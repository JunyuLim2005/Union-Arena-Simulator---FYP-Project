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

