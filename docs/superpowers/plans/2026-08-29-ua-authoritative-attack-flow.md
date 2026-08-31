# Authoritative Attack Flow Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the current block-first Battle Phase path with a resumable Host-authoritative workflow that resolves `[When Attacking]`, reserves hidden Life, asks the defender whether to block, reconciles Impact after battle, and reveals the final Life set simultaneously.

**Architecture:** `PendingAttackState` is the sole authoritative aggregate and `UAAttackEngine.AdvancePendingAttack(MatchState)` is the only owner of automatic attack transitions. Clients submit append-only commands and reconstruct every prompt, selection mode, and reservation marker from player snapshots; physical Life IDs remain Host-only while snapshots carry opaque card-back tokens.

**Tech Stack:** Unity 6000.3.9f1, C#/.NET, NUnit EditMode and PlayMode tests, deterministic Host-authoritative snapshots and JSON DTOs.

## Global Constraints

- Work only on branch `codex/remote-card-art` in `C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`.
- Preserve all unrelated gameplay, UI components, scenes, prefabs, card data, and remote-card-art behavior.
- Keep the numeric values of every existing `AttackStep`, `MatchCommandType`, and `MatchCommandWireType` member stable; append new values only.
- All new dialog titles, prompts, instructions, and actions must be English.
- Do not implement the printed `[When Attacking]` effects of `EVA-1-018SR`, `EVA-1-026U`, `EVA-1-057R`, or `EVA-1-104SR`; add only the generic continuation hook.
- Do not expose reserved Life definition IDs, physical instance IDs, or Effect Session token-to-card mappings to either client.
- A rejected, duplicate, stale, wrong-player, wrong-state, or invalid-target command must leave canonical match state unchanged.
- Use TDD for every task and commit only after its focused tests pass.

---

## File and Interface Map

- `Assets/Script/Network/Domain/Model/MatchState.cs`: stable attack substates and Host-only reservation aggregate.
- `Assets/Script/Network/Domain/Commands/MatchCommand.cs`: `BeginBlockSelectionCommand` intent and command type.
- `Assets/Script/Network/Transport/NetworkDtos.cs`: append-only wire value `BeginBlockSelection = 22` and snapshot DTO fields.
- `Assets/Script/Network/Transport/NetworkDtoMapper.cs`: command/snapshot round-trip mappings.
- `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`: central `AdvancePendingAttack`, reservation, block, battle, Impact, and reveal transitions.
- `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`: expected-player gate, dispatch, canonical invariant checks, and event creation.
- `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`: generic `OnWhenAttacking` hook and effect-completion continuation.
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`: public opaque reservation markers.
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`: physical-ID-to-card-back-token projection.
- `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`: reservation privacy and consistency checks.
- `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`: Yes intent and click gating.
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`: English block dialog, blocker mode, cancel action, and snapshot-restored markers.
- `Assets/Tests/EditMode/AttackResolutionTests.cs`: authoritative attack state-machine coverage.
- `Assets/Tests/EditMode/EffectSessionTests.cs`: stable command enumeration and effect-session continuation coverage.
- `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`: simultaneous reveal, trigger order, and zero-Life timing.
- `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`: append-only wire and snapshot round trips.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: dialog ownership, click gating, selection markers, retry, and reconnect-derived UI.
- `Assets/Tests/PlayMode/UAReconnectTests.cs`: recovery of every stable attack substate without hidden identity leakage.
- `Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs`: both approved Damage/Impact examples through the real command path.

---

### Task 1: Append Stable Attack States and the Block-Yes Command

**Files:**
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Modify: `Assets/Script/Network/Domain/Commands/MatchCommand.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtos.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- Test: `Assets/Tests/EditMode/EffectSessionTests.cs`
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`

**Interfaces:**
- Consumes: existing `MatchCommand`, `MatchCommandType`, `MatchCommandWireType`, and `NetworkDtoMapper` patterns.
- Produces: `AttackStep.SelectingInitialLife = 8`, `AwaitingBlockDecision = 9`, `SelectingBlocker = 10`, `AdjustingImpactLife = 11`; `MatchCommandType.BeginBlockSelection`; `BeginBlockSelectionCommand()`; `MatchCommandWireType.BeginBlockSelection = 22`.

- [ ] **Step 1: Write failing stability and round-trip tests**

```csharp
[Test]
public void NewAttackStatesAppendWithoutRenumberingExistingValues()
{
    Assert.That((int)AttackStep.None, Is.EqualTo(0));
    Assert.That((int)AttackStep.AttackEnd, Is.EqualTo(7));
    Assert.That((int)AttackStep.SelectingInitialLife, Is.EqualTo(8));
    Assert.That((int)AttackStep.AwaitingBlockDecision, Is.EqualTo(9));
    Assert.That((int)AttackStep.SelectingBlocker, Is.EqualTo(10));
    Assert.That((int)AttackStep.AdjustingImpactLife, Is.EqualTo(11));
}

