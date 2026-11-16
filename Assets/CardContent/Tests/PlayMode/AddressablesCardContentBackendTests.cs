using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class AddressablesCardContentBackendTests
    {
        private string temporaryRoot;
        private string bundleName;
        private byte[] bundleBytes;
        private string bundleHash;

        [SetUp]
        public void SetUp()
        {
            temporaryRoot = Path.Combine(Path.GetTempPath(), "FYP-CardContent-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryRoot);
            string fixtureRoot = Path.GetFullPath(Path.Combine("Library", "CardContentTask4Fixture"));
            string readyPath = Path.Combine(fixtureRoot, "ready.json");
            Assert.That(File.Exists(readyPath), Is.True, "Run CardContentTestBundleBuilder.Build before PlayMode tests.");
            FixtureMetadata metadata = JsonUtility.FromJson<FixtureMetadata>(File.ReadAllText(readyPath));
            Assert.That(metadata, Is.Not.Null, "The Task 4 fixture ready metadata is invalid JSON.");
            Assert.That(metadata.SchemaVersion, Is.EqualTo(1), "The Task 4 fixture schema is unsupported; rebuild it.");
            Assert.That(metadata.BundleName, Is.EqualTo("card-content-task4-test"));
            Assert.That(metadata.Hash128, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(metadata.Sha256, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(metadata.SizeBytes, Is.GreaterThan(0));
            bundleName = metadata.BundleName;
            string bundlePath = Path.Combine(fixtureRoot, bundleName);
            Assert.That(File.Exists(bundlePath), Is.True, "The Task 4 fixture bundle is missing; rebuild it.");
            bundleBytes = File.ReadAllBytes(bundlePath);
            bundleHash = metadata.Hash128;
            Assert.That(bundleBytes.LongLength, Is.EqualTo(metadata.SizeBytes));
            Assert.That(Sha256(bundleBytes), Is.EqualTo(metadata.Sha256));
        }

        [TearDown]
        public void TearDown()
        {
            Caching.ClearAllCachedVersions(bundleName);
            if (Directory.Exists(temporaryRoot))
            {
                Directory.Delete(temporaryRoot, true);
            }
        }

        [UnityTest]
        public IEnumerator LoopbackLargeBundleCompletesWithExistingRequestHelper()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            using (var server = new LoopbackHttpServer())
            {
                server.Add("/bundle", bundleBytes);
                string destination = Path.Combine(temporaryRoot, "reference.part");
                var request = new UnityWebRequest(server.UriFor("/bundle").AbsoluteUri, UnityWebRequest.kHttpVerbGET)
                { downloadHandler = new DownloadHandlerFile(destination) { removeFileOnAbort = false } };
                Task<string> task = UnityWebRequestTask.SendAsync(request, CancellationToken.None,
                    completed => completed.result == UnityWebRequest.Result.Success ? null : completed.error);
                yield return Await(task);
                Assert.That(task.Result, Is.Null, "Server error: " + server.Error);
                Assert.That(File.ReadAllBytes(destination), Is.EqualTo(bundleBytes));
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_DownloadsValidBundleIntoUnityCacheAndCleansTemp()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                server.Add("/bundle", bundleBytes);
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                var progress = new ProgressRecorder();

                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, progress, CancellationToken.None);
                yield return Await(task);

                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Success), task.Result.ErrorMessage + "; server: " + server.Error);
                Assert.That(backend.IsBundleCached(record), Is.True);
                Assert.That(progress.Values, Is.Not.Empty);
                Assert.That(progress.Values.Select(value => value.DownloadedBytes), Is.Ordered.Ascending);
                Assert.That(progress.Values.Last().DownloadedBytes, Is.EqualTo(bundleBytes.LongLength));
                AssertNoTemporaryFiles();
                Assert.That(File.Exists(PartPath(record)), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_WhenAlreadyCached_DoesNotDownloadAgain()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                server.Add("/bundle", bundleBytes);
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Task<CardContentBackendResult> first = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(first);
                int requestCount = server.RequestCount;
                File.WriteAllText(PartPath(record), "stale prefix");
                var progress = new ProgressRecorder();

                Task<CardContentBackendResult> second = backend.StageBundleAsync(record, progress, CancellationToken.None);
                yield return Await(second);

                Assert.That(first.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(second.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(server.RequestCount, Is.EqualTo(requestCount));
                Assert.That(File.ReadAllText(PartPath(record)), Is.EqualTo("stale prefix"));
                Assert.That(progress.Values.Single().DownloadedBytes, Is.EqualTo(record.SizeBytes));
                AssertNoTemporaryFiles();
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_ReimportsDeletedDataAfterCacheIsReopened()
        {
            Cache originalCache = Caching.currentCacheForWriting;
            string cachePath = Path.Combine(temporaryRoot, "cache");
            Directory.CreateDirectory(cachePath);
            var selector = new UnityCardContentCacheSelector();
            try
            {
                selector.SelectForWriting(cachePath);
                using (var server = new LoopbackHttpServer())
                using (var backend = Backend())
                {
                    server.Add("/bundle", bundleBytes);
                    CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                    Task<CardContentBackendResult> initial = backend.StageBundleAsync(record, null, CancellationToken.None);
                    yield return Await(initial);
                    Assert.That(initial.Result.IsSuccess, Is.True, initial.Result.ErrorMessage);
                    foreach (string removedPart in new[] { "__data", "__info", "version-directory" })
                    {
                        string[] cachedFiles = Directory.GetFiles(cachePath, "__data", SearchOption.AllDirectories);
                        Assert.That(cachedFiles, Has.Length.EqualTo(1));
                        string versionDirectory = Path.GetDirectoryName(cachedFiles[0]);
                        if (removedPart == "version-directory")
                        {
                            StringAssert.StartsWith(Path.GetFullPath(cachePath) + Path.DirectorySeparatorChar,
                                Path.GetFullPath(versionDirectory));
                            Directory.Delete(versionDirectory, true);
                        }
                        else
                        {
                            File.Delete(Path.Combine(versionDirectory, removedPart));
                        }
                        Caching.currentCacheForWriting = originalCache;
                        Assert.That(Caching.RemoveCache(Caching.GetCacheByPath(cachePath)), Is.True);
                        selector.SelectForWriting(cachePath);

                        Assert.That(backend.IsBundleCached(record), Is.False, removedPart);
                        int requestsBeforeRepair = server.RequestCount;
                        Task<CardContentBackendResult> repaired = backend.StageBundleAsync(record, null, CancellationToken.None);
                        yield return Await(repaired);
                        Assert.That(repaired.Result.IsSuccess, Is.True, repaired.Result.ErrorMessage);
                        Assert.That(server.RequestCount, Is.GreaterThan(requestsBeforeRepair));
                        Assert.That(Directory.GetFiles(cachePath, "__data", SearchOption.AllDirectories), Has.Length.EqualTo(1));
                        Assert.That(backend.IsBundleCached(record), Is.True);
                    }
                }
            }
            finally
            {
                Caching.ClearAllCachedVersions(bundleName);
                Caching.currentCacheForWriting = originalCache;
                Cache cache = Caching.GetCacheByPath(cachePath);
                if (cache.valid) Caching.RemoveCache(cache);
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_ReportsIntegrityFailureForWrongSizeShaOrHash()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                server.Add("/bundle", bundleBytes);
                var records = new[]
                {
                    new CardBundleRecord
                    {
                        Name = bundleName + "-size-mismatch",
                        Url = server.UriFor("/bundle").AbsoluteUri,
                        SizeBytes = bundleBytes.Length + 1L,
                        Sha256 = Sha256(bundleBytes),
                        Hash128 = new string('1', 32)
                    },
                    new CardBundleRecord
                    {
                        Name = bundleName + "-sha-mismatch",
                        Url = server.UriFor("/bundle").AbsoluteUri,
                        SizeBytes = bundleBytes.Length,
                        Sha256 = new string('0', 64),
                        Hash128 = new string('2', 32)
                    },
                    Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), "not-a-hash")
                };

                foreach (CardBundleRecord record in records)
                {
                    Task<CardContentBackendResult> task = backend.StageBundleAsync(record, null, CancellationToken.None);
                    yield return Await(task);
                    Assert.That(
                        task.Result.Status,
                        Is.EqualTo(CardContentBackendStatus.IntegrityFailure),
                        "Record {0} ({1}, {2}, {3}) returned {4}.",
                        record.Name,
                        record.SizeBytes,
                        record.Sha256,
                        record.Hash128,
                        task.Result.Status);
                    AssertNoTemporaryFiles();
                }
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_WhenBytesMatchManifestButAreNotAnAssetBundle_ReturnsCacheFailure()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                byte[] invalidBundle = Encoding.UTF8.GetBytes("this is not an AssetBundle");
                server.Add("/not-a-bundle", invalidBundle);
                CardBundleRecord record = new CardBundleRecord
                {
                    Name = bundleName + "-invalid-import",
                    Url = server.UriFor("/not-a-bundle").AbsoluteUri,
                    SizeBytes = invalidBundle.Length,
                    Sha256 = Sha256(invalidBundle),
                    Hash128 = new string('3', 32)
                };

                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(task);

                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.CacheFailure));
                Assert.That(File.ReadAllBytes(PartPath(record)), Is.EqualTo(invalidBundle));
                AssertNoTemporaryFiles();
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_ReportsNetworkFailureFor404AndCleansTemp()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                CardBundleRecord record = Record(server.UriFor("/missing"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(task);

                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.NetworkFailure));
                AssertNoTemporaryFiles();
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_AbortsSlowRequestOnCancellationAndCleansTemp()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            using (var cancellation = new CancellationTokenSource())
            {
                server.AddSlow("/slow", bundleBytes);
                CardBundleRecord record = Record(server.UriFor("/slow"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, null, cancellation.Token);
                yield return WaitUntil(() => server.RequestCount > 0);
                cancellation.Cancel();
                yield return Await(task);

                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
                AssertNoTemporaryFiles();
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_ResumesPrefixWithRangeAndImportsIntoCache()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                server.AddRange("/bundle", bundleBytes);
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Directory.CreateDirectory(StagingRoot);
                File.WriteAllBytes(PartPath(record), bundleBytes.Take(32).ToArray());
                var progress = new ProgressRecorder();
                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, progress, CancellationToken.None);
                yield return Await(task);
                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(server.RangeHeaders, Is.EqualTo(new[] { "bytes=32-" }));
                Assert.That(progress.Values.First().DownloadedBytes, Is.EqualTo(32));
                Assert.That(backend.IsBundleCached(record), Is.True);
                Assert.That(File.Exists(PartPath(record)), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_WhenServerIgnoresRange_RestartsOnce()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                server.Add("/bundle", bundleBytes);
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Directory.CreateDirectory(StagingRoot);
                File.WriteAllBytes(PartPath(record), bundleBytes.Take(32).ToArray());
                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(task);
                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(server.RangeHeaders, Is.EqualTo(new[] { "bytes=32-", null }));
                Assert.That(server.RequestCount, Is.EqualTo(2));
                Assert.That(File.Exists(PartPath(record)), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_CompletePartImportsWithoutHttpRequest()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Directory.CreateDirectory(StagingRoot);
                File.WriteAllBytes(PartPath(record), bundleBytes);
                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(task);
                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(server.RequestCount, Is.Zero);
                Assert.That(backend.IsBundleCached(record), Is.True);
                Assert.That(File.Exists(PartPath(record)), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_CancelledInitial200RetainsPrefixAndNextCallResumes()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            using (var cancellation = new CancellationTokenSource())
            {
                server.AddRange("/bundle", bundleBytes, slow: true);
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Assert.That(File.Exists(PartPath(record)), Is.False);
                var progress = new ProgressRecorder();
                Task<CardContentBackendResult> interrupted = backend.StageBundleAsync(record, progress, cancellation.Token);
                yield return WaitUntil(() => progress.Values.Any(value => value.DownloadedBytes > 0));
                cancellation.Cancel();
                yield return Await(interrupted);

                Assert.That(interrupted.Result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
                Assert.That(File.ReadAllBytes(PartPath(record)), Is.EqualTo(bundleBytes.Take(32)));
                server.AddRange("/bundle", bundleBytes);
                Task<CardContentBackendResult> resumed = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(resumed);

                Assert.That(resumed.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(server.RangeHeaders, Is.EqualTo(new[] { null, "bytes=32-" }));
                Assert.That(backend.IsBundleCached(record), Is.True);
                Assert.That(File.Exists(PartPath(record)), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator StageBundleAsync_Cancelled206RetainsNewBytes()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            using (var cancellation = new CancellationTokenSource())
            {
                server.AddRange("/bundle", bundleBytes, slow: true);
                CardBundleRecord record = Record(server.UriFor("/bundle"), bundleBytes.Length, Sha256(bundleBytes), bundleHash);
                Directory.CreateDirectory(StagingRoot);
                File.WriteAllBytes(PartPath(record), bundleBytes.Take(32).ToArray());
                var progress = new ProgressRecorder();
                Task<CardContentBackendResult> task = backend.StageBundleAsync(record, progress, cancellation.Token);
                yield return WaitUntil(() => progress.Values.Any(value => value.DownloadedBytes > 32));
                cancellation.Cancel();
                yield return Await(task);
                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
                Assert.That(File.ReadAllBytes(PartPath(record)), Is.EqualTo(bundleBytes.Take(64)));
            }
        }

        [UnityTest]
        public IEnumerator FetchManifestAsync_DistinguishesHttpAndStrictParseFailures()
        {
            using (var server = new LoopbackHttpServer())
            using (var backend = Backend())
            {
                server.Add("/invalid", Encoding.UTF8.GetBytes("{}"), "application/json");
                Task<CardContentBackendResult<CardContentManifest>> http = backend.FetchManifestAsync(server.UriFor("/missing"), CancellationToken.None);
                yield return Await(http);
                Task<CardContentBackendResult<CardContentManifest>> parse = backend.FetchManifestAsync(server.UriFor("/invalid"), CancellationToken.None);
                yield return Await(parse);

                Assert.That(http.Result.Status, Is.EqualTo(CardContentBackendStatus.NetworkFailure));
                Assert.That(parse.Result.Status, Is.EqualTo(CardContentBackendStatus.ManifestFailure));
            }
        }

        [UnityTest]
        public IEnumerator UnityCatalogBytesDownloader_persists_a_loopback_download_in_the_real_active_artifact_store()
        {
            byte[] catalogBytes = Encoding.UTF8.GetBytes("{\"locatorId\":\"loopback-catalog\"}");
            string hash = CatalogArtifactHash.Compute(catalogBytes);
            var store = new ActiveCatalogArtifactStore(Path.Combine(temporaryRoot, "catalogs"));
            using (var server = new LoopbackHttpServer())
            {
                server.Add("/catalog.json", catalogBytes, "application/json");
                Task<byte[]> download = new UnityCatalogBytesDownloader().DownloadAsync(server.UriFor("/catalog.json").AbsoluteUri, CancellationToken.None);
                yield return Await(download);
                store.Save(hash, download.Result);
            }

            Assert.That(store.TryRead(hash, out byte[] saved), Is.True);
            Assert.That(saved, Is.EqualTo(catalogBytes));
            Assert.That(store.GetUri(hash).IsFile, Is.True);
            Assert.That(File.Exists(store.GetUri(hash).LocalPath), Is.True);
        }

        [UnityTest]
        public IEnumerator ActivateCatalogAsync_SwitchesOnlyAfterSuccessfulLoadAndReleasesOwnedHandles()
        {
            var loader = new FakeCatalogLoader();
            var oldHandle = loader.EnqueueSuccess("old");
            var failedHandle = loader.EnqueueFailure("new-failed");
            var newHandle = loader.EnqueueSuccess("new");
            var backend = new AddressablesCardContentBackend(StagingRoot, RuntimePlatform.WindowsPlayer, loader);

            Task<CardContentBackendResult> loadOld = backend.LoadActiveCatalogAsync(Version("https://cdn.example.com/releases/v1/catalog.json"), CancellationToken.None);
            yield return Await(loadOld);
            Task<CardContentBackendResult> failed = backend.ActivateCatalogAsync(Manifest("https://cdn.example.com/releases/v2/catalog.json"), CancellationToken.None);
            yield return Await(failed);

            Assert.That(loadOld.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
            Assert.That(failed.Result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(failedHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(0));
            Assert.That(loader.Removed, Is.Empty);

            Task<CardContentBackendResult> succeeded = backend.ActivateCatalogAsync(Manifest("https://cdn.example.com/releases/v3/catalog.json"), CancellationToken.None);
            yield return Await(succeeded);
            Assert.That(succeeded.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
            Assert.That(oldHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Is.EqualTo(new[] { oldHandle.Locator }));

            backend.Dispose();
            Assert.That(newHandle.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.Removed, Is.EqualTo(new[] { oldHandle.Locator, newHandle.Locator }));
        }

        private AddressablesCardContentBackend Backend()
        {
            return new AddressablesCardContentBackend(StagingRoot);
        }

        private string StagingRoot
        {
            get { return Path.Combine(temporaryRoot, "staging"); }
        }

        private string PartPath(CardBundleRecord record) => Path.Combine(StagingRoot, record.Name + "." + record.Sha256 + ".part");

        private void AssertNoTemporaryFiles()
        {
            string[] files = Directory.Exists(StagingRoot) ? Directory.GetFiles(StagingRoot, "*.tmp") : new string[0];
            Assert.That(files, Is.Empty);
        }

        private CardBundleRecord Record(Uri uri, long size, string sha256, string hash128)
        {
            return new CardBundleRecord
            {
                Name = bundleName,
                Url = uri.AbsoluteUri,
                SizeBytes = size,
                Sha256 = sha256,
                Hash128 = hash128
            };
        }

        private static string Sha256(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static ActiveContentVersion Version(string url)
        {
            return new ActiveContentVersion { CatalogUrl = url, CatalogHash = new string('0', 32), ContentVersion = "v1", InstalledAtUtc = DateTime.UtcNow };
        }

        private static CardContentManifest Manifest(string url)
        {
            return new CardContentManifest { CatalogUrl = url, CatalogHash = new string('0', 32), ContentVersion = "v2", Platform = "WindowsPlayer", Bundles = new List<CardBundleRecord>() };
        }

        private static IEnumerator Await(Task task)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!task.IsCompleted)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Timed out waiting for the backend task to converge.");
                yield return null;
            }

            if (task.IsFaulted)
            {
                throw task.Exception;
            }
        }

        private static IEnumerator WaitUntil(Func<bool> predicate)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!predicate())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Timed out waiting for the fixture request.");
                yield return null;
            }
        }

        private sealed class ProgressRecorder : IProgress<CardDownloadProgress>
        {
            public readonly List<CardDownloadProgress> Values = new List<CardDownloadProgress>();
            public void Report(CardDownloadProgress value) { Values.Add(value); }
        }

        [Serializable]
        private sealed class FixtureMetadata
        {
            public int SchemaVersion;
            public string BundleName;
            public string Hash128;
            public string Sha256;
            public long SizeBytes;
        }

        private sealed class FakeCatalogLoader : ICardContentCatalogLoader
        {
            private readonly Queue<ICardContentCatalogHandle> outcomes = new Queue<ICardContentCatalogHandle>();
            public readonly List<IResourceLocator> Removed = new List<IResourceLocator>();

            public FakeCatalogHandle EnqueueSuccess(string id)
            {
                var handle = new FakeCatalogHandle(new FakeLocator(id), true);
                outcomes.Enqueue(handle);
                return handle;
            }

            public FakeCatalogHandle EnqueueFailure(string id)
            {
                var handle = new FakeCatalogHandle(new FakeLocator(id), false);
                outcomes.Enqueue(handle);
                return handle;
            }

            public Task<ICardContentCatalogHandle> LoadAsync(string catalogUrl, CancellationToken cancellationToken)
            {
                return Task.FromResult(outcomes.Dequeue());
            }

            public void RemoveLocator(IResourceLocator locator) { Removed.Add(locator); }
        }

        private sealed class FakeCatalogHandle : ICardContentCatalogHandle
        {
            public FakeCatalogHandle(IResourceLocator locator, bool succeeded) { Locator = locator; Succeeded = succeeded; }
            public bool Succeeded { get; private set; }
            public IResourceLocator Locator { get; private set; }
            public Exception Error { get { return Succeeded ? null : new InvalidOperationException("catalog failed"); } }
            public int ReleaseCount { get; private set; }
            public void Release() { ReleaseCount++; }
        }

        private sealed class FakeLocator : IResourceLocator
        {
            public FakeLocator(string id) { LocatorId = id; }
            public string LocatorId { get; private set; }
            public IEnumerable<object> Keys { get { return new object[0]; } }
            public IEnumerable<IResourceLocation> AllLocations { get { return new IResourceLocation[0]; } }
            public bool Locate(object key, Type type, out IList<IResourceLocation> locations) { locations = null; return false; }
        }

        private sealed class LoopbackHttpServer : IDisposable
        {
            private readonly TcpListener listener;
            private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
            private readonly Dictionary<string, Response> responses = new Dictionary<string, Response>(StringComparer.Ordinal);
            private readonly Task serverTask;
            private int requestCount;
            public Exception Error;
            public readonly List<string> RangeHeaders = new List<string>();

            public LoopbackHttpServer()
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                serverTask = RunAsync();
            }

            public int RequestCount { get { return Volatile.Read(ref requestCount); } }
            public Uri UriFor(string path) { return new Uri("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + path); }
            public void Add(string path, byte[] body, string contentType = "application/octet-stream") { responses[path] = new Response(body, contentType, false); }
            public void AddSlow(string path, byte[] body) { responses[path] = new Response(body, "application/octet-stream", true); }
            public void AddRange(string path, byte[] body, bool slow = false) { responses[path] = new Response(body, "application/octet-stream", slow) { SupportsRange = true }; }

            public void Dispose()
            {
                cancellation.Cancel();
                listener.Stop();
                try { serverTask.GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
                cancellation.Dispose();
            }

            private async Task RunAsync()
            {
                while (!cancellation.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                    catch (ObjectDisposedException) { break; }
                    catch (SocketException) when (cancellation.IsCancellationRequested) { break; }
                    _ = ObserveClientAsync(client);
                }
            }

            private async Task ObserveClientAsync(TcpClient client)
            {
                try { await HandleAsync(client).ConfigureAwait(false); }
                catch (Exception exception) { Error = exception; }
            }

            private async Task HandleAsync(TcpClient client)
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true))
                {
                    string requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
                    string line;
                    string range = null;
                    do
                    {
                        line = await reader.ReadLineAsync().ConfigureAwait(false);
                        if (line != null && line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase))
                            range = line.Substring(6).Trim();
                    } while (!string.IsNullOrEmpty(line));
                    RangeHeaders.Add(range);
                    Interlocked.Increment(ref requestCount);
                    string path = requestLine == null ? string.Empty : requestLine.Split(' ')[1];
                    Response response;
                    if (!responses.TryGetValue(path, out response))
                    {
                        byte[] notFound = Encoding.UTF8.GetBytes("not found");
                        await WriteAsync(stream, "HTTP/1.1 404 Not Found", notFound, "text/plain").ConfigureAwait(false);
                        await FinishResponseAsync(stream).ConfigureAwait(false);
                        return;
                    }

                    if (response.SupportsRange && (range != null || response.Slow))
                    {
                        int offset = range == null ? 0 : int.Parse(range.Substring(6).TrimEnd('-'));
                        byte[] body = response.Body.Skip(offset).ToArray();
                        string headers = (range == null ? "HTTP/1.1 200 OK" : "HTTP/1.1 206 Partial Content") +
                            "\r\nContent-Length: " + body.Length +
                            (range == null ? "" : "\r\nContent-Range: bytes " + offset + "-" + (response.Body.Length - 1) + "/" + response.Body.Length) +
                            "\r\nConnection: close\r\n\r\n";
                        byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
                        await stream.WriteAsync(headerBytes, 0, headerBytes.Length).ConfigureAwait(false);
                        await stream.WriteAsync(body, 0, response.Slow ? 32 : body.Length).ConfigureAwait(false);
                        await stream.FlushAsync().ConfigureAwait(false);
                        if (response.Slow)
                            try { await Task.Delay(Timeout.Infinite, cancellation.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
                        else await FinishResponseAsync(stream).ConfigureAwait(false);
                        return;
                    }

                    if (response.Slow)
                    {
                        try { await Task.Delay(Timeout.Infinite, cancellation.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
                        return;
                    }

                    await WriteAsync(stream, "HTTP/1.1 200 OK", response.Body, response.ContentType).ConfigureAwait(false);
                    await FinishResponseAsync(stream).ConfigureAwait(false);
                }
            }

            private static async Task FinishResponseAsync(Stream stream)
            {
                // Content-Length lets the client finish first. Closing/shutting down the sending
                // socket immediately after WriteAsync can drop the queued response tail in Unity Mono.
                var remaining = new byte[1];
                while (await stream.ReadAsync(remaining, 0, remaining.Length).ConfigureAwait(false) > 0) { }
            }

            private static async Task WriteAsync(Stream stream, string status, byte[] body, string contentType)
            {
                byte[] headers = Encoding.ASCII.GetBytes(status + "\r\nContent-Length: " + body.Length + "\r\nContent-Type: " + contentType + "\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(headers, 0, headers.Length).ConfigureAwait(false);
                await stream.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
                await stream.FlushAsync().ConfigureAwait(false);
            }

            private sealed class Response
            {
                public Response(byte[] body, string contentType, bool slow) { Body = body; ContentType = contentType; Slow = slow; }
                public byte[] Body { get; private set; }
                public string ContentType { get; private set; }
                public bool Slow { get; private set; }
                public bool SupportsRange { get; set; }
            }
        }
    }
}
