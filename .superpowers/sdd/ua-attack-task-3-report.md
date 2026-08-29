# UA Attack Tasks 3 + 4 Report

## Status

Implemented the combined attack progression required by Tasks 3 and 4. Attack
declaration now resolves `When Attacking`, reserves the attacker's selected
Life cards without revealing them, and requires an authoritative defender
decision before blocking. No printed `When Attacking` card effects or Task 5
Impact-reservation reconciliation were added.

## Implementation

- Added the default `EvaRedCardRule.OnWhenAttacking(...)` hook and registry
  dispatch.
- Added validated internal registry composition for focused rule tests. Rules
  are bound to their owning registry so nested sidelining and attack-end
  callbacks do not fall back to `EvaRedRuleRegistry.Shared`.
- Added `UAAttackEngine.AdvancePendingAttack(...)` as the central automatic
  progression owner. Attack declaration rests the attacker, resolves or pauses
  for `When Attacking`, rechecks that the attacker remains in the Front Line,
  then calculates the current `Damage (n)` value.
- Completed declarative effects resume attack progression only after their
  completion is consumed and no chained session remains.
- Post-attack queues are drained only outside an attack or at `AttackEnd`.
  Deferred sidelined effects therefore cannot interrupt initial Life selection,
  and trigger completion uses the same injected registry for attack-end work.
- Initial Life selection stores physical ids in the Host-private reservation;
  it does not remove or reveal Life cards.
- Blocker eligibility is exactly an active Character in the defending Front
  Line. With no eligible blocker, the attack automatically follows the shared
  unblocked path.
- Added defender-owned `BeginBlockSelectionCommand` dispatch. `DeclareBlock`
  is accepted only after Yes enters `SelectingBlocker`; `PassBlock` represents
  both No and Cancel Blocking.
- The shared unblocked path reveals the complete reservation simultaneously and
  begins Trigger Check.
- `BeginBlockSelectionCommand` emits only its existing generic
  `CommandApplied` event. `BlockDeclared` is reserved for an actual selected
  blocker.

## Strict RED -> GREEN Evidence

### Original RED

- `Logs/UnityTests-EditMode-20260829T132335629Z.log`: compiler RED with
  `CS0115` because `EvaRedCardRule.OnWhenAttacking` did not exist.
- Task 3 behavioral RED: 263/267 passed; the four expected failures covered
  attack-time session ordering, the old `AwaitingBlock` jump, attacker removal,
  and post-effect continuation.
- Task 4 behavioral RED: 229/274 passed; the seven new failures showed immediate
  Life reveal and the missing defender decision states.

### Review RED

- `Logs/UnityTests-EditMode-20260829T180622851Z.log`: compiler RED because the
  registry-bound sideline helper did not exist.
- `Logs/UnityTests-EditMode-20260829T180920777Z.log`: the deferred-effect
  regression failed because completion remained in `WhenAttacking` with the
  sidelined effect opened too early.
- `Logs/UnityTests-EditMode-20260829T181016276Z.log`: after gating the early
  drain, the regression reached `AttackEnd` but exposed the remaining Shared
  registry finalization path.
- `Logs/UnityTests-EditMode-20260829T181249988Z.log`: the event regression failed
  because Yes also emitted `BlockDeclared`.

### Final GREEN

Command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Result: `Unity EditMode tests passed: 276` (276/276), recorded in
`Logs/UnityTests-EditMode-20260829T181351036Z.log`.

## Files Changed

- `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- `Assets/Tests/EditMode/AttackResolutionTests.cs`
- `Assets/Tests/EditMode/EffectSessionTests.cs`
- `Assets/Tests/EditMode/EvaRules069To085Tests.cs`
- `Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`
- `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

## Self-review

- Both exact task briefs were re-read and checked against the final diff.
- Legacy tests advance attacks through real commands and shared helpers; no
  production compatibility bypass or manual attack-state progression was
  introduced.
- Wrong-player, rested-blocker, stale, duplicate, early block, No, Cancel, and
  automatic no-block paths preserve the expected authority and mutation rules.
- Reserved Life stays opaque until the unblocked reveal point.
- An independent review found two Important registry/deferral issues and one
  Minor event issue. All three were fixed with RED -> GREEN regressions; the
  follow-up review reported no remaining Critical or Important findings.
- Scoped `git diff --check` reported no whitespace errors; only the repository's
  existing LF-to-CRLF working-copy warnings appeared.
- Unity-generated `link.xml`, `link.xml.meta`, and tracked test-result changes
  were restored. Unrelated dirty `progress.md` and `task-1-brief.md` changes were
  preserved and excluded.

## Concerns

- Task 5 still must reconcile legacy Impact Life selection with the initial
  reservation. The existing Impact path can target a reserved physical Life id;
  that candidate is deliberately avoided by the adapted regression until Task 5
  defines the authoritative adjustment behavior.
- No other Task 3 or Task 4 concern remains after the final test and review pass.

## Commit

This report is included in the commit with subject:
`feat: resolve when attacking before block decision`.