[Test]
public void BeginBlockSelectionUsesAppendOnlyWireValueAndRoundTrips()
{
    Assert.That((int)MatchCommandWireType.CancelOptionalChoice,
        Is.EqualTo(21));
    Assert.That((int)MatchCommandWireType.BeginBlockSelection,
        Is.EqualTo(22));
    AssertCommandRoundTrip(new BeginBlockSelectionCommand());
}
```

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation fails because the four states, command class, and wire member do not exist.

- [ ] **Step 3: Add explicit stable values and the command**

```csharp
public enum AttackStep
{
    None = 0,
    Declared = 1,
    WhenAttacking = 2,
    AwaitingBlock = 3,
    WhenBlocking = 4,
    ResolveBattleOrDamage = 5,
    TriggerCheck = 6,
    AttackEnd = 7,
    SelectingInitialLife = 8,
    AwaitingBlockDecision = 9,
    SelectingBlocker = 10,
    AdjustingImpactLife = 11
}

public sealed class BeginBlockSelectionCommand : MatchCommand
{
    public BeginBlockSelectionCommand()
        : base(MatchCommandType.BeginBlockSelection)
    {
    }
}
```

Append `BeginBlockSelection` to `MatchCommandType`; add `BeginBlockSelection = 22` to `MatchCommandWireType`; map it in both command serialization switches and in the exact-payload validation switch. It has no payload fields.

- [ ] **Step 4: Run the focused suites and verify GREEN**

Run the two commands from Step 2.

Expected: both assemblies compile; enum stability and command round-trip tests pass.

- [ ] **Step 5: Commit the protocol seam**

```powershell
git add Assets/Script/Network/Domain/Model/MatchState.cs Assets/Script/Network/Domain/Commands/MatchCommand.cs Assets/Script/Network/Transport/NetworkDtos.cs Assets/Script/Network/Transport/NetworkDtoMapper.cs Assets/Tests/EditMode/EffectSessionTests.cs Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs
git commit -m "feat: add authoritative block decision protocol"
```

---

### Task 2: Store Reserved Life Privately and Snapshot Opaque Markers

**Files:**
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtos.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Test: `Assets/Tests/PlayMode/UAReconnectTests.cs`

**Interfaces:**
- Consumes: `CardSnapshot.BackToken`, `PlayerMatchState.Life`, `MatchState.DeepClone()`, `MatchState.CommitFrom(...)`.
- Produces: `PendingAttackState.DirectHitTargetCount`, `EffectiveImpactTargetCount`, `ReservedLifeInstanceIds`, `SetReservedLife(IEnumerable<string>)`, `ClearReservedLife()`; `PendingAttackSnapshot.ReservedLifeBackTokens`.

- [ ] **Step 1: Write failing clone, snapshot, round-trip, and privacy tests**

```csharp
[Test]
public void PendingAttackCloneCopiesReservationWithoutSharingItsList()
{
    MatchState state = BattleState();
    state.PendingAttack.SetReservedLife(new[] { "life-a", "life-b" });
    state.PendingAttack.DirectHitTargetCount = 2;
    state.PendingAttack.EffectiveImpactTargetCount = 1;

    MatchState clone = state.DeepClone();
    clone.PendingAttack.SetReservedLife(new[] { "life-a" });

    CollectionAssert.AreEqual(new[] { "life-a", "life-b" },
        state.PendingAttack.ReservedLifeInstanceIds);
    CollectionAssert.AreEqual(new[] { "life-a" },
        clone.PendingAttack.ReservedLifeInstanceIds);
}

