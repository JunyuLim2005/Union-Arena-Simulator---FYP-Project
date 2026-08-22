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

                Assert.That(task.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(backend.IsBundleCached(record), Is.True);
                Assert.That(progress.Values, Is.Not.Empty);
                Assert.That(progress.Values.Select(value => value.DownloadedBytes), Is.Ordered.Ascending);
                Assert.That(progress.Values.Last().DownloadedBytes, Is.EqualTo(bundleBytes.LongLength));
                AssertNoTemporaryFiles();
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

                Task<CardContentBackendResult> second = backend.StageBundleAsync(record, null, CancellationToken.None);
                yield return Await(second);

                Assert.That(first.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(second.Result.Status, Is.EqualTo(CardContentBackendStatus.Success));
                Assert.That(server.RequestCount, Is.EqualTo(requestCount));
                AssertNoTemporaryFiles();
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
                    _ = HandleAsync(client);
                }
            }

            private async Task HandleAsync(TcpClient client)
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true))
                {
                    string requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
                    string line;
                    do { line = await reader.ReadLineAsync().ConfigureAwait(false); } while (!string.IsNullOrEmpty(line));
                    Interlocked.Increment(ref requestCount);
                    string path = requestLine == null ? string.Empty : requestLine.Split(' ')[1];
                    Response response;
                    if (!responses.TryGetValue(path, out response))
                    {
                        byte[] notFound = Encoding.UTF8.GetBytes("not found");
                        await WriteAsync(stream, "HTTP/1.1 404 Not Found", notFound, "text/plain").ConfigureAwait(false);
                        return;
                    }

                    if (response.Slow)
                    {
                        try { await Task.Delay(Timeout.Infinite, cancellation.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
                        return;
                    }

                    await WriteAsync(stream, "HTTP/1.1 200 OK", response.Body, response.ContentType).ConfigureAwait(false);
                }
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
            }
        }
    }
}
