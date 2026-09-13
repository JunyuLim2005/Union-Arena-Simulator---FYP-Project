# Trigger Runtime Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Prove and repair every standard life Trigger through the real authoritative attack, command, snapshot, and presentation path, including explicit Raid destination choices.

**Architecture:** Keep `UATriggerEngine` as the only Trigger rules engine. Add end-to-end characterization tests before changing behavior, repair the earliest shared failure boundary they reveal, and represent Raid choices as opaque host-owned values with explicit display labels. Never simulate Trigger results in the client.

**Tech Stack:** Unity 6.0, C#, NUnit EditMode/PlayMode, authoritative MatchCore state, JSON DTO transport, Unity uGUI presenter.

## Global Constraints

- Cover Get, Draw, Active, Red/Blue/Purple/Yellow/Green Color, Special, Final, and Raid.
- Cover ordinary direct damage and Impact multi-damage ordering.
- Trigger activation and ordering belong to the damaged player.
- Preserve all official target, energy, Body, capacity, replacement, and stale-choice restrictions already implemented.
- Purple never sees the still-revealed Trigger source as an Outside candidate.
- Raid always offers `Add to Hand` and `Send to Sideline`; legal Raid choices are additional, never mandatory.
- Trigger Raid pays no AP and may use a legal Body in Front Line or Energy Line.
- Do not change unrelated UI, scenes, prefabs, or visual assets.
- Follow red-green-refactor and commit only task-owned files.
- Never stage `.plastic/*`, `Assets/AddressableAssetsData/link.xml*`, the Noto Sans font asset, or `FYP.zip`.

---

## File Map

- Modify `Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs`: real-card, real-attack Trigger matrix and snapshot assertions.
- Modify `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`: focused generic Trigger, Raid destination, Impact ordering, and stale-choice tests.
- Modify `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: Raid labels/commands and Draw hand reconciliation.
- Modify `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`: Raid command/session DTO coverage.
- Modify `Assets/Script/Network/Domain/Commands/MatchCommand.cs`: add `RaidTriggerChoice.SendToSideline`.
- Modify `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`: build/resolve complete Raid choices and any demonstrated shared Trigger-flow fix.
- Modify `Assets/Script/Network/Domain/Effects/EffectSessionState.cs`: retain explicit safe display text for legacy system choices.
- Modify `Assets/Script/Network/Domain/Effects/EffectSessionEngine.cs`: expose Raid display candidates without treating encoded values as card instance IDs.
- Modify `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`: only if the red tests locate the shared failure in token resolution or nested continuation.
- Modify `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`: render explicit Raid labels and submit the selected opaque token.

---

### Task 1: Characterize Every Trigger Through Real Damage

**Files:**
- Modify: `Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs`
- Modify: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Consumes: `MatchCommandProcessor.Process`, `UAAttackEngine`, `PlayerSnapshotBuilder.Build`.
- Produces: one shared test helper that drives attack → life selection → activation/order → optional target choice.

- [ ] **Step 1: Add a real-attack helper without bypassing Trigger APIs**

The helper must issue the same public commands as a match client. It may arrange the fixture state, but must not call `ResolveUntilInput`, `DrawTop`, or move the Trigger card directly.

```csharp
private static EffectSessionState DamageAndOrderTrigger(
    MatchState state, string attackerId, string triggerId)
{
    Process(state, new PlayerId(0), "attack",
        new DeclareAttackCommand(attackerId));
    Process(state, new PlayerId(1), "no-block", new PassBlockCommand());
    EffectSessionState life = state.PendingEffectSession;
    Process(state, new PlayerId(0), "select-life",
        new SelectLifeCardsCommand(life.Id,
            new[] { life.TokenFor(triggerId) }));
    EffectSessionState order = state.PendingEffectSession;
    Process(state, new PlayerId(1), "order-trigger",
        new OrderLifeTriggersCommand(order.Id,
            new[] { order.TokenFor(triggerId) }));
    return state.PendingEffectSession;
}
```

- [ ] **Step 2: Add the complete Trigger matrix**

Use production cards where the EVA catalog contains the required kind. Use focused fixture definitions only for missing colors. Assert exact observable results:

```csharp
[TestCase(TriggerKind.Get)]
[TestCase(TriggerKind.Draw)]
[TestCase(TriggerKind.Active)]
[TestCase(TriggerKind.Color)]
[TestCase(TriggerKind.Special)]
[TestCase(TriggerKind.Final)]
[TestCase(TriggerKind.Raid)]
public void RealAttackExecutesTriggerThroughSnapshot(TriggerKind kind)
{
    // Arrange one real attack and a known top life card.
    // Act only through MatchCommandProcessor commands.
    // Assert authoritative zones/session and both viewer snapshots.
}
```

Add separate color cases for Red, Blue, Purple, Yellow, and Green. Include no-candidate cases, because a legal Trigger with no target must finish instead of freezing the attack.

- [ ] **Step 3: Add Impact and nested-continuation coverage**

Reveal at least two Trigger cards from Impact damage, choose both, order them, pause on a target/Raid session, then resolve it. Assert the second Trigger runs and `PendingTriggerCheck` clears only after both finish.

- [ ] **Step 4: Run MatchCore and catalog tests to locate the earliest red boundary**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Then run the existing catalog adapter suite through its documented Editor test command. Expected: any real defect fails at a named stage; do not change assertions to match broken behavior.

- [ ] **Step 5: Apply the smallest shared-flow repair demonstrated by the tests**

If immediate effects mutate state but the next snapshot is stale, repair command completion/snapshot publication. If selection tokens are lost, repair token resolution. If nested effects stall, repair the single resume path. Do not add per-Trigger Presenter mutations.

- [ ] **Step 6: Re-run focused tests and commit**

Expected: the complete matrix passes and existing trigger tests remain green.

```powershell
git add -- 'Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs'
git commit -m "fix: execute all life triggers through real attacks"
```

Only add production files that were actually required by the failing test.

---

### Task 2: Add the Complete Raid Destination Model

**Files:**
- Modify: `Assets/Script/Network/Domain/Commands/MatchCommand.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Produces: `RaidTriggerChoice.SendToSideline`.
- Consumes: existing opaque Raid token encoding and `FinishCurrentTriggerCard` continuation.