[Test]
public void ReservationSnapshotContainsOnlyOpaqueLifeBackTokens()
{
    MatchState state = BattleState();
    CardState reserved = state.Player(1).Life[0];
    state.PendingAttack.SetReservedLife(new[] { reserved.TopInstanceId });

    PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state,
        new PlayerId(0));

    Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
        Is.EqualTo(new[] { snapshot.Players[1].Life.Cards[0].BackToken }));
    Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
        Has.None.EqualTo(reserved.TopInstanceId));
    Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
        new PlayerId(0)), Is.Empty);
}
```

Add a DTO round-trip assertion that preserves the opaque token list and a reconnect assertion that the same list is restored for both seats while all Life `DefinitionId` and `InstanceId` values remain null.

- [ ] **Step 2: Run EditMode and PlayMode suites and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation fails on the new aggregate and snapshot members.

- [ ] **Step 3: Implement the Host-only aggregate and public token projection**

```csharp
private readonly List<string> reservedLifeInstanceIds = new();

public int DirectHitTargetCount { get; internal set; }
public int EffectiveImpactTargetCount { get; internal set; }
internal IReadOnlyList<string> ReservedLifeInstanceIds =>
    reservedLifeInstanceIds;

internal void SetReservedLife(IEnumerable<string> instanceIds)
{
    string[] ids = (instanceIds ?? throw new ArgumentNullException(
        nameof(instanceIds))).ToArray();
    if (ids.Any(string.IsNullOrWhiteSpace) ||
        ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
        throw new ArgumentException("Reserved Life ids must be unique.");
    reservedLifeInstanceIds.Clear();
    reservedLifeInstanceIds.AddRange(ids);
}

internal void ClearReservedLife() => reservedLifeInstanceIds.Clear();
```

Deep clone all three fields. In `PendingAttackSnapshot`, expose only:

```csharp
public IReadOnlyList<string> ReservedLifeBackTokens { get; }
```

Change `PlayerSnapshotBuilder.BuildAttack` to receive `MatchState`, find each reserved ID's index in the defender's authoritative Life list, and copy the `BackToken` from the already-redacted `PlayerStateSnapshot.Life` card at that index. Never copy the physical ID into the snapshot or transport DTO.

Extend `MatchStateInvariantValidator.AssertValid` to require unique reserved IDs, require every reserved ID to still exist in the defending Life zone, require non-negative counts, and require `SelectingInitialLife`, `AwaitingBlockDecision`, `SelectingBlocker`, and `AdjustingImpactLife` to have a pending attack. Extend `SnapshotPrivacyScanner` to compare the expected positional back tokens and reject any token equal to a hidden physical or definition ID.

- [ ] **Step 4: Run both focused suites and verify GREEN**

Run the two commands from Step 2.

Expected: clone isolation, DTO round trip, reconnect restoration, invariant, and privacy tests pass.

- [ ] **Step 5: Commit the private reservation model**

```powershell
git add Assets/Script/Network/Domain/Model/MatchState.cs Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs Assets/Script/Network/Domain/Snapshots Assets/Script/Network/Transport Assets/Tests/EditMode/AttackResolutionTests.cs Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs Assets/Tests/PlayMode/UAReconnectTests.cs
git commit -m "feat: snapshot opaque life reservations"
```

---

### Task 3: Resolve When-Attacking Before Initial Life Selection

**Files:**
- Modify: `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Test: `Assets/Tests/EditMode/EffectSessionTests.cs`

**Interfaces:**
- Consumes: `EvaRedCardRule`, `EvaRedRuleRegistry.ResolveCompletedEffect`, `EffectSessionState`, `Keyword.Damage`.
- Produces: `EvaRedCardRule.OnWhenAttacking(MatchState, CardState)`, `EvaRedRuleRegistry.OnWhenAttacking(...)`, `UAAttackEngine.AdvancePendingAttack(MatchState)`.

- [ ] **Step 1: Write failing ordering and continuation tests**

```csharp
[Test]
public void DeclareAttackRestsBeforeWhenAttackingAndPausesForItsSession()
{
    MatchState state = BattleStateWithWhenAttackingProbe();
    CardState attacker = state.Player(0).FrontLine[0];

    RuleResult result = engine.DeclareAttack(state, new PlayerId(0),
        attacker.TopInstanceId);

    Assert.That(result.Accepted, Is.True);
    Assert.That(attacker.Orientation, Is.EqualTo(CardOrientation.Rested));
    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.WhenAttacking));
    Assert.That(state.PendingEffectSession, Is.Not.Null);
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo("test-when-attacking"));
}

[Test]
public void CompletingWhenAttackingReadsUpdatedDamageThenSelectsLife()
{
    MatchState state = BattleStateWithDamageGrantedByAttackSession(2);
    CompletePendingChoice(state);

    Assert.That(state.AttackStep,
        Is.EqualTo(AttackStep.SelectingInitialLife));
    Assert.That(state.PendingAttack.DirectHitTargetCount, Is.EqualTo(2));
    Assert.That(state.PendingEffectSession.RequiredSelectionCount,
        Is.EqualTo(2));
}
```

Also test that Life and block commands reject while the attack-time session is pending, and that an attacker removed from the Front Line by the hook finishes the attack without a Life session.

- [ ] **Step 2: Run EditMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: ordering and continuation tests fail because declaration jumps directly to the legacy block state.

- [ ] **Step 3: Add the generic hook and the central progression loop**

Use a default no-op virtual rule method:

```csharp
internal virtual RuleResult OnWhenAttacking(
    MatchState state, CardState attacker) => RuleResult.Accept();
```

Registry dispatch:

```csharp
internal RuleResult OnWhenAttacking(MatchState state, CardState attacker)
{
    return TryGetRule(attacker.TopDefinition.CardId, out EvaRedCardRule rule)
        ? rule.OnWhenAttacking(state, attacker)
        : RuleResult.Accept();
}
```

Create one automatic transition owner:

```csharp
internal RuleResult AdvancePendingAttack(MatchState state)
{
    while (state.PendingAttack != null &&
           state.PendingEffectSession == null &&
           state.PendingTriggerCheck == null)
    {
        switch (state.AttackStep)
        {
            case AttackStep.WhenAttacking:
                CardState attacker = FindAttacker(state);
                if (attacker == null)
                {
                    FinishAttack(state);
                    return RuleResult.Accept();
                }
                RuleResult result = EvaRedRuleRegistry.Shared
                    .OnWhenAttacking(state, attacker);
                if (!result.Accepted || state.PendingEffectSession != null)
                    return result;
                BeginInitialLifeSelection(state, attacker);
                return RuleResult.Accept();
            case AttackStep.ResolveBattleOrDamage:
                ResolveBattle(state);
                return RuleResult.Accept();
            default:
                return RuleResult.Accept();
        }
    }
    return RuleResult.Accept();
}
```

`DeclareAttack` must set `WhenAttacking` and call `AdvancePendingAttack`. `BeginInitialLifeSelection` calculates `Damage (n)` only now, caps it by current defending Life, stores `DirectHitTargetCount`, sets `SelectingInitialLife`, and opens an attacker-owned `LifeDamageSelection` session. Update the effect completion path to call `AdvancePendingAttack` after the registry consumes a completed attack-time effect and no new session remains.

- [ ] **Step 4: Run EditMode tests and verify GREEN**

Run the command from Step 2.

Expected: rest-before-effect, pause, post-effect Damage calculation, invalid input gating, and missing-attacker tests pass.

- [ ] **Step 5: Commit the attack-time continuation seam**

```powershell
git add Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs Assets/Script/Network/Domain/Engine/UAAttackEngine.cs Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs Assets/Tests/EditMode/AttackResolutionTests.cs Assets/Tests/EditMode/EffectSessionTests.cs
git commit -m "feat: resolve when attacking before life selection"
```

---

### Task 4: Reserve Initial Life and Require an Authoritative Block Decision

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`

**Interfaces:**
- Consumes: `BeginBlockSelectionCommand`, `PendingAttackState.SetReservedLife`, `AttackStep.SelectingInitialLife`.
- Produces: `UAAttackEngine.BeginBlockSelection(MatchState, PlayerId)`, `HasEligibleBlocker`, shared `ResolveUnblockedAttack`.

- [ ] **Step 1: Write failing reservation and decision tests**

```csharp
[Test]
public void InitialLifeSelectionReservesWithoutRevealThenWaitsForDecision()
{
    MatchState state = StateSelectingInitialLife(withActiveBlocker: true);
    string selectedId = state.Player(1).Life[0].TopInstanceId;

    RuleResult result = engine.SelectLifeCards(state, new PlayerId(0),
        state.PendingEffectSession.Id, new[] { selectedId });

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.Player(1).Life, Has.Count.EqualTo(4));
    Assert.That(state.Player(1).RevealedLife, Is.Empty);
    Assert.That(state.PendingAttack.ReservedLifeInstanceIds,
        Is.EqualTo(new[] { selectedId }));
    Assert.That(state.AttackStep,
        Is.EqualTo(AttackStep.AwaitingBlockDecision));
}

