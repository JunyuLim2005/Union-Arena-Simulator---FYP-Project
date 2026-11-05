using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FYP.CardContent
{
    public sealed class CardContentCoordinator
    {
        private readonly ICardContentBackend backend;
        private readonly IActiveContentStore store;
        private readonly IActiveManifestStore manifestStore;
        private readonly IRuntimeEnvironment environment;

        public CardContentCoordinator(ICardContentBackend backend, IActiveContentStore store, IActiveManifestStore manifestStore, IRuntimeEnvironment environment)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.manifestStore = manifestStore ?? throw new ArgumentNullException(nameof(manifestStore));
            this.environment = environment ?? throw new ArgumentNullException(nameof(environment));
        }

        public async Task<CardContentResult> EnsureReadyAsync(CardContentRequest request, IProgress<CardContentProgress> progress, CancellationToken cancellationToken)
        {
            request = request ?? new CardContentRequest();
            Report(progress, CardContentState.Checking);
            if (cancellationToken.IsCancellationRequested)
            {
                return Failure(progress, CardContentState.RetryableFailure, "Card content setup was cancelled.");
            }

            ActiveContentVersion active = store.Load();
            CardContentManifest activeManifest = manifestStore.Load(environment.Platform);
            if (active == null && activeManifest != null)
            {
                string orphanClearError;
                if (!TryClearActiveRecords(out orphanClearError)) return Failure(progress, CardContentState.RetryableFailure, orphanClearError);
                activeManifest = null;
            }
            bool canUseOldVersion = IsCompleteActiveInstall(active, activeManifest);
            if (active != null && !canUseOldVersion)
            {
                string clearError;
                if (!TryClearActiveRecords(out clearError)) return Failure(progress, CardContentState.RetryableFailure, clearError);
                active = null;
            }
            if (canUseOldVersion)
            {
                foreach (CardBundleRecord bundle in activeManifest.Bundles)
                {
                    if (backend.IsBundleCached(bundle)) continue;
                    string clearError;
                    if (!TryClearActiveRecords(out clearError)) return Failure(progress, CardContentState.RetryableFailure, clearError);
                    active = null;
                    canUseOldVersion = false;
                    break;
                }
            }
            if (canUseOldVersion)
            {
                CardContentBackendResult loaded = await backend.LoadActiveCatalogAsync(active, cancellationToken);
                if (cancellationToken.IsCancellationRequested || loaded == null || loaded.Status == CardContentBackendStatus.Cancelled)
                {
                    CardContentData.Clear();
                    return Failure(progress, CardContentState.RetryableFailure, "Loading the installed catalog was cancelled.");
                }

                if (!loaded.IsSuccess)
                {
                    CardContentData.Clear();
                    string clearError;
                    if (!TryClearActiveRecords(out clearError)) return Failure(progress, CardContentState.RetryableFailure, clearError);
                    active = null;
                    canUseOldVersion = false;
                }
                else
                {
                    CardContentBackendResult<CardContentPayload> data =
                        await backend.LoadCardDataAsync(cancellationToken);
                    if (cancellationToken.IsCancellationRequested ||
                        data == null ||
                        data.Status == CardContentBackendStatus.Cancelled)
                    {
                        CardContentData.Clear();
                        return Failure(progress, CardContentState.RetryableFailure,
                            "Loading the installed card data was cancelled.");
                    }

                    string dataError;
                    if (!TryActivateCardData(data, true, out dataError))
                    {
                        CardContentData.Clear();
                        string clearError;
                        if (!TryClearActiveRecords(out clearError))
                        {
                            return Failure(progress,
                                CardContentState.RetryableFailure,
                                dataError + " " + clearError);
                        }
                        active = null;
                        canUseOldVersion = false;
                    }
                }
            }

            CardContentBackendResult<CardContentManifest> manifestResult = await backend.FetchManifestAsync(environment.GetManifestUri(), cancellationToken);
            if (cancellationToken.IsCancellationRequested || manifestResult == null || manifestResult.Status == CardContentBackendStatus.Cancelled)
            {
                return Failure(progress, CardContentState.RetryableFailure, "Fetching the latest manifest was cancelled.");
            }

            if (!manifestResult.IsSuccess || manifestResult.Value == null)
            {
                return FallbackOrFirstInstallFailure(progress, canUseOldVersion, active, manifestResult == null ? "Fetching the latest manifest failed." : manifestResult.ErrorMessage);
            }

            CardContentManifest manifest = manifestResult.Value;
            List<CardBundleRecord> missing = MissingBundles(manifest);
            bool matchesActiveVersion = canUseOldVersion && string.Equals(active.ContentVersion, manifest.ContentVersion, StringComparison.Ordinal);
            if (matchesActiveVersion && missing.Count == 0)
            {
                Report(progress, CardContentState.Ready);
                return new CardContentResult(CardContentState.Ready, active);
            }

            if (matchesActiveVersion && missing.Count != 0)
            {
                string clearError;
                if (!TryClearActiveRecords(out clearError)) return Failure(progress, CardContentState.RetryableFailure, clearError);
                active = null;
                canUseOldVersion = false;
            }

            if (environment.IsCarrierDataNetwork && !request.MobileDataConfirmed)
            {
                Report(progress, CardContentState.AwaitingMobileConsent);
                return new CardContentResult(CardContentState.AwaitingMobileConsent);
            }

            long requiredSpaceBytes;
            if (!HasSufficientSpace(missing, out requiredSpaceBytes))
            {
                if (canUseOldVersion)
                {
                    Report(progress, CardContentState.ReadyWithOldVersion, message: "Insufficient space for the update.");
                    return new CardContentResult(CardContentState.ReadyWithOldVersion, active, "Insufficient space for the update.");
                }
                Report(progress, CardContentState.InsufficientSpace, 0, requiredSpaceBytes);
                return new CardContentResult(CardContentState.InsufficientSpace, active, "Insufficient free storage for card content.");
            }

            long missingBytes = TotalBundleBytes(missing);
            long completedBytes = 0;
            foreach (CardBundleRecord bundle in missing)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return Failure(progress, CardContentState.RetryableFailure, "Bundle staging was cancelled.");
                }
                long bundleProgress = 0;
                Report(progress, CardContentState.Downloading, completedBytes,
                    missingBytes, currentBundleName: bundle.Name);
                var aggregateProgress = new CallbackProgress<CardDownloadProgress>(value =>
                {
                    long clamped = Clamp(value.DownloadedBytes, 0, bundle.SizeBytes);
                    bundleProgress = Math.Max(bundleProgress, clamped);
                    Report(progress, CardContentState.Downloading,
                        SafeAdd(completedBytes, bundleProgress), missingBytes,
                        currentBundleName: bundle.Name);
                });
                CardContentBackendResult staged = await backend.StageBundleAsync(bundle, aggregateProgress, cancellationToken);
                if (cancellationToken.IsCancellationRequested || staged == null || staged.Status == CardContentBackendStatus.Cancelled)
                {
                    return Failure(progress, CardContentState.RetryableFailure, "Bundle staging was cancelled.");
                }

                if (!staged.IsSuccess)
                {
                    return FallbackOrFirstInstallFailure(progress, canUseOldVersion, active, staged.ErrorMessage);
                }

                completedBytes = SafeAdd(completedBytes, bundle.SizeBytes);
                Report(progress, CardContentState.Downloading, completedBytes,
                    missingBytes, currentBundleName: bundle.Name);
            }

            Report(progress, CardContentState.Validating, missingBytes, missingBytes);
            CardContentBackendResult activated = await backend.ActivateCatalogAsync(manifest, cancellationToken);
            if (cancellationToken.IsCancellationRequested || activated == null || activated.Status == CardContentBackendStatus.Cancelled)
            {
                return Failure(progress, CardContentState.RetryableFailure, "Catalog activation was cancelled.");
            }

            if (!activated.IsSuccess)
            {
                return FallbackOrFirstInstallFailure(progress, canUseOldVersion, active, activated.ErrorMessage);
            }

            CardContentBackendResult<CardContentPayload> newData =
                await backend.LoadCardDataAsync(cancellationToken);
            bool dataCancelled = cancellationToken.IsCancellationRequested ||
                newData == null ||
                newData.Status == CardContentBackendStatus.Cancelled;
            string newDataError = null;
            if (dataCancelled ||
                !TryActivateCardData(newData, false, out newDataError))
            {
                string error = dataCancelled
                    ? "Loading the new card data was cancelled."
                    : newDataError;
                if (canUseOldVersion)
                {
                    CardContentResult restored = await RestoreOldContentAsync(
                        active,
                        progress,
                        error,
                        cancellationToken,
                        !dataCancelled);
                    if (dataCancelled &&
                        restored.State == CardContentState.ReadyWithOldVersion)
                    {
                        return Failure(progress,
                            CardContentState.RetryableFailure,
                            error);
                    }
                    return restored;
                }

                CardContentData.Clear();
                return FallbackOrFirstInstallFailure(
                    progress, false, null, error);
            }

            var installed = new ActiveContentVersion
            {
                ContentVersion = manifest.ContentVersion,
                CatalogUrl = manifest.CatalogUrl,
                CatalogHash = manifest.CatalogHash,
                InstalledAtUtc = DateTime.UtcNow
            };
            try
            {
                manifestStore.Save(manifest, environment.Platform);
                store.Save(installed);
            }
            catch (Exception exception)
            {
                CardContentData.Clear();
                string clearError;
                string suffix = TryClearActiveRecords(out clearError) ? string.Empty : " " + clearError;
                return Failure(progress, CardContentState.RetryableFailure, "The activated card content version could not be saved: " + exception.Message + suffix);
            }

            Report(progress, CardContentState.Ready, missingBytes, missingBytes);
            return new CardContentResult(CardContentState.Ready, installed);
        }

        private List<CardBundleRecord> MissingBundles(CardContentManifest manifest)
        {
            var missing = new List<CardBundleRecord>();
            foreach (CardBundleRecord bundle in manifest.Bundles)
            {
                if (!backend.IsBundleCached(bundle))
                {
                    missing.Add(bundle);
                }
            }
            return missing;
        }

        private bool HasSufficientSpace(IList<CardBundleRecord> missing, out long requiredBytes)
        {
            long total = 0;
            long largest = 0;
            try
            {
                foreach (CardBundleRecord bundle in missing)
                {
                    total = checked(total + bundle.SizeBytes);
                    largest = Math.Max(largest, bundle.SizeBytes);
                }
                requiredBytes = checked((long)Math.Ceiling(checked((decimal)(total + largest) * 1.10m)));
            }
            catch (OverflowException)
            {
                requiredBytes = long.MaxValue;
                return false;
            }

            long available;
            return !environment.TryGetAvailableBytes(out available) || available >= requiredBytes;
        }

        private static long TotalBundleBytes(IList<CardBundleRecord> bundles)
        {
            long total = 0;
            foreach (CardBundleRecord bundle in bundles)
            {
                total = SafeAdd(total, bundle.SizeBytes);
            }
            return total;
        }

        private CardContentResult FallbackOrFirstInstallFailure(IProgress<CardContentProgress> progress, bool canUseOldVersion, ActiveContentVersion active, string errorMessage)
        {
            CardContentState state = canUseOldVersion ? CardContentState.ReadyWithOldVersion : CardContentState.FatalFirstInstallFailure;
            if (!canUseOldVersion) CardContentData.Clear();
            Report(progress, state, message: errorMessage);
            return new CardContentResult(state, canUseOldVersion ? active : null, errorMessage);
        }

        private async Task<CardContentResult> RestoreOldContentAsync(
            ActiveContentVersion active,
            IProgress<CardContentProgress> progress,
            string updateError,
            CancellationToken cancellationToken,
            bool reportReady)
        {
            CardContentBackendResult catalog =
                await backend.LoadActiveCatalogAsync(active, cancellationToken);
            if (catalog == null || !catalog.IsSuccess)
            {
                CardContentData.Clear();
                return Failure(progress, CardContentState.RetryableFailure,
                    updateError + " Restoring the installed catalog failed: " +
                    ResultError(catalog));
            }

            CardContentBackendResult<CardContentPayload> data =
                await backend.LoadCardDataAsync(cancellationToken);
            string dataError;
            if (!TryActivateCardData(data, true, out dataError))
            {
                CardContentData.Clear();
                return Failure(progress, CardContentState.RetryableFailure,
                    updateError + " Restoring the installed card data failed: " +
                    dataError);
            }

            if (reportReady)
            {
                Report(progress, CardContentState.ReadyWithOldVersion,
                    message: updateError);
            }
            return new CardContentResult(CardContentState.ReadyWithOldVersion,
                active, updateError);
        }

        private static bool TryActivateCardData(
            CardContentBackendResult<CardContentPayload> result,
            bool allowLegacyFallback,
            out string error)
        {
            if (result != null && result.IsSuccess)
            {
                try
                {
                    CardContentData.SetValidated(result.Value);
                    error = null;
                    return true;
                }
                catch (CardContentDataException exception)
                {
                    error = exception.Message;
                    return false;
                }
            }

            if (allowLegacyFallback &&
                result != null &&
                result.Status == CardContentBackendStatus.ContentNotFound)
            {
                CardContentData.Clear();
                error = null;
                return true;
            }

            error = ResultError(result);
            return false;
        }

        private static string ResultError(CardContentBackendResult result)
        {
            return result == null
                ? "Card data load returned no result."
                : string.IsNullOrEmpty(result.ErrorMessage)
                    ? result.Status.ToString()
                    : result.ErrorMessage;
        }

        private CardContentResult Failure(IProgress<CardContentProgress> progress, CardContentState state, string errorMessage)
        {
            Report(progress, state, message: errorMessage);
            return new CardContentResult(state, errorMessage: errorMessage);
        }

        private bool IsCompleteActiveInstall(ActiveContentVersion version, CardContentManifest manifest)
        {
            return version != null && manifest != null &&
                   string.Equals(version.ContentVersion, manifest.ContentVersion, StringComparison.Ordinal) &&
                   string.Equals(version.CatalogUrl, manifest.CatalogUrl, StringComparison.Ordinal) &&
                   string.Equals(version.CatalogHash, manifest.CatalogHash, StringComparison.Ordinal) &&
                   PlatformName(environment.Platform) == manifest.Platform;
        }

        private bool TryClearActiveRecords(out string errorMessage)
        {
            Exception versionError = null;
            Exception manifestError = null;
            try { store.Clear(); } catch (Exception exception) { versionError = exception; }
            try { manifestStore.Clear(); } catch (Exception exception) { manifestError = exception; }
            if (versionError == null && manifestError == null)
            {
                errorMessage = null;
                return true;
            }

            errorMessage = "Could not clear invalid active card-content records: " +
                (versionError == null ? string.Empty : versionError.Message) +
                (versionError != null && manifestError != null ? "; " : string.Empty) +
                (manifestError == null ? string.Empty : manifestError.Message);
            return false;
        }

        private static string PlatformName(UnityEngine.RuntimePlatform platform)
        {
            switch (platform)
            {
                case UnityEngine.RuntimePlatform.Android: return "Android";
                case UnityEngine.RuntimePlatform.WindowsPlayer:
                case UnityEngine.RuntimePlatform.WindowsEditor: return "WindowsPlayer";
                default: return null;
            }
        }

        private static void Report(IProgress<CardContentProgress> progress,
            CardContentState state, long downloadedBytes = 0,
            long totalBytes = 0, string message = null,
            string currentBundleName = null)
        {
            progress?.Report(new CardContentProgress(state, downloadedBytes,
                totalBytes, message, currentBundleName));
        }

        private static long Clamp(long value, long minimum, long maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static long SafeAdd(long left, long right)
        {
            try { return checked(left + right); }
            catch (OverflowException) { return long.MaxValue; }
        }

        private sealed class CallbackProgress<T> : IProgress<T>
        {
            private readonly Action<T> callback;

            public CallbackProgress(Action<T> callback)
            {
                this.callback = callback;
            }

            public void Report(T value)
            {
                callback(value);
            }
        }
    }
}