- [ ] **Step 1: Write failing Raid destination tests**

Cover zero legal Raid targets and legal targets. Candidate values must contain both non-Raid destinations in either case.

```csharp
Assert.That(RaidValues(raid), Has.Some.StartsWith("0|"));
Assert.That(RaidValues(raid), Has.Some.StartsWith("1|"));
```

Update numeric expectations after inserting `SendToSideline`; prefer enum-based helper assertions rather than hard-coded numbers. Resolve `SendToSideline` and assert the revealed card is in `Outside`, not `Hand`, then assert the Trigger check resumes.

- [ ] **Step 2: Run MatchCore tests and verify RED**

Expected: missing `SendToSideline` enum member/branch.

- [ ] **Step 3: Implement the minimal domain branch**

```csharp
public enum RaidTriggerChoice
{
    AddToHand,
    SendToSideline,
    PerformRaidStay,
    PerformRaidMoveToFront
}
```

`OpenRaidSession` adds both destination values before legal Raid values. `ResolveRaidTrigger` moves the revealed source to `Outside` for `SendToSideline`, then uses the same finish/resume path as other completed Raid choices.

- [ ] **Step 4: Preserve full Raid validation**

Re-run/extend tests for insufficient energy, wrong Body, printed Raid Body, Front/Energy placement, full-front replacement, no AP payment, and stale candidate rejection. The new destination choices must stay available when every Raid candidate is illegal.

- [ ] **Step 5: Run MatchCore tests and commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Commands/MatchCommand.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs'
git commit -m "feat: add raid trigger destination choices"
```

---

### Task 3: Present Explicit Raid Choice Labels Safely

**Files:**
- Modify: `Assets/Script/Network/Domain/Effects/EffectSessionState.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EffectSessionEngine.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`

**Interfaces:**
- Produces: Raid candidate snapshots with opaque `Token`, optional public target `DefinitionId`, and nonblank `DisplayText`.
- Consumes: `ResolveRaidTriggerCommand(effectSessionId, candidateToken)`.

- [ ] **Step 1: Write failing snapshot and Presenter tests**

Assert exact non-Raid labels and meaningful Raid labels:

```csharp
Assert.That(session.Candidates.Select(x => x.DisplayText),
    Does.Contain("Add to Hand").And.Contain("Send to Sideline"));
