using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class CardDownloadViewTests
    {
        private const long MiB = 1024L * 1024L;
        private readonly List<UnityEngine.Object> createdObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = createdObjects.Count - 1; index >= 0; index--)
            {
                if (createdObjects[index] != null)
                    UnityEngine.Object.DestroyImmediate(createdObjects[index]);
            }
            createdObjects.Clear();
        }

        [Test]
        public void FatalResultShowsTheRealFailureDetail()
        {
            CardDownloadPresentation presentation =
                CardDownloadPresentation.FromResult(new CardContentResult(
                    CardContentState.FatalFirstInstallFailure,
                    errorMessage:
                        "Invalid path in AssetBundleProvider: '<undefined>'."));

            Assert.That(presentation.StatusText, Is.EqualTo(
                "The first installation requires card content. Please retry.\n" +
                "Details: Invalid path in AssetBundleProvider: '<undefined>'."));
        }

        [Test]
        public void DownloadingPresentationShowsZeroTotalCurrentBundleAndEnglishStatus()
        {
            CardDownloadPresentation presentation =
                CardDownloadPresentation.FromProgress(
                    new CardContentProgress(CardContentState.Downloading, 0,
                        2 * MiB, message: "network detail",
                        currentBundleName: "cards-ua44bt.bundle"),
                    speedBytesPerSecond: 0);

            Assert.That(presentation.StatusText,
                Is.EqualTo("Downloading card image resources..."));
            Assert.That(presentation.BundleText,
                Is.EqualTo("Current bundle: cards-ua44bt.bundle"));
            Assert.That(presentation.BytesText,
                Is.EqualTo("0 B / 2.00 MiB"));
            Assert.That(presentation.SpeedText, Is.EqualTo("0.00 MiB/s"));
            Assert.That(presentation.Progress01, Is.Zero);
            Assert.That(presentation.ShowMobileConsent, Is.False);
            Assert.That(presentation.ShowRetry, Is.False);
            Assert.That(presentation.ShowExit, Is.True);
        }

        [Test]
        public void DownloadingPresentationUsesMiBPerSecondAndGiBForLargeTotals()
        {
            CardDownloadPresentation presentation =
                CardDownloadPresentation.FromProgress(
                    new CardContentProgress(CardContentState.Downloading,
                        512 * MiB, 3L * 1024L * MiB,
                        message: "network detail",
                        currentBundleName: "cards-uapr.bundle"),
                    speedBytesPerSecond: 2.5 * MiB);

            Assert.That(presentation.BytesText,
                Is.EqualTo("512.00 MiB / 3.00 GiB"));
            Assert.That(presentation.SpeedText, Is.EqualTo("2.50 MiB/s"));
            Assert.That(presentation.Progress01,
                Is.EqualTo(1f / 6f).Within(0.0001f));
        }

        [TestCase(CardContentState.AwaitingMobileConsent,
            "Mobile data detected. Confirm to start downloading.", true, false, true)]
        [TestCase(CardContentState.InsufficientSpace,
            "Not enough storage space to download card content.", false, true, true)]
        [TestCase(CardContentState.RetryableFailure,
            "Card content update failed. Please retry.", false, true, true)]
        [TestCase(CardContentState.FatalFirstInstallFailure,
            "The first installation requires card content. Please retry.", false, true, true)]
        public void BlockingProgressMapsEnglishStatusAndButtonVisibility(
            CardContentState state, string status, bool consent, bool retry,
            bool exit)
        {
            CardDownloadPresentation presentation =
                CardDownloadPresentation.FromProgress(
                    new CardContentProgress(state, message: "network detail"),
                    speedBytesPerSecond: 0);

            Assert.That(presentation.StatusText, Is.EqualTo(status));
            Assert.That(presentation.ShowMobileConsent, Is.EqualTo(consent));
            Assert.That(presentation.ShowRetry, Is.EqualTo(retry));
            Assert.That(presentation.ShowExit, Is.EqualTo(exit));
        }

        [TestCase(CardContentState.Checking,
            "Checking card image resources...")]
        [TestCase(CardContentState.Validating,
            "Validating card image resources...")]
        [TestCase(CardContentState.Ready, "Card content is ready.")]
        public void ProgressMapsEnglishStatus(CardContentState state,
            string status)
        {
            CardDownloadPresentation presentation =
                CardDownloadPresentation.FromProgress(
                    new CardContentProgress(state), speedBytesPerSecond: 0);

            Assert.That(presentation.StatusText, Is.EqualTo(status));
        }

        [Test]
        public void ReadyWithOldVersionExplainsFallbackAndHidesActions()
        {
            CardDownloadPresentation presentation =
                CardDownloadPresentation.FromResult(new CardContentResult(
                    CardContentState.ReadyWithOldVersion,
                    errorMessage: "offline"));

            Assert.That(presentation.StatusText,
                Is.EqualTo("Update failed. Using the installed card content."));
            Assert.That(presentation.ShowMobileConsent, Is.False);
            Assert.That(presentation.ShowRetry, Is.False);
            Assert.That(presentation.ShowExit, Is.False);
        }

        [UnityTest]
        public IEnumerator ViewMapsEventsComputesSpeedAndUnsubscribesWhenDisabled()
        {
            double now = 10;
            ViewFixture fixture = CreateView(() => now);

            fixture.Bootstrapper.ProgressChanged.Invoke(new CardContentProgress(
                CardContentState.Downloading, 0, 4 * MiB,
                message: "network detail",
                currentBundleName: "cards-ua44bt.bundle"));
            now = 11;
            fixture.Bootstrapper.ProgressChanged.Invoke(new CardContentProgress(
                CardContentState.Downloading, 2 * MiB, 4 * MiB,
                message: "network detail",
                currentBundleName: "cards-ua44bt.bundle"));

            Assert.That(fixture.Status.text,
                Is.EqualTo("Downloading card image resources..."));
            Assert.That(fixture.Bundle.text,
                Is.EqualTo("Current bundle: cards-ua44bt.bundle"));
            Assert.That(fixture.Bytes.text,
                Is.EqualTo("2.00 MiB / 4.00 MiB"));
            Assert.That(fixture.Speed.text, Is.EqualTo("2.00 MiB/s"));
            Assert.That(fixture.Slider.value, Is.EqualTo(0.5f));

            fixture.View.gameObject.SetActive(false);
            fixture.Bootstrapper.ProgressChanged.Invoke(new CardContentProgress(
                CardContentState.RetryableFailure));
            Assert.That(fixture.Status.text,
                Is.EqualTo("Downloading card image resources..."));

            fixture.View.gameObject.SetActive(true);
            now = 12;
            fixture.Bootstrapper.ProgressChanged.Invoke(
                new CardContentProgress(CardContentState.Downloading, 0,
                    4 * MiB, message: "network detail",
                    currentBundleName: "cards-uapr.bundle"));
            now = 13;
            fixture.Bootstrapper.ProgressChanged.Invoke(
                new CardContentProgress(CardContentState.Downloading, 2 * MiB,
                    4 * MiB, message: "network detail",
                    currentBundleName: "cards-uapr.bundle"));
            Assert.That(fixture.Speed.text, Is.EqualTo("2.00 MiB/s"),
                "Re-enabling must not duplicate progress listeners.");

            yield return null;
        }

        [TestCase(CardContentState.Ready)]
        [TestCase(CardContentState.ReadyWithOldVersion)]
        public void ReadyResultLoadsNetworkBootstrapOnlyOnce(
            CardContentState readyState)
        {
            var loadedScenes = new List<string>();
            ViewFixture fixture = CreateView(() => 1,
                scene => loadedScenes.Add(scene));

            fixture.Bootstrapper.Completed.Invoke(
                new CardContentResult(readyState));
            fixture.Bootstrapper.Completed.Invoke(
                new CardContentResult(readyState));

            Assert.That(loadedScenes,
                Is.EqualTo(new[] { "UA Network Bootstrap" }));
        }

        [UnityTest]
        public IEnumerator ExitButtonInvokesInjectedHandlerOnceAndRespectsLifecycle()
        {
            int exitCount = 0;
            ViewFixture fixture = CreateView(() => 1,
                exitHandler: () => exitCount++);

            fixture.Exit.onClick.Invoke();
            Assert.That(exitCount, Is.EqualTo(1));

            fixture.View.gameObject.SetActive(false);
            fixture.Exit.onClick.Invoke();
            Assert.That(exitCount, Is.EqualTo(1),
                "A disabled view must not retain its Exit listener.");

            fixture.View.gameObject.SetActive(true);
            fixture.Exit.onClick.Invoke();
            Assert.That(exitCount, Is.EqualTo(2),
                "Re-enabling must register exactly one Exit listener.");

            yield return null;
        }

        private ViewFixture CreateView(Func<double> clock,
            Action<string> sceneLoader = null, Action exitHandler = null)
        {
            var bootstrapperHost = new GameObject("Bootstrapper");
            bootstrapperHost.SetActive(false);
            createdObjects.Add(bootstrapperHost);
            CardContentBootstrapper bootstrapper =
                bootstrapperHost.AddComponent<CardContentBootstrapper>();

            var root = new GameObject("View");
            root.SetActive(false);
            createdObjects.Add(root);
            CardDownloadView view = root.AddComponent<CardDownloadView>();
            TMP_Text status = CreateText(root.transform, "Status");
            TMP_Text bundle = CreateText(root.transform, "Bundle");
            TMP_Text bytes = CreateText(root.transform, "Bytes");
            TMP_Text speed = CreateText(root.transform, "Speed");
            Slider slider = CreateUi<Slider>(root.transform, "Progress");
            GameObject consent = new GameObject("Consent");
            consent.transform.SetParent(root.transform, false);
            Button confirm = CreateUi<Button>(consent.transform, "Confirm");
            Button retry = CreateUi<Button>(root.transform, "Retry");
            Button exit = CreateUi<Button>(root.transform, "Exit");

            SetField(view, "bootstrapper", bootstrapper);
            SetField(view, "statusText", status);
            SetField(view, "bundleText", bundle);
            SetField(view, "bytesText", bytes);
            SetField(view, "speedText", speed);
            SetField(view, "progressSlider", slider);
            SetField(view, "mobileConsentPanel", consent);
            SetField(view, "confirmButton", confirm);
            SetField(view, "retryButton", retry);
            SetField(view, "exitButton", exit);
            view.ConfigureForTests(sceneLoader ?? (_ => { }),
                exitHandler ?? (() => { }), clock);
            root.SetActive(true);
            return new ViewFixture(view, bootstrapper, status, bundle, bytes,
                speed, slider, exit);
        }

        private static TMP_Text CreateText(Transform parent, string name)
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<TMP_Text>();
        }

        private static T CreateUi<T>(Transform parent, string name)
            where T : Component
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(T));
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<T>();
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            return (T)field.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private sealed class ViewFixture
        {
            public ViewFixture(CardDownloadView view,
                CardContentBootstrapper bootstrapper, TMP_Text status,
                TMP_Text bundle, TMP_Text bytes, TMP_Text speed, Slider slider,
                Button exit)
            {
                View = view;
                Bootstrapper = bootstrapper;
                Status = status;
                Bundle = bundle;
                Bytes = bytes;
                Speed = speed;
                Slider = slider;
                Exit = exit;
            }

            public CardDownloadView View { get; }
            public CardContentBootstrapper Bootstrapper { get; }
            public TMP_Text Status { get; }
            public TMP_Text Bundle { get; }
            public TMP_Text Bytes { get; }
            public TMP_Text Speed { get; }
            public Slider Slider { get; }
            public Button Exit { get; }
        }
    }
}
