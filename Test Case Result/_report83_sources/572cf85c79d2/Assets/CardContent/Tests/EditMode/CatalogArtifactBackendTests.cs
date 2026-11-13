using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CatalogArtifactBackendTests
    {
        [Test]
        public async Task LoadActiveCatalogAsync_missing_artifact_fails_without_passing_the_remote_url_to_loader()
        {
            var loader = new RecordingLoader();
            var artifacts = new MemoryArtifacts();
            var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, loader, null, artifacts, new BytesDownloader());

            CardContentBackendResult result = await backend.LoadActiveCatalogAsync(Version(new string('0', 32)), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(loader.Urls, Is.Empty);
        }

        [Test]
        public async Task ActivateCatalogAsync_hashes_downloaded_bytes_saves_then_loads_a_file_uri()
        {
            byte[] bytes = { 1, 2, 3, 4 };
            string hash = CatalogArtifactHash.Compute(bytes);
            var loader = new RecordingLoader();
            var artifacts = new MemoryArtifacts();
            var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, loader, null, artifacts, new BytesDownloader(bytes));

            CardContentBackendResult result = await backend.ActivateCatalogAsync(Manifest(hash), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.Success));
            Assert.That(artifacts.Saved, Is.EqualTo(hash));
            Assert.That(loader.Urls, Has.Count.EqualTo(1));
            Assert.That(loader.Urls[0], Does.StartWith("file:"));
        }

        [Test]
        public async Task ActivateCatalogAsync_rejects_hash_mismatch_without_writing_or_loading()
        {
            var loader = new RecordingLoader(); var artifacts = new MemoryArtifacts();
            var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, loader, null, artifacts, new BytesDownloader(new byte[] { 9 }));
            CardContentBackendResult result = await backend.ActivateCatalogAsync(Manifest(new string('0', 32)), CancellationToken.None);
            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.IntegrityFailure)); Assert.That(artifacts.Saved, Is.Null); Assert.That(loader.Urls, Is.Empty);
        }

        [Test]
        public async Task LoadActiveCatalogAsync_hash_mismatch_fails_without_calling_the_loader()
        {
            var loader = new RecordingLoader();
            var artifacts = new MemoryArtifacts();
            artifacts.Save(new string('0', 32), new byte[] { 1, 2, 3, 4 });
            var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, loader, null, artifacts, new BytesDownloader());

            CardContentBackendResult result = await backend.LoadActiveCatalogAsync(Version(new string('0', 32)), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(loader.Urls, Is.Empty);
        }

        [Test]
        public async Task ActivateCatalogAsync_loader_failure_preserves_the_verified_content_addressed_artifact()
        {
            byte[] bytes = { 1, 2, 3, 4 };
            string hash = CatalogArtifactHash.Compute(bytes);
            var artifacts = new MemoryArtifacts();
            var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, new FailingLoader(), null, artifacts, new BytesDownloader(bytes));

            CardContentBackendResult result = await backend.ActivateCatalogAsync(Manifest(hash), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(artifacts.TryRead(hash, out byte[] saved), Is.True);
            Assert.That(saved, Is.EqualTo(bytes));
        }

        [Test]
        public void Disposed_backend_fails_before_touching_its_catalog_downloader()
        {
            var downloader = new CountingDownloader();
            var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, new RecordingLoader(), null, new MemoryArtifacts(), downloader);
            backend.Dispose();

            Assert.That(async () => await backend.ActivateCatalogAsync(Manifest(new string('0', 32)), CancellationToken.None), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(downloader.CallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ActivateCatalogAsync_loader_cancellation_keeps_a_real_verified_artifact_loadable_by_a_later_backend()
        {
            string root = Path.Combine(Path.GetTempPath(), "FYP-CatalogArtifact-Cancellation-" + Guid.NewGuid().ToString("N"));
            byte[] bytes = { 1, 2, 3, 4 };
            string hash = CatalogArtifactHash.Compute(bytes);
            var artifacts = new ActiveCatalogArtifactStore(root);
            var blockingLoader = new BlockingLoader();
            try
            {
                var backend = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, blockingLoader, null, artifacts, new BytesDownloader(bytes));
                using (var cancellation = new CancellationTokenSource())
                {
                    Task<CardContentBackendResult> activation = backend.ActivateCatalogAsync(Manifest(hash), cancellation.Token);
                    await blockingLoader.Started.Task;
                    cancellation.Cancel();
                    CardContentBackendResult cancelled = await activation;
                    Assert.That(cancelled.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
                }
                Assert.That(artifacts.TryRead(hash, out byte[] saved), Is.True);
                Assert.That(saved, Is.EqualTo(bytes));
                blockingLoader.CompleteFailure();

                var recoveryLoader = new RecordingLoader();
                var recovery = new AddressablesCardContentBackend("C:/tmp/catalog-artifact", RuntimePlatform.WindowsPlayer, recoveryLoader, null, artifacts, new BytesDownloader());
                CardContentBackendResult loaded = await recovery.LoadActiveCatalogAsync(Version(hash), CancellationToken.None);
                Assert.That(loaded.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(recoveryLoader.Urls.Single(), Does.StartWith("file:"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static ActiveContentVersion Version(string hash) { return new ActiveContentVersion { ContentVersion="v1", CatalogUrl="https://cdn.example.com/releases/v1/catalog.json", CatalogHash=hash, InstalledAtUtc=DateTime.UtcNow }; }
        private static CardContentManifest Manifest(string hash) { return new CardContentManifest { ContentVersion="v1", CatalogUrl="https://cdn.example.com/releases/v1/catalog.json", CatalogHash=hash, Platform="WindowsPlayer", Bundles=new List<CardBundleRecord>() }; }
        private sealed class BytesDownloader : ICatalogBytesDownloader { private readonly byte[] bytes; public BytesDownloader(byte[] bytes=null){this.bytes=bytes??Array.Empty<byte>();} public Task<byte[]> DownloadAsync(string url,CancellationToken token){return Task.FromResult(bytes);} }
        private sealed class CountingDownloader : ICatalogBytesDownloader { public int CallCount { get; private set; } public Task<byte[]> DownloadAsync(string url, CancellationToken token) { CallCount++; return Task.FromResult(Array.Empty<byte>()); } }
        private sealed class MemoryArtifacts : IActiveCatalogArtifactStore { private readonly Dictionary<string,byte[]> map=new Dictionary<string,byte[]>(); public string Saved; public bool TryRead(string h,out byte[] b)=>map.TryGetValue(h,out b); public void Save(string h,byte[] b){Saved=h;map[h]=b;} public void Delete(string h){map.Remove(h);} public Uri GetUri(string h)=>new Uri("file:///catalogs/"+h+".json"); }
        private sealed class RecordingLoader : ICardContentCatalogLoader { public readonly List<string> Urls=new List<string>(); public Task<ICardContentCatalogHandle> LoadAsync(string u,CancellationToken t){Urls.Add(u);return Task.FromResult<ICardContentCatalogHandle>(new Handle());} public void RemoveLocator(IResourceLocator l){} }
        private sealed class FailingLoader : ICardContentCatalogLoader { public Task<ICardContentCatalogHandle> LoadAsync(string u, CancellationToken t) { return Task.FromResult<ICardContentCatalogHandle>(new FailedHandle()); } public void RemoveLocator(IResourceLocator l) {} }
        private sealed class BlockingLoader : ICardContentCatalogLoader { private readonly TaskCompletionSource<ICardContentCatalogHandle> completion = new TaskCompletionSource<ICardContentCatalogHandle>(); public readonly TaskCompletionSource<bool> Started = new TaskCompletionSource<bool>(); public Task<ICardContentCatalogHandle> LoadAsync(string u, CancellationToken t) { Started.TrySetResult(true); return completion.Task; } public void CompleteFailure() { completion.TrySetResult(new FailedHandle()); } public void RemoveLocator(IResourceLocator l) {} }
        private sealed class Handle : ICardContentCatalogHandle { public bool Succeeded=>true; public IResourceLocator Locator=>new Locator(); public Exception Error=>null; public void Release(){} }
        private sealed class FailedHandle : ICardContentCatalogHandle { public bool Succeeded=>false; public IResourceLocator Locator=>null; public Exception Error=>new InvalidOperationException("catalog failed"); public void Release(){} }
        private sealed class Locator : IResourceLocator { public string LocatorId=>"artifact"; public IEnumerable<object> Keys=>Array.Empty<object>(); public IEnumerable<IResourceLocation> AllLocations=>Array.Empty<IResourceLocation>(); public bool Locate(object key,Type type,out IList<IResourceLocation> locations){locations=null;return false;} }
    }
}