[Test]
public void NoEligibleActiveBlockerAutomaticallyResolvesNoBlock()
{
    MatchState state = StateSelectingInitialLife(withActiveBlocker: false);
    SelectFirstLife(state);

    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
    Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
}

[Test]
public void DeclareBlockIsRejectedUntilDefenderAnswersYes()
{
    MatchState state = StateAwaitingBlockDecision();
    string blocker = state.Player(1).FrontLine[0].TopInstanceId;

    Assert.That(Process(state, new PlayerId(1),
        new DeclareBlockCommand(blocker)).Reason,
        Is.EqualTo(RejectReason.WrongPhase));
    Assert.That(Process(state, new PlayerId(1),
        new BeginBlockSelectionCommand()).Accepted, Is.True);
    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.SelectingBlocker));
}
```

Add wrong-player, rested-only field, and stale/duplicate command tests, each comparing the canonical pre/post state or deep-cloned public state to prove no mutation.

- [ ] **Step 2: Run EditMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: selected Life is immediately revealed and no Yes command is dispatched.

- [ ] **Step 3: Split reservation from reveal and dispatch the Yes command**

In `SelectLifeCards`, branch by state:

```csharp
if (state.AttackStep == AttackStep.SelectingInitialLife)
{
    attack.SetReservedLife(selected);
    state.PendingEffectSession = null;
    if (HasEligibleBlocker(state))
        state.AttackStep = AttackStep.AwaitingBlockDecision;
    else
        ResolveUnblockedAttack(state);
    return RuleResult.Accept();
}
```

Eligibility is exactly an active Character in the defending Front Line. `ExpectedPlayer` returns the defender for both `AwaitingBlockDecision` and `SelectingBlocker`. Dispatch `BeginBlockSelectionCommand` to:

```csharp
public RuleResult BeginBlockSelection(MatchState state, PlayerId actor)
{
    RuleResult valid = ValidateBlockDecision(state, actor,
        AttackStep.AwaitingBlockDecision);
    if (!valid.Accepted) return valid;
    state.AttackStep = AttackStep.SelectingBlocker;
    return RuleResult.Accept();
}
```

Accept `DeclareBlockCommand` only in `SelectingBlocker`. Accept `PassBlockCommand` in either decision state and route both to `ResolveUnblockedAttack`, which reveals the reservation simultaneously and calls the existing Trigger Check engine.

- [ ] **Step 4: Run EditMode tests and verify GREEN**

Run the command from Step 2.

Expected: reservation, auto-pass, Yes gate, No/Cancel equivalence, illegal blocker, and unchanged-state tests pass.

- [ ] **Step 5: Commit block decision authority**

```powershell
git add Assets/Script/Network/Domain/Engine/UAAttackEngine.cs Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs Assets/Tests/EditMode/AttackResolutionTests.cs
git commit -m "feat: reserve life before block decision"
```

---

### Task 5: Reconcile Impact and Reveal the Final Life Set Simultaneously

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Consumes: `EvaRedRuleRegistry.CurrentImpactDamage`, `Keyword.NullifyImpact`, `UATriggerEngine.BeginTriggerCheck`.
- Produces: `BeginImpactReconciliation`, `RevealReservedLife`, `DiscardLifeReservation`.

- [ ] **Step 1: Write failing battle and Impact matrix tests**

```csharp
[TestCase(false, 0)]
[TestCase(true, 0)]
public void LostBattleOrWonBattleWithoutImpactDiscardsReservation(
    bool attackerWins, int impact)
{
    MatchState state = BlockedState(attackerWins, impact);
    string reserved = state.PendingAttack.ReservedLifeInstanceIds.Single();

    engine.ResolveBattle(state);

    Assert.That(state.Player(1).Life.Any(card =>
        card.TopInstanceId == reserved), Is.True);
    Assert.That(state.Player(1).RevealedLife, Is.Empty);
    Assert.That(state.PendingAttack.ReservedLifeInstanceIds, Is.Empty);
}

