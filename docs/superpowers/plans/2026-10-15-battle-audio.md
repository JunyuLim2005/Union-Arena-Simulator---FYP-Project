# Battle Audio Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a gentle looping battle BGM plus authoritative draw, play, and character-entry sound effects to the UA battle scene.

**Architecture:** A focused `UABattleAudioController` owns one 2D looping BGM source and one 2D SFX source. `UACombatAnimationController` reports the start of each Draw/Entry cue, while `UABattlePresenter` queues Field/Event `CardPlayed` audio until the matching non-recovery snapshot is accepted.

**Tech Stack:** Unity 6000.3.9f1, C#, Unity `AudioSource`/`AudioClip`, NUnit EditMode and PlayMode tests, existing `FYP.UA.Presentation` assembly.

## Global Constraints

- Use `Slow Stride Loop.ogg` for battle BGM, `draw.wav` for Draw, and `playcard.wav` for Play Card.
- All three selected assets are CC0; keep author, source URL, and retrieval date in the repository.
- BGM and SFX default volumes are `0.25` and `0.8` respectively.
- Audio is presentation-only and must not alter domain rules, command results, snapshot order, animation duration, input, or network synchronization.
- First snapshot, mulligan/setup, recovery, reconnect, old revisions, and MatchId changes must not replay historical audio.
- Missing clips must fail silently without blocking gameplay.
- Preserve all unrelated dirty-worktree changes.

---

## File Structure

- Create `Assets/Audio/UA/Battle/Slow Stride Loop.ogg`: imported, stream-loaded looping BGM.
- Create `Assets/Audio/UA/SFX/draw.wav`: imported Draw Card sound.
- Create `Assets/Audio/UA/SFX/playcard.wav`: imported Play Card sound.
- Create `Assets/Audio/UA/THIRD_PARTY_AUDIO.md`: exact CC0 provenance and source URLs.
- Create `Assets/Script/Network/Presentation/UABattleAudioController.cs`: owns and configures the two audio sources and maps presentation cues to clips.
- Modify `Assets/Script/Network/Presentation/UACombatAnimationController.cs`: add a cue-start callback next to the existing cue-completion callback.
- Modify `Assets/Script/Network/Presentation/UABattlePresenter.cs`: route Draw/Entry cue starts and accepted Field/Event events to the audio controller.
- Modify `Assets/Script/Editor/UANetworkSceneBuilder.cs`: idempotently attach and serialize the battle audio component and import settings.
- Modify `Assets/Scenes/UA/UA Battle Zone.unity`: persist the controller and clip references through the scene builder.
- Create `Assets/Tests/PlayMode/UABattleAudioTests.cs`: controller and cue-start behavior.
- Modify `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: authoritative Field/Event and recovery behavior.
- Modify `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`: asset import and idempotent scene wiring.

---

### Task 1: Import and Verify the CC0 Audio Assets

**Files:**
- Create: `Assets/Audio/UA/Battle/Slow Stride Loop.ogg`
- Create: `Assets/Audio/UA/SFX/draw.wav`
- Create: `Assets/Audio/UA/SFX/playcard.wav`
- Create: `Assets/Audio/UA/THIRD_PARTY_AUDIO.md`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

**Interfaces:**
- Consumes: official files at `https://opengameart.org/sites/default/files/Slow%20Stride%20Loop_0.ogg` and `https://opengameart.org/sites/default/files/Cardsounds.zip`.
- Produces: Unity assets at the three exact paths above for the scene-wiring task.

- [ ] **Step 1: Add a failing editor test for exact audio assets and import modes**

Add this test to `UANetworkSceneBuilderTests`:

```csharp
[Test]
public void BattleAudioAssetsUseRuntimeAppropriateImportModes()
{
    const string bgmPath =
        "Assets/Audio/UA/Battle/Slow Stride Loop.ogg";
    const string drawPath = "Assets/Audio/UA/SFX/draw.wav";
    const string playPath = "Assets/Audio/UA/SFX/playcard.wav";

    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath), Is.Not.Null);
    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(drawPath), Is.Not.Null);
    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(playPath), Is.Not.Null);

    var bgmImporter = (AudioImporter)AssetImporter.GetAtPath(bgmPath);
    Assert.That(bgmImporter.defaultSampleSettings.loadType,
        Is.EqualTo(AudioClipLoadType.Streaming));
    foreach (string path in new[] { drawPath, playPath })
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        Assert.That(importer.defaultSampleSettings.loadType,
            Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
    }
}
```

