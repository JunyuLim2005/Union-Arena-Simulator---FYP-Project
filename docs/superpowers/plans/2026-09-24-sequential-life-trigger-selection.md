# Sequential Life Trigger Selection Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Spec:** `docs/superpowers/specs/2026-09-24-sequential-life-trigger-selection-design.md`

**Goal:** Let the damaged player select and fully resolve one Life Trigger per `Trigger Effect` panel, repeating for remaining Triggers until none remain or Cancel is chosen.

**Architecture:** Keep `UATriggerEngine` authoritative. Reuse `LifeTriggerOrder` and `OrderLifeTriggersCommand` with a one-card limit; after each completed Trigger, create a new session from the remaining revealed Trigger cards. The presenter uses the session's one-card bounds and existing Cancel command path.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit EditMode and PlayMode tests.

## Global Constraints

- `Trigger Effect` remains the panel title.
- `Cancel` submits an empty `OrderLifeTriggersCommand` and declines all unresolved Triggers.
- Completed Trigger effects stay committed after Cancel.
- No new command, DTO, transport type, queue abstraction, or client-owned Trigger state.
- Preserve unrelated workspace changes. Stage only files owned by this plan.

## File Map

- `Assets/Script/Network/Domain/Effects/EffectSessionState.cs`: limits the legacy `LifeTriggerOrder` session to one selected card while retaining optional Cancel.
- `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`: validates one selection, executes it, and reopens selection after completion.
- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`: existing one-card submission and Cancel route; change only if tests reveal a presenter defect.
- `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`: authoritative state, nested resolution, invalid input, Cancel, and victory regression tests.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: single-card panel request and emitted commands.

## Task 1: One Trigger per Authoritative Session

**Files:**
- Modify: `Assets/Script/Network/Domain/Effects/EffectSessionState.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Consumes: `OrderLifeTriggersCommand(string effectSessionId, IEnumerable<string> orderedCandidateTokens)` and `EffectSessionState.TokenFor(string instanceId)`.
- Produces: `UATriggerEngine.OrderLifeTriggers(MatchState, PlayerId, string, IReadOnlyList<string>)` accepts zero or one id; `LifeTriggerOrder` has `MinimumSelections == 1`, `MaximumSelections == 1`, `IsOptional == true`.

- [ ] **Step 1: Add focused failing EditMode tests.** Update `MultipleLifeCardsRevealTogetherAndDefenderOrdersTriggers` to assert minimum and maximum are both 1. Add `SelectingDrawTriggerReopensSelectionForRemainingTrigger`: reveal Draw and Final, add a remaining Life card, select only Draw, assert Draw source enters Outside, Final remains revealed, and a fresh `LifeTriggerOrder` session offers only Final. Add `MultipleTriggerTokensAreRejectedWithoutMutation`: submit two valid tokens and compare `CanonicalStateWriter.Write(state)` before and after rejection. Add `CancelAfterDrawDeclinesOnlyRemainingTrigger`: after Draw and the second panel, submit an empty order, assert the Draw was applied, Final enters Outside without restoring Life, and Trigger Check ends.

```csharp
Assert.That(order.MinimumSelections, Is.EqualTo(1));
Assert.That(order.MaximumSelections, Is.EqualTo(1));
Assert.That(order.IsOptional, Is.True);
CommandResult chosen = Process(state, new PlayerId(1), "choose-draw",
    new OrderLifeTriggersCommand(order.Id,
        new[] { order.TokenFor(drawId) }));
Assert.That(chosen.Accepted, Is.True);
Assert.That(state.PendingEffectSession.Kind,
    Is.EqualTo(EffectSessionKind.LifeTriggerOrder));
Assert.That(state.PendingEffectSession.Id, Is.Not.EqualTo(order.Id));
Assert.That(state.PendingEffectSession.CandidateInstanceIds,
    Is.EqualTo(new[] { finalId }));
```

- [ ] **Step 2: Run red tests.** Run `& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'` from the implementation worktree. Expected: the new one-card or continuation assertions fail against the original behavior.
- [ ] **Step 3: Implement the smallest server change.** Set `MinimumSelections` and `MaximumSelections` to 1 for `LifeTriggerOrder`; retain `IsOptional`. In `OrderLifeTriggers`, reject `ordered.Length > 1`; for zero, clear the pending session and complete Trigger Check; for one, `check.SetOrder(ordered)`, leave other revealed Trigger cards in place, and call `ResolveUntilInput`. At the end of `ResolveUntilInput`, call `BeginTriggerCheck(state)` if unresolved revealed Trigger cards remain, otherwise `CompleteTriggerCheck(state)`. Keep the existing target, Raid, color, and nested-effect completion paths flowing through `ResolveUntilInput`.

```csharp
if (ordered.Length > 1 ||
    ordered.Distinct(StringComparer.Ordinal).Count() != ordered.Length ||
    ordered.Any(id => !candidates.Contains(id)))
    return RuleResult.Reject(RejectReason.InvalidSelection);

state.PendingEffectSession = null;
if (ordered.Length == 0)
    CompleteTriggerCheck(state);
else
{
    check.SetOrder(ordered);
    ResolveUntilInput(state);
}
return RuleResult.Accept();
```

