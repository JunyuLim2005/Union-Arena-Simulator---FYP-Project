# Battle Card Drag Preview Implementation Plan

**Goal:** On new-ui, local Battle cards follow the pointer during a permitted hand play or field move, without changing authoritative state or hand layout before a drop is accepted.

**Architecture:** Keep UAPresentedCardIntentRelay as the pointer entry point and UAFieldSlot/UAInputCommandAdapter as the existing drop-command path. Add one canvas-owned UACardDragPreview which copies only the currently visible Image, tracks the grab offset in canvas coordinates, preserves source layout/alpha/raycast state, and cleans up on release, rejection, disable, recovery or rebinding. Add a shared input eligibility query for local hand/Main and controlled field/Move only.

**Constraints:** Preserve previous uncommitted RPS work; do not change scenes, Deck Builder or transport commands. No preview or hidden-art resolution for opponent cards, life/deck or read-only inspection. A cancelled native drag must not produce a later drop. Only one pointer owns a canvas preview at a time. No new dependencies or automatic commit.

- [x] Add and run a failing UI regression showing that a local hand drag currently produces no following visual.
- [x] Implement the canvas preview and relay/input integration, then verify mouse/camera/scaling coordinates, layout preservation, pointer ownership, release and cancellation.
- [x] Run focused existing presenter/input/drop/privacy/tutorial regressions, inspect a Unity-rendered drag preview, review the diff and restore only test-generated asset changes.

**Verification:** Use tmp/new-ui-run.ps1 with PlayMode fixture filters; keep evidence in tmp/new-ui. Record results here when complete.

**Results:** Initial missing-preview regression failed as expected (`card-drag-red.xml`), then passed. Independent read-only review found an unbalanced tutorial drag-ended notification on cancellation; six additional lifecycle assertions reproduced it (`card-drag-events-red.xml`) and cleanup was fixed. Full tutorial validation also exposed an artwork-loading compatibility issue; a focused missing-sprite test reproduced it (`card-drag-loading-red.xml`) before removing the unnecessary sprite-ready restriction. Final run: **33/33 PlayMode tests passed**, including four actual tutorial flows and selected existing hover, drop and hidden-card privacy regressions (`card-drag-verified.xml`). Unity rendered both 1920×1080 and 1280×720 examples under `tmp/new-ui/card-drag`; both were visually inspected. Temporary capture code is retained outside Assets only, and no scenes were saved. No commit requested or created.
