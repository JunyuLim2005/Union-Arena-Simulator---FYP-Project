# Rock Paper Scissors Turn Order Implementation Plan

> **For agentic workers:** Use inline execution with executing-plans and test-driven-development; preserve work in the user's `new-ui` checkout.

**Goal:** LAN and Online players choose rock/paper/scissors after entering Battle, then the winner chooses Go First or Go Second before hands are dealt. Tutorial retains its fixed opening.

**Architecture:** Keep authenticated seats unchanged. Add an opening duel to the authoritative match state, private per-player projections, append-only command wire values, and an explicit FirstPlayer. Existing snapshots, command processing, reconnect recovery and the room's shared LAN/Online path carry the new flow. A dedicated presentation component renders the opening modal from snapshots.

**Tech Stack:** Unity 6000.3.9f1, C#, existing MatchCore/Networking assemblies, TMP/UGUI, NUnit Unity test runner.

## Global constraints

- Modify only new-ui; retain main and existing scene layouts.
- CreateForNetwork opts into RPS; Create/CreateOrdered and Tutorial retain fixed Player 0 openings.
- Reveal no hand before turn order selection and no opponent throw before both players lock.
- Ties increment the round; previous-round commands, duplicate choices and non-winner order choices are rejected.
- Two valid simultaneous submissions from the same revision must both succeed within their round.
- Existing reconnect pause and recovery snapshots remain authoritative; UI disable/enable must retain the current opening stage.
- No commits, merge or push are requested; retain reviewable working changes.

## Tasks

- [x] Add a failing opening-hand regression against the network creation entry point, run it, then implement opening state, commands and engine. Add behavioral coverage for all nine throws, ties, privacy, duplicate/stale actions, winner selection, and either seat starting.
- [x] Integrate FirstPlayer into mulligan order, starting AP and first-turn draw. Preserve fixed-opening tests and Tutorial behavior. Include opening state in clone/commit and invariants.
- [x] Map the two new commands and private opening snapshots through the existing strict DTO mapper. Validate round, enum and privacy consistency. Wire the shared LAN/Online room factory to CreateForNetwork. Verify round trips and coordinator behavior.
- [x] Add a modern opening modal with three choice buttons, confirmation, waiting, revealed results, and winner-only Go First/Go Second. Bind through the existing input adapter and presenter; block gameplay at the domain and input layers until setup completes. Preserve disconnect/reconnect and lifecycle behavior.
- [x] Run focused EditMode and PlayMode regressions, inspect rendered opening states at 1080p/720p, review the final diff, and record evidence below.

## Verification and ledger

Use `tmp/new-ui-run.ps1 -RunName <name> -TestFilter <fixture> [-Platform PlayMode]` for Unity verification. Evidence remains in tmp/new-ui. Back up scene/settings hashes before testing and restore only tool-caused unrelated mutations.

Ruling: use an explicit network setup factory to preserve Tutorial, local development fixtures and existing deterministic setup behavior. Keep the existing host-trusted authority model; private choices are excluded from opponent snapshots.

- `opening-red.xml`: expected failure before the pre-deal network factory existed.
- `opening-domain-green.xml`: 75/75 passed (opening matrix, existing setup, privacy and command-coverage checks).
- `opening-wire-red.xml`: 28 passed, expected missing-panel failure before UI implementation.
- `opening-network-ui.xml`: 250/250 passed (network DTO corpus, coordinator, room bootstrap and initial UI behavior). The canonical PlayMode report is updated with all 25 command round-trips; its original report is backed up under `tmp/new-ui/opening-baseline`.
- Independent requesting-code-review audit identified recovery of lost submissions, sticky modal hiding, impossible double-lock snapshots and the authored controller outside Canvas. `opening-review-red.xml` reproduced four failures and `opening-canvas-red.xml` reproduced the scene integration failure; fixes are in place for final verification.
- Opening choice, locked, tie, winner and loser previews were inspected at 1920x1080 and 1280x720 under `tmp/new-ui/opening-duel`.
- `opening-final-editor.xml`: 749/749 passed, including all MatchCore tests, Tutorial rules, the real Battle controller/Canvas regression and production build verifier checks.
- `opening-final-runtime.xml`: 666/666 passed, including all 25 command round-trips, coordinator, room bootstrap, Battle Presenter, Tutorial host/full flow/overlay, and all opening UI recovery/lifecycle regressions. The canonical report now contains this final run.
- `opening-final-previews.log`: exit 0, no compiler/cleanup exceptions. Final images use the actual authored Battle Presenter and recovery snapshots, including hidden legacy hand placeholders.
- Independent review follow-up found no unresolved material issues after synchronizing the panel's enabled state with its owning presenter.
- Final cleanup restored only test-generated Battle geometry/font cache/project ordering. Every UA scene matches the baseline byte hash, project settings are unchanged, main remains `026c91a6976e817fd357bfc9262b5e66d48938b3`, and `git diff --check` passes.
- Validation is automated and local; no manual two-device LAN/Online session was performed.