- [ ] **Step 2: Run the EditMode test and verify the red state**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: `BattleAudioAssetsUseRuntimeAppropriateImportModes` fails because the three audio assets are absent.

- [ ] **Step 3: Download and place only the selected files**

Download the OGG from the exact official URL. Download `Cardsounds.zip`, extract only `cockatrice/draw.wav` and `cockatrice/playcard.wav`, and place them at the exact asset paths. Do not import the other eight sounds from the archive.

Create `THIRD_PARTY_AUDIO.md` with this exact content:

```markdown
# Third-party UA audio

Retrieved 2026-10-15.

## Slow Stride Loop

- File: `Battle/Slow Stride Loop.ogg`
- Author: isaiah658
- Source: https://opengameart.org/content/slow-stride
- Direct file: https://opengameart.org/sites/default/files/Slow%20Stride%20Loop_0.ogg
- License: CC0 1.0 — https://creativecommons.org/publicdomain/zero/1.0/

## Card Game sounds

- Files: `SFX/draw.wav`, `SFX/playcard.wav`
- Author: HaelDB
- Source: https://opengameart.org/content/card-game-sounds
- Archive: https://opengameart.org/sites/default/files/Cardsounds.zip
- Original archive paths: `cockatrice/draw.wav`, `cockatrice/playcard.wav`
- License: CC0 1.0 — https://creativecommons.org/publicdomain/zero/1.0/
```

- [ ] **Step 4: Apply deterministic Unity import settings**

In the Unity editor, set `Slow Stride Loop.ogg` to `Load Type = Streaming`. Set both WAV files to `Load Type = Decompress On Load`. Leave compression format and sample rate at Unity defaults; do not normalize, trim, or transcode the source files.

- [ ] **Step 5: Run the editor test and verify green**

Run the same EditMode command. Expected: `BattleAudioAssetsUseRuntimeAppropriateImportModes` passes and no existing editor test regresses.

- [ ] **Step 6: Commit the imported assets and provenance**

```powershell
git add -- 'Assets/Audio/UA' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'
git commit -m "assets: add UA battle audio"
```

---

### Task 2: Add the Focused Audio Controller and Cue-Start Hook

**Files:**
- Create: `Assets/Script/Network/Presentation/UABattleAudioController.cs`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Create: `Assets/Tests/PlayMode/UABattleAudioTests.cs`

**Interfaces:**
- Consumes: `UACombatAnimationCue` and `UACombatAnimationCueType` from `UACombatAnimationController.cs`.
- Produces: `UABattleAudioController.PlayCue(UACombatAnimationCue)`, `PlayCard()`, and `ResetPresentation()`; `UACombatAnimationController.Enqueue(..., Action<UACombatAnimationCue> onCueStarted = null)`.

- [ ] **Step 1: Write failing controller lifecycle and cue mapping tests**

Create `UABattleAudioTests.cs` with tests that create three in-memory clips and configure the controller:

```csharp
using System.Collections;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FYP.UA.Networking.Tests
{
    public sealed class UABattleAudioTests
    {
        [UnityTest]
        public IEnumerator ControllerUsesSeparateLoopingBgmAndSfxSources()
        {
            var root = new GameObject("battle-audio");
            root.SetActive(false);
            var controller = root.AddComponent<UABattleAudioController>();
            AudioClip bgm = AudioClip.Create("bgm", 4410, 1, 44100, false);
            AudioClip draw = AudioClip.Create("draw", 4410, 1, 44100, false);
            AudioClip play = AudioClip.Create("play", 4410, 1, 44100, false);
            controller.ConfigureForTests(bgm, draw, play);
            root.SetActive(true);
            yield return null;

            Assert.That(controller.BgmSource, Is.Not.SameAs(controller.SfxSource));
            Assert.That(controller.BgmSource.clip, Is.SameAs(bgm));
            Assert.That(controller.BgmSource.loop, Is.True);
            Assert.That(controller.BgmSource.spatialBlend, Is.Zero);
            Assert.That(controller.SfxSource.spatialBlend, Is.Zero);
            Assert.That(controller.BgmSource.volume, Is.EqualTo(0.25f));
            Assert.That(controller.SfxSource.volume, Is.EqualTo(0.8f));

            Object.Destroy(root);
            Object.Destroy(bgm);
            Object.Destroy(draw);
            Object.Destroy(play);
        }

        [Test]
        public void DrawAndEntryCuesMapToTheSelectedSounds()
        {
            var root = new GameObject("battle-audio");
            root.SetActive(false);
            var controller = root.AddComponent<UABattleAudioController>();
            AudioClip bgm = AudioClip.Create("bgm", 32, 1, 8000, false);
            AudioClip draw = AudioClip.Create("draw", 32, 1, 8000, false);
            AudioClip play = AudioClip.Create("play", 32, 1, 8000, false);
            controller.ConfigureForTests(bgm, draw, play);

            controller.PlayCue(new UACombatAnimationCue(
                UACombatAnimationCueType.Draw, new PlayerId(0),
                new PlayerId(1), new[] { "back:draw" }));
            controller.PlayCue(new UACombatAnimationCue(
                UACombatAnimationCueType.Entry, new PlayerId(0),
                new PlayerId(1), new[] { "instance:entry" }));
            controller.PlayCue(new UACombatAnimationCue(
                UACombatAnimationCueType.Attack, new PlayerId(0),
                new PlayerId(1), new[] { "instance:attack" }));

            Assert.That(controller.DrawPlayCount, Is.EqualTo(1));
            Assert.That(controller.CardPlayCount, Is.EqualTo(1));
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(bgm);
            Object.DestroyImmediate(draw);
            Object.DestroyImmediate(play);
        }
    }
}
```

- [ ] **Step 2: Add a failing cue-start ordering test**

Add a Unity test using a Draw cue and a missing visual so the fallback still runs. Enqueue it with both callbacks and assert immediately that the first recorded item is `start:Draw`; after the controller finishes, assert the second is `complete:Draw`.

```csharp
var calls = new List<string>();
controller.Enqueue(prepared,
    onCueCompleted: cue => calls.Add("complete:" + cue.Type),
    onCueStarted: cue => calls.Add("start:" + cue.Type));
yield return null;
Assert.That(calls.First(), Is.EqualTo("start:Draw"));
while (controller.IsPlaying)
    yield return null;
Assert.That(calls, Is.EqualTo(new[] { "start:Draw", "complete:Draw" }));
```

- [ ] **Step 3: Run the targeted PlayMode tests and verify red**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation fails because `UABattleAudioController`, `ConfigureForTests`, and `onCueStarted` do not exist.

- [ ] **Step 4: Implement the minimal audio controller**

Create `UABattleAudioController.cs` with this complete implementation:

```csharp
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UABattleAudioController : MonoBehaviour
{
    [SerializeField] private AudioClip battleMusic;
    [SerializeField] private AudioClip drawCardSound;
    [SerializeField] private AudioClip playCardSound;
    [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.25f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
    [SerializeField, HideInInspector] private AudioSource bgmSource;
    [SerializeField, HideInInspector] private AudioSource sfxSource;

internal AudioSource BgmSource => bgmSource;
internal AudioSource SfxSource => sfxSource;
internal int DrawPlayCount { get; private set; }
internal int CardPlayCount { get; private set; }

    private void Awake() => EnsureSources();

    private void OnEnable()
    {
        EnsureSources();
        StartBattleMusic();
    }

    private void OnDisable()
    {
        bgmSource?.Stop();
        sfxSource?.Stop();
    }

internal void ConfigureForTests(AudioClip music, AudioClip draw, AudioClip play)
{
    battleMusic = music;
    drawCardSound = draw;
    playCardSound = play;
    EnsureSources();
}

internal void PlayCue(UACombatAnimationCue cue)
{
    if (cue?.Type == UACombatAnimationCueType.Draw)
        PlayDraw();
    else if (cue?.Type == UACombatAnimationCueType.Entry)
        PlayCard();
}

internal void PlayDraw()
{
    EnsureSources();
    if (drawCardSound == null)
        return;
    DrawPlayCount++;
    sfxSource.PlayOneShot(drawCardSound);
}

internal void PlayCard()
{
    EnsureSources();
    if (playCardSound == null)
        return;
    CardPlayCount++;
    sfxSource.PlayOneShot(playCardSound);
}

internal void ResetPresentation()
{
    DrawPlayCount = 0;
    CardPlayCount = 0;
}

    private void EnsureSources()
    {
        bgmSource ??= gameObject.AddComponent<AudioSource>();
        sfxSource ??= gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgmSource.spatialBlend = 0f;
        bgmSource.volume = bgmVolume;
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = sfxVolume;
    }

    private void StartBattleMusic()
    {
        if (battleMusic == null || bgmSource.isPlaying &&
            bgmSource.clip == battleMusic)
            return;
        bgmSource.clip = battleMusic;
        bgmSource.Play();
    }
}
```

