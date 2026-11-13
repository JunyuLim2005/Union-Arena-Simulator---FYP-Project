using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public sealed class UASettingsUI : MonoBehaviour
    {
        public const string MainMenuSceneName = "UA Main Menu";
        public const string BattleOverlayResourcePath = "UA-UI/Battle Settings Overlay";

        [SerializeField] private Slider bgmSlider;
        [SerializeField] private TMP_Text bgmValueText;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TMP_Text sfxValueText;
        [SerializeField] private Button testSfxButton;
        [SerializeField] private TMP_Dropdown displayModeDropdown;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown cardLanguageDropdown;
        [SerializeField] private Button backButton;
        [SerializeField] private Button applyButton;
        [SerializeField] private TMP_Text errorText;
        [SerializeField] private GameObject confirmationOverlay;
        [SerializeField] private TMP_Text countdownText;
        [SerializeField] private Button keepButton;
        [SerializeField] private Button revertButton;
        [SerializeField] private AudioClip battleMusic;
        [SerializeField] private AudioClip testSfx;
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        private static readonly (int Width, int Height)[] Resolutions =
        {
            (1280, 720), (1600, 900), (1920, 1080)
        };

        private bool awaitingConfirmation;
        private float remainingSeconds;
        private UADisplaySettings rollbackDisplay;
        private UADisplaySettings pendingDisplay;
        private Action<int, int, FullScreenMode> setResolution =
            (width, height, mode) => Screen.SetResolution(width, height, mode);
        private Action<string> loadScene = SceneManager.LoadScene;
        private Action closeBattleOverlay;

        public void ConfigureBattleOverlay(Action close)
        {
            closeBattleOverlay = close ?? throw new ArgumentNullException(nameof(close));
        }

        internal bool IsAwaitingDisplayConfirmation => awaitingConfirmation;
        internal GameObject ConfirmationOverlay => confirmationOverlay;
        internal TMP_Text ErrorText => errorText;
        internal int TestSfxPlayCount { get; private set; }

        private UADisplaySettings SelectedDisplay => new UADisplaySettings(
            displayModeDropdown.value == 0 ? UADisplayMode.Windowed : UADisplayMode.Borderless,
            Resolutions[resolutionDropdown.value].Width,
            Resolutions[resolutionDropdown.value].Height);

        private void Awake()
        {
            displayModeDropdown.ClearOptions();
            displayModeDropdown.AddOptions(new List<string> { "Windowed", "Borderless" });
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(new List<string> { "1280 × 720", "1600 × 900", "1920 × 1080" });
            cardLanguageDropdown.ClearOptions();
            cardLanguageDropdown.AddOptions(new List<string> { "Japanese", "English" });
        }

        private void SubscribeControls()
        {
            bgmSlider.onValueChanged.AddListener(SetBgmVolume);
            sfxSlider.onValueChanged.AddListener(SetSfxVolume);
            testSfxButton.onClick.AddListener(PlayTestSfx);
            displayModeDropdown.onValueChanged.AddListener(HandleDisplaySelectionChanged);
            resolutionDropdown.onValueChanged.AddListener(HandleDisplaySelectionChanged);
            cardLanguageDropdown.onValueChanged.AddListener(SetCardLanguage);
            backButton.onClick.AddListener(HandleBack);
            applyButton.onClick.AddListener(ApplyDisplaySelection);
            keepButton.onClick.AddListener(KeepDisplayChanges);
            revertButton.onClick.AddListener(RevertDisplayChanges);
        }

        private void UnsubscribeControls()
        {
            bgmSlider.onValueChanged.RemoveListener(SetBgmVolume);
            sfxSlider.onValueChanged.RemoveListener(SetSfxVolume);
            testSfxButton.onClick.RemoveListener(PlayTestSfx);
            displayModeDropdown.onValueChanged.RemoveListener(HandleDisplaySelectionChanged);
            resolutionDropdown.onValueChanged.RemoveListener(HandleDisplaySelectionChanged);
            cardLanguageDropdown.onValueChanged.RemoveListener(SetCardLanguage);
            backButton.onClick.RemoveListener(HandleBack);
            applyButton.onClick.RemoveListener(ApplyDisplaySelection);
            keepButton.onClick.RemoveListener(KeepDisplayChanges);
            revertButton.onClick.RemoveListener(RevertDisplayChanges);
        }

        private void OnEnable()
        {
            SubscribeControls();
            cardLanguageDropdown.SetValueWithoutNotify((int)UASettings.CardLanguage);
            bgmSlider.SetValueWithoutNotify(UASettings.BgmVolume);
            sfxSlider.SetValueWithoutNotify(UASettings.SfxVolume);
            bgmValueText.text = $"{Mathf.RoundToInt(bgmSlider.value * 100f)}%";
            sfxValueText.text = $"{Mathf.RoundToInt(sfxSlider.value * 100f)}%";
            ResetDisplaySelection();
            errorText.text = string.Empty;
            confirmationOverlay.SetActive(false);
            RefreshInteractableState();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;
            bgmSource.volume = UASettings.BgmVolume;
            bgmSource.clip = battleMusic;
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = UASettings.SfxVolume;
            if (battleMusic != null && closeBattleOverlay == null) bgmSource.Play();
            if (closeBattleOverlay != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(bgmSlider.gameObject);
        }

        private void Update() => AdvanceCountdownForTests(Time.unscaledDeltaTime);

        private void OnDisable()
        {
            UnsubscribeControls();
            RevertDisplayChanges();
            RefreshInteractableState();
            bgmSource.Stop();
            sfxSource.Stop();
        }

        internal void ConfigureForTests(Action<int, int, FullScreenMode> applyResolution, Action<string> changeScene)
        {
            if (applyResolution == null) throw new ArgumentNullException(nameof(applyResolution));
            if (changeScene == null) throw new ArgumentNullException(nameof(changeScene));
            setResolution = applyResolution;
            loadScene = changeScene;
        }

        internal void AdvanceCountdownForTests(float seconds)
        {
            if (!awaitingConfirmation) return;
            remainingSeconds -= seconds;
            if (remainingSeconds <= 0f) RevertDisplayChanges();
            else UpdateCountdownCopy();
        }

        private void SetBgmVolume(float value)
        {
            UASettings.BgmVolume = value;
            bgmSource.volume = UASettings.BgmVolume;
            bgmValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        private void SetSfxVolume(float value)
        {
            UASettings.SfxVolume = value;
            sfxSource.volume = UASettings.SfxVolume;
            sfxValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        private void PlayTestSfx()
        {
            TestSfxPlayCount++;
            sfxSource.PlayOneShot(testSfx);
        }

        private void ApplyDisplaySelection()
        {
            if (awaitingConfirmation || SelectedDisplay == UASettings.ConfirmedDisplay) return;
            rollbackDisplay = UASettings.ConfirmedDisplay;
            pendingDisplay = SelectedDisplay;
            errorText.text = string.Empty;
            try
            {
                ApplyToScreen(pendingDisplay);
                awaitingConfirmation = true;
                remainingSeconds = 10f;
                confirmationOverlay.SetActive(true);
                UpdateCountdownCopy();
                RefreshInteractableState();
            }
            catch (Exception)
            {
                TryRestore(rollbackDisplay);
                EndConfirmation(resetSelection: true);
                errorText.text = "Unable to apply display settings. Previous settings were restored.";
            }
        }

        private void KeepDisplayChanges()
        {
            if (!awaitingConfirmation) return;
            UASettings.SaveDisplay(pendingDisplay);
            EndConfirmation(resetSelection: false);
        }

        private void RevertDisplayChanges()
        {
            if (!awaitingConfirmation) return;
            TryRestore(rollbackDisplay);
            EndConfirmation(resetSelection: true);
        }

        private void ApplyToScreen(UADisplaySettings display) =>
            setResolution(display.Width, display.Height, UASettings.ToFullScreenMode(display.Mode));

        private void TryRestore(UADisplaySettings display)
        {
            try { ApplyToScreen(display); }
            catch (Exception) { }
        }

        private void EndConfirmation(bool resetSelection)
        {
            awaitingConfirmation = false;
            remainingSeconds = 0f;
            confirmationOverlay.SetActive(false);
            if (resetSelection) ResetDisplaySelection();
            RefreshInteractableState();
        }

        private void ResetDisplaySelection()
        {
            UADisplaySettings display = UASettings.ConfirmedDisplay;
            displayModeDropdown.SetValueWithoutNotify((int)display.Mode);
            resolutionDropdown.SetValueWithoutNotify(Array.FindIndex(Resolutions,
                resolution => resolution.Width == display.Width && resolution.Height == display.Height));
        }

        private void RefreshInteractableState()
        {
            bool canEdit = isActiveAndEnabled && !awaitingConfirmation;
            bgmSlider.interactable = canEdit;
            sfxSlider.interactable = canEdit;
            testSfxButton.interactable = canEdit;
            displayModeDropdown.interactable = canEdit;
            resolutionDropdown.interactable = canEdit;
            cardLanguageDropdown.interactable = canEdit;
            backButton.interactable = canEdit;
            applyButton.interactable = canEdit && SelectedDisplay != UASettings.ConfirmedDisplay;
            keepButton.interactable = isActiveAndEnabled && awaitingConfirmation;
            revertButton.interactable = isActiveAndEnabled && awaitingConfirmation;
        }

        private void HandleDisplaySelectionChanged(int value) => RefreshInteractableState();
        private void SetCardLanguage(int value) => UASettings.CardLanguage = (UACardLanguage)value;

        private void UpdateCountdownCopy() => countdownText.text =
            $"Reverting in {Mathf.Clamp(Mathf.CeilToInt(remainingSeconds), 1, 10)} seconds.";

        private void HandleBack()
        {
            if (awaitingConfirmation) return;
            ResetDisplaySelection();
            if (closeBattleOverlay != null) closeBattleOverlay();
            else loadScene(MainMenuSceneName);
        }
    }
}
