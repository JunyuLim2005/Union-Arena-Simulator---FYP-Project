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
        private readonly IRuntimeEnvironment environment;

        public CardContentCoordinator(ICardContentBackend backend, IActiveContentStore store, IRuntimeEnvironment environment)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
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
            bool canUseOldVersion = active != null;
            if (canUseOldVersion)
            {
                CardContentBackendResult loaded = await backend.LoadActiveCatalogAsync(active, cancellationToken);
                if (cancellationToken.IsCancellationRequested || loaded == null || loaded.Status == CardContentBackendStatus.Cancelled)
                {
                    return Failure(progress, CardContentState.RetryableFailure, "Loading the installed catalog was cancelled.");
                }

                if (!loaded.IsSuccess)
                {
                    ClearIncompleteRecord();
                    active = null;
                    canUseOldVersion = false;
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
                ClearIncompleteRecord();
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
                Report(progress, CardContentState.Downloading, completedBytes, missingBytes);
                var aggregateProgress = new CallbackProgress<CardDownloadProgress>(value =>
                {
                    long clamped = Clamp(value.DownloadedBytes, 0, bundle.SizeBytes);
                    bundleProgress = Math.Max(bundleProgress, clamped);
                    Report(progress, CardContentState.Downloading, SafeAdd(completedBytes, bundleProgress), missingBytes);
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
                Report(progress, CardContentState.Downloading, completedBytes, missingBytes);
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

            var installed = new ActiveContentVersion
            {
                ContentVersion = manifest.ContentVersion,
                CatalogUrl = manifest.CatalogUrl,
                CatalogHash = manifest.CatalogHash,
                InstalledAtUtc = DateTime.UtcNow
            };
            try
            {
                store.Save(installed);
            }
            catch (Exception exception)
            {
                ClearIncompleteRecord();
                return Failure(progress, CardContentState.RetryableFailure, "The activated card content version could not be saved: " + exception.Message);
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
            Report(progress, state, message: errorMessage);
            return new CardContentResult(state, canUseOldVersion ? active : null, errorMessage);
        }

        private CardContentResult Failure(IProgress<CardContentProgress> progress, CardContentState state, string errorMessage)
        {
            Report(progress, state, message: errorMessage);
            return new CardContentResult(state, errorMessage: errorMessage);
        }

        private void ClearIncompleteRecord()
        {
            try { store.Clear(); }
            catch (Exception) { }
        }

        private static void Report(IProgress<CardContentProgress> progress, CardContentState state, long downloadedBytes = 0, long totalBytes = 0, string message = null)
        {
            progress?.Report(new CardContentProgress(state, downloadedBytes, totalBytes, message));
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