Assert.That(session.Candidates.All(x =>
    !string.IsNullOrWhiteSpace(x.Token) &&
    !string.IsNullOrWhiteSpace(x.DisplayText)), Is.True);
```

Click each rendered button and assert one `ResolveRaidTriggerCommand` with the same opaque snapshot token. Assert the snapshot never exposes the encoded host value as `Token`, `DefinitionId`, or display text.

- [ ] **Step 2: Run Networking PlayMode tests and verify RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: current Raid labels are empty because encoded values are looked up as card instance IDs.

- [ ] **Step 3: Add a focused legacy-choice display seam**

Store explicit display labels beside host values in `EffectSessionState`. `EffectSessionEngine.CreateView` uses that seam only for `RaidTriggerChoice`; ordinary card-selection sessions continue resolving public card identity normally. Suggested display strings:

- `Add to Hand`
- `Send to Sideline`
- `Raid: <card name/id> (Stay in Front Line)`
- `Raid: <card name/id> (Stay in Energy Line)`
- `Raid: <card name/id> (Move to Front Line)`
- include the replaced front card when replacement is required.

- [ ] **Step 4: Keep the Presenter dumb**

`UAEffectSessionPresenter` renders `candidate.DisplayText` and submits `candidate.Token`; it must not parse Raid tokens or re-evaluate Raid legality.

- [ ] **Step 5: Run transport/privacy and Presenter tests**

Expected: labels survive DTO round-trip, opaque tokens still resolve, and privacy validation passes for both viewers.

- [ ] **Step 6: Commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Effects/EffectSessionState.cs' 'Assets/Script/Network/Domain/Effects/EffectSessionEngine.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs'
git commit -m "fix: present explicit raid trigger choices"
```

---

### Task 4: Prove Immediate Trigger Results Reach the Actual Board UI

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs` only if coordinator publication needs repair.
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs` only if the red test demonstrates a reconciliation defect.
- Modify: `Assets/Script/Network/Presentation/UANetworkCoordinator.cs` only if the red test demonstrates a publication defect.

**Interfaces:**
- Consumes: accepted post-command `PlayerSnapshot` revisions.
- Produces: correct local hand/deck visuals after Draw and Get without client-side state mutation.

- [ ] **Step 1: Add a Draw acceptance test**

Drive the real attack and order command through the coordinator/adapter. Apply the resulting snapshot to the Presenter and assert deck count decreases, local hand count increases, the drawn definition is visible only to its owner, and the Trigger source enters Outside.

- [ ] **Step 2: Add a representative choice Trigger UI test**

For Active or Color, assert the owned session appears, selecting its candidate emits the correct command, and the next snapshot removes the session and applies the effect.

- [ ] **Step 3: Run Networking tests and verify RED or confirmed GREEN**

If already green, retain the tests as proof and do not change production code. If red, repair only the earliest missing snapshot/presenter reconciliation seam.

- [ ] **Step 4: Re-run tests and commit**

```powershell
git add -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UANetworkCoordinator.cs'
git commit -m "test: cover trigger results in live battle presentation"
```

Only add production files if a failing acceptance test required them.

---

### Task 5: Trigger Regression Gate

**Files:**
- No planned production changes.

**Interfaces:**
- Consumes: Tasks 1–4.
- Produces: evidence that all Trigger types work without regressions.

- [ ] **Step 1: Run all MatchCore EditMode tests**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

- [ ] **Step 2: Run the production catalog adapter suite**

Use the repository's Editor test command and confirm all real-card integration tests pass.

- [ ] **Step 3: Run all Networking PlayMode tests**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

- [ ] **Step 4: Inspect the staged diff**

Confirm no unrelated Unity-generated files or `FYP.zip` are staged. Record exact test totals in the final handoff.
