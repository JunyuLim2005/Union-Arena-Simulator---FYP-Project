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

