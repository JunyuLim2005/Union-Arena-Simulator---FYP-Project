### Task 4: Tutorial Match Host and Authoritative Unity Binding

**Files:**
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs`
- Create: `Assets/Tests/PlayMode/UATutorialMatchHostTests.cs`

**Interfaces:**
- Consumes: ordered `MatchState`, `UATutorialDirector`, `UATutorialOpponent`, `UABattlePresenter`, `UAInputCommandAdapter`, `UAEffectSessionPresenter`.
- Produces: `SubmitPlayer(MatchCommand)`, `ContinueLesson()`, `RetryCurrentStep()`, `SetPaused(bool)`, `Tick(bool presentationReady)`, `ViewChanged`, `FeedbackRequested`, `LastSnapshot`.

Use these constructors so the production owner and test fake share the same host logic:

```csharp
public UATutorialMatchHost(
    MatchState state,
    UABattlePresenter presenter,
    UAInputCommandAdapter inputAdapter,
    UAEffectSessionPresenter effectPresenter,
    UAInMemoryMatchHost inMemoryHost)

internal UATutorialMatchHost(
    MatchState state,
    UATutorialDirector director,
    UATutorialOpponent opponent,
    IUATutorialBattleView view,
    Action<Action<MatchCommand>> configureCommandSink)
```

Events are `Action<UATutorialViewState> ViewChanged`, `Action<string> FeedbackRequested`, and `Action<RejectReason> CommandRejected`.

- [ ] **Step 1: Write failing host tests**

Tests must prove:

1. construction disables the scene `UAInMemoryMatchHost` and configures local seat 0;
2. denied player command does not increment revision and raises feedback;
3. accepted command publishes events then the new Snapshot;
4. opponent submits at most one command per `Tick`;
5. `presentationReady == false` prevents opponent commands;
6. third rejection requests recovery UI;
7. system rejection sets `Failed` and stops further commands.
8. `SetPaused(true)` disables both player and opponent actions until resumed.

Use a small `IUATutorialBattleView` fake instead of instantiating the entire Battle scene. Define the interface in the host file:

```csharp
public interface IUATutorialBattleView
{
    bool AllowsInteraction { get; }
    void ConfigureLocalPlayer(PlayerId player);
    void ApplyEvents(IReadOnlyList<MatchEvent> events);
    void ApplySnapshot(PlayerSnapshot snapshot, bool recovery);
    void SetInteractionEnabled(bool enabled);
}
```

- [ ] **Step 2: Run Networking PlayMode tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: compiler failure for missing Tutorial Host and view interface.

- [ ] **Step 3: Implement atomic player submission**

The host must gate before constructing the envelope and process only once:

```csharp
public void SubmitPlayer(MatchCommand command)
{
    UATutorialCommandDecision gate = director.EvaluatePlayerCommand(
        command, LastSnapshot);
    if (!gate.Allowed)
    {
        FeedbackRequested?.Invoke(gate.Feedback);
        return;
    }

    CommandResult result = Submit(new PlayerId(0), command, "player");
    if (!result.Accepted)
    {
        director.NotifyRejected();
        CommandRejected?.Invoke(result.Reason);
        Publish(Array.Empty<MatchEvent>(), recovery: true);
        return;
    }
    director.ObserveAcceptedSnapshot(LastSnapshot);
}
```

`Submit` must use `state.Revision` immediately before processing, unique monotonic action ids, publish events before Snapshot, and never retry an accepted command.

- [ ] **Step 4: Implement one-command opponent ticking and adapters**

`Tick` exits when disposed, Tutorial complete/failed, presentation is not ready, or the Director is waiting for player input. Otherwise obtain exactly one opponent command and submit it. Add private adapters for real `UABattlePresenter`／`UAEffectSessionPresenter`／`UAInputCommandAdapter` without changing their normal network binding.

`ContinueLesson` calls `director.TryContinue(LastSnapshot)` and republishes `ViewChanged`. `RetryCurrentStep` calls `director.RetryStep()`, republishes a recovery Snapshot and view, but never rewinds MatchState. `SetPaused` updates both adapter and effect-presenter interaction availability and prevents `Tick` from submitting system commands.

- [ ] **Step 5: Run Networking PlayMode tests and verify GREEN**

Use the Task 4 command.

Expected: Host tests pass and existing Networking PlayMode tests remain green.

- [ ] **Step 6: Commit Task 4**

```powershell
git add -- 'Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs' 'Assets/Tests/PlayMode/UATutorialMatchHostTests.cs'
git commit -m "feat: bind tutorial to authoritative battle flow"
```

---

