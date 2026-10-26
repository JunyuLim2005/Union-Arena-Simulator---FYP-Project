# Settings Scene Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add an English Bootstrap-style `UA Settings` scene that immediately persists BGM/SFX volume, previews existing audio, and safely applies Windowed/Borderless resolutions with a ten-second confirmation rollback.

**Architecture:** Put the shared preferences and Settings controller in the existing `FYP.UA.Presentation` assembly so both the Battle audio controller and default `Assembly-CSharp` startup policy can consume one source of truth. Keep persistence as a static `PlayerPrefs` service, and isolate `Screen.SetResolution` behind an injected delegate so tests never change the test machine display. Generate the scene from an Editor builder, then make the shared scene-order contract, Main Menu navigation, global verifier, and English audit include it.

**Tech Stack:** Unity 6000.3.9f1, C#, Unity UI, TextMesh Pro, `PlayerPrefs`, NUnit EditMode/PlayMode tests, existing PowerShell Unity test runners.

## Global Constraints

- Work only on the current `codex/public-network` branch and current worktree.
- Preserve existing unrelated modifications in `Assets/AddressableAssetsData/AddressableAssetSettings.asset`, `ProjectSettings/ProjectSettings.asset`, test-result XML files, and CardArt test artifacts.
- Do not add an AudioMixer, localization framework, package, assembly definition, persistent GameObject, or third-party dependency.
- All player-visible copy is English sentence case and follows the existing dark Bootstrap-style palette.
- Defaults remain BGM `0.25`, SFX `0.80`, Borderless `1920 × 1080`.
- Display choices are exactly Windowed/Borderless and `1280 × 720`, `1600 × 900`, `1920 × 1080`.
- Volume changes apply and save immediately; display changes save only after `Keep changes`.
- Revert, ten-second unscaled timeout, apply failure, component disable, and Scene unload restore the last confirmed display settings.
- Automated tests must not call the real `Screen.SetResolution`.
- Do not claim Windows Player display behavior passed until the manual Player checklist is executed.

## File Map

- Create `Assets/Script/Network/Presentation/UASettings.cs`: validated PlayerPrefs-backed settings, display value type, and volume events.
- Modify `Assets/Script/Network/Presentation/AssemblyInfo.cs`: let the existing Editor test assembly use the settings test-reset seam.
- Create `Assets/Script/Network/Presentation/UASettingsUI.cs`: Settings screen interaction, audio preview, display confirmation, rollback, and test seams.
- Modify `Assets/Script/Network/Presentation/UABattleAudioController.cs`: consume and observe the shared volume settings.
- Modify `Assets/Script/WindowsPlayerResolution.cs`: apply confirmed display settings at Windows Player startup through an injectable seam.
- Create `Assets/Tests/PlayMode/UASettingsTests.cs`: persistence, validation, UI, rollback, preview, and Battle audio coverage.
- Modify `Assets/Tests/PlayMode/UABattleAudioTests.cs`: assert saved and live-updated settings instead of fixed serialized volumes.
- Modify `Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs`: verify defaults and injected startup application without changing the display.
- Create `Assets/Script/Editor/UASettingsSceneBuilder.cs`: authoritative Bootstrap-style scene generation and idempotency validation.
- Create `Assets/Script/Editor/Tests/UASettingsSceneBuilderTests.cs`: scene references, copy, modal structure, audio bindings, and repeat-build coverage.
- Create `Assets/Scenes/UA/UA Settings.unity`: generated Settings scene.
- Modify `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`: add `SettingsScenePath` as build index 2.
- Modify every independent exact-order assertion in `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`, `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`, `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`, `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`, and `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`.
- Modify `Assets/Script/Editor/UANetworkBuildVerifier.cs`: validate the Settings scene as part of the production build gate.
- Modify `Assets/Script/UI/UAMainMenuUI.cs`: navigate Settings to `UA Settings`.
- Modify `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`: retain the Settings button wiring for navigation and write the new build order.
- Modify `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`: require the Settings copy while retaining project-wide English checks.
- Modify generated Unity `.meta` files and `ProjectSettings/EditorBuildSettings.asset` only as produced by Unity import/build commands.

---

### Task 1: Shared Settings Persistence and Windows Startup Policy

**Files:**
- Create: `Assets/Script/Network/Presentation/UASettings.cs`
- Modify: `Assets/Script/Network/Presentation/AssemblyInfo.cs`
- Create: `Assets/Tests/PlayMode/UASettingsTests.cs`
- Modify: `Assets/Script/WindowsPlayerResolution.cs`
- Modify: `Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs`

