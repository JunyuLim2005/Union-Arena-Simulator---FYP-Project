# Modern Competitive UI Implementation Plan

The approved interactive reference is the `ua-ui-prototype` produced in this chat. Work proceeds on `new-ui`, based on `026c91a6976e817fd357bfc9262b5e66d48938b3`.

## Goal

Apply the approved dark competitive card-game presentation to the existing Unity application, including menus, deck building, LAN, online rooms, battle, tutorial, settings, loading, and operation panels.

## Architecture

`UAModernTheme` in the existing presentation assembly owns colors, font resources, and UI control styling. `UAApplicationStyleBuilder` in the existing editor assembly applies authored layouts to existing scenes without replacing their controllers or bindings. Existing scene builders finish by applying the same styles. Runtime-generated confirmation and collapse controls use the shared theme when created.

## Constraints

- Continue in the user's existing `new-ui` checkout.
- Keep the existing networking, deck storage, turn processing, card visibility, tutorial targeting, and operation lifecycle.
- Preserve authored battle card, hand, and life geometry and serialized references.
- Display both players' Sideline and Remove Area using their existing public-zone controls.
- Keep card artwork and mask transparency intact.
- Use a 1920 by 1080 reference canvas, screen-size scaling, and existing English interface copy.
- Use local font and sprite assets. Dynamic fonts retain the project's Japanese fallback for card text.
- Reapplying styles must preserve bindings and object counts.

## Steps

- [x] Add focused editor regression checks for palette, menu navigation bindings, three-column deck layout, and repeated application. Run them before implementation and record the expected missing-style failure.
- [x] Implement shared theme resources and styling, the scene authoring pass, and builder integration. Keep existing controls as the interaction entry points.
- [x] Apply the authoring pass to all eight enabled application scenes. Render representative scenes at 1920 by 1080 and 1280 by 720, inspect them, and correct clipping or overlap.
- [x] Run the style checks, existing builder checks, collapse and public-zone interaction tests, and match/network regression checks. Review the final diff against the approved prototype.

## Verification

Use `tmp/new-ui-run.ps1 -RunName <name> -TestFilter <fixture>` for focused editor or play-mode checks. Use `-ExecuteMethod FYP.UA.Editor.UAApplicationStyleBuilder.ApplyAll` to update authored scenes and `-ExecuteMethod FYP.UA.Editor.UAApplicationStyleBuilder.RenderPreviews` for visual inspection. Test and render evidence stays under `tmp/new-ui/`.

## Progress

Initial inspection found a clean tracked worktree on `new-ui`. The existing battle geometry parity checks remain applicable because the battle card, hand, and life layout is preserved. Main menu, deck builder, LAN, and online lobby layouts receive scene-specific changes.

The initial three style checks failed before the authoring pass existed, then passed after implementation. A fourth regression check exposed modal input blockers being repainted; styling now preserves their `Transition.None` behavior, and authored tutorial blockers are restored explicitly.

The first full EditMode run reported 1163 passed and 13 failed out of 1176. The failures concerned changed UI copy, child order, and stale overlay/header state; focused verification follows those repairs. Core gameplay checks and battle geometry parity passed in that run.

Visual review at both target resolutions found and corrected online table header overlap, deck count overlap, and narrow card-effect text. Card details now place artwork above a full-width scrollable description with reset text margins. An independent review confirmed all three findings resolved. Rendered deck/room examples use in-memory sample content, not live matchmaking data.

Final focused verification:

- `final-editor-regressions.xml`: 34/36 passed initially. The remaining title-coordinate assertion was updated for the approved layout; the project verifier required current command round-trip execution evidence.
- `final-playmode.xml`: 103/103 passed, including collapse/restore, retained selection, read-only inspection, both players' public zones, online UI, a faulted LAN match, and all 23 concrete command round-trips.
- `final-editor-verifier.xml`: 6/6 passed, covering the remaining two checks and all four style checks. `CurrentProjectPassesEveryCollectedInvariant` passed with the new PlayMode evidence.
- `TestResults-PlayMode.xml` is refreshed from the successful focused runtime run because the existing production verifier reads that exact path. The previous report is backed up in `tmp/new-ui/original-playmode-evidence.xml`.

The full 1176-case suite was not rerun after the targeted fixes; the earlier full run and focused reruns are separate evidence. No merge or push is performed.