- [ ] **Step 5: Implement cue-start notification without changing old callers**

Add `CueStarted` to `UACombatPreparedSequence`, clear it in both `TakeCompletion()` and `TakeCancellation()`, append the optional parameter to `Enqueue`, assign it, and invoke it immediately before the cue type switch:

```csharp
internal void Enqueue(UACombatPreparedSequence sequence,
    Action onCompleted = null, Action onCancelled = null,
    Action<UACombatAnimationCue> onCueCompleted = null,
    Action<UACombatAnimationCue> onCueStarted = null)
```

```csharp
current.CueStarted?.Invoke(cue.Cue);
```

Do not change the existing switch cases or animation coroutines; the new invocation is the only addition inside the per-cue loop before the switch.

- [ ] **Step 6: Run PlayMode tests and verify green**

Run the command from Step 3. Expected: all `FYP.UA.Networking.Tests` pass, including the new controller and cue-order tests.

- [ ] **Step 7: Commit the controller and cue hook**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattleAudioController.cs' 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UABattleAudioTests.cs'
git commit -m "feat: add UA battle audio controller"
```

---

### Task 3: Route Authoritative Presentation Signals and Wire the Scene

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

**Interfaces:**
- Consumes: `UABattleAudioController.PlayCue`, `PlayCard`, `ResetPresentation`, and the cue-start callback from Task 2.
- Produces: idempotent `UANetworkSceneBuilder.EnsureBattleAudio()` and authoritative audio behavior in `UABattlePresenter`.

- [ ] **Step 1: Write failing Presenter tests for event gating**

Extend the existing Presenter fixture so its root has `UABattleAudioController`, configure it with three in-memory clips, and assign it to the private `battleAudio` field. Add tests with these exact expectations:

```csharp
[UnityTest]
public IEnumerator FieldAndEventPlaySoundAfterMatchingAcceptedSnapshot()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UABattleAudioController audio = ConfigureAudio(
        fixture.Presenter.GetComponent<UABattleAudioController>());
    fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(2, 0, MatchEventType.CardPlayed, "field"),
        new MatchEvent(2, 1, MatchEventType.CardPlayed, "event")
    });
    Assert.That(audio.CardPlayCount, Is.Zero);

    fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
    yield return null;
    Assert.That(audio.CardPlayCount, Is.EqualTo(2));
}
```

Add these two additional tests using the same fixture and in-memory clips:

```csharp
[Test]
public void CharacterEventDoesNotBypassEntryCueOrDoublePlay()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UABattleAudioController audio = fixture.Presenter.GetComponent<
        UABattleAudioController>();
    ConfigureAudio(audio);
    fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(2, 0, MatchEventType.CardPlayed, "character")
    });

    Assert.That(audio.CardPlayCount, Is.Zero);
}