**Interfaces:**
- Produces: `UADisplayMode`, immutable `UADisplaySettings`, `UASettings.BgmVolume`, `UASettings.SfxVolume`, `UASettings.ConfirmedDisplay`, `UASettings.SaveDisplay(UADisplaySettings)`, `UASettings.ToFullScreenMode(UADisplayMode)`, and `UASettings.ResetForTests()`.
- Produces: `WindowsPlayerResolution.ApplyForTests(Action<int,int,FullScreenMode>)` for display-safe EditMode verification.
- Consumes: Unity `PlayerPrefs`, `Mathf.Clamp01`, and `FullScreenMode` only.

- [ ] **Step 1: Write failing persistence and validation tests**

Create `UASettingsTests.cs` with a fixture that calls `UASettings.ResetForTests()` in both `[SetUp]` and `[TearDown]`. Add these exact assertions:

```csharp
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
```

- [ ] **Step 2: Run the PlayMode assembly and verify the new tests fail**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation/test failure because `UASettings`, `UADisplayMode`, and `UADisplaySettings` do not exist.

- [ ] **Step 3: Implement the minimal validated settings service**

Create `UASettings.cs` in namespace `FYP.UA.Presentation`. Use these exact public shapes and validation rules:

```csharp
using System;
using UnityEngine;

namespace FYP.UA.Presentation
{
    public enum UADisplayMode { Windowed = 0, Borderless = 1 }

    public readonly struct UADisplaySettings : IEquatable<UADisplaySettings>
    {
        public UADisplaySettings(UADisplayMode mode, int width, int height)
        {
            Mode = mode;
            Width = width;
            Height = height;
        }

        public UADisplayMode Mode { get; }
        public int Width { get; }
        public int Height { get; }
        public bool Equals(UADisplaySettings other) =>
            Mode == other.Mode && Width == other.Width && Height == other.Height;
        public override bool Equals(object obj) =>
            obj is UADisplaySettings other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Mode, Width, Height);
        public static bool operator ==(UADisplaySettings left, UADisplaySettings right) => left.Equals(right);
        public static bool operator !=(UADisplaySettings left, UADisplaySettings right) => !left.Equals(right);
    }

    public static class UASettings
    {
        internal const string BgmVolumeKey = "ua.settings.bgmVolume";
        internal const string SfxVolumeKey = "ua.settings.sfxVolume";
        internal const string DisplayModeKey = "ua.settings.displayMode";
        internal const string ResolutionWidthKey = "ua.settings.resolutionWidth";
        internal const string ResolutionHeightKey = "ua.settings.resolutionHeight";
        public const float DefaultBgmVolume = 0.25f;
        public const float DefaultSfxVolume = 0.80f;
        public static readonly UADisplaySettings DefaultDisplay =
            new UADisplaySettings(UADisplayMode.Borderless, 1920, 1080);

        public static event Action<float> BgmVolumeChanged;
        public static event Action<float> SfxVolumeChanged;

        public static float BgmVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, DefaultBgmVolume));
            set => SaveVolume(BgmVolumeKey, value, BgmVolumeChanged);
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume));
            set => SaveVolume(SfxVolumeKey, value, SfxVolumeChanged);
        }

        public static UADisplaySettings ConfirmedDisplay
        {
            get
            {
                var value = new UADisplaySettings(
                    (UADisplayMode)PlayerPrefs.GetInt(DisplayModeKey, (int)DefaultDisplay.Mode),
                    PlayerPrefs.GetInt(ResolutionWidthKey, DefaultDisplay.Width),
                    PlayerPrefs.GetInt(ResolutionHeightKey, DefaultDisplay.Height));
                return IsSupported(value) ? value : DefaultDisplay;
            }
        }

        public static void SaveDisplay(UADisplaySettings value)
        {
            if (!IsSupported(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            PlayerPrefs.SetInt(DisplayModeKey, (int)value.Mode);
            PlayerPrefs.SetInt(ResolutionWidthKey, value.Width);
            PlayerPrefs.SetInt(ResolutionHeightKey, value.Height);
            PlayerPrefs.Save();
        }

        public static FullScreenMode ToFullScreenMode(UADisplayMode mode) =>
            mode == UADisplayMode.Windowed
                ? FullScreenMode.Windowed
                : FullScreenMode.FullScreenWindow;

        public static bool IsSupported(UADisplaySettings value) =>
            (value.Mode == UADisplayMode.Windowed || value.Mode == UADisplayMode.Borderless) &&
            (value.Width == 1280 && value.Height == 720 ||
             value.Width == 1600 && value.Height == 900 ||
             value.Width == 1920 && value.Height == 1080);

        internal static void ResetForTests()
        {
            foreach (string key in new[] { BgmVolumeKey, SfxVolumeKey, DisplayModeKey,
                         ResolutionWidthKey, ResolutionHeightKey })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            BgmVolumeChanged = null;
            SfxVolumeChanged = null;
        }

        private static void SaveVolume(string key, float value, Action<float> changed)
        {
            float clamped = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(key, clamped);
            PlayerPrefs.Save();
            changed?.Invoke(clamped);
        }
    }
}
```