[TestCase(3, 1, AttackStep.AdjustingImpactLife, 2)]
[TestCase(1, 1, AttackStep.TriggerCheck, 0)]
[TestCase(1, 2, AttackStep.AdjustingImpactLife, 1)]
public void WonBattleReconcilesImpactAgainstInitialReservation(
    int impact, int reservedCount, AttackStep expectedStep,
    int expectedSelectionCount)
{
    MatchState state = BlockedWinningState(impact, reservedCount);
    engine.ResolveBattle(state);
    Assert.That(state.AttackStep, Is.EqualTo(expectedStep));
    Assert.That(state.PendingEffectSession?.RequiredSelectionCount ?? 0,
        Is.EqualTo(expectedSelectionCount));
}
```

Add assertions that expansion candidates exclude reserved cards; reduction candidates contain only reserved cards; nullified Impact behaves as zero; all final cards leave Life before `PendingTriggerCheck` is created; trigger ordering remains defender-controlled; zero-Life victory is checked only after all triggers complete.

- [ ] **Step 2: Run EditMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: the legacy battle path immediately opens a generic damage selection and cannot expand or reduce the reservation.

- [ ] **Step 3: Implement the reconciliation matrix**

After a block, compare BP. If the attacker does not win, call `DiscardLifeReservation` and `FinishAttack`. If it wins, compute effective Impact only after `Nullify Impact`:

```csharp
int impact = HasKeyword(attacker, Keyword.Impact) &&
    !HasKeyword(blocker, Keyword.NullifyImpact)
        ? Math.Max(0, EvaRedRuleRegistry.Shared
            .CurrentImpactDamage(state, attacker))
        : 0;
