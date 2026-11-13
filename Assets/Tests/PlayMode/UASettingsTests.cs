using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FYP.UA.Networking.Tests
{
    public sealed class UASettingsTests
    {
        private SettingsFixture fixture;
        private Scene battleScene;
        private Scene originalScene;

        [UnityTearDown]
        public IEnumerator CloseBattleSettingsScenes()
        {
            if (!battleScene.IsValid()) yield break;
            if (originalScene.isLoaded) SceneManager.SetActiveScene(originalScene);
            if (battleScene.isLoaded) yield return SceneManager.UnloadSceneAsync(battleScene);
            battleScene = default;
        }

        [UnityTest]
        public IEnumerator BattleSettingsOpensLocallyAndBackPreservesBattle()
        {
            originalScene = SceneManager.GetActiveScene();
            battleScene = SceneManager.CreateScene("Settings battle test");
            SceneManager.SetActiveScene(battleScene);
            var canvasObject = new GameObject("Battle canvas", typeof(RectTransform),
                typeof(Canvas), typeof(GraphicRaycaster), typeof(AudioListener));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var events = new GameObject("Battle events", typeof(EventSystem), typeof(StandaloneInputModule));
            EventSystem.current = events.GetComponent<EventSystem>();
            var turn = new GameObject("Turn", typeof(RectTransform), typeof(TextMeshProUGUI));
            turn.transform.SetParent(canvasObject.transform, false);
            var hud = canvasObject.AddComponent<UABattleHud>();
            hud.turnText = turn.GetComponent<TMP_Text>();
            var audio = canvasObject.AddComponent<UABattleAudioController>();
            yield return null;

            Button button = canvasObject.GetComponentsInChildren<Button>(true)
                .SingleOrDefault(item => item.name == "Battle Settings");
            Assert.That(button, Is.Not.Null, "Players need a Settings entry in the battle HUD.");
            var battleAction = new GameObject("Battle action", typeof(RectTransform), typeof(Image), typeof(Button));
            battleAction.transform.SetParent(canvasObject.transform, false);
            var duel = new GameObject("Opening duel blocker", typeof(RectTransform), typeof(Canvas),
                typeof(Image), typeof(GraphicRaycaster));
            duel.transform.SetParent(canvasObject.transform, false);
            var duelRect = (RectTransform)duel.transform;
            duelRect.anchorMin = Vector2.zero;
            duelRect.anchorMax = Vector2.one;
            duelRect.offsetMin = duelRect.offsetMax = Vector2.zero;
            duel.GetComponent<Canvas>().overrideSorting = true;
            duel.GetComponent<Canvas>().sortingOrder = 30000;
            yield return null;
            var buttonHits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position =
                RectTransformUtility.WorldToScreenPoint(null, button.transform.TransformPoint(
                    ((RectTransform)button.transform).rect.center)) }, buttonHits);
            buttonHits.RemoveAll(hit => hit.gameObject.scene != battleScene);
            Assert.That(buttonHits, Is.Not.Empty);
            Assert.That(buttonHits[0].gameObject, Is.EqualTo(button.gameObject),
                "Players must still be able to open settings during the opening duel.");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                EventSystem.current.SetSelectedGameObject(button.gameObject);
                button.onClick.Invoke();
                yield return null;
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(battleScene));
                UASettingsUI view = canvasObject.GetComponentsInChildren<UASettingsUI>().Single();
                Assert.That(view.GetComponent<Canvas>().overrideSorting, Is.True);
                Assert.That(view.GetComponent<Canvas>().sortingOrder, Is.EqualTo(32000));
                Assert.That(battleAction.GetComponent<Button>().IsInteractable(), Is.False,
                    "Keyboard navigation must not reach hidden battle actions.");
                Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(view.transform), Is.True);
                foreach (TMP_Dropdown dropdown in view.GetComponentsInChildren<TMP_Dropdown>())
                {
                    dropdown.Show();
                    yield return null;
                    Transform list = dropdown.transform.Find("Dropdown List");
                    Assert.That(list, Is.Not.Null);
                    Toggle[] options = list.GetComponentsInChildren<Toggle>();
                    Toggle option = options.First(item => item.IsInteractable() && !item.isOn);
                    var optionHits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position =
                        RectTransformUtility.WorldToScreenPoint(null, option.transform.TransformPoint(
                            ((RectTransform)option.transform).rect.center)) }, optionHits);
                    optionHits.RemoveAll(hit => hit.gameObject.scene != battleScene);
                    Assert.That(optionHits, Is.Not.Empty);
                    Assert.That(optionHits[0].gameObject.transform.IsChildOf(list), Is.True,
                        "Settings dropdown options must render and receive clicks above the modal.");
                    ExecuteEvents.Execute(option.gameObject, new PointerEventData(EventSystem.current),
                        ExecuteEvents.pointerClickHandler);
                    Assert.That(dropdown.value, Is.EqualTo(Array.IndexOf(options, option)));
                    float deadline = Time.realtimeSinceStartup + 3f;
                    while (dropdown.IsExpanded && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(dropdown.IsExpanded, Is.False);
                    yield return null;
                }
                Assert.That(SceneManager.GetSceneByName("UA Settings").isLoaded, Is.False,
                    "Local settings must not load another network scene.");
                Assert.That(view.GetComponentsInChildren<EventSystem>(true), Is.Empty);
                Assert.That(view.GetComponentsInChildren<AudioListener>(true), Is.Empty);
                Assert.That(view.GetComponentsInChildren<AudioSource>(true)
                    .Any(item => item.loop && item.isPlaying), Is.False,
                    "Opening settings must not start a second battle music source.");
                var slider = (Slider)typeof(UASettingsUI).GetField("bgmSlider",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                slider.value = 0.37f;
                Assert.That(audio.BgmSource.volume, Is.EqualTo(0.37f).Within(0.001f));
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current)
                    { position = new Vector2(Screen.width / 2f, Screen.height / 2f) }, hits);
                hits.RemoveAll(hit => hit.gameObject.scene != battleScene);
                Assert.That(hits, Is.Not.Empty);
                Assert.That(hits[0].gameObject.transform.IsChildOf(view.transform), Is.True,
                    "Settings must block clicks from reaching battle controls underneath. Hits: " +
                    string.Join(", ", hits.Select(hit => hit.gameObject.name + ":" + hit.sortingOrder +
                        "/" + hit.module.sortOrderPriority)));
                var back = (Button)typeof(UASettingsUI).GetField("backButton",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                back.onClick.Invoke();
                yield return null;
                Assert.That(canvasObject.GetComponentsInChildren<UASettingsUI>(true), Is.Empty);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(battleScene));
                Assert.That(hud != null && audio != null && events != null, Is.True);
                Assert.That(button.interactable, Is.True);
                Assert.That(battleAction.GetComponent<Button>().IsInteractable(), Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(button.gameObject));
            }
        }

        [SetUp]
        public void SetUp() => UASettings.ResetForTests();

        [TearDown]
        public void TearDown()
        {
            fixture?.Dispose();
            fixture = null;
            UASettings.ResetForTests();
        }

        [Test]
        public void DefaultsMatchCurrentProductPolicy()
        {
            Assert.That(UASettings.BgmVolume, Is.EqualTo(0.25f));
            Assert.That(UASettings.SfxVolume, Is.EqualTo(0.80f));
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(
                new UADisplaySettings(UADisplayMode.Borderless, 1920, 1080)));
        }

        [Test]
        public void VolumeSettersClampPersistAndBroadcast()
        {
            float observedBgm = -1f;
            float observedSfx = -1f;
            UASettings.BgmVolumeChanged += value => observedBgm = value;
            UASettings.SfxVolumeChanged += value => observedSfx = value;

            UASettings.BgmVolume = 2f;
            UASettings.SfxVolume = -1f;

            Assert.That(UASettings.BgmVolume, Is.EqualTo(1f));
            Assert.That(UASettings.SfxVolume, Is.Zero);
            Assert.That(observedBgm, Is.EqualTo(1f));
            Assert.That(observedSfx, Is.Zero);
            Assert.That(PlayerPrefs.GetFloat(UASettings.BgmVolumeKey), Is.EqualTo(1f));
            Assert.That(PlayerPrefs.GetFloat(UASettings.SfxVolumeKey), Is.Zero);
        }

        [Test]
        public void DisplayIsSavedOnlyThroughValidatedConfirmation()
        {
            var selected = new UADisplaySettings(UADisplayMode.Windowed, 1600, 900);
            UASettings.SaveDisplay(selected);
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(selected));

            PlayerPrefs.SetInt(UASettings.DisplayModeKey, 99);
            PlayerPrefs.SetInt(UASettings.ResolutionWidthKey, 1366);
            PlayerPrefs.SetInt(UASettings.ResolutionHeightKey, 768);
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(
                new UADisplaySettings(UADisplayMode.Borderless, 1920, 1080)));
        }

        [Test]
        public void UnsupportedDisplayCannotBeSaved()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UASettings.SaveDisplay(
                new UADisplaySettings(UADisplayMode.Windowed, 1366, 768)));
        }

        [UnityTest]
        public IEnumerator SlidersInitializePreviewAndPersistImmediately()
        {
            UASettings.BgmVolume = 0.4f;
            UASettings.SfxVolume = 0.6f;
            var ui = CreateFixture();
            yield return null;

            Assert.That(ui.BgmSlider.value, Is.EqualTo(0.4f));
            Assert.That(ui.SfxSlider.value, Is.EqualTo(0.6f));
            Assert.That(ui.BgmText.text, Is.EqualTo("40%"));
            Assert.That(ui.SfxText.text, Is.EqualTo("60%"));
            Assert.That(ui.BgmSource.clip, Is.SameAs(ui.Music));
            Assert.That(ui.BgmSource.loop, Is.True);
            Assert.That(ui.BgmSource.isPlaying, Is.True);
            Assert.That(ui.BgmSource.spatialBlend, Is.Zero);
            Assert.That(ui.SfxSource.loop, Is.False);
            Assert.That(ui.SfxSource.spatialBlend, Is.Zero);
            Assert.That(ui.BgmSource.volume, Is.EqualTo(0.4f));
            Assert.That(ui.SfxSource.volume, Is.EqualTo(0.6f));

            ui.BgmSlider.value = 0.32f;
            ui.SfxSlider.value = 0.74f;
            ui.TestButton.onClick.Invoke();

            Assert.That(UASettings.BgmVolume, Is.EqualTo(0.32f));
            Assert.That(UASettings.SfxVolume, Is.EqualTo(0.74f));
            Assert.That(PlayerPrefs.GetFloat(UASettings.BgmVolumeKey), Is.EqualTo(0.32f));
            Assert.That(PlayerPrefs.GetFloat(UASettings.SfxVolumeKey), Is.EqualTo(0.74f));
            Assert.That(ui.BgmText.text, Is.EqualTo("32%"));
            Assert.That(ui.SfxText.text, Is.EqualTo("74%"));
            Assert.That(ui.BgmSource.volume, Is.EqualTo(0.32f));
            Assert.That(ui.SfxSource.volume, Is.EqualTo(0.74f));
            Assert.That(ui.View.TestSfxPlayCount, Is.EqualTo(1));
            Assert.That(ui.SfxSource.isPlaying, Is.True);

            ui.Root.SetActive(false);
            Assert.That(ui.BgmSource.isPlaying, Is.False);
            Assert.That(ui.SfxSource.isPlaying, Is.False);
        }

        [Test]
        public void DisplaySelectionControlsApplyDirtyState()
        {
            var ui = CreateFixture();
            Assert.That(ui.Resolution.options.Select(option => option.text), Is.EqualTo(
                new[] { "1280 × 720", "1600 × 900", "1920 × 1080" }));
            Assert.That(ui.Mode.value, Is.EqualTo(1));
            Assert.That(ui.Resolution.value, Is.EqualTo(2));
            Assert.That(ui.Apply.interactable, Is.False);
            ui.Mode.value = 0;
            Assert.That(ui.Apply.interactable, Is.True);
            ui.Mode.value = 1;
            Assert.That(ui.Apply.interactable, Is.False);
            ui.Resolution.value = 0;
            Assert.That(ui.Apply.interactable, Is.True);
            ui.Apply.onClick.Invoke();
            Assert.That(ui.ScreenCalls, Is.EqualTo(new[] { (1280, 720, FullScreenMode.FullScreenWindow) }));
        }

        [Test]
        public void ApplyShowsBlockingConfirmationWithoutSaving()
        {
            var ui = CreateFixture();
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            Assert.That(ui.ScreenCalls, Is.EqualTo(new[] { (1600, 900, FullScreenMode.Windowed) }));
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(UASettings.DefaultDisplay));
            Assert.That(PlayerPrefs.HasKey(UASettings.DisplayModeKey), Is.False);
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.True);
            Assert.That(ui.View.ConfirmationOverlay.activeSelf, Is.True);
            Assert.That(ui.OverlayImage.raycastTarget, Is.True);
            Assert.That(ui.Countdown.text, Is.EqualTo("Reverting in 10 seconds."));
            Assert.That(ui.Mode.interactable, Is.False);
            Assert.That(ui.Resolution.interactable, Is.False);
            Assert.That(ui.Apply.interactable, Is.False);
            Assert.That(ui.Back.interactable, Is.False);
            ui.Back.onClick.Invoke();
            ui.Apply.onClick.Invoke();
            Assert.That(ui.LoadedScenes, Is.Empty);
            Assert.That(ui.ScreenCalls.Count, Is.EqualTo(1));
        }

        [Test]
        public void KeepPersistsAppliedDisplay()
        {
            var ui = CreateFixture();
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            ui.Keep.onClick.Invoke();
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(new UADisplaySettings(UADisplayMode.Windowed, 1600, 900)));
            Assert.That(PlayerPrefs.GetInt(UASettings.ResolutionWidthKey), Is.EqualTo(1600));
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.False);
            Assert.That(ui.View.ConfirmationOverlay.activeSelf, Is.False);
            Assert.That(ui.Apply.interactable, Is.False);
            Assert.That(ui.Back.interactable, Is.True);
            Assert.That(ui.Mode.interactable, Is.True);
            Assert.That(ui.Resolution.interactable, Is.True);
            ui.Root.SetActive(false);
            Assert.That(ui.ScreenCalls.Count, Is.EqualTo(1));
        }

        [Test]
        public void RevertRestoresPreviousDisplay()
        {
            var ui = CreateFixture();
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            ui.Revert.onClick.Invoke();
            AssertRolledBack(ui);
        }

        [Test]
        public void TenSecondUnscaledCountdownRestoresPreviousDisplay()
        {
            var ui = CreateFixture();
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            ui.View.AdvanceCountdownForTests(9f);
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.True);
            Assert.That(ui.Countdown.text, Is.EqualTo("Reverting in 1 seconds."));
            ui.View.AdvanceCountdownForTests(1f);
            AssertRolledBack(ui);
        }

        [Test]
        public void ApplyExceptionRestoresAndShowsStableEnglishError()
        {
            var ui = CreateFixture();
            ui.View.ConfigureForTests((width, height, mode) =>
            {
                ui.ScreenCalls.Add((width, height, mode));
                if (width == 1600) throw new InvalidOperationException("screen unavailable");
            }, ui.LoadedScenes.Add);
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            AssertRolledBack(ui);
            Assert.That(ui.View.ErrorText.text, Is.EqualTo(
                "Unable to apply display settings. Previous settings were restored."));
        }

        [Test]
        public void DisableWhilePendingRestoresPreviousDisplay()
        {
            var ui = CreateFixture();
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            ui.Root.SetActive(false);
            AssertRolledBack(ui);
            ui.Root.SetActive(true);
            Assert.That(ui.Apply.interactable, Is.False);
        }

        [Test]
        public void DisabledComponentIgnoresAllControlsAndReenableRestoresOneListenerSet()
        {
            var ui = CreateFixture();
            int bgmChanges = 0;
            int sfxChanges = 0;
            UASettings.BgmVolumeChanged += _ => bgmChanges++;
            UASettings.SfxVolumeChanged += _ => sfxChanges++;
            ui.View.enabled = false;
            Assert.That(ui.Root.activeInHierarchy, Is.True);
            Assert.That(ui.BgmSlider.gameObject.activeInHierarchy, Is.True);

            ui.BgmSlider.value = 0.35f;
            ui.SfxSlider.value = 0.65f;
            ui.SelectWindowed1600();
            ui.Apply.onClick.Invoke();
            ui.Keep.onClick.Invoke();
            ui.Revert.onClick.Invoke();
            ui.Back.onClick.Invoke();
            ui.TestButton.onClick.Invoke();

            Assert.That(ui.ScreenCalls, Is.Empty);
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.False);
            Assert.That(ui.View.ConfirmationOverlay.activeSelf, Is.False);
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(UASettings.DefaultDisplay));
            Assert.That(UASettings.BgmVolume, Is.EqualTo(UASettings.DefaultBgmVolume));
            Assert.That(UASettings.SfxVolume, Is.EqualTo(UASettings.DefaultSfxVolume));
            Assert.That(PlayerPrefs.HasKey(UASettings.BgmVolumeKey), Is.False);
            Assert.That(PlayerPrefs.HasKey(UASettings.SfxVolumeKey), Is.False);
            Assert.That(PlayerPrefs.HasKey(UASettings.DisplayModeKey), Is.False);
            Assert.That(bgmChanges, Is.Zero);
            Assert.That(sfxChanges, Is.Zero);
            Assert.That(ui.BgmText.text, Is.EqualTo("25%"));
            Assert.That(ui.SfxText.text, Is.EqualTo("80%"));
            Assert.That(ui.BgmSource.volume, Is.EqualTo(UASettings.DefaultBgmVolume));
            Assert.That(ui.SfxSource.volume, Is.EqualTo(UASettings.DefaultSfxVolume));
            Assert.That(ui.BgmSource.isPlaying, Is.False);
            Assert.That(ui.SfxSource.isPlaying, Is.False);
            Assert.That(ui.LoadedScenes, Is.Empty);
            Assert.That(ui.View.TestSfxPlayCount, Is.Zero);
            foreach (Selectable control in new Selectable[] { ui.BgmSlider, ui.SfxSlider,
                         ui.Mode, ui.Resolution, ui.Apply, ui.Back, ui.TestButton, ui.Keep, ui.Revert })
                Assert.That(control.interactable, Is.False, control.name);

            ui.View.enabled = true;
            ui.View.enabled = false;
            ui.View.enabled = true;
            Assert.That(ui.BgmSlider.value, Is.EqualTo(UASettings.DefaultBgmVolume));
            Assert.That(ui.SfxSlider.value, Is.EqualTo(UASettings.DefaultSfxVolume));
            Assert.That(ui.Mode.value, Is.EqualTo(1));
            Assert.That(ui.Resolution.value, Is.EqualTo(2));
            Assert.That(ui.Apply.interactable, Is.False);
            Assert.That(ui.Back.interactable, Is.True);
            Assert.That(ui.Keep.interactable, Is.False);
            Assert.That(ui.Revert.interactable, Is.False);

            ui.BgmSlider.value = 0.35f;
            ui.SfxSlider.value = 0.65f;
            ui.TestButton.onClick.Invoke();
            ui.Back.onClick.Invoke();
            Assert.That(bgmChanges, Is.EqualTo(1));
            Assert.That(sfxChanges, Is.EqualTo(1));
            Assert.That(ui.View.TestSfxPlayCount, Is.EqualTo(1));
            Assert.That(ui.LoadedScenes, Is.EqualTo(new[] { UASettingsUI.MainMenuSceneName }));

            ui.SelectWindowed1600();
            Assert.That(ui.Apply.interactable, Is.True);
            ui.Apply.onClick.Invoke();
            Assert.That(ui.ScreenCalls, Is.EqualTo(new[] { (1600, 900, FullScreenMode.Windowed) }));
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.True);
            Assert.That(ui.Keep.interactable, Is.True);
            Assert.That(ui.Revert.interactable, Is.True);
            ui.Keep.onClick.Invoke();
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(
                new UADisplaySettings(UADisplayMode.Windowed, 1600, 900)));
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.False);
        }

        [Test]
        public void BackDiscardsUnappliedSelectionAndLoadsMainMenu()
        {
            var ui = CreateFixture();
            ui.SelectWindowed1600();
            ui.Back.onClick.Invoke();
            Assert.That(ui.LoadedScenes, Is.EqualTo(new[] { UASettingsUI.MainMenuSceneName }));
            Assert.That(ui.ScreenCalls, Is.Empty);
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(UASettings.DefaultDisplay));
            ui.Root.SetActive(false);
            ui.Root.SetActive(true);
            Assert.That(ui.Mode.value, Is.EqualTo(1));
            Assert.That(ui.Resolution.value, Is.EqualTo(2));
            Assert.That(ui.Apply.interactable, Is.False);
        }

        private SettingsFixture CreateFixture() => fixture = new SettingsFixture();

        [Test]
        public void LanguageDropdownPersistsImmediatelyWithoutDisplayApply()
        {
            SettingsFixture ui = CreateFixture();
            Assert.That(ui.Language.value, Is.EqualTo(0));
            ui.Language.value = 1;
            Assert.That(UASettings.CardLanguage, Is.EqualTo(UACardLanguage.English));
            Assert.That(PlayerPrefs.GetInt("ua.settings.cardLanguage"), Is.EqualTo(1));
            Assert.That(ui.Apply.interactable, Is.False);
            ui.Root.SetActive(false);
            ui.Root.SetActive(true);
            Assert.That(ui.Language.value, Is.EqualTo(1));
        }

        private static void AssertRolledBack(SettingsFixture ui)
        {
            Assert.That(ui.ScreenCalls, Is.EqualTo(new[]
            {
                (1600, 900, FullScreenMode.Windowed),
                (1920, 1080, FullScreenMode.FullScreenWindow)
            }));
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(UASettings.DefaultDisplay));
            Assert.That(ui.View.IsAwaitingDisplayConfirmation, Is.False);
            Assert.That(ui.View.ConfirmationOverlay.activeSelf, Is.False);
            Assert.That(ui.Mode.value, Is.EqualTo(1));
            Assert.That(ui.Resolution.value, Is.EqualTo(2));
            Assert.That(ui.Apply.interactable, Is.False);
        }

        private sealed class SettingsFixture : IDisposable
        {
            internal readonly GameObject Root = new GameObject("settings-ui", typeof(RectTransform));
            internal readonly List<(int, int, FullScreenMode)> ScreenCalls = new List<(int, int, FullScreenMode)>();
            internal readonly List<string> LoadedScenes = new List<string>();
            internal readonly AudioClip Music = AudioClip.Create("preview-music", 44100, 1, 44100, false);
            private readonly AudioClip testSfx = AudioClip.Create("preview-sfx", 44100, 1, 44100, false);
            internal readonly UASettingsUI View;
            internal readonly Slider BgmSlider, SfxSlider;
            internal readonly TMP_Text BgmText, SfxText, Countdown;
            internal readonly TMP_Dropdown Mode, Resolution, Language;
            internal readonly Button Apply, Back, TestButton, Keep, Revert;
            internal readonly AudioSource BgmSource, SfxSource;
            internal readonly Image OverlayImage;

            internal SettingsFixture()
            {
                Root.SetActive(false);
                View = Root.AddComponent<UASettingsUI>();
                BgmSlider = Bind<Slider>("bgmSlider");
                SfxSlider = Bind<Slider>("sfxSlider");
                BgmText = Bind<TextMeshProUGUI>("bgmValueText");
                SfxText = Bind<TextMeshProUGUI>("sfxValueText");
                Mode = Bind<TMP_Dropdown>("displayModeDropdown");
                Resolution = Bind<TMP_Dropdown>("resolutionDropdown");
                Language = Bind<TMP_Dropdown>("cardLanguageDropdown");
                Apply = Bind<Button>("applyButton");
                Back = Bind<Button>("backButton");
                TestButton = Bind<Button>("testSfxButton");
                Keep = Bind<Button>("keepButton");
                Revert = Bind<Button>("revertButton");
                Bind<TextMeshProUGUI>("errorText");
                OverlayImage = Child<Image>("confirmationOverlay");
                OverlayImage.rectTransform.anchorMin = Vector2.zero;
                OverlayImage.rectTransform.anchorMax = Vector2.one;
                OverlayImage.rectTransform.offsetMin = Vector2.zero;
                OverlayImage.rectTransform.offsetMax = Vector2.zero;
                Set("confirmationOverlay", OverlayImage.gameObject);
                Countdown = Bind<TextMeshProUGUI>("countdownText");
                Countdown.transform.SetParent(OverlayImage.transform, false);
                Keep.transform.SetParent(OverlayImage.transform, false);
                Revert.transform.SetParent(OverlayImage.transform, false);
                BgmSource = Bind<AudioSource>("bgmSource");
                SfxSource = Bind<AudioSource>("sfxSource");
                Set("battleMusic", Music);
                Set("testSfx", testSfx);
                View.ConfigureForTests((width, height, mode) => ScreenCalls.Add((width, height, mode)), LoadedScenes.Add);
                Root.SetActive(true);
            }

            internal void SelectWindowed1600()
            {
                Mode.value = 0;
                Resolution.value = 1;
            }

            public void Dispose()
            {
                Object.DestroyImmediate(Root);
                Object.DestroyImmediate(Music);
                Object.DestroyImmediate(testSfx);
            }

            private T Bind<T>(string field) where T : Component
            {
                T component = Child<T>(field);
                Set(field, component);
                return component;
            }

            private T Child<T>(string name) where T : Component
            {
                var child = new GameObject(name, typeof(RectTransform));
                child.SetActive(false);
                child.transform.SetParent(Root.transform, false);
                T component = child.AddComponent<T>();
                child.SetActive(true);
                return component;
            }

            private void Set(string name, object value) => typeof(UASettingsUI)
                .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(View, value);
        }
    }
}