Add the existing predefined Editor test assembly as a friend in `AssemblyInfo.cs` so its startup-policy tests can call `ResetForTests()` without exposing test cleanup in the production API:

```csharp
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
```

- [ ] **Step 4: Replace the fixed startup policy with confirmed settings and a test seam**

In `WindowsPlayerResolution.cs`, preserve the runtime initialization attribute and Windows-only guard, but route through this method:

```csharp
using System;
using FYP.UA.Presentation;
using UnityEngine;

internal static class WindowsPlayerResolution
{
    internal static void ApplyForTests(Action<int, int, FullScreenMode> setter)
    {
        if (setter == null) throw new ArgumentNullException(nameof(setter));
        UADisplaySettings settings = UASettings.ConfirmedDisplay;
        setter(settings.Width, settings.Height,
            UASettings.ToFullScreenMode(settings.Mode));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        ApplyForTests((width, height, mode) =>
            Screen.SetResolution(width, height, mode));
#endif
    }
}
```

Replace the reflection assertions for removed `Width`, `Height`, and `Mode` fields with reflection invocation of `ApplyForTests`. Call `UASettings.ResetForTests()` in `[SetUp]` and `[TearDown]`; assert the default call is `(1920,1080,FullScreenWindow)`, then save Windowed 1600×900 and assert `(1600,900,Windowed)`. Keep `StandalonePlayerSettingsMatchFixedResolutionPolicy` unchanged because it verifies the build-time fallback, not the player preference.

- [ ] **Step 5: Run targeted tests and commit**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: both commands report zero failures; no real resolution change occurs.

Commit only Task 1 files and their Unity-generated `.meta` files:

```powershell
git add -- 'docs/superpowers/plans/2026-10-27-settings-scene.md' 'Assets/Script/Network/Presentation/UASettings.cs' 'Assets/Script/Network/Presentation/UASettings.cs.meta' 'Assets/Script/Network/Presentation/AssemblyInfo.cs' 'Assets/Tests/PlayMode/UASettingsTests.cs' 'Assets/Tests/PlayMode/UASettingsTests.cs.meta' 'Assets/Script/WindowsPlayerResolution.cs' 'Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs'
git commit -m "feat: persist audio and display settings"
```

---

### Task 2: Settings Runtime UI, Preview Audio, and Battle Audio Synchronization

**Files:**
- Create: `Assets/Script/Network/Presentation/UASettingsUI.cs`
- Modify: `Assets/Tests/PlayMode/UASettingsTests.cs`
- Modify: `Assets/Script/Network/Presentation/UABattleAudioController.cs`
- Modify: `Assets/Tests/PlayMode/UABattleAudioTests.cs`

**Interfaces:**
- Consumes: Task 1 `UASettings` and `UADisplaySettings` APIs.
- Produces: `UASettingsUI.MainMenuSceneName`, `ConfigureForTests(Action<int,int,FullScreenMode>, Action<string>)`, `AdvanceCountdownForTests(float)`, `IsAwaitingDisplayConfirmation`, `ConfirmationOverlay`, `ErrorText`, and `TestSfxPlayCount` for deterministic PlayMode tests.
- Produces: live Battle `AudioSource.volume` updates via `UASettings.BgmVolumeChanged` and `UASettings.SfxVolumeChanged`.

- [ ] **Step 1: Add failing PlayMode tests for all runtime flows**

Extend `UASettingsTests.cs` with a fixture helper that creates inactive GameObjects for the controller, two sliders, percentage TMP labels, two TMP dropdowns, Back/Apply/Test/Keep/Revert buttons, an error TMP label, a full-screen overlay, two AudioSources, and two generated AudioClips. Set private serialized fields by reflection before activating the root. Add these tests with direct assertions:

```csharp
[UnityTest] public IEnumerator SlidersInitializePreviewAndPersistImmediately()
[Test] public void DisplaySelectionControlsApplyDirtyState()
[Test] public void ApplyShowsBlockingConfirmationWithoutSaving()
[Test] public void KeepPersistsAppliedDisplay()
[Test] public void RevertRestoresPreviousDisplay()
[Test] public void TenSecondUnscaledCountdownRestoresPreviousDisplay()
[Test] public void ApplyExceptionRestoresAndShowsStableEnglishError()
[Test] public void DisableWhilePendingRestoresPreviousDisplay()
[Test] public void BackDiscardsUnappliedSelectionAndLoadsMainMenu()
```

The helper injects a delegate that appends `(width,height,mode)` tuples to a list. The tests must assert:

```csharp
Assert.That(screenCalls, Is.EqualTo(new[]
{
    (1600, 900, FullScreenMode.Windowed),
    (1920, 1080, FullScreenMode.FullScreenWindow)
}));
Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(UASettings.DefaultDisplay));
Assert.That(view.ConfirmationOverlay.activeSelf, Is.False);
Assert.That(view.ErrorText.text, Is.EqualTo(
    "Unable to apply display settings. Previous settings were restored."));
```

For timeout, call `AdvanceCountdownForTests(9f)`, assert still pending and copy `Reverting in 1 seconds.`, then call `AdvanceCountdownForTests(1f)` and assert rollback. This proves the production `Update()` can use unscaled delta without a ten-second test wait.

- [ ] **Step 2: Run the PlayMode assembly and verify the UI tests fail**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation failure because `UASettingsUI` does not exist.

- [ ] **Step 3: Implement `UASettingsUI` with one pending-display state machine**

Create a sealed `UASettingsUI` MonoBehaviour in namespace `FYP.UA.Presentation` with these serialized fields:

```csharp
public const string MainMenuSceneName = "UA Main Menu";

[SerializeField] private Slider bgmSlider;
[SerializeField] private TMP_Text bgmValueText;
[SerializeField] private Slider sfxSlider;
[SerializeField] private TMP_Text sfxValueText;
[SerializeField] private Button testSfxButton;
[SerializeField] private TMP_Dropdown displayModeDropdown;
[SerializeField] private TMP_Dropdown resolutionDropdown;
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

internal bool IsAwaitingDisplayConfirmation => awaitingConfirmation;
internal GameObject ConfirmationOverlay => confirmationOverlay;
internal TMP_Text ErrorText => errorText;
internal int TestSfxPlayCount { get; private set; }
```

Use one `bool awaitingConfirmation`, one `float remainingSeconds`, one `UADisplaySettings rollbackDisplay`, and one `UADisplaySettings pendingDisplay`. Wire listeners once in `Awake`; initialize sliders/dropdowns, clear the error, configure sources, and start looping BGM in `OnEnable`. `Update()` must call the same internal countdown method as tests with `Time.unscaledDeltaTime`.

Implement selection mapping exactly:

```csharp
private static readonly (int Width, int Height)[] Resolutions =
{
    (1280, 720), (1600, 900), (1920, 1080)
};

private UADisplaySettings SelectedDisplay => new UADisplaySettings(
    displayModeDropdown.value == 0 ? UADisplayMode.Windowed : UADisplayMode.Borderless,
    Resolutions[resolutionDropdown.value].Width,
    Resolutions[resolutionDropdown.value].Height);
```

Implement apply/keep/revert without a second state abstraction:

```csharp
private void ApplyDisplaySelection()
{
    if (awaitingConfirmation || SelectedDisplay == UASettings.ConfirmedDisplay) return;
    rollbackDisplay = UASettings.ConfirmedDisplay;
    pendingDisplay = SelectedDisplay;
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
```

`AdvanceCountdownForTests(float seconds)` subtracts from `remainingSeconds`, uses `Mathf.CeilToInt` clamped from 10 to 1 for `Reverting in {seconds} seconds.`, and calls `RevertDisplayChanges()` at zero. `OnDisable` calls revert before stopping audio. `HandleBack` ignores calls while confirmation is pending; otherwise it loads `MainMenuSceneName`. Keep this local constant because the named `FYP.UA.Presentation` assembly cannot reference the predefined `Assembly-CSharp` assembly that currently contains `UAMainMenuUI`. Slider listeners update `%` labels using `Mathf.RoundToInt(value * 100f)`, write `UASettings`, and update local AudioSources. `Test SFX` increments `TestSfxPlayCount` and calls `sfxSource.PlayOneShot(testSfx)`.

The injected defaults are:

```csharp
private Action<int, int, FullScreenMode> setResolution =
    (width, height, mode) => Screen.SetResolution(width, height, mode);
private Action<string> loadScene = SceneManager.LoadScene;
```

`ConfigureForTests` replaces both delegates and rejects null. `ApplyToScreen` converts the mode only through `UASettings.ToFullScreenMode`.

- [ ] **Step 4: Make Battle audio read and observe the same settings**

In `UABattleAudioController`, retain the existing clips, two AudioSources, and legacy serialized volume fields so existing Scene YAML remains compatible. Change lifecycle logic to subscribe once on enable, unsubscribe on disable, and apply authoritative settings:

```csharp
private void OnEnable()
{
    EnsureSources();
    UASettings.BgmVolumeChanged += SetBgmVolume;
    UASettings.SfxVolumeChanged += SetSfxVolume;
    SetBgmVolume(UASettings.BgmVolume);
    SetSfxVolume(UASettings.SfxVolume);
    StartBattleMusic();
}

private void OnDisable()
{
    UASettings.BgmVolumeChanged -= SetBgmVolume;
    UASettings.SfxVolumeChanged -= SetSfxVolume;
    if (bgmSource != null) bgmSource.Stop();
    if (sfxSource != null) sfxSource.Stop();
}

private void SetBgmVolume(float value) => bgmSource.volume = value;
private void SetSfxVolume(float value) => sfxSource.volume = value;
```

Remove volume assignment from `EnsureSources`; only configure playOnAwake, loop, and spatialBlend there. Update `UABattleAudioTests.ControllerUsesSeparateLoopingBgmAndSfxSources` to set `UASettings.BgmVolume = 0.4f` and `UASettings.SfxVolume = 0.6f` before enabling, then assert those values. Add a live-update test that changes both settings while enabled and asserts both source volumes, disables the controller, changes settings again, and asserts the disabled sources do not receive the change. Reset PlayerPrefs and static events around every audio test.

- [ ] **Step 5: Run PlayMode tests and commit**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failures, including all existing Battle audio tests.

Commit only Task 2 files and generated `.meta`:

```powershell
git add -- 'Assets/Script/Network/Presentation/UASettingsUI.cs' 'Assets/Script/Network/Presentation/UASettingsUI.cs.meta' 'Assets/Tests/PlayMode/UASettingsTests.cs' 'Assets/Script/Network/Presentation/UABattleAudioController.cs' 'Assets/Tests/PlayMode/UABattleAudioTests.cs'
git commit -m "feat: add settings runtime controls"
```

---

### Task 3: Authoritative Settings Scene Builder and Build Contract

**Files:**
- Create: `Assets/Script/Editor/UASettingsSceneBuilder.cs`
- Create: `Assets/Script/Editor/Tests/UASettingsSceneBuilderTests.cs`
- Create: `Assets/Scenes/UA/UA Settings.unity`
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `ProjectSettings/EditorBuildSettings.asset` through the builder only.

**Interfaces:**
- Consumes: all `UASettingsUI` serialized field names from Task 2.
- Produces: `CardContentBuildSceneOrder.SettingsScenePath` and seven-scene exact `Paths` order.
- Produces: `UASettingsSceneBuilder.Build()` and `BuildTwiceAndValidate()`.

- [ ] **Step 1: Write failing Editor tests for the exact scene contract**

Create `UASettingsSceneBuilderTests.cs` with tests that call `BuildTwiceAndValidate()`, open `CardContentBuildSceneOrder.SettingsScenePath`, and assert:

```csharp
Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).ToArray(), Has.Length.EqualTo(1));
Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<EventSystem>(true)).ToArray(), Has.Length.EqualTo(1));
Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<UASettingsUI>(true)).ToArray(), Has.Length.EqualTo(1));
Assert.That(controllerState.FindProperty("confirmationOverlay").objectReferenceValue, Is.Not.Null);
Assert.That(((GameObject)controllerState.FindProperty("confirmationOverlay").objectReferenceValue).activeSelf, Is.False);
Assert.That(((Image)overlay.GetComponent<Image>()).raycastTarget, Is.True);
Assert.That(overlay.transform.GetSiblingIndex(), Is.EqualTo(overlay.transform.parent.childCount - 1));
```

Assert every serialized reference listed in Task 2 is non-null and belongs to the Settings Scene. Assert exactly two Sliders, two TMP_Dropdowns, five Buttons (`Test SFX`, `Back`, `Apply`, `Keep changes`, `Revert`), and two AudioSources. Assert the required copy and options:

```csharp
string[] required =
{
    "Settings", "Audio", "BGM volume", "25%", "SFX volume", "80%",
    "Test SFX", "Display", "Display mode", "Resolution", "Back", "Apply",
    "Keep display changes?", "Reverting in 10 seconds.", "Keep changes", "Revert"
};
CollectionAssert.IsSubsetOf(required, copy);
CollectionAssert.AreEqual(new[] { "Windowed", "Borderless" }, mode.options.Select(x => x.text));
CollectionAssert.AreEqual(new[] { "1280 × 720", "1600 × 900", "1920 × 1080" }, resolution.options.Select(x => x.text));
```

Assert audio references resolve to `Assets/Audio/UA/Battle/Slow Stride Loop.ogg` and `Assets/Audio/UA/SFX/draw.wav`. Assert `CanvasScaler.referenceResolution == new Vector2(1920,1080)` and Apply starts non-interactable.

- [ ] **Step 2: Update independent build-order tests first and confirm red state**

Change every exact expected array to this single seven-item contract, and rename the Card Content test to `CurrentBuildSettingsContainOnlySevenEnabledScenes` with count 7:

```csharp
new[]
{
    "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
    "Assets/Scenes/UA/UA Main Menu.unity",
    "Assets/Scenes/UA/UA Settings.unity",
    "Assets/Scenes/UA/UA Network Bootstrap.unity",
    "Assets/Scenes/UA/UA Online Lobby.unity",
    "Assets/Scenes/UA/UA Battle Zone.unity",
    "Assets/Scenes/UA/UA Deck Builder Scene.unity"
}
```

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: failure because `SettingsScenePath`, the generated scene, and builder do not exist yet.

- [ ] **Step 3: Add Settings to the shared scene order**

In `CardContentBuildSceneOrder.cs`, add:

```csharp
public const string SettingsScenePath =
    "Assets/Scenes/UA/UA Settings.unity";
```

Insert it immediately after `MainMenuScenePath` in `ScenePaths`. Do not reorder any other scene.

- [ ] **Step 4: Implement the deterministic Bootstrap-style builder**

Create `UASettingsSceneBuilder` in `FYP.UA.Editor` with menu item `FYP/UA/Build Settings Scene`. `Build()` must always create a new empty scene, create objects in one stable order, save to `SettingsScenePath`, write all `CardContentBuildSceneOrder.Paths` to enabled `EditorBuildSettingsScene` entries, save/refresh assets, and reopen the Settings scene.

Use the existing palette verbatim:

```csharp
private static readonly Color Background = Hex("#090D16");
private static readonly Color Panel = Hex("#101827");
private static readonly Color Control = Hex("#172033");
private static readonly Color Accent = Hex("#C93636");
private static readonly Color PrimaryText = Hex("#F8FAFC");
private static readonly Color SecondaryText = Hex("#94A3B8");
```

Build this exact hierarchy/layout on a 1920×1080 reference Canvas:

```text
Canvas (UASettingsUI, GraphicRaycaster, CanvasScaler)
└── Background (stretch full screen)
    └── Settings card (1180×860)
        ├── Title: Settings
        ├── Audio title: Audio
        ├── BGM volume label / BGM slider / BGM value
        ├── SFX volume label / SFX slider / SFX value / Test SFX
        ├── Display title: Display
        ├── Display mode label / Display mode dropdown
        ├── Resolution label / Resolution dropdown
        ├── Error (empty)
        ├── Back
        └── Apply (initially non-interactable)
└── Display confirmation overlay (stretch full screen, initially inactive, last sibling)
    └── Modal (680×340)
        ├── Keep display changes?
        ├── Reverting in 10 seconds.
        ├── Keep changes
        └── Revert
EventSystem (StandaloneInputModule)
```

Create sliders with `DefaultControls.CreateSlider`, set min/max to `0/1`, wholeNumbers false, initial values `0.25/0.80`, and recolor Background/Fill/Handle children. Create TMP dropdowns with `TMP_DefaultControls.CreateDropdown`, apply `SimHei SDF.asset` to every child TMP label, clear default options, add the exact options, and select Borderless/1920×1080. Use legacy Text with `SimHei.ttf` for static labels/buttons to match existing builders.

Create two AudioSources on the Canvas, with `playOnAwake=false`, BGM `loop=true`, SFX `loop=false`, `spatialBlend=0`; bind the existing BGM and `draw.wav` clips plus both sources to `UASettingsUI` using `SerializedObject.FindProperty(...).objectReferenceValue`. Throw `InvalidOperationException` if either font or clip is missing.

