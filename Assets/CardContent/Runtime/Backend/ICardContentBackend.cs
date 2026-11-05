using System;
using System.Threading;
using System.Threading.Tasks;

namespace FYP.CardContent
{
    public enum CardContentBackendStatus
    {
        Success,
        Cancelled,
        NetworkFailure,
        ManifestFailure,
        IntegrityFailure,
        CacheFailure,
        CatalogFailure,
        ContentNotFound
    }

    public class CardContentBackendResult
    {
        protected CardContentBackendResult(CardContentBackendStatus status, string errorMessage, Exception exception)
        {
            Status = status;
            ErrorMessage = errorMessage;
            Exception = exception;
        }

        public CardContentBackendStatus Status { get; private set; }
        public string ErrorMessage { get; private set; }
        public Exception Exception { get; private set; }
        public bool IsSuccess { get { return Status == CardContentBackendStatus.Success; } }

        public static CardContentBackendResult Success()
        {
            return new CardContentBackendResult(CardContentBackendStatus.Success, null, null);
        }

        public static CardContentBackendResult Failure(CardContentBackendStatus status, string message, Exception exception = null)
        {
            if (status == CardContentBackendStatus.Success)
            {
                throw new ArgumentException("A failure result cannot use Success status.", nameof(status));
            }

            return new CardContentBackendResult(status, message, exception);
        }
    }

    public sealed class CardContentBackendResult<T> : CardContentBackendResult
    {
        private CardContentBackendResult(CardContentBackendStatus status, T value, string errorMessage, Exception exception)
            : base(status, errorMessage, exception)
        {
            Value = value;
        }

        public T Value { get; private set; }

        public static CardContentBackendResult<T> Success(T value)
        {
            return new CardContentBackendResult<T>(CardContentBackendStatus.Success, value, null, null);
        }

        public static new CardContentBackendResult<T> Failure(CardContentBackendStatus status, string message, Exception exception = null)
        {
            if (status == CardContentBackendStatus.Success)
            {
                throw new ArgumentException("A failure result cannot use Success status.", nameof(status));
            }

            return new CardContentBackendResult<T>(status, default(T), message, exception);
        }
    }

    public struct CardDownloadProgress
    {
        public CardDownloadProgress(long downloadedBytes, long totalBytes)
        {
            DownloadedBytes = downloadedBytes;
            TotalBytes = totalBytes;
        }

        public long DownloadedBytes { get; private set; }
        public long TotalBytes { get; private set; }
    }

    public interface ICardContentBackend : IDisposable
    {
        Task<CardContentBackendResult> LoadActiveCatalogAsync(ActiveContentVersion version, CancellationToken cancellationToken);
        Task<CardContentBackendResult<CardContentPayload>> LoadCardDataAsync(CancellationToken cancellationToken);
        Task<CardContentBackendResult<CardContentManifest>> FetchManifestAsync(Uri uri, CancellationToken cancellationToken);
        bool IsBundleCached(CardBundleRecord record);
        Task<CardContentBackendResult> StageBundleAsync(CardBundleRecord record, IProgress<CardDownloadProgress> progress, CancellationToken cancellationToken);
        Task<CardContentBackendResult> ActivateCatalogAsync(CardContentManifest manifest, CancellationToken cancellationToken);
    }
}
