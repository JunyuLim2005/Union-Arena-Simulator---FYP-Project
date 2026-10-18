using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.CardContent
{
    public sealed class CardDownloadView : MonoBehaviour
    {
        public const string NextSceneName = "UA Main Menu";

        [SerializeField] private CardContentBootstrapper bootstrapper;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text bundleText;
        [SerializeField] private TMP_Text bytesText;
        [SerializeField] private TMP_Text speedText;
        [SerializeField] private Slider progressSlider;
        [SerializeField] private GameObject mobileConsentPanel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private string nextScene = NextSceneName;

        private Action<string> sceneLoader =
            scene => SceneManager.LoadSceneAsync(scene);
        private Action quitHandler = QuitApplication;
        private Func<double> clock = () => Time.realtimeSinceStartupAsDouble;
        private bool subscribed;
        private bool sceneLoadRequested;
        private bool hasDownloadSample;
        private long lastDownloadedBytes;
        private double lastSampleTime;

        private void OnEnable()
        {
            Subscribe();
            Apply(CardDownloadPresentation.FromProgress(
                new CardContentProgress(CardContentState.Checking), 0));
        }

        private void OnDisable()
        {
            Unsubscribe();
            ResetSpeedSample();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (subscribed || bootstrapper == null)
                return;
            bootstrapper.ProgressChanged.AddListener(HandleProgress);
            bootstrapper.Completed.AddListener(HandleCompleted);
            confirmButton?.onClick.AddListener(ConfirmMobileData);
            retryButton?.onClick.AddListener(Retry);
            exitButton?.onClick.AddListener(Exit);
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
                return;
            bootstrapper.ProgressChanged.RemoveListener(HandleProgress);
            bootstrapper.Completed.RemoveListener(HandleCompleted);
            confirmButton?.onClick.RemoveListener(ConfirmMobileData);
            retryButton?.onClick.RemoveListener(Retry);
            exitButton?.onClick.RemoveListener(Exit);
            subscribed = false;
        }

        private void HandleProgress(CardContentProgress progress)
        {
            if (progress == null)
                return;
            double speed = MeasureSpeed(progress);
            Apply(CardDownloadPresentation.FromProgress(progress, speed));
        }

        private void HandleCompleted(CardContentResult result)
        {
            if (result == null)
                return;
            Apply(CardDownloadPresentation.FromResult(result));
            if (sceneLoadRequested ||
                (result.State != CardContentState.Ready &&
                 result.State != CardContentState.ReadyWithOldVersion))
                return;

            sceneLoadRequested = true;
            sceneLoader(nextScene);
        }

        private double MeasureSpeed(CardContentProgress progress)
        {
            if (progress.State != CardContentState.Downloading)
            {
                ResetSpeedSample();
                return 0;
            }

            double now = clock();
            double speed = 0;
            if (hasDownloadSample)
            {
                double elapsed = now - lastSampleTime;
                long delta = progress.DownloadedBytes - lastDownloadedBytes;
                if (elapsed > 0 && delta > 0)
                    speed = delta / elapsed;
            }
            hasDownloadSample = true;
            lastDownloadedBytes = progress.DownloadedBytes;
            lastSampleTime = now;
            return speed;
        }

        private void ResetSpeedSample()
        {
            hasDownloadSample = false;
            lastDownloadedBytes = 0;
            lastSampleTime = 0;
        }

        private void Apply(CardDownloadPresentation presentation)
        {
            if (statusText != null) statusText.text = presentation.StatusText;
            if (bundleText != null) bundleText.text = presentation.BundleText;
            if (bytesText != null) bytesText.text = presentation.BytesText;
            if (speedText != null) speedText.text = presentation.SpeedText;
            if (progressSlider != null)
                progressSlider.value = presentation.Progress01;
            if (mobileConsentPanel != null)
                mobileConsentPanel.SetActive(presentation.ShowMobileConsent);
            if (retryButton != null)
                retryButton.gameObject.SetActive(presentation.ShowRetry);
            if (exitButton != null)
                exitButton.gameObject.SetActive(presentation.ShowExit);
        }

        private void ConfirmMobileData()
        {
            ResetSpeedSample();
            bootstrapper?.ConfirmMobileData();
        }

        private void Retry()
        {
            ResetSpeedSample();
            bootstrapper?.Retry();
        }

        private void Exit()
        {
            quitHandler();
        }

        private static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        internal void ConfigureForTests(Action<string> replacementSceneLoader,
            Action replacementQuitHandler, Func<double> replacementClock)
        {
            sceneLoader = replacementSceneLoader ??
                throw new ArgumentNullException(nameof(replacementSceneLoader));
            quitHandler = replacementQuitHandler ??
                throw new ArgumentNullException(nameof(replacementQuitHandler));
            clock = replacementClock ??
                throw new ArgumentNullException(nameof(replacementClock));
        }
    }

    internal sealed class CardDownloadPresentation
    {
        private const double BytesPerMiB = 1024d * 1024d;
        private const double BytesPerGiB = BytesPerMiB * 1024d;

        private CardDownloadPresentation(string statusText, string bundleText,
            string bytesText, string speedText, float progress01,
            bool showMobileConsent, bool showRetry, bool showExit)
        {
            StatusText = statusText;
            BundleText = bundleText;
            BytesText = bytesText;
            SpeedText = speedText;
            Progress01 = progress01;
            ShowMobileConsent = showMobileConsent;
            ShowRetry = showRetry;
            ShowExit = showExit;
        }

        public string StatusText { get; }
        public string BundleText { get; }
        public string BytesText { get; }
        public string SpeedText { get; }
        public float Progress01 { get; }
        public bool ShowMobileConsent { get; }
        public bool ShowRetry { get; }
        public bool ShowExit { get; }

        public static CardDownloadPresentation FromProgress(
            CardContentProgress progress, double speedBytesPerSecond)
        {
            if (progress == null)
                throw new ArgumentNullException(nameof(progress));

            bool downloading = progress.State == CardContentState.Downloading;
            bool consent = progress.State ==
                CardContentState.AwaitingMobileConsent;
            bool retry = progress.State == CardContentState.InsufficientSpace ||
                progress.State == CardContentState.RetryableFailure ||
                progress.State == CardContentState.FatalFirstInstallFailure;
            bool ready = progress.State == CardContentState.Ready ||
                progress.State == CardContentState.ReadyWithOldVersion;
            string bundle = downloading &&
                !string.IsNullOrWhiteSpace(progress.CurrentBundleName)
                    ? "当前资源包：" + progress.CurrentBundleName
                    : string.Empty;
            long downloaded = Math.Max(0, progress.DownloadedBytes);
            long total = Math.Max(0, progress.TotalBytes);
            float normalized = total == 0 ? 0 :
                Mathf.Clamp01((float)((double)downloaded / total));
            return new CardDownloadPresentation(
                StatusFor(progress.State), bundle,
                FormatBytes(downloaded) + " / " + FormatBytes(total),
                (Math.Max(0, speedBytesPerSecond) / BytesPerMiB)
                    .ToString("0.00") + " MiB/s",
                normalized, consent, retry, !ready);
        }

        public static CardDownloadPresentation FromResult(
            CardContentResult result)
        {
            if (result == null)
                throw new ArgumentNullException(nameof(result));
            CardDownloadPresentation presentation = FromProgress(
                new CardContentProgress(result.State), 0);
            if (!ShowsFailureDetail(result.State) ||
                string.IsNullOrWhiteSpace(result.ErrorMessage))
            {
                return presentation;
            }

            return new CardDownloadPresentation(
                presentation.StatusText + "\n详细信息：" +
                result.ErrorMessage.Trim(),
                presentation.BundleText,
                presentation.BytesText,
                presentation.SpeedText,
                presentation.Progress01,
                presentation.ShowMobileConsent,
                presentation.ShowRetry,
                presentation.ShowExit);
        }

        private static bool ShowsFailureDetail(CardContentState state)
        {
            return state == CardContentState.InsufficientSpace ||
                   state == CardContentState.RetryableFailure ||
                   state == CardContentState.FatalFirstInstallFailure;
        }

        private static string StatusFor(CardContentState state)
        {
            switch (state)
            {
                case CardContentState.Checking:
                    return "正在检查卡图内容…";
                case CardContentState.AwaitingMobileConsent:
                    return "检测到移动网络，确认后开始下载。";
                case CardContentState.InsufficientSpace:
                    return "存储空间不足，无法下载卡图内容。";
                case CardContentState.Downloading:
                    return "正在下载卡图资源…";
                case CardContentState.Validating:
                    return "正在验证卡图内容…";
                case CardContentState.Ready:
                    return "卡图内容已准备完成。";
                case CardContentState.ReadyWithOldVersion:
                    return "更新失败，继续使用已安装的卡图版本。";
                case CardContentState.RetryableFailure:
                    return "卡图更新失败，请重试。";
                case CardContentState.FatalFirstInstallFailure:
                    return "首次安装必须完成卡图下载，请重试。";
                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state,
                        "Unknown card-content state.");
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= BytesPerGiB)
                return (bytes / BytesPerGiB).ToString("0.00") + " GiB";
            if (bytes >= BytesPerMiB)
                return (bytes / BytesPerMiB).ToString("0.00") + " MiB";
            return bytes + " B";
        }
    }
}