`BuildTwiceAndValidate()` must call `Build()`, read the scene bytes, call `Build()` again, compare bytes with `SequenceEqual`, verify the seven enabled build paths exactly, and call `UANetworkBuildVerifier.ValidateSettingsRoots(...)`. This method is the CI/editor entry point.

- [ ] **Step 5: Extend the production verifier to cover Settings**

In `ValidateBuildSettingsAndScenes`, change “six required enabled scenes” to “seven required enabled scenes” and call `ValidateSettingsScene()` after `ValidateMainMenuScene()`. Add:

```csharp
private static void ValidateSettingsScene()
{
    Scene scene = OpenScene(CardContentBuildSceneOrder.SettingsScenePath);
    ValidateSettingsRoots(scene.GetRootGameObjects());
}

internal static void ValidateSettingsRoots(GameObject[] roots)
{
    ValidateRequiredComponentCounts(new Dictionary<string, int>
    {
        [nameof(UASettingsUI)] = Count<UASettingsUI>(roots),
        [nameof(Canvas)] = Count<Canvas>(roots),
        [nameof(EventSystem)] = Count<EventSystem>(roots)
    }, "Settings scene");
    if (Count<Slider>(roots) != 2 || Count<TMP_Dropdown>(roots) != 2 ||
        Count<AudioSource>(roots) != 2)
        throw new InvalidOperationException(
            "Settings scene requires exactly two sliders, dropdowns and audio sources.");
    UASettingsUI ui = FindSingle<UASettingsUI>(roots);
    var references = new Dictionary<string, bool>();
    AddSerializedReferences(references, ui,
        "bgmSlider", "bgmValueText", "sfxSlider", "sfxValueText",
        "testSfxButton", "displayModeDropdown", "resolutionDropdown",
        "backButton", "applyButton", "errorText", "confirmationOverlay",
        "countdownText", "keepButton", "revertButton", "battleMusic",
        "testSfx", "bgmSource", "sfxSource");
    ValidateSerializedReferences(references, "Settings scene");
    GameObject overlay = (GameObject)ReadObjectReference(ui, "confirmationOverlay");
    if (overlay.activeSelf || overlay.GetComponent<Image>()?.raycastTarget != true ||
        overlay.transform.GetSiblingIndex() != overlay.transform.parent.childCount - 1)
        throw new InvalidOperationException(
            "Settings confirmation overlay must be inactive, topmost and raycast-blocking.");
}
```

The separate count guard is required because `ValidateRequiredComponentCounts` intentionally enforces exactly one for every dictionary entry.

- [ ] **Step 6: Generate the scene, run Editor tests, and commit**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UASettingsSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: builder reports repeat-build validation passed; EditMode and Networking PlayMode report zero failures. Inspect `git diff -- ProjectSettings/EditorBuildSettings.asset` and confirm it contains exactly the seven scene GUID entries in required order.

Commit only Task 3 sources, tests, generated scene/meta, exact-order updates, verifier updates, and EditorBuildSettings:

```powershell
git add -- 'Assets/Script/Editor/UASettingsSceneBuilder.cs' 'Assets/Script/Editor/UASettingsSceneBuilder.cs.meta' 'Assets/Script/Editor/Tests/UASettingsSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UASettingsSceneBuilderTests.cs.meta' 'Assets/Scenes/UA/UA Settings.unity' 'Assets/Scenes/UA/UA Settings.unity.meta' 'Assets/CardContent/Editor/CardContentBuildSceneOrder.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'ProjectSettings/EditorBuildSettings.asset'
git commit -m "feat: build settings scene"
```

---

### Task 4: Main Menu Navigation and English UI Contract

**Files:**
- Modify: `Assets/Script/UI/UAMainMenuUI.cs`
- Modify: `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- Modify: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Scenes/UA/UA Main Menu.unity` through its builder only.

**Interfaces:**
- Consumes: `UA Settings` scene name and path from Task 3.
- Produces: `UAMainMenuUI.SettingsSceneName = "UA Settings"` and real Settings button navigation.

- [ ] **Step 1: Replace the coming-soon test with a failing navigation test**

Rename `SettingsStaysOnMenuAndShowsComingSoon` to `SettingsLoadsSettingsScene`. Inject a scene loader, click the Settings button, and assert:

```csharp
Assert.That(loaded, Is.EqualTo(UAMainMenuUI.SettingsSceneName));
Assert.That(UAMainMenuUI.SettingsSceneName, Is.EqualTo("UA Settings"));
```