[Test]
public void RecoveryAndDuplicateFieldEventsStaySilentOrPlayOnce()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UABattleAudioController audio = fixture.Presenter.GetComponent<
        UABattleAudioController>();
    ConfigureAudio(audio);
    fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
    var events = new[]
    {
        new MatchEvent(2, 0, MatchEventType.CardPlayed, "field")
    };
    fixture.Presenter.ApplyEvents(events);
    fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2, Player(0), Player(1)));
    Assert.That(audio.CardPlayCount, Is.Zero);

    fixture.Presenter.ApplyEvents(events);
    fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1)));
    Assert.That(audio.CardPlayCount, Is.Zero,
        "The already accepted revision must not be replayed at revision 3.");
}
```

Add this helper to the test class and register every clip with the existing `Track` cleanup helper:

```csharp
private UABattleAudioController ConfigureAudio(
    UABattleAudioController audio)
{
    AudioClip bgm = Track(AudioClip.Create("bgm", 32, 1, 8000, false));
    AudioClip draw = Track(AudioClip.Create("draw", 32, 1, 8000, false));
    AudioClip play = Track(AudioClip.Create("play", 32, 1, 8000, false));
    audio.ConfigureForTests(bgm, draw, play);
    audio.ResetPresentation();
    return audio;
}
```

- [ ] **Step 2: Run the targeted PlayMode suite and verify red**

Run the Task 2 PlayMode command. Expected: new Presenter audio assertions fail because events and cue starts are not routed.

- [ ] **Step 3: Add pending Field/Event audio state to Presenter**

Add:

```csharp
private readonly Dictionary<long, int> pendingPlayCardSounds = new();
private UABattleAudioController battleAudio;
```

In `Awake`, reuse or add the controller:

```csharp
battleAudio = GetComponent<UABattleAudioController>() ??
    gameObject.AddComponent<UABattleAudioController>();
```

In `ApplyEvents`, after accepting a new event, count only `CardPlayed` payloads `field` and `event` by revision. Do not count `character` or `RaidPerformed` because Entry cues cover them.

```csharp
if (item.EventType == MatchEventType.CardPlayed &&
    (string.Equals(item.Payload, "field", StringComparison.Ordinal) ||
     string.Equals(item.Payload, "event", StringComparison.Ordinal)))
{
    pendingPlayCardSounds.TryGetValue(item.Revision, out int count);
    pendingPlayCardSounds[item.Revision] = count + 1;
}
```

Add one helper:

```csharp
private void PlayPendingCardSounds(long revision, bool recovery)
{
    pendingPlayCardSounds.TryGetValue(revision, out int count);
    foreach (long old in pendingPlayCardSounds.Keys
                 .Where(value => value <= revision).ToArray())
        pendingPlayCardSounds.Remove(old);
    if (recovery)
        return;
    for (int index = 0; index < count; index++)
        battleAudio?.PlayCard();
}
```

Call it only after the snapshot passes revision checks and is accepted. Clear pending counts and call `battleAudio?.ResetPresentation()` in recovery and new-Match reset paths.

In the recovery block at the start of `ApplySnapshot`, add:

```csharp
pendingPlayCardSounds.Clear();
battleAudio?.ResetPresentation();
```

After `latestAcceptedSnapshot = snapshot;`, add:

```csharp
PlayPendingCardSounds(snapshot.Revision, recovery);
```

Add the same clear/reset pair to `ResetForNewMatch()` beside the existing deferred-animation resets.

- [ ] **Step 4: Route Draw/Entry sound at actual cue start**

In the existing `preparedPresentation` enqueue call, preserve completion, cancellation, and cue-completion callbacks and add:

```csharp
onCueStarted: cue => battleAudio?.PlayCue(cue)
```

Do not play audio while cues are merely planned or prepared; cancelled queued cues must remain silent.

- [ ] **Step 5: Add a failing idempotent scene-wiring test**

Add this editor test:

```csharp
[Test]
public void BattleAudioBuilderRunsTwiceWithoutDuplicates()
{
    FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattleAudio();
    FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattleAudio();
    Scene scene = EditorSceneManager.OpenScene(
        CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
    UABattlePresenter presenter = scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<
            UABattlePresenter>(true)).Single();
    UABattleAudioController[] controllers = presenter.GetComponents<
        UABattleAudioController>();
    Assert.That(controllers, Has.Length.EqualTo(1));

    var state = new SerializedObject(controllers[0]);
    Assert.That(AssetDatabase.GetAssetPath(state.FindProperty(
        "battleMusic").objectReferenceValue),
        Is.EqualTo("Assets/Audio/UA/Battle/Slow Stride Loop.ogg"));
    Assert.That(AssetDatabase.GetAssetPath(state.FindProperty(
        "drawCardSound").objectReferenceValue),
        Is.EqualTo("Assets/Audio/UA/SFX/draw.wav"));
    Assert.That(AssetDatabase.GetAssetPath(state.FindProperty(
        "playCardSound").objectReferenceValue),
        Is.EqualTo("Assets/Audio/UA/SFX/playcard.wav"));
    Assert.That(state.FindProperty("bgmVolume").floatValue,
        Is.EqualTo(0.25f));
    Assert.That(state.FindProperty("sfxVolume").floatValue,
        Is.EqualTo(0.8f));
}
```

- [ ] **Step 6: Implement `EnsureBattleAudio()`**

Add this method to `UANetworkSceneBuilder`:

```csharp
[MenuItem("FYP/UA/Ensure Battle Audio")]
public static void EnsureBattleAudio()
{
    const string bgmPath =
        "Assets/Audio/UA/Battle/Slow Stride Loop.ogg";
    const string drawPath = "Assets/Audio/UA/SFX/draw.wav";
    const string playPath = "Assets/Audio/UA/SFX/playcard.wav";
    Scene scene = EditorSceneManager.OpenScene(
        CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
    UABattlePresenter presenter = scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<
            UABattlePresenter>(true)).Single();
    UABattleAudioController audio = presenter.GetComponent<
        UABattleAudioController>() ??
        presenter.gameObject.AddComponent<UABattleAudioController>();
    AudioClip music = AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath);
    AudioClip draw = AssetDatabase.LoadAssetAtPath<AudioClip>(drawPath);
    AudioClip play = AssetDatabase.LoadAssetAtPath<AudioClip>(playPath);
    if (music == null || draw == null || play == null)
        throw new InvalidOperationException(
            "UA battle audio assets are missing from Assets/Audio/UA.");

    var state = new SerializedObject(audio);
    state.FindProperty("battleMusic").objectReferenceValue = music;
    state.FindProperty("drawCardSound").objectReferenceValue = draw;
    state.FindProperty("playCardSound").objectReferenceValue = play;
    state.FindProperty("bgmVolume").floatValue = 0.25f;
    state.FindProperty("sfxVolume").floatValue = 0.8f;
    state.ApplyModifiedPropertiesWithoutUndo();
    if (!EditorSceneManager.SaveScene(scene,
            CardContentBuildSceneOrder.BattleScenePath))
        throw new InvalidOperationException(
            "Failed to save UA battle audio wiring.");
    AssetDatabase.SaveAssets();
}
```

- [ ] **Step 7: Run the builder twice and verify the scene**

Run Unity with execute method `FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattleAudio` twice using the existing `Tools/RunUnityEditor.ps1`, then run all EditMode tests. Expected: both builder runs succeed, the scene diff contains one controller with three clip references, and all editor tests pass.

- [ ] **Step 8: Run all PlayMode networking tests**

Run the Task 2 PlayMode command. Expected: all tests pass; recovery and duplicate-event tests remain silent.

- [ ] **Step 9: Commit authoritative routing and scene wiring**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'
git commit -m "feat: play authoritative UA battle audio"
```

