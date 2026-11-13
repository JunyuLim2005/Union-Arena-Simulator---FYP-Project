using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentBackendReviewTests
    {
        [Test]
        public async Task Catalog_lifecycle_publishes_only_the_successful_active_locator()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var locations = new RecordingActiveCatalogLocationResolver();
            var backend = new AddressablesCardContentBackend(
                "C:/tmp/card-content-review",
                RuntimePlatform.WindowsPlayer,
                loader,
                null,
                locations);

            CardContentBackendResult loaded = await backend
                .LoadActiveCatalogAsync(Version("old"), CancellationToken.None);
            Assert.That(loaded.IsSuccess, Is.True);
            Assert.That(locations.Active, Is.SameAs(oldHandle.Locator));

            Task<CardContentBackendResult> failedActivation = backend
                .ActivateCatalogAsync(Manifest("failed"), CancellationToken.None);
            FakeCatalogHandle failedHandle = loader.LastIssuedHandle;
            loader.ResolveLastIssued(success: false);
            Assert.That((await failedActivation).Status,
                Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(locations.Active, Is.SameAs(oldHandle.Locator));
            Assert.That(locations.Active, Is.Not.SameAs(failedHandle.Locator));

            backend.Dispose();
            Assert.That(locations.Active, Is.Null);
        }

        [Test]
        public async Task FakeCardContentBackend_returns_queued_results_in_order()
        {
            var backend = new FakeCardContentBackend();
            CardBundleRecord bundle = Bundle("bundle-a");
            CardContentManifest manifest = Manifest("v2");
            ActiveContentVersion version = Version("v1");

            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Failure(CardContentBackendStatus.CatalogFailure, "load failed"));
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(bundle, true);
            backend.EnqueueStage(CardContentBackendResult.Success());
            backend.EnqueueActivate(CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "activate cancelled"));

            CardContentBackendResult load = await backend.LoadActiveCatalogAsync(version, CancellationToken.None);
            CardContentBackendResult<CardContentManifest> fetched = await backend.FetchManifestAsync(new Uri("https://cdn.example.com/releases/v2/manifest.json"), CancellationToken.None);
            bool cached = backend.IsBundleCached(bundle);
            CardContentBackendResult staged = await backend.StageBundleAsync(bundle, null, CancellationToken.None);
            CardContentBackendResult activated = await backend.ActivateCatalogAsync(manifest, CancellationToken.None);

            Assert.That(load.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(fetched.Value, Is.SameAs(manifest));
            Assert.That(cached, Is.True);
            Assert.That(staged.Status, Is.EqualTo(CardContentBackendStatus.Success));
            Assert.That(activated.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
        }

        [Test]
        public async Task StageBundleAsync_when_staging_directory_cannot_be_created_returns_cache_failure()
        {
            var files = new ThrowingStagingFileSystem();
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, new DeferredCatalogLoader(), files);

            CardContentBackendResult result = await backend.StageBundleAsync(Bundle("directory-failure"), null, CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CacheFailure));
            Assert.That(files.SweepCalled, Is.False);
        }

        [Test]
        public void StagingFileSystem_next_sweep_removes_stale_temp_without_deleting_active_temp_or_resumable_part()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "card-content-review-" + Guid.NewGuid().ToString("N"));
            string stale = System.IO.Path.Combine(root, "stale.tmp");
            string active = System.IO.Path.Combine(root, "active.tmp");
            string part = System.IO.Path.Combine(root, "bundle.sha.part");
            var files = new CardContentStagingFileSystem();
            try
            {
                files.EnsureDirectory(root);
                System.IO.File.WriteAllText(stale, "stale");
                System.IO.File.WriteAllText(active, "active");
                System.IO.File.WriteAllText(part, "prefix");

                files.SweepStaleTemporaryFiles(root, path => string.Equals(path, active, StringComparison.OrdinalIgnoreCase));

                Assert.That(System.IO.File.Exists(stale), Is.False);
                Assert.That(System.IO.File.Exists(active), Is.True);
                Assert.That(System.IO.File.ReadAllText(part), Is.EqualTo("prefix"));
            }
            finally
            {
                if (System.IO.Directory.Exists(root))
                {
                    System.IO.Directory.Delete(root, true);
                }
            }
        }

        [Test]
        public async Task ActivateCatalogAsync_when_cancellation_arrives_after_deferred_success_rejects_candidate_and_preserves_old_catalog()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            await backend.LoadActiveCatalogAsync(Version("old"), CancellationToken.None);

            using (var cancellation = new CancellationTokenSource())
            {
                Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest("new"), cancellation.Token);
                FakeCatalogHandle candidate = loader.LastIssuedHandle;
                cancellation.Cancel();
                loader.ResolveLastIssued(success: true);
                CardContentBackendResult result = await activation;
                for (int attempt = 0; attempt < 10 && candidate.ReleaseCount == 0; attempt++)
                {
                    await Task.Yield();
                }

                Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
                Assert.That(candidate.ReleaseCount, Is.EqualTo(1));
                Assert.That(loader.Removed, Does.Contain(candidate.Locator));
                Assert.That(oldHandle.ReleaseCount, Is.EqualTo(0));
                Assert.That(loader.Removed, Has.None.EqualTo(oldHandle.Locator));
            }

            backend.Dispose();
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(oldHandle.Locator));
        }

        [Test]
        public async Task ActivateCatalogAsync_when_failed_candidate_invalidates_getters_after_release_returns_catalog_failure_once()
        {
            var loader = new DeferredCatalogLoader();
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest("failed"), CancellationToken.None);
            FakeCatalogHandle candidate = loader.LastIssuedHandle;
            candidate.ThrowOnGetterAfterRelease = true;
            loader.ResolveLastIssued(success: false);

            CardContentBackendResult result = await activation;

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(candidate.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ActivateCatalogAsync_when_loader_is_still_pending_returns_cancelled_before_native_completion_and_eventually_releases_candidate()
        {
            var loader = new DeferredCatalogLoader();
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            using (var cancellation = new CancellationTokenSource())
            {
                Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest("cancelled-native"), cancellation.Token);
                FakeCatalogHandle candidate = loader.LastIssuedHandle;
                cancellation.Cancel();

                Task completed = await Task.WhenAny(activation, Task.Delay(250));
                Assert.That(completed, Is.SameAs(activation));
                Assert.That((await activation).Status, Is.EqualTo(CardContentBackendStatus.Cancelled));

                loader.ResolveLastIssued(success: true);
                for (int attempt = 0; attempt < 10 && candidate.ReleaseCount == 0; attempt++)
                {
                    await Task.Yield();
                }

                Assert.That(loader.Removed, Does.Contain(candidate.Locator));
                Assert.That(candidate.ReleaseCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task Dispose_when_locator_removal_throws_still_releases_the_detached_handle_once()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            await backend.LoadActiveCatalogAsync(Version("old"), CancellationToken.None);
            loader.ThrowOnNextRemove = oldHandle.Locator;

            Assert.DoesNotThrow(() => backend.Dispose());
            backend.Dispose();

            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Dispose_during_in_flight_catalog_load_rejects_candidate_and_keeps_old_catalog_active()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            await backend.LoadActiveCatalogAsync(Version("old"), CancellationToken.None);

            Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest("new"), CancellationToken.None);
            FakeCatalogHandle candidate = loader.LastIssuedHandle;
            backend.Dispose();
            loader.ResolveLastIssued(success: true);
            CardContentBackendResult result = await activation;

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
            Assert.That(candidate.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(candidate.Locator));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(oldHandle.Locator));
        }

        [Test]
        public async Task ActivateCatalogAsync_when_two_activations_overlap_rejects_superseded_candidate_without_retiring_old_catalog()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            await backend.LoadActiveCatalogAsync(Version("old"), CancellationToken.None);

            Task<CardContentBackendResult> first = backend.ActivateCatalogAsync(Manifest("new-1"), CancellationToken.None);
            FakeCatalogHandle firstCandidate = loader.LastIssuedHandle;
            Task<CardContentBackendResult> second = backend.ActivateCatalogAsync(Manifest("new-2"), CancellationToken.None);
            FakeCatalogHandle secondCandidate = loader.LastIssuedHandle;

            loader.Resolve("new-1", success: true);
            CardContentBackendResult firstResult = await first;

            Assert.That(firstResult.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
            Assert.That(firstCandidate.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(firstCandidate.Locator));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(0));
            Assert.That(loader.Removed, Has.None.EqualTo(oldHandle.Locator));

            loader.Resolve("new-2", success: true);
            CardContentBackendResult secondResult = await second;

            Assert.That(secondResult.Status, Is.EqualTo(CardContentBackendStatus.Success));
            Assert.That(secondCandidate.ReleaseCount, Is.EqualTo(0));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(oldHandle.Locator));

            backend.Dispose();
            Assert.That(secondCandidate.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(secondCandidate.Locator));
        }

        [Test]
        public async Task ActivateCatalogAsync_when_old_release_throws_rolls_back_candidate_and_preserves_old_catalog()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            await backend.LoadActiveCatalogAsync(Version("old"), CancellationToken.None);

            oldHandle.ThrowOnNextRelease = true;
            Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest("new"), CancellationToken.None);
            FakeCatalogHandle candidate = loader.LastIssuedHandle;
            loader.ResolveLastIssued(success: true);
            CardContentBackendResult result = await activation;

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(candidate.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(candidate.Locator));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(0));
            Assert.That(loader.Removed, Has.None.EqualTo(oldHandle.Locator));

            oldHandle.ThrowOnNextRelease = false;
            backend.Dispose();
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(oldHandle.Locator));
        }

        [Test]
        public async Task ActivateCatalogAsync_when_old_locator_removal_throws_rolls_back_candidate_and_preserves_old_catalog()
        {
            var loader = new DeferredCatalogLoader();
            FakeCatalogHandle oldHandle = loader.EnqueueSuccess("old");
            var backend = new AddressablesCardContentBackend("C:/tmp/card-content-review", RuntimePlatform.WindowsPlayer, loader);
            await backend.LoadActiveCatalogAsync(Version("old"), CancellationToken.None);

            loader.ThrowOnNextRemove = oldHandle.Locator;
            Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest("new"), CancellationToken.None);
            FakeCatalogHandle candidate = loader.LastIssuedHandle;
            loader.ResolveLastIssued(success: true);
            CardContentBackendResult result = await activation;

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(candidate.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(candidate.Locator));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Has.None.EqualTo(oldHandle.Locator));

            loader.ThrowOnNextRemove = null;
            backend.Dispose();
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Does.Contain(oldHandle.Locator));
        }

        private static ActiveContentVersion Version(string version)
        {
            return new ActiveContentVersion
            {
                ContentVersion = version,
                CatalogUrl = "https://cdn.example.com/releases/" + version + "/catalog.json",
                CatalogHash = new string('0', 32),
                InstalledAtUtc = new DateTime(2026, 8, 22, 1, 2, 3, DateTimeKind.Utc)
            };
        }

        private static CardContentManifest Manifest(string version)
        {
            return new CardContentManifest
            {
                ContentVersion = version,
                CatalogUrl = "https://cdn.example.com/releases/" + version + "/catalog.json",
                CatalogHash = new string('0', 32),
                Platform = "WindowsPlayer",
                Bundles = new List<CardBundleRecord>()
            };
        }

        private static CardBundleRecord Bundle(string name)
        {
            return new CardBundleRecord
            {
                Name = name,
                Url = "https://cdn.example.com/releases/v1/" + name,
                SizeBytes = 128,
                Sha256 = new string('a', 64),
                Hash128 = new string('1', 32)
            };
        }

        private sealed class DeferredCatalogLoader : ICardContentCatalogLoader
        {
            private readonly Queue<FakeCatalogHandle> immediate = new Queue<FakeCatalogHandle>();
            private readonly Dictionary<string, TaskCompletionSource<ICardContentCatalogHandle>> deferred = new Dictionary<string, TaskCompletionSource<ICardContentCatalogHandle>>(StringComparer.Ordinal);
            private readonly Dictionary<string, FakeCatalogHandle> deferredHandles = new Dictionary<string, FakeCatalogHandle>(StringComparer.Ordinal);

            public readonly List<IResourceLocator> Removed = new List<IResourceLocator>();

            public IResourceLocator ThrowOnNextRemove { get; set; }

            public FakeCatalogHandle LastIssuedHandle { get; private set; }

            public FakeCatalogHandle EnqueueSuccess(string id)
            {
                var handle = new FakeCatalogHandle(new FakeLocator(id), true);
                immediate.Enqueue(handle);
                return handle;
            }

            public Task<ICardContentCatalogHandle> LoadAsync(string catalogUrl, CancellationToken cancellationToken)
            {
                if (immediate.Count > 0)
                {
                    LastIssuedHandle = immediate.Dequeue();
                    return Task.FromResult<ICardContentCatalogHandle>(LastIssuedHandle);
                }

                Uri uri = new Uri(catalogUrl);
                string[] segments = uri.AbsolutePath.TrimEnd('/').Split('/');
                string id = segments[segments.Length - 2];
                LastIssuedHandle = new FakeCatalogHandle(new FakeLocator(id), true);
                var source = new TaskCompletionSource<ICardContentCatalogHandle>(TaskCreationOptions.RunContinuationsAsynchronously);
                deferred[id] = source;
                deferredHandles[id] = LastIssuedHandle;
                return source.Task;
            }

            public void ResolveLastIssued(bool success)
            {
                LastIssuedHandle.Succeeded = success;
                Resolve(((FakeLocator)LastIssuedHandle.Locator).LocatorId, success);
            }

            public void Resolve(string id, bool success)
            {
                TaskCompletionSource<ICardContentCatalogHandle> source = deferred[id];
                FakeCatalogHandle handle = deferredHandles[id];
                handle.Succeeded = success;
                source.SetResult(handle);
                deferred.Remove(id);
                deferredHandles.Remove(id);
            }

            public void RemoveLocator(IResourceLocator locator)
            {
                if (ThrowOnNextRemove == locator)
                {
                    ThrowOnNextRemove = null;
                    throw new InvalidOperationException("remove failed");
                }

                Removed.Add(locator);
            }
        }

        private sealed class ThrowingStagingFileSystem : ICardContentStagingFileSystem
        {
            public bool SweepCalled { get; private set; }

            public void EnsureDirectory(string path)
            {
                throw new UnauthorizedAccessException("denied");
            }

            public void SweepStaleTemporaryFiles(string root, Func<string, bool> isActive)
            {
                SweepCalled = true;
            }

            public Exception TryDeleteFile(string path)
            {
                return null;
            }
        }

        private sealed class FakeCatalogHandle : ICardContentCatalogHandle
        {
            public FakeCatalogHandle(IResourceLocator locator, bool succeeded)
            {
                Locator = locator;
                Succeeded = succeeded;
            }

            public bool ThrowOnNextRelease { get; set; }
            public bool ThrowOnGetterAfterRelease { get; set; }

            public bool Succeeded
            {
                get { ThrowIfReleased(); return succeeded; }
                set { succeeded = value; }
            }
            private bool succeeded;

            public IResourceLocator Locator
            {
                get { ThrowIfReleased(); return locator; }
                private set { locator = value; }
            }
            private IResourceLocator locator;

            public Exception Error
            {
                get { ThrowIfReleased(); return Succeeded ? null : new InvalidOperationException("catalog failed"); }
            }

            public int ReleaseCount { get; private set; }

            public void Release()
            {
                if (ThrowOnNextRelease)
                {
                    ThrowOnNextRelease = false;
                    throw new InvalidOperationException("release failed");
                }

                ReleaseCount++;
            }

            private void ThrowIfReleased()
            {
                if (ThrowOnGetterAfterRelease && ReleaseCount > 0)
                {
                    throw new InvalidOperationException("released handle getter");
                }
            }
        }

        private sealed class FakeLocator : IResourceLocator
        {
            public FakeLocator(string id)
            {
                LocatorId = id;
            }

            public string LocatorId { get; private set; }

            public IEnumerable<object> Keys
            {
                get { return Array.Empty<object>(); }
            }

            public IEnumerable<IResourceLocation> AllLocations
            {
                get { return Array.Empty<IResourceLocation>(); }
            }

            public bool Locate(object key, Type type, out IList<IResourceLocation> locations)
            {
                locations = null;
                return false;
            }
        }

        private sealed class RecordingActiveCatalogLocationResolver :
            IActiveCatalogLocationResolver
        {
            public IResourceLocator Active { get; private set; }

            public void Activate(IResourceLocator locator)
            {
                Active = locator;
            }

            public void Deactivate(IResourceLocator locator)
            {
                if (ReferenceEquals(Active, locator)) Active = null;
            }

            public bool TryLocate(object key, Type type,
                out IResourceLocation location)
            {
                location = null;
                return false;
            }
        }
    }
}