Also update `MainMenuButtonsUseInjectedNavigationAndQuitDelegates` to click Settings and assert the same destination before Exit.

- [ ] **Step 2: Run EditMode tests and verify the old behavior fails**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: Settings navigation assertion fails because the button still calls the coming-soon status method.

- [ ] **Step 3: Wire Main Menu Settings directly to the new Scene**

In `UAMainMenuUI` add:

```csharp
public const string SettingsSceneName = "UA Settings";
```

Replace:

```csharp
settingsButton.onClick.AddListener(ShowSettingsStatus);
```

with:

```csharp
settingsButton.onClick.AddListener(() => loadScene(SettingsSceneName));
```

Delete `ShowSettingsStatus`. Keep `statusText` and its Scene binding because it remains the Main Menu status surface and removing it would create unrelated Scene churn. `UAMainMenuSceneBuilder` needs no new UI element; rebuilding it serializes the existing button with the updated runtime behavior and writes the already-updated shared build order.

- [ ] **Step 4: Add Settings copy to the English audit contract**

Add these `FixedSceneOwnedCopyExistsInSentenceCase` cases:

```csharp
[TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Settings")]
[TestCase(CardContentBuildSceneOrder.SettingsScenePath, "BGM volume")]
[TestCase(CardContentBuildSceneOrder.SettingsScenePath, "SFX volume")]
[TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Display mode")]
[TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Keep display changes?")]
[TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Keep changes")]
```

Do not exempt any Settings path or string from the existing CJK and sentence-case scans.

- [ ] **Step 5: Rebuild Main Menu, run tests, and commit**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UAMainMenuSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failures; generated Main Menu still has exactly the original five buttons, with Settings navigating to `UA Settings`.

Commit only Task 4 files and the builder-generated Main Menu Scene if its YAML changed:

```powershell
git add -- 'Assets/Script/UI/UAMainMenuUI.cs' 'Assets/Script/Editor/UAMainMenuSceneBuilder.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Scenes/UA/UA Main Menu.unity'
git commit -m "feat: open settings from main menu"
```

---

### Task 5: Final Build Verification and Windows Player Acceptance Boundary

**Files:**
- Modify only if a verification defect is found: files owned by Tasks 1–4.
- Record no generated logs or test-result XML files in commits.

**Interfaces:**
- Consumes: complete Settings implementation and the repository’s established validation commands.
- Produces: reproducible automated evidence plus an explicit manual Windows Player checklist.

- [ ] **Step 1: Re-run both authoritative builders**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UASettingsSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UAMainMenuSceneBuilder.BuildTwiceAndValidate'
```

Expected: both exit 0, both repeated-build checks pass, and no unrelated Scene changes appear.

- [ ] **Step 2: Run the complete relevant automated suites**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failures. Compare any Card Content failures only against the documented baseline; do not claim unrelated baseline AssetBundle fixture failures were fixed.

- [ ] **Step 3: Inspect the final diff and generated assets**

Run:

```powershell
git diff --check
git status --short
git diff --stat
git diff -- 'Assets/Scenes/UA/UA Settings.unity' 'ProjectSettings/EditorBuildSettings.asset'
```

Expected: no whitespace errors; no user-owned dirty files are staged; Settings is build index 2; the confirmation overlay is inactive in Scene YAML; audio clips and all serialized references are present.

- [ ] **Step 4: Perform or explicitly defer Windows Player manual acceptance**

Build a Windows Player and verify all of the following before claiming real display switching is fully passed:

1. Main Menu → Settings opens the new Scene.
2. BGM starts automatically; both sliders update audio and integer percentages immediately; `Test SFX` plays `draw.wav` at the selected SFX volume.
3. Windowed works at 1280×720, 1600×900, and 1920×1080.
4. Borderless works at all three render resolutions without clipping controls.
5. Apply blocks all background interaction and Back while the modal is visible.
6. `Keep changes` persists after restart.
7. `Revert`, waiting ten seconds, and leaving the Scene during confirmation each restore the previous confirmed display.
8. Battle BGM/SFX use the saved Settings values.

If this manual run is not performed, report automated results separately and state “Windows Player display switching requires manual acceptance.”

- [ ] **Step 5: Handle verification defects without broad staging**

If verification finds a defect, return to the owning task, add a regression assertion beside that task's existing tests, apply the minimal fix, rerun that task's targeted command and both authoritative suites, then stage only the named source/test files shown by `git status --short`. Do not use `git add -A`, do not stage test-result XML files, and do not create an empty commit when no defect was found.