---

### Task 4: Final Verification and Asset Audit

**Files:**
- Verify only; modify implementation/test files only when a failing check identifies a concrete defect.

**Interfaces:**
- Consumes: all deliverables from Tasks 1–3.
- Produces: evidence that audio assets, scene wiring, presentation behavior, and existing match behavior pass together.

- [ ] **Step 1: Run whitespace and repository-scope checks**

```powershell
git diff --check
git status --short
```

Expected: no whitespace errors; only battle-audio work plus the user's pre-existing unrelated changes appear.

- [ ] **Step 2: Run the full relevant automated suites**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: both commands report zero failed tests.

- [ ] **Step 3: Run the build verifier**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkBuildVerifier.Verify'
```

Expected: the verifier exits successfully and reports no missing scene or runtime references.

- [ ] **Step 4: Perform a short in-editor smoke check**

Open `Assets/Scenes/UA/UA Battle Zone.unity`, enter Play Mode, and confirm: one quiet looping BGM is audible; a normal draw makes one Draw sound; Character entry and Field/Event play each make one Play Card sound; changing or recovering a snapshot does not emit a burst of historical sounds; leaving Play Mode stops all audio.

- [ ] **Step 5: Commit only concrete verification fixes, if any**

If verification required a fix, stage only the affected battle-audio files and commit with a message naming that fix. If every check passed without changes, do not create an empty commit.