impact = Math.Min(impact,
    state.Player(attack.DefendingPlayer).Life.Count);
attack.EffectiveImpactTargetCount = impact;
```

Implement these exact branches:

```csharp
if (impact == 0)
{
    DiscardLifeReservation(state);
    FinishAttack(state);
}
else if (impact == attack.ReservedLifeInstanceIds.Count)
{
    RevealReservedLife(state);
}
else
{
    bool expanding = impact > attack.ReservedLifeInstanceIds.Count;
    IEnumerable<string> candidates = expanding
        ? defender.Life.Select(card => card.TopInstanceId)
            .Except(attack.ReservedLifeInstanceIds, StringComparer.Ordinal)
        : attack.ReservedLifeInstanceIds;
    int required = expanding
        ? impact - attack.ReservedLifeInstanceIds.Count
        : impact;
    state.AttackStep = AttackStep.AdjustingImpactLife;
    state.PendingEffectSession = new EffectSessionState(
        state.NextSessionId("impact-life"), attack.AttackingPlayer,
        required, candidates, EffectSessionKind.LifeDamageSelection);
}
```

In `SelectLifeCards`, the adjustment branch appends the selected additional IDs during expansion or replaces the reservation during reduction, clears the session, then calls `RevealReservedLife`. That method first resolves every reserved ID to a card, then removes/moves every card, then creates one `TriggerCheckState` with the complete ordered ID list and calls `BeginTriggerCheck`.

- [ ] **Step 4: Run EditMode tests and verify GREEN**

Run the command from Step 2.

Expected: loss/no-Impact/nullification discard tests, expansion/equality/reduction tests, simultaneous reveal, trigger ordering, and Final Trigger timing pass.

- [ ] **Step 5: Commit Impact reconciliation**

```powershell
git add Assets/Script/Network/Domain/Engine/UAAttackEngine.cs Assets/Tests/EditMode/AttackResolutionTests.cs Assets/Tests/EditMode/TriggerAndVictoryTests.cs
git commit -m "feat: reconcile impact with reserved life"
```

---

### Task 6: Present English Block Decisions and Snapshot-Derived Selection Modes

**Files:**
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `UAYesNoConfirmationDialog`, `PendingAttackSnapshot.ReservedLifeBackTokens`, `AttackStep.AwaitingBlockDecision`, `SelectingBlocker`, `AdjustingImpactLife`.
- Produces: `UAInputCommandAdapter.RequestBeginBlockSelection()`, snapshot-derived `canSelectBlocker`, English dialog and instruction copy.

- [ ] **Step 1: Write failing presenter and input-gating tests**

```csharp
[Test]
public void DefenderSeesEnglishBlockDialogAndYesNoEmitExactCommands()
{
    PresenterFixture fixture = CreatePresenter(localSeat: 1);
    fixture.Apply(SnapshotAt(AttackStep.AwaitingBlockDecision));

    Assert.That(fixture.Dialog.Title, Is.EqualTo("Block"));
    Assert.That(fixture.Dialog.Prompt, Is.EqualTo("Block this attack?"));
    fixture.Dialog.ClickYes();
    Assert.That(fixture.Commands.Single(),
        Is.TypeOf<BeginBlockSelectionCommand>());

    fixture.Apply(SnapshotAt(AttackStep.AwaitingBlockDecision,
        revision: 2));
    fixture.Dialog.ClickNo();
    Assert.That(fixture.Commands.Last(), Is.TypeOf<PassBlockCommand>());
}

