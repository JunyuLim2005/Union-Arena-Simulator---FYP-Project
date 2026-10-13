# Starred Card Rules and Trigger Arbitration Design

## Goal

Fix two Union Arena match regressions:

1. Alternate-art printings such as `UA44BT/EVA-1-085R★` must execute the same card rules as `UA44BT/EVA-1-085R`, including its When Played effect.
2. When Player 1 has a pending Attack End effect and Player 0 receives an Active Trigger decision, Player 0 must receive the trigger panel. Player 1 must stop showing an actionable Attack End panel and wait until the trigger finishes. Attack End processing then resumes normally.

## Card Rule Identity

Card definitions and snapshots keep their complete printed `CardId`, including trailing `★` characters, so alternate artwork remains distinguishable.

Rule lookup uses two steps:

1. Try the complete `CardId` exactly.
2. If no rule exists, remove trailing `★` characters and try the resulting base printing ID.

The fallback belongs in the shared EVA rule registry lookup so When Played, Activate Main, attack timing, trigger, keyword, BP, and other rule consumers all receive identical behavior. It must not strip the rarity suffix (`R`, `SR`, and so on), and it must not change deck or snapshot identity.

## Trigger and Attack End Arbitration

The authoritative match state may retain an Attack End queue while a nested life-trigger decision is pending. Only the current pending effect session is actionable.

The required presentation contract is:

- If the pending effect session belongs to Player 0, Player 0 sees its Active Trigger panel even while the Attack End queue remains present.
- Player 1 does not retain an actionable Attack End confirmation while Player 0 owns the pending trigger session.
- Animation deferral must present the latest pending session after the animation completes; it must not restore a stale Attack End dialog.
- After Player 0 resolves or cancels the trigger choice, the domain resumes the preserved Attack End queue and presents its next decision to the correct owner.

Diagnosis will first distinguish whether the broken sequence is produced by the domain state machine, snapshot construction, or presenter reconciliation. The fix will be made at the earliest shared boundary that violates this contract.

## Error Handling and Scope

- Unknown card IDs continue to behave as cards without a registered custom rule.
- A `CardId` containing `★` anywhere except as a trailing alternate-art suffix is not rewritten.
- No timeout, automatic cancellation, or client-side state mutation will be added to escape the stalled match.
- Existing unrelated workspace changes are out of scope.

## Tests

Implementation follows red-green-refactor:

1. Add a domain regression test that plays `UA44BT/EVA-1-085R★` and proves the `eva.085.on-play.option` session opens, while the card retains its starred definition ID.
2. Add the smallest end-to-end state/presentation regression that reproduces Player 1 Attack End plus Player 0 Active Trigger. Assert that the Player 0 trigger session is visible/actionable, Player 1's stale Attack End dialog is closed, and the Attack End queue resumes after trigger resolution.
3. Run the focused EditMode/PlayMode assemblies, followed by the relevant full Unity test suites.

## Acceptance Criteria

- `UA44BT/EVA-1-085R` and every trailing-star variant execute the same registered rules.
- Player 0 can complete Active Trigger in the reported cross-player sequence.
- Player 1 cannot act on a stale Attack End panel while Player 0 owns the trigger decision.
- Resolving the trigger returns the match to the pending Attack End flow without losing or duplicating an effect.
