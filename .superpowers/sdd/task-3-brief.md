### Task 3: Fixed Opponent and Complete MatchCore Tutorial Script

**Files:**
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs`
- Create: `Assets/Tests/EditMode/UATutorialScenarioTests.cs`

**Interfaces:**
- Consumes: authoritative `MatchState` and `UATutorialStep`.
- Produces: `MatchCommand NextCommand(MatchState state, UATutorialStep step)`; returns `null` only when waiting for the player or when complete.

- [ ] **Step 1: Write one end-to-end core acceptance test**

The test must use `MatchCommandProcessor`, never call engine helpers after setup, and submit unique action ids with the current revision. It must run this exact sequence:

```csharp
Submit(0, new DecideMulliganCommand(false));
Submit(1, new DecideMulliganCommand(false));
Submit(0, new DecideExtraDrawCommand(false));
Submit(0, new AdvancePhaseCommand());
Submit(0, new PlayCharacterCommand(PlayerHand(
    UATutorialDeckOrder.Eva069),
    CardZone.EnergyLine));
Submit(0, new SelectPhaseCommand(UAPhase.End));

RunOpponentUntilPlayerInput();

Submit(0, new DecideExtraDrawCommand(false));
Submit(0, new MoveCardsCommand(new[]
{
    new MoveSelection(PlayerEnergy(UATutorialDeckOrder.Eva069),
        CardZone.FrontLine)
}));
Submit(0, new AdvancePhaseCommand());
Submit(0, new PlayCharacterCommand(PlayerHand(
    UATutorialDeckOrder.Eva069),
    CardZone.EnergyLine));
Submit(0, new AdvancePhaseCommand());
Submit(0, new DeclareAttackCommand(PlayerFront(
    UATutorialDeckOrder.Eva069)));
Submit(1, new PassBlockCommand());
Submit(0, SelectOpponentLife(UATutorialDeckOrder.Eva069));
Submit(0, new SelectPhaseCommand(UAPhase.End));

RunOpponentUntilPlayerInput();
Submit(0, new PassBlockCommand());
RunOpponentUntilPlayerInput();
Submit(0, new BeginBlockSelectionCommand());
Submit(0, new DeclareBlockCommand(PlayerFront(
    UATutorialDeckOrder.Eva069)));
```

Final assertions:

```csharp
Assert.That(state.Player(0).Outside.Any(card =>
    card.Definition.CardId == UATutorialDeckOrder.Eva069), Is.True);
Assert.That(state.Player(0).Hand.Any(card =>
    card.Definition.CardId == UATutorialDeckOrder.Eva074), Is.True,
    "The fixed Draw Trigger draw must enter the player's hand.");
Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
Assert.That(allResults.All(result => result.Accepted), Is.True);
```

Define the test helpers in `UATutorialScenarioTests.cs`; each helper reads the current authoritative state so it cannot accidentally reuse a stale instance id:

```csharp
private readonly MatchCommandProcessor processor = new();
private readonly List<CommandResult> allResults = new();
private MatchState state;
private UATutorialDirector director;
private UATutorialOpponent opponent;
private int action;

private void Submit(int seat, MatchCommand command)
{
    CommandResult result = processor.Process(state, new PlayerId(seat),
        new MatchCommandEnvelope(state.MatchId, $"tutorial-{++action}",
            state.Revision, command));
    allResults.Add(result);
    Assert.That(result.Accepted, Is.True, result.Reason.ToString());
    director.ObserveAcceptedSnapshot(PlayerSnapshotBuilder.Build(
        state, new PlayerId(0)));
}

private string PlayerHand(string cardId) => state.Player(0).Hand
    .First(card => card.Definition.CardId == cardId).TopInstanceId;

private string PlayerEnergy(string cardId) => state.Player(0).EnergyLine
    .First(card => card.Definition.CardId == cardId).TopInstanceId;

private string PlayerFront(string cardId) => state.Player(0).FrontLine
    .First(card => card.Definition.CardId == cardId).TopInstanceId;

private MatchCommand SelectOpponentLife(string cardId)
{
    EffectSessionState session = state.PendingEffectSession;
    string instanceId = state.Player(1).Life.First(card =>
        card.Definition.CardId == cardId).TopInstanceId;
    int index = session.CandidateInstanceIds.ToList().IndexOf(instanceId);
    Assert.That(index, Is.GreaterThanOrEqualTo(0));
    return new SelectLifeCardsCommand(session.Id,
        new[] { session.CandidateTokens[index] });
}

private void RunOpponentUntilPlayerInput()
{
    MatchCommand command;
    while ((command = opponent.NextCommand(state,
               director.CurrentStep)) != null)
        Submit(1, command);
}
```

- [ ] **Step 2: Run MatchCore tests and verify RED**

Use the Task 1 EditMode command.

Expected: compiler failure for missing `UATutorialOpponent`.

- [ ] **Step 3: Implement the deterministic opponent command table**

Use current turn, phase, pending decision, pending attack and board zones to return one command at a time. Required commands are:

```csharp
private static MatchCommand FirstTurn(MatchState state)
{
    PlayerMatchState opponent = state.Player(1);
    if (state.PendingDecision?.Kind == DecisionKind.ExtraDraw)
        return new DecideExtraDrawCommand(false);
    if (state.Phase == UAPhase.Move)
        return new AdvancePhaseCommand();
    if (state.Phase == UAPhase.Main &&
        !Has(opponent.FrontLine, UATutorialDeckOrder.Eva074))
        return new PlayCharacterCommand(
            Hand(opponent, UATutorialDeckOrder.Eva074),
            CardZone.FrontLine);
    if (state.Phase == UAPhase.Main &&
        !Has(opponent.EnergyLine, UATutorialDeckOrder.Eva069))
        return new PlayCharacterCommand(
            Hand(opponent, UATutorialDeckOrder.Eva069),
            CardZone.EnergyLine);
    return new AdvancePhaseCommand();
}
```

The second-turn table must: decline Extra Draw, move 069 to Front, advance to Attack, attack first with 069, select the player's `EVA-1-084C` Life using the host-only `CandidateInstanceIds`／`CandidateTokens` mapping, then attack with 074. It returns `null` while awaiting the player's Pass Block or Declare Block.

- [ ] **Step 4: Run the full MatchCore suite and verify GREEN**

Use the Task 1 command.

Expected: the full scripted test finishes at `Complete`; all submitted commands are accepted.

- [ ] **Step 5: Commit Task 3**

```powershell
git add -- 'Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs' 'Assets/Tests/EditMode/UATutorialScenarioTests.cs'
git commit -m "feat: add fixed tutorial opponent script"
```

---