[Test]
public void CharacterClickCannotBlockBeforeYesAndCancelUsesPassBlock()
{
    PresenterFixture fixture = CreatePresenter(localSeat: 1,
        activeBlockers: 1);
    fixture.Apply(SnapshotAt(AttackStep.AwaitingBlockDecision));
    fixture.ClickLocalFront(0);
    Assert.That(fixture.Commands, Is.Empty);

    fixture.Apply(SnapshotAt(AttackStep.SelectingBlocker, revision: 2));
    fixture.ClickLocalFront(0);
    Assert.That(fixture.Commands.Single(),
        Is.TypeOf<DeclareBlockCommand>());
    fixture.ClickCancelBlocking();
    Assert.That(fixture.Commands.Last(), Is.TypeOf<PassBlockCommand>());
}
```

Add tests for: attacker sees no block dialog; rested blockers are not marked/actionable; initial and Impact Life instructions use the exact English examples from the spec; reservation outlines appear by opaque back token for both seats; submitting disables controls until a newer snapshot; reapplying an unchanged/rejected state re-enables the same controls; reconnect rebuilds the dialog or selection mode without local latches.

- [ ] **Step 2: Run PlayMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: the existing manual Pass Block button appears instead of the English Yes/No decision, and clicks block in the legacy state.

- [ ] **Step 3: Implement snapshot-derived presentation**

Add:

```csharp
public void RequestBeginBlockSelection() =>
    Emit(new BeginBlockSelectionCommand());
```

Gate defender card clicks only when:

```csharp
attack != null && attack.DefendingPlayer == LocalPlayer &&
currentSnapshot.AttackStep == AttackStep.SelectingBlocker &&
card.Orientation == CardOrientation.Active
```

Replace the legacy decision use of `passBlockButton` with a `UAYesNoConfirmationDialog` configured as title `Block`, prompt `Block this attack?`, `Yes`, and `No`. Show it only to the local defender in `AwaitingBlockDecision`; Yes emits `RequestBeginBlockSelection`, No emits `RequestPassBlock`. During `SelectingBlocker`, label the existing button `Cancel Blocking` and allow it to emit `PassBlockCommand`.

Derive every outline and instruction on each accepted snapshot:

- `SelectingInitialLife`: `Choose {n} Life Card` or `Choose {n} Life Cards`.
- Impact expansion: `Choose {difference} more Life Cards for Impact ({n})`.
- Impact reduction: `Choose {n} of the previously selected Life Cards for Impact ({n})`.
- `ReservedLifeBackTokens`: outline matching `back:<token>` visuals without revealing their fronts.
- `SelectingBlocker`: mark only active local Front Line Characters.

On command submission disable the relevant dialog/button/card intents. A newer snapshot clears the pending-submit flag; an equal authoritative recovery snapshot must reconstruct and re-enable the same UI.

- [ ] **Step 4: Run PlayMode tests and verify GREEN**

Run the command from Step 2.

Expected: English copy, ownership, gating, cancellation, markers, retry, and reconnect-derived UI tests pass.

- [ ] **Step 5: Commit presentation behavior**

```powershell
git add Assets/Script/Network/Presentation/UAInputCommandAdapter.cs Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "feat: present authoritative block workflow"
```

---

### Task 7: Exercise Both Approved Examples Through LAN and Recovery

**Files:**
- Modify: `Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs`
- Modify: `Assets/Tests/PlayMode/UAReconnectTests.cs`
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Modify: `Assets/Tests/EditMode/AttackResolutionTests.cs`

**Interfaces:**
- Consumes: the complete command, engine, snapshot, DTO, presenter, and trigger path from Tasks 1–6.
- Produces: end-to-end acceptance coverage for `Impact (3)` and `Damage (2) + Impact (1)`.

- [ ] **Step 1: Add the two end-to-end acceptance tests**

```csharp
[UnityTest]
public IEnumerator ImpactThreeKeepsInitialLifeAndAddsTwoAfterWonBlock()
{
    MatchHarness match = StartBattle(attackerImpact: 3,
        attackerDamage: 1, defenderLife: 4, blockerBp: 1000);
    yield return match.AttackAndSelectInitialLife(indices: new[] { 0 });
    yield return match.DefenderAnswersYesAndBlocks(index: 0);
    Assert.That(match.AttackerSnapshot.AttackStep,
        Is.EqualTo(AttackStep.AdjustingImpactLife));
    yield return match.SelectAdditionalLife(indices: new[] { 1, 2 });
    CollectionAssert.AreEquivalent(new[] { 0, 1, 2 },
        match.RevealedLifeOriginalIndices);
}

