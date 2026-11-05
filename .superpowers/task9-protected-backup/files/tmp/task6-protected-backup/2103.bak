### Task 2: Tutorial Step Model and Player Command Gate

**Files:**
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs`
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs`
- Create: `Assets/Tests/EditMode/UATutorialDirectorTests.cs`

**Interfaces:**
- Consumes: `PlayerSnapshot`, `MatchCommand`, fixed definition ids from `UATutorialDeckOrder`.
- Produces: `UATutorialDirector.View`, `TryContinue`, `EvaluatePlayerCommand`, `ObserveAcceptedSnapshot`, `NotifyRejected`, `RetryStep`.
- Produces: immutable `UATutorialViewState` used by Host and Overlay.

- [ ] **Step 1: Write failing gate and progression tests**

Cover these exact behaviors:

```csharp
[Test]
public void FirstEnergyAllowsOnlyFirst069IntoEnergyLine()
{
    TutorialFixture fixture = TutorialFixture.AtFirstMain();
    UATutorialDirector director = fixture.DirectorAt(
        UATutorialStep.PlayFirstEnergy);
    string target = fixture.Local.Hand.Cards.First(card =>
        card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;

    Assert.That(director.EvaluatePlayerCommand(
        new PlayCharacterCommand(target, CardZone.EnergyLine),
        fixture.Snapshot).Allowed, Is.True);
    Assert.That(director.EvaluatePlayerCommand(
        new PlayCharacterCommand(target, CardZone.FrontLine),
        fixture.Snapshot).Allowed, Is.False);
    Assert.That(director.EvaluatePlayerCommand(
        new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
}

[Test]
public void RejectedCommandNeverAdvancesAndThirdRejectShowsRecovery()
{
    TutorialFixture fixture = TutorialFixture.AtFirstMain();
    UATutorialDirector director = fixture.DirectorAt(
        UATutorialStep.PlayFirstEnergy);

    director.NotifyRejected();
    director.NotifyRejected();
    director.NotifyRejected();

    Assert.That(director.CurrentStep,
        Is.EqualTo(UATutorialStep.PlayFirstEnergy));
    Assert.That(director.View.ShowRecovery, Is.True);
    Assert.That(director.View.Feedback,
        Is.EqualTo("Follow the highlighted step."));
}
```

Also test all player-controlled transitions: two Continue steps, first energy, end first turn, second-turn move, second energy, attack, opponent first Pass Block, opponent Life selection, `No Block`, second `BeginBlockSelection`, and final `DeclareBlock`.

- [ ] **Step 2: Run MatchCore tests and verify RED**

Use the Task 1 EditMode command.

Expected: compilation fails because tutorial step and director types are absent.

- [ ] **Step 3: Add the immutable tutorial view contract**

Define these exact enums and properties:

```csharp
public enum UATutorialStep
{
    BoardOverview,
    PhaseOrder,
    PlayFirstEnergy,
    EndFirstTurn,
    OpponentFirstTurn,
    MoveToFront,
    PlaySecondEnergy,
    PlayerAttack,
    OpponentDirectAttack,
    ObserveDrawTrigger,
    OpponentBlockAttack,
    Complete,
    Failed
}

public enum UATutorialTargetKind
{
    None,
    ContinueButton,
    PhaseBar,
    HandCard,
    EnergyLine,
    FrontLine,
    NextPhaseButton,
    OpponentLife,
    PassBlockButton,
    LocalFrontCard
}
```

`UATutorialViewState` must expose `LessonNumber`, `LessonCount` (always 8), `Title`, `Body`, `Hint`, `TargetKind`, `TargetInstanceId`, `InputBlocked`, `ShowContinue`, `ShowRecovery`, `ShowPause`, and `ShowSummary` through constructor-only properties.

Use this constructor signature so Tasks 4 and 6 consume one stable contract:

```csharp
public UATutorialViewState(
    int lessonNumber,
    int lessonCount,
    string title,
    string body,
    string hint,
    UATutorialTargetKind targetKind,
    string targetInstanceId,
    bool inputBlocked,
    bool showContinue,
    bool showRecovery,
    bool showPause,
    bool showSummary)
```

Map internal steps to the eight displayed lessons exactly:

| Internal step | Display lesson |
|---|---:|
| `BoardOverview` | 1 |
| `PhaseOrder` | 2 |
| `PlayFirstEnergy`, `EndFirstTurn` | 3 |
| `OpponentFirstTurn` | 4 |
| `MoveToFront` | 5 |
| `PlaySecondEnergy`, `PlayerAttack` | 6 |
| `OpponentDirectAttack`, `ObserveDrawTrigger` | 7 |
| `OpponentBlockAttack`, `Complete` | 8 |

Use these English view strings as the Director's source of truth:

| Lesson | Title | Primary body |
|---:|---|---|
| 1 | `Win the Battle` | `Reduce your opponent's Life to zero. Your Front Line attacks and blocks; your Energy Line provides energy.` |
| 2 | `Turn Phases` | `A turn follows Start, Movement, Main, Attack, then End. This game displays the automatic Start processing as Draw.` |
| 3 | `AP and Energy` | `Play the highlighted character to your Energy Line. AP is spent; energy remains as a requirement.` |
| 4 | `Opponent Turn` | `Opponent is taking a turn…` |
| 5 | `Movement` | `Move the highlighted character to your Front Line. It will stop providing Energy Line energy.` |
| 6 | `Main and Attack` | `Play one Energy Line character, then attack with the highlighted Active Front Line character.` |
| 7 | `Trigger` | `Choose No Block to see a Trigger. This tutorial will activate the Draw Trigger for you.` |
| 8 | `Block and BP` | `Block with the highlighted character. An attacker wins when its BP is greater than or equal to the blocker's BP.` |

The default wrong-action feedback is `Follow the highlighted step.` and the inactivity hint is `Need a hint? Look for the highlighted card.`. `Complete` uses title `Tutorial Complete`.

Define the decision result used by Host:

```csharp
public sealed class UATutorialCommandDecision
{
    private UATutorialCommandDecision(bool allowed, string feedback)
    {
        Allowed = allowed;
        Feedback = feedback ?? string.Empty;
    }

    public bool Allowed { get; }
    public string Feedback { get; }

    public static UATutorialCommandDecision Allow() =>
        new UATutorialCommandDecision(true, string.Empty);

    public static UATutorialCommandDecision Deny(string feedback) =>
        new UATutorialCommandDecision(false, feedback);
}
```

`UATutorialDirector()` starts at `BoardOverview`. Add an internal test constructor `UATutorialDirector(UATutorialStep initialStep)` and expose `CurrentStep`, `View`, `TryContinue(PlayerSnapshot)`, `EvaluatePlayerCommand(MatchCommand, PlayerSnapshot)`, `ObserveAcceptedSnapshot(PlayerSnapshot)`, `NotifyRejected()` and `RetryStep()`.

In `UATutorialDirectorTests.cs`, define the fixture used above in the same file:

```csharp
private sealed class TutorialFixture
{
    private readonly MatchCommandProcessor processor = new();
    private int action;

    private TutorialFixture(MatchState state)
    {
        State = state;
    }

    public MatchState State { get; }
    public PlayerSnapshot Snapshot => PlayerSnapshotBuilder.Build(
        State, new PlayerId(0));
    public PlayerStateSnapshot Local => Snapshot.Players.Single(player =>
        player.Id == new PlayerId(0));

    public static TutorialFixture AtFirstMain()
    {
        EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
        var fixture = new TutorialFixture(MatchSetupEngine.CreateOrdered(
            "tutorial-director",
            UATutorialDeckOrder.CreatePlayerZero(source),
            UATutorialDeckOrder.CreatePlayerOne(source), 12012));
        fixture.Submit(0, new DecideMulliganCommand(false));
        fixture.Submit(1, new DecideMulliganCommand(false));
        fixture.Submit(0, new DecideExtraDrawCommand(false));
        fixture.Submit(0, new AdvancePhaseCommand());
        return fixture;
    }

    public UATutorialDirector DirectorAt(UATutorialStep step) =>
        new UATutorialDirector(step);

    private void Submit(int seat, MatchCommand command)
    {
        CommandResult result = processor.Process(State, new PlayerId(seat),
            new MatchCommandEnvelope(State.MatchId,
                $"fixture-{++action}", State.Revision, command));
        Assert.That(result.Accepted, Is.True, result.Reason.ToString());
    }
}
```

- [ ] **Step 4: Implement state-specific command matching**

`EvaluatePlayerCommand` returns `UATutorialCommandDecision.Allow()` only for the exact command shape required by the current step. Use type checks plus instance id, target zone and target phase checks; do not reimplement costs.

For example:

```csharp
private UATutorialCommandDecision EvaluatePlayFirstEnergy(
    MatchCommand command, PlayerSnapshot snapshot)
{
    string target = FirstLocalCard(snapshot, CardZone.Hand,
        UATutorialDeckOrder.Eva069);
    return command is PlayCharacterCommand play &&
           play.HandInstanceId == target &&
           play.TargetZone == CardZone.EnergyLine
        ? UATutorialCommandDecision.Allow()
        : UATutorialCommandDecision.Deny(
            "Follow the highlighted step.");
}
```

`ObserveAcceptedSnapshot` advances only when its authoritative predicate is true. For example, `PlayFirstEnergy` requires local Energy Line to contain `EVA-1-069C`, AP to be 0, and phase to remain Main. Never advance based on an attempted command alone.

- [ ] **Step 5: Run tests and verify GREEN**

Run the Task 1 EditMode command.

Expected: director tests pass; the full MatchCore assembly remains green.

- [ ] **Step 6: Commit Task 2**

```powershell
git add -- 'Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs' 'Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs' 'Assets/Tests/EditMode/UATutorialDirectorTests.cs'
git commit -m "feat: add tutorial lesson director"
```

---

