using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FYP.CardContent
{
    public sealed class AddressablesCardContentBackend : ICardContentBackend
    {
        private readonly string stagingRoot;
        private readonly ICardContentStagingFileSystem stagingFileSystem;
        private readonly RuntimePlatform manifestPlatform;
        private readonly ICardContentCatalogLoader catalogLoader;
        private readonly IActiveCatalogArtifactStore catalogArtifacts;
        private readonly ICatalogBytesDownloader catalogDownloader;
        private readonly ICardDataLoader cardDataLoader;
        private readonly IActiveCatalogLocationResolver activeLocations;
        private readonly object catalogGate = new object();
        private ICardContentCatalogHandle activeCatalogHandle;
        private IResourceLocator activeCatalogLocator;
        private bool disposed;
        private long catalogGeneration;
        private static readonly object stagingGate = new object();
        private static readonly HashSet<string> activeTemporaryPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal AddressablesCardContentBackend(string stagingRoot)
            : this(stagingRoot, ManifestPlatform(Application.platform), new AddressablesCatalogLoader(), null, TestCatalogArtifacts(stagingRoot), new UnityCatalogBytesDownloader(), null, null)
        {
        }

        internal AddressablesCardContentBackend(string stagingRoot, RuntimePlatform manifestPlatform, ICardContentCatalogLoader catalogLoader, ICardContentStagingFileSystem stagingFileSystem = null, IActiveCatalogLocationResolver activeLocations = null)
            : this(stagingRoot, manifestPlatform, catalogLoader, stagingFileSystem, TestCatalogArtifacts(stagingRoot), null, null, activeLocations)
        {
        }

        internal AddressablesCardContentBackend(string stagingRoot, RuntimePlatform manifestPlatform, ICardContentCatalogLoader catalogLoader, ICardContentStagingFileSystem stagingFileSystem, IActiveCatalogArtifactStore catalogArtifacts, ICatalogBytesDownloader catalogDownloader, ICardDataLoader cardDataLoader = null, IActiveCatalogLocationResolver activeLocations = null)
        {
            if (string.IsNullOrWhiteSpace(stagingRoot))
            {
                throw new ArgumentException("A staging root is required.", nameof(stagingRoot));
            }

            this.stagingRoot = Path.GetFullPath(stagingRoot);
            this.manifestPlatform = manifestPlatform;
            this.catalogLoader = catalogLoader ?? throw new ArgumentNullException(nameof(catalogLoader));
            this.stagingFileSystem = stagingFileSystem ?? new CardContentStagingFileSystem();
            this.catalogArtifacts = catalogArtifacts ?? throw new ArgumentNullException(nameof(catalogArtifacts));
            this.catalogDownloader = catalogDownloader;
            this.activeLocations = activeLocations ??
                new ActiveCatalogLocationResolver();
            this.cardDataLoader = cardDataLoader ??
                new AddressableCardDataLoader(this.activeLocations);
        }

        public Task<CardContentBackendResult<string>> LoadCardDataAsync(
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            return cardDataLoader.LoadAsync(cancellationToken);
        }

        private static IActiveCatalogArtifactStore TestCatalogArtifacts(string stagingRoot)
        {
            string parent = Path.GetDirectoryName(Path.GetFullPath(stagingRoot));
            return new ActiveCatalogArtifactStore(Path.Combine(parent, "catalogs"));
        }

        public Task<CardContentBackendResult> LoadActiveCatalogAsync(ActiveContentVersion version, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            if (version == null)
            {
                throw new ArgumentNullException(nameof(version));
            }

            if (catalogDownloader == null)
            {
                return LoadAndReplaceCatalogAsync(version.CatalogUrl, cancellationToken);
            }
            byte[] bytes;
            if (!catalogArtifacts.TryRead(version.CatalogHash, out bytes) || !string.Equals(CatalogArtifactHash.Compute(bytes), version.CatalogHash, StringComparison.Ordinal))
            {
                return Task.FromResult(CardContentBackendResult.Failure(CardContentBackendStatus.CatalogFailure, "The local active catalog artifact is missing or invalid."));
            }
            return LoadAndReplaceCatalogAsync(catalogArtifacts.GetUri(version.CatalogHash).AbsoluteUri, cancellationToken);
        }

        public async Task<CardContentBackendResult<CardContentManifest>> FetchManifestAsync(Uri uri, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            if (uri == null)
            {
                throw new ArgumentNullException(nameof(uri));
            }

            try
            {
                UnityWebRequest request = UnityWebRequest.Get(uri);
                UnityWebRequestResponse response = await UnityWebRequestTask.SendAsync(
                    request,
                    cancellationToken,
                    completed => new UnityWebRequestResponse(completed.result, completed.responseCode, completed.error, completed.downloadHandler.text, completed.downloadedBytes));
                if (response.Result != UnityWebRequest.Result.Success)
                {
                    return CardContentBackendResult<CardContentManifest>.Failure(
                        CardContentBackendStatus.NetworkFailure,
                        response.ErrorMessage);
                }

                try
                {
                    CardContentManifest manifest = CardContentManifest.ParseAndValidate(response.Text, manifestPlatform);
                    return CardContentBackendResult<CardContentManifest>.Success(manifest);
                }
                catch (CardContentManifestException exception)
                {
                    return CardContentBackendResult<CardContentManifest>.Failure(
                        CardContentBackendStatus.ManifestFailure,
                        exception.Message,
                        exception);
                }
            }
            catch (OperationCanceledException exception)
            {
                return CardContentBackendResult<CardContentManifest>.Failure(CardContentBackendStatus.Cancelled, "Manifest request was cancelled.", exception);
            }
            catch (Exception exception)
            {
                return CardContentBackendResult<CardContentManifest>.Failure(CardContentBackendStatus.NetworkFailure, exception.Message, exception);
            }
        }

        public bool IsBundleCached(CardBundleRecord record)
        {
            ThrowIfDisposed();
            Hash128 hash;
            if (!TryReadBundleIdentity(record, out hash))
            {
                return false;
            }

            return Caching.IsVersionCached(new CachedAssetBundle(record.Name, hash));
        }

        public async Task<CardContentBackendResult> StageBundleAsync(
            CardBundleRecord record,
            IProgress<CardDownloadProgress> progress,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            Hash128 hash;
            if (!TryReadBundleIdentity(record, out hash))
            {
                return CardContentBackendResult.Failure(CardContentBackendStatus.IntegrityFailure, "Bundle name or Hash128 is invalid.");
            }

            if (record.SizeBytes < 0 || string.IsNullOrWhiteSpace(record.Url) || string.IsNullOrWhiteSpace(record.Sha256))
            {
                return CardContentBackendResult.Failure(CardContentBackendStatus.IntegrityFailure, "Bundle metadata is invalid.");
            }

            var cacheKey = new CachedAssetBundle(record.Name, hash);
            if (Caching.IsVersionCached(cacheKey))
            {
                Report(progress, record.SizeBytes, record.SizeBytes);
                return CardContentBackendResult.Success();
            }

            string temporaryPath = null;
            CardContentBackendResult result = null;
            try
            {
                lock (stagingGate)
                {
                    stagingFileSystem.EnsureDirectory(stagingRoot);
                    stagingFileSystem.SweepStaleTemporaryFiles(stagingRoot, path => activeTemporaryPaths.Contains(path));
                    temporaryPath = Path.Combine(stagingRoot, Guid.NewGuid().ToString("N") + ".tmp");
                    activeTemporaryPaths.Add(temporaryPath);
                }

                await DownloadToFileAsync(record, temporaryPath, progress, cancellationToken);
                ValidateDownloadedFile(record, temporaryPath);
                await ImportIntoCacheAsync(temporaryPath, cacheKey, cancellationToken);
                if (!Caching.IsVersionCached(cacheKey))
                {
                    throw new StageFailureException(CardContentBackendStatus.CacheFailure, "Unity did not register the staged AssetBundle in its cache.");
                }

                Report(progress, record.SizeBytes, record.SizeBytes);
                result = CardContentBackendResult.Success();
            }
            catch (StageFailureException exception)
            {
                result = CardContentBackendResult.Failure(exception.Status, exception.Message, exception.InnerException);
            }
            catch (OperationCanceledException exception)
            {
                result = CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Bundle staging was cancelled.", exception);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                result = CardContentBackendResult.Failure(CardContentBackendStatus.CacheFailure, exception.Message, exception);
            }
            catch (Exception exception)
            {
                result = CardContentBackendResult.Failure(CardContentBackendStatus.CacheFailure, exception.Message, exception);
            }
            finally
            {
                if (temporaryPath != null)
                {
                    lock (stagingGate)
                    {
                        activeTemporaryPaths.Remove(temporaryPath);
                    }
                }

                Exception cleanupError = temporaryPath == null ? null : stagingFileSystem.TryDeleteFile(temporaryPath);
                if (cleanupError != null)
                {
                    result = CardContentBackendResult.Failure(CardContentBackendStatus.CacheFailure, "Could not remove the bundle staging file.", cleanupError);
                }
            }

            return result;
        }

        public async Task<CardContentBackendResult> ActivateCatalogAsync(CardContentManifest manifest, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            if (catalogDownloader == null)
            {
                return await LoadAndReplaceCatalogAsync(manifest.CatalogUrl, cancellationToken);
            }
            try
            {
                byte[] bytes = await catalogDownloader.DownloadAsync(manifest.CatalogUrl, cancellationToken);
                if (bytes == null || !string.Equals(CatalogArtifactHash.Compute(bytes), manifest.CatalogHash, StringComparison.Ordinal))
                    return CardContentBackendResult.Failure(CardContentBackendStatus.IntegrityFailure, "Catalog content does not match CatalogHash.");
                catalogArtifacts.Save(manifest.CatalogHash, bytes);
                CardContentBackendResult result = await LoadAndReplaceCatalogAsync(catalogArtifacts.GetUri(manifest.CatalogHash).AbsoluteUri, cancellationToken);
                return result;
            }
            catch (OperationCanceledException exception) { return CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Catalog activation was cancelled.", exception); }
            catch (Exception exception) { return CardContentBackendResult.Failure(CardContentBackendStatus.CatalogFailure, exception.Message, exception); }
        }

        public void Dispose()
        {
            lock (catalogGate)
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                catalogGeneration++;
                ReleaseActiveCatalog();
            }
        }

        private async Task<CardContentBackendResult> LoadAndReplaceCatalogAsync(string catalogUrl, CancellationToken cancellationToken)
        {
            long operationGeneration;
            lock (catalogGate)
            {
                ThrowIfDisposed();
                if (cancellationToken.IsCancellationRequested)
                {
                    return CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Catalog load was cancelled.");
                }

                operationGeneration = ++catalogGeneration;
            }

            ICardContentCatalogHandle candidate = null;
            try
            {
                Task<ICardContentCatalogHandle> loadTask = catalogLoader.LoadAsync(catalogUrl, cancellationToken);
                if (!loadTask.IsCompleted && cancellationToken.CanBeCanceled)
                {
                    Task winner = await Task.WhenAny(loadTask, Task.Delay(Timeout.Infinite, cancellationToken));
                    if (winner != loadTask)
                    {
                        _ = ObserveRejectedCandidateAsync(loadTask);
                        return CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Catalog load was cancelled.");
                    }
                }

                candidate = await loadTask;
                CatalogCandidateSnapshot snapshot = CaptureCandidate(candidate);
                bool reject;
                bool cancelled;
                lock (catalogGate)
                {
                    cancelled = cancellationToken.IsCancellationRequested || disposed || operationGeneration != catalogGeneration;
                    reject = cancelled || candidate == null || !snapshot.Succeeded || snapshot.Locator == null;
                }

                if (reject)
                {
                    Exception cleanupError = RejectCandidate(candidate, snapshot);
                    candidate = null;
                    if (cancelled)
                    {
                        return CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Catalog load was cancelled.", cleanupError);
                    }

                    Exception error = snapshot.Error;
                    return CardContentBackendResult.Failure(CardContentBackendStatus.CatalogFailure, error == null ? "Catalog load failed." : error.Message, error ?? cleanupError);
                }

                lock (catalogGate)
                {
                    if (disposed || cancellationToken.IsCancellationRequested || operationGeneration != catalogGeneration)
                    {
                        Exception cleanupError = RejectCandidate(candidate, snapshot);
                        candidate = null;
                        return CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Catalog load was cancelled.", cleanupError);
                    }

                    ICardContentCatalogHandle oldHandle = activeCatalogHandle;
                    IResourceLocator oldLocator = activeCatalogLocator;
                    bool oldHandleReleased;
                    Exception oldCleanupError = TryRetireCatalog(oldHandle, oldLocator, out oldHandleReleased);
                    if (oldCleanupError != null)
                    {
                        if (oldHandleReleased && activeCatalogHandle == oldHandle)
                        {
                            activeCatalogHandle = null;
                        }

                        Exception candidateCleanupError = RejectCandidate(candidate, snapshot);
                        candidate = null;
                        return CardContentBackendResult.Failure(CardContentBackendStatus.CatalogFailure, oldCleanupError.Message, oldCleanupError ?? candidateCleanupError);
                    }

                    activeCatalogHandle = candidate;
                    activeCatalogLocator = snapshot.Locator;
                    activeLocations.Activate(snapshot.Locator);
                    candidate = null;
                }

                return CardContentBackendResult.Success();
            }
            catch (OperationCanceledException exception)
            {
                RejectCandidate(candidate, CaptureCandidate(candidate));
                return CardContentBackendResult.Failure(CardContentBackendStatus.Cancelled, "Catalog load was cancelled.", exception);
            }
            catch (Exception exception)
            {
                RejectCandidate(candidate, CaptureCandidate(candidate));
                return CardContentBackendResult.Failure(CardContentBackendStatus.CatalogFailure, exception.Message, exception);
            }
        }

        private async Task DownloadToFileAsync(
            CardBundleRecord record,
            string path,
            IProgress<CardDownloadProgress> progress,
            CancellationToken cancellationToken)
        {
            var request = new UnityWebRequest(record.Url, UnityWebRequest.kHttpVerbGET);
            try
            {
                request.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
            }
            catch
            {
                request.Dispose();
                throw;
            }

            Report(progress, 0, record.SizeBytes);
            Task<UnityWebRequestResponse> requestTask = UnityWebRequestTask.SendAsync(
                request,
                cancellationToken,
                completed => new UnityWebRequestResponse(completed.result, completed.responseCode, completed.error, null, completed.downloadedBytes));
            long lastReported = 0;
            while (!requestTask.IsCompleted)
            {
                long downloaded = request.downloadedBytes > long.MaxValue ? long.MaxValue : (long)request.downloadedBytes;
                if (downloaded > lastReported)
                {
                    lastReported = downloaded;
                    Report(progress, downloaded, record.SizeBytes);
                }

                await Awaitable.NextFrameAsync();
            }

            UnityWebRequestResponse response = await requestTask;
            if (response.Result != UnityWebRequest.Result.Success)
            {
                throw new StageFailureException(CardContentBackendStatus.NetworkFailure, response.ErrorMessage);
            }

            long finalBytes = response.DownloadedBytes > long.MaxValue ? long.MaxValue : (long)response.DownloadedBytes;
            Report(progress, Math.Max(lastReported, finalBytes), record.SizeBytes);
        }

        private static void ValidateDownloadedFile(CardBundleRecord record, string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length != record.SizeBytes)
            {
                throw new StageFailureException(CardContentBackendStatus.IntegrityFailure, "Downloaded bundle size does not match the manifest.");
            }

            string actualSha;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan))
            using (SHA256 sha = SHA256.Create())
            {
                actualSha = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
            }

            if (!string.Equals(actualSha, record.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new StageFailureException(CardContentBackendStatus.IntegrityFailure, "Downloaded bundle SHA-256 does not match the manifest.");
            }
        }

        private static async Task ImportIntoCacheAsync(string path, CachedAssetBundle cacheKey, CancellationToken cancellationToken)
        {
            string fileUri = new Uri(Path.GetFullPath(path)).AbsoluteUri;
            UnityWebRequest request = UnityWebRequestAssetBundle.GetAssetBundle(fileUri, cacheKey, 0);
            await UnityWebRequestTask.SendAsync(request, cancellationToken, completed =>
            {
                if (completed.result != UnityWebRequest.Result.Success)
                {
                    throw new StageFailureException(CardContentBackendStatus.CacheFailure, completed.error);
                }

                AssetBundle bundle = DownloadHandlerAssetBundle.GetContent(completed);
                if (bundle == null)
                {
                    throw new StageFailureException(CardContentBackendStatus.CacheFailure, "Unity could not load the staged AssetBundle.");
                }

                bundle.Unload(false);
                return true;
            });
        }

        private void ReleaseActiveCatalog()
        {
            IResourceLocator locator = activeCatalogLocator;
            ICardContentCatalogHandle handle = activeCatalogHandle;
            activeCatalogLocator = null;
            activeCatalogHandle = null;
            activeLocations.Deactivate(locator);
            try
            {
                if (locator != null)
                {
                    catalogLoader.RemoveLocator(locator);
                }
            }
            catch (Exception)
            {
                // Dispose is best effort: a failed locator removal must not retain the handle.
            }

            try { handle?.Release(); }
            catch (Exception) { }
        }

        private static CatalogCandidateSnapshot CaptureCandidate(ICardContentCatalogHandle candidate)
        {
            if (candidate == null)
            {
                return new CatalogCandidateSnapshot(false, null, null);
            }

            return new CatalogCandidateSnapshot(candidate.Succeeded, candidate.Locator, candidate.Error);
        }

        private async Task ObserveRejectedCandidateAsync(Task<ICardContentCatalogHandle> loadTask)
        {
            try
            {
                ICardContentCatalogHandle loaded = await loadTask;
                RejectCandidate(loaded, CaptureCandidate(loaded));
            }
            catch
            {
                // The caller already received cancellation. A failed native operation owns no candidate locator.
            }
        }

        private Exception RejectCandidate(ICardContentCatalogHandle candidate, CatalogCandidateSnapshot snapshot)
        {
            if (candidate == null)
            {
                return null;
            }

            Exception failure = null;
            if (snapshot.Succeeded && snapshot.Locator != null)
            {
                try { catalogLoader.RemoveLocator(snapshot.Locator); }
                catch (Exception exception) { failure = exception; }
            }

            try { candidate.Release(); }
            catch (Exception exception) when (failure == null) { failure = exception; }
            catch (Exception) { }
            return failure;
        }

        private sealed class CatalogCandidateSnapshot
        {
            public CatalogCandidateSnapshot(bool succeeded, IResourceLocator locator, Exception error)
            {
                Succeeded = succeeded;
                Locator = locator;
                Error = error;
            }

            public bool Succeeded { get; private set; }
            public IResourceLocator Locator { get; private set; }
            public Exception Error { get; private set; }
        }

        private Exception TryRetireCatalog(ICardContentCatalogHandle handle, IResourceLocator locator, out bool handleReleased)
        {
            handleReleased = false;
            try
            {
                handle?.Release();
                handleReleased = handle != null;
                if (locator != null)
                {
                    catalogLoader.RemoveLocator(locator);
                }

                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private static bool TryReadBundleIdentity(CardBundleRecord record, out Hash128 hash)
        {
            hash = default(Hash128);
            if (record == null || string.IsNullOrWhiteSpace(record.Name) || !LooksLikeHash128(record.Hash128))
            {
                return false;
            }

            try
            {
                hash = Hash128.Parse(record.Hash128);
                return hash.isValid;
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentException)
            {
                return false;
            }
        }

        private static bool LooksLikeHash128(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length != 32)
            {
                return false;
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool isDigit = character >= '0' && character <= '9';
                bool isLowerHex = character >= 'a' && character <= 'f';
                bool isUpperHex = character >= 'A' && character <= 'F';
                if (!isDigit && !isLowerHex && !isUpperHex)
                {
                    return false;
                }
            }

            return true;
        }

        private static RuntimePlatform ManifestPlatform(RuntimePlatform platform)
        {
            if (platform == RuntimePlatform.WindowsEditor)
            {
                return RuntimePlatform.WindowsPlayer;
            }

            return platform;
        }

        private sealed class UnityWebRequestResponse
        {
            public UnityWebRequestResponse(UnityWebRequest.Result result, long responseCode, string error, string text, ulong downloadedBytes)
            {
                Result = result;
                ErrorMessage = "HTTP " + responseCode + ": " + error;
                Text = text;
                DownloadedBytes = downloadedBytes;
            }

            public UnityWebRequest.Result Result { get; private set; }
            public string ErrorMessage { get; private set; }
            public string Text { get; private set; }
            public ulong DownloadedBytes { get; private set; }
        }

        private static void Report(IProgress<CardDownloadProgress> progress, long downloadedBytes, long totalBytes)
        {
            progress?.Report(new CardDownloadProgress(downloadedBytes, totalBytes));
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AddressablesCardContentBackend));
            }
        }

        private sealed class StageFailureException : Exception
        {
            public StageFailureException(CardContentBackendStatus status, string message, Exception innerException = null)
                : base(message, innerException)
            {
                Status = status;
            }

            public CardContentBackendStatus Status { get; private set; }
        }
    }

    internal interface ICardContentCatalogLoader
    {
        Task<ICardContentCatalogHandle> LoadAsync(string catalogUrl, CancellationToken cancellationToken);
        void RemoveLocator(IResourceLocator locator);
    }

    internal interface ICardContentCatalogHandle
    {
        bool Succeeded { get; }
        IResourceLocator Locator { get; }
        Exception Error { get; }
        void Release();
    }

    internal interface ICardContentStagingFileSystem
    {
        void EnsureDirectory(string path);
        void SweepStaleTemporaryFiles(string root, Func<string, bool> isActive);
        Exception TryDeleteFile(string path);
    }

    internal sealed class CardContentStagingFileSystem : ICardContentStagingFileSystem
    {
        public void EnsureDirectory(string path)
        {
            Directory.CreateDirectory(path);
        }

        public void SweepStaleTemporaryFiles(string root, Func<string, bool> isActive)
        {
            foreach (string path in Directory.GetFiles(root, "*.tmp", SearchOption.TopDirectoryOnly))
            {
                if (isActive(path))
                {
                    continue;
                }

                Exception error = TryDeleteFile(path);
                if (error != null)
                {
                    throw error;
                }
            }
        }

        public Exception TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return exception;
            }
        }
    }

    internal sealed class AddressablesCatalogLoader : ICardContentCatalogLoader
    {
        public async Task<ICardContentCatalogHandle> LoadAsync(string catalogUrl, CancellationToken cancellationToken)
        {
            AsyncOperationHandle<IResourceLocator> operation = Addressables.LoadContentCatalogAsync(catalogUrl, false);
            try
            {
                await operation.Task;
            }
            catch
            {
                // The returned handle preserves Addressables' typed status and exception for the backend.
            }

            return new AddressablesCatalogHandle(operation);
        }

        public void RemoveLocator(IResourceLocator locator)
        {
            Addressables.RemoveResourceLocator(locator);
        }
    }

    internal sealed class AddressablesCatalogHandle : ICardContentCatalogHandle
    {
        private AsyncOperationHandle<IResourceLocator> operation;
        private bool released;

        public AddressablesCatalogHandle(AsyncOperationHandle<IResourceLocator> operation)
        {
            this.operation = operation;
        }

        public bool Succeeded { get { return operation.Status == AsyncOperationStatus.Succeeded; } }
        public IResourceLocator Locator { get { return Succeeded ? operation.Result : null; } }
        public Exception Error { get { return operation.OperationException; } }

        public void Release()
        {
            if (released)
            {
                return;
            }

            released = true;
            if (operation.IsValid())
            {
                Addressables.Release(operation);
            }
        }
    }
}