[UnityTest]
public IEnumerator DamageTwoThenImpactOneChoosesOneOriginalLifeAfterWonBlock()
{
    MatchHarness match = StartBattle(attackerImpact: 1,
        attackerDamage: 2, defenderLife: 4, blockerBp: 1000);
    yield return match.AttackAndSelectInitialLife(indices: new[] { 0, 1 });
    yield return match.DefenderAnswersYesAndBlocks(index: 0);
    yield return match.SelectPreviouslyReservedLife(index: 1);
    CollectionAssert.AreEqual(new[] { 1 },
        match.RevealedLifeOriginalIndices);
}
```

For each test, assert both snapshots show the same reservation positions but neither contains the selected Life instance IDs/definitions before reveal. Insert a reconnect while `AwaitingBlockDecision` in the first test and while `AdjustingImpactLife` in the second; assert the resumed command succeeds exactly once.

- [ ] **Step 2: Run the complete focused assemblies and verify RED if any integration seam is missing**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected before final integration corrections: any missing real-path DTO, recovery, trigger-order, or command ownership seam fails with a specific assertion; no unrelated suite should regress.

- [ ] **Step 3: Make only the integration corrections demonstrated by Step 2**

Use the same interfaces established above. The accepted command sequence must be exactly:

```text
DeclareAttack
SelectLifeCards (initial reservation)
BeginBlockSelection
DeclareBlock | PassBlock
SelectLifeCards (only when Impact expansion/reduction requires it)
OrderLifeTriggers (only when multiple triggers require ordering)
```

Do not introduce a second progression owner or any client-local attack state. If the real-path tests expose a missing continuation, route it back to `UAAttackEngine.AdvancePendingAttack`.

- [ ] **Step 4: Re-run both complete assemblies and verify GREEN**

Run the two commands from Step 2.

Expected: all EditMode and PlayMode tests pass, including Direct Damage, Impact, Nullify Impact, Double Block, Trigger order, reconnect, DTO, presenter, and LAN acceptance coverage.

- [ ] **Step 5: Restore only Unity-generated unrelated side effects**

Run:

```powershell
git status --short
```

Expected: only files named in this plan are modified. If Unity touched tracked generated files outside this list, inspect their diffs and restore only those confirmed generated side effects with `git restore --source=HEAD -- '<exact-path>'`; never restore a task file.

- [ ] **Step 6: Commit the end-to-end regression coverage**

```powershell
git add Assets/Script/Network Assets/Tests/EditMode Assets/Tests/PlayMode
git commit -m "test: cover authoritative attack flow end to end"
```

---

### Task 8: Final Verification and Review Gate

**Files:**
- Verify: every file listed in the File and Interface Map
- Verify: `docs/superpowers/specs/2026-08-29-ua-authoritative-attack-flow-design.md`

**Interfaces:**
- Consumes: the committed implementation and approved design.
- Produces: evidence that the implementation is complete, scoped, private, and regression-safe.

- [ ] **Step 1: Run final deterministic verification**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git status --short
git diff --check HEAD~1..HEAD
```

Expected: both test assemblies report zero failures; status is clean; `git diff --check` prints no whitespace errors.

- [ ] **Step 2: Review the authoritative and privacy invariants**

Confirm from code and tests that:

```text
[When Attacking] completes before initial Life selection.
Only the Host stores reserved physical Life IDs.
No blocker click is accepted before BeginBlockSelection.
No/automatic no-block/Cancel Blocking share one reveal path.
Lost battle or won battle without effective Impact reveals no reserved Life.
Impact expansion retains originals; equality reuses; reduction chooses originals.
All final Life cards move before Trigger Check begins.
Every stable UI is recreated from snapshots after reconnect or rejection.
```

Expected: each statement maps to at least one named test and one authoritative implementation branch.

- [ ] **Step 3: Review scope and history**

```powershell
git log --oneline --decorate -8
git diff --stat 5fbf5902..HEAD
git status --short
```

Expected: commits are task-sized; only attack-flow, snapshot/transport, presentation, tests, and this plan changed; status is clean; the four out-of-scope printed effects remain unimplemented.

- [ ] **Step 4: Commit a verification-only correction if review found one**

If Steps 1–3 required a code or test correction, repeat the full commands from Step 1 and commit the verified correction with:

```powershell
git add Assets/Script/Network Assets/Tests/EditMode Assets/Tests/PlayMode
git commit -m "fix: close authoritative attack review findings"
```

Expected: the correction commit exists only when review produced an actual diff; otherwise the working tree remains clean with no empty commit.