- [ ] **Step 4: Update old batch-order tests to the new protocol.** In `CompletedTriggerCanPrecedeSerializableTargetTrigger` and `TriggerSessionsUseOneMonotonicSequenceAndRejectOldModal`, issue one order command per Trigger and check the intermediate `LifeTriggerOrder` session. Keep the stale-session assertion against the latest target session. Search all `OrderLifeTriggersCommand` submissions in `TriggerAndVictoryTests.cs` and replace any two-token submissions that represent a batch order.
- [ ] **Step 5: Run green EditMode tests.** Run the same MatchCore EditMode assembly. Expected: 0 failures, including existing victory, Raid, target, and stale-session tests.
- [ ] **Step 6: Commit only the Task 1 files.** `git add -- 'Assets/Script/Network/Domain/Effects/EffectSessionState.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs'` then `git commit -m "fix: resolve life triggers one at a time"`.

## Task 2: Single-card Panel and Cancel

**Files:**
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify if necessary: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`

**Interfaces:**
- Consumes: the Task 1 `LifeTriggerOrder` session with one-card bounds and the existing `UAEffectCardSelectionRequest`.
- Produces: one token in `OrderLifeTriggersCommand` after Confirm; an empty token list after Cancel.

- [ ] **Step 1: Add or update the PlayMode test.** Change `LifeTriggerOrderAllowsSelectingARevealedTrigger` to confirm one candidate. Assert the captured `cardView.Request` has `MinimumSelections == 1`, `MaximumSelections == 1`, `IsOptional == true`, and title `Trigger Effect`. Assert the emitted order command contains exactly that candidate token. Retain `CancellingLifeTriggerOrderDeclinesAllTriggers` and expand its fixture to two candidates so Cancel proves it declines every remaining candidate.

```csharp
Assert.That(cardView.Request.Title, Is.EqualTo("Trigger Effect"));
Assert.That(cardView.Request.MinimumSelections, Is.EqualTo(1));
Assert.That(cardView.Request.MaximumSelections, Is.EqualTo(1));
cardView.Confirm(new[] { candidates[1].Token });
Assert.That(((OrderLifeTriggersCommand)commands.Single())
    .OrderedCandidateTokens, Is.EqualTo(new[] { candidates[1].Token }));
```

- [ ] **Step 2: Run red or characterization PlayMode tests.** Run `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'`. Expected: if the presenter needs a change, the new assertion fails; otherwise this characterizes the already correct presenter against Task 1's changed session bounds.
- [ ] **Step 3: Fix only a demonstrated presenter defect.** If the view accepts a multi-token callback, ensure `SubmitCardViewSelection` rejects it using `currentSession.MaximumSelections`. If Cancel fails to submit an empty order, route the Life Trigger branch in `CancelCardViewSelection` to `OrderLifeTriggers(Array.Empty<string>())`. Do not change the presenter when both paths already work.
- [ ] **Step 4: Run green PlayMode tests.** Run the same Networking PlayMode assembly. Expected: 0 failures and the one-card/cancel commands match the assertions.
- [ ] **Step 5: Commit only changed Task 2 files.** Stage `Assets/Tests/PlayMode/UABattlePresenterTests.cs` and, only if changed, `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`; commit with `git commit -m "test: verify sequential trigger panel commands"`.

## Task 3: End-to-End Regression and Final Verification

**Files:**
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs` only if its existing two-token scenario fails.
- Test: `Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs` only if its existing scenario fails.

**Interfaces:**
- Consumes: Task 1 authoritative continuation and Task 2 panel behavior.
- Produces: regression evidence for paused target or Raid resolution, snapshot round trips, and the normal attack finish.

- [ ] **Step 1: Add a failing paused-effect regression if not already covered by Task 1.** Reveal Active and Draw with a legal friendly target. Select Active. Assert `ActiveTriggerTarget` is pending and Draw is still revealed. Resolve the target; assert the next `LifeTriggerOrder` session offers only Draw. Include a Raid variant if existing tests do not cover its completion path.

```csharp
Assert.That(state.PendingEffectSession.Kind,
    Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
Assert.That(state.Player(1).RevealedLife.Select(card => card.TopInstanceId),
    Does.Contain(drawId));
CommandResult resolved = Process(state, new PlayerId(1), "target-active",
    new ResolveTriggerTargetCommand(target.Id,
        target.TokenFor("friendly-target")));
Assert.That(resolved.Accepted, Is.True);
Assert.That(state.PendingEffectSession.Kind,
    Is.EqualTo(EffectSessionKind.LifeTriggerOrder));
```

- [ ] **Step 2: Run the new test red, make only the correction it demonstrates, then rerun green.** Use the MatchCore EditMode command from Task 1. Expected: the test fails for the old batch progression and passes with the finished continuation; any new failure is diagnosed at its actual boundary before editing.
- [ ] **Step 3: Run final relevant suites.** Run MatchCore EditMode, Networking PlayMode, and `git diff --check`. Expected: both Unity runs report 0 failures and `git diff --check` reports no errors. Read the XML result counts and logs if a runner exits abnormally.
- [ ] **Step 4: Review the diff against the spec.** Check one-token validation, repeated fresh sessions, delayed continuation after nested effects, Cancel after a completed effect, zero-Life victory, stale commands, and no protocol changes. Commit any test-only correction with `git commit -m "test: cover sequential trigger continuation"` after staging only the touched test files.

## Review Focus

Check `ResolveUntilInput` completion paths for an immediate Trigger, target choice, Raid choice, color declarative effect, and nested When Played effect. Confirm no branch reopens selection before its current Trigger finishes, and no branch completes Trigger Check while an unresolved revealed Trigger remains.
