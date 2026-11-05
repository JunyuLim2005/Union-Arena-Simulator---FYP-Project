# Battle web blueprint implementation plan

Approved direction: adapt the existing web Battle screen on `new-ui` only. This supersedes the earlier decision to preserve main's Battle geometry. Other scene changes from the previous iteration remain untouched.

Use existing card/zone/panel objects and command controllers. Author a three-column layout: player summaries, symmetric four-row field with hand and controls, card details with recent phase activity. Public zones remain separately accessible for both players. Keep life cards visible and clickable, keep hidden opponent hand identities private, and retain decision selection while minimizing.

- [x] Add focused editor checks for field ordering, three columns, public-zone bindings and repeat application. Verify they expose the old layout.
- [x] Add Battle-only scene authoring, a snapshot-driven HUD, and compact operation panels/status bars. Do not rebuild other scenes or change match/network rules.
- [x] Save only Battle; render populated illustrative previews and panel/minimized states at 1920x1080 and 1280x720. Inspect and correct clipping.
- [x] Run editor layout/binding checks and focused PlayMode zone/selection/animation regressions; review changes and confirm protected scenes unchanged.

Files: `UAApplicationStyleBuilder.cs` delegates Battle layout to `UABattleStyleBuilder.cs`; `UABattleHud.cs` renders accepted public snapshot data; `UABattlePresenter.cs` calls it after accepting a snapshot. Existing geometry parity assertions are replaced by blueprint layout and unchanged-controller/binding contracts because the user explicitly requested moving the Battle layout away from main.

Verification uses `tmp/new-ui-run.ps1`; evidence remains in `tmp/new-ui`. Preserve existing uncommitted work. No merge, branch switch, or push.

Progress: initial layout check failed on the missing central board; both new checks then passed. Final editor run `battle-blueprint-editor-verified.xml` passed all 13 cases, including repeated authoring, binding preservation, scene wiring, English audit and production build invariants. CurrentPhaseText remains the existing bound status component, now in a wide field header; Phase Section retains its tutorial target path. The inactive Tutorial Overlay remains last, with Match Result Modal immediately below it, matching the verifier's explicit hierarchy contract.

Visual review corrected inherited TMP margins, hand layout widths, modal scroll anchors, selected-card opacity and candidate caption sizing. The existing independent reviewer confirmed no outstanding P1/P2 findings in the final field/selection/minimized previews. Other seven scene files match the start-of-turn backups by hash. Preview artwork and counts are illustrative, stored only in memory after saving the production scene.

Final evidence:

- `battle-blueprint-playmode.xml`: 403 of 404 passed, including all collapse, public-zone, animation, HUD and full real Tutorial flow tests. The remaining scene-wiring case still asserted the old vertical footer and opponent AP parent.
- `battle-blueprint-scene-verified.xml`: the remaining scene-wiring case passed after its geometry expectations were updated to the approved horizontal footer and opponent summary. Its command-routing, art, phase and missing-script checks remain intact.
- `battle-blueprint-contracts-passed.xml`: 4/4 final editor checks passed after explicit heading/body font assignments fixed first-pass versus second-pass serialization drift.
- `battle-blueprint-delivery.log`: saved only Battle and rendered field, selection, minimized, effect and public-zone previews at both resolutions. No edit-mode Destroy warnings remain in this final preview run.

The full 404-case PlayMode run and the one-case rerun are separate evidence. No gameplay/network protocol changes or merge to main were made.
