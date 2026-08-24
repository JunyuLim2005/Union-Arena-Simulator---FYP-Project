using System;

namespace FYP.CardContent
{
    public enum CardContentState
    {
        Checking,
        AwaitingMobileConsent,
        InsufficientSpace,
        Downloading,
        Validating,
        Ready,
        ReadyWithOldVersion,
        RetryableFailure,
        FatalFirstInstallFailure
    }

    [Serializable]
    public sealed class CardContentRequest
    {
        public bool MobileDataConfirmed;
    }

    [Serializable]
    public sealed class CardContentProgress
    {
        public CardContentProgress(CardContentState state,
            long downloadedBytes = 0, long totalBytes = 0,
            string message = null, string currentBundleName = null)
        {
            State = state;
            DownloadedBytes = downloadedBytes;
            TotalBytes = totalBytes;
            Message = message;
            CurrentBundleName = currentBundleName;
        }

        public CardContentState State { get; private set; }
        public long DownloadedBytes { get; private set; }
        public long TotalBytes { get; private set; }
        public string Message { get; private set; }
        public string CurrentBundleName { get; private set; }
    }

    [Serializable]
    public sealed class CardContentResult
    {
        public CardContentResult(CardContentState state, ActiveContentVersion version = null, string errorMessage = null)
        {
            State = state;
            Version = version;
            ErrorMessage = errorMessage;
        }

        public CardContentState State { get; private set; }
        public ActiveContentVersion Version { get; private set; }
        public string ErrorMessage { get; private set; }
    }
}
