# Deck Builder Feedback Implementation Plan

**Goal:** Show reliable, consistent popup feedback for Deck Builder operation failures on `new-ui`.

**Architecture:** Reuse `UAYesNoConfirmationDialog.ShowMessage` through one Deck Builder helper. Add an error-returning UA add-card overload and shared deletion overload, check loaded save structure before replacing the working deck, and guard saved-deck list loading. Preserve current public entry points and exact save-validator messages.

**Tech stack:** Unity 6000.3.9f1, C#, uGUI, TextMeshPro, existing NUnit Unity test runner.

**Constraints:** Approved design is `docs/superpowers/specs/2026-11-06-deck-builder-feedback-design.md`. Stay on `new-ui`; preserve all previous uncommitted RPS, card-drag and font work. No Battle Scene changes, no new dependencies, and no commit requested. Test file operations use an isolated temporary folder.

## Task 1 — operation feedback and state protection

- [x] Write `Assets/Script/Editor/Tests/UADeckBuilderFeedbackTests.cs` covering add-card failure reasons, blank save name, unchanged-save feedback, failed dropdown load, malformed/incompatible save data, failed deletion, inaccessible list folder, popup reuse and Close.
- [x] Run `tmp/new-ui-run.ps1 -RunName deck-feedback-red -TestFilter FYP.UA.EditorTests.UADeckBuilderFeedbackTests` and inspect expected failures before implementation.
- [x] In `UADeckManager.cs`, keep `TryAddCard(string)` and delegate it to `TryAddCard(string, out string error)` so the same rules return precise reasons to the UI.
- [x] In `BaseDeckManager.cs`, preserve `DeleteDeck(string)` and add `TryDeleteDeck(string, out string error)`; validate non-null CardIds, nonempty IDs and expected GameType before replacing a loaded deck.
- [x] In `UADeckFileStore.cs`, expose invalid/inaccessible folder errors through the existing list call and keep filesystem exceptions contained in the UI operation boundary.
- [x] In `UADeckBuilderUI.cs`, route player-facing failures through `ShowDeckMessage(title, description)`, reuse the current dialog, avoid resetting name/dirty state on load failure, and only clear after successful deletion. Use `try/finally` around dropdown initialization; do not autoload another deck during a successful Save refresh.
- [x] Re-run focused tests and fix failures.

## Task 2 — verification and visual review

- [x] Run new tests together with `UADeckManagerValidationTests` and the existing save-error/dropdown PlayMode regressions.
- [x] Render the actual Deck Builder with representative errors at 1920×1080 and 1280×720 through a temporary editor-only capture script; inspect text fit, backdrop and Close behavior.
- [x] Request an independent read-only review using the requesting-code-review skill; resolve material findings.
- [x] Remove the temporary capture script from Assets, restore only test-generated collateral from this task's baseline, verify scene hashes and `git diff --check`, and record evidence here.

**Execution:** Continue inline as already requested by the user. No further approval checkpoint is needed for this approved scope.

## Verified results

- Initial regression: `tmp/new-ui/deck-feedback-red.xml` — 12 expected failures and 1 pass before implementation.
- Additional regressions: `deck-feedback-extra-red.xml` — readable validation and failed-autoload identity both failed as expected; `deck-feedback-folder-red.xml` — ancestor obstruction failed before the native directory-creation fix.
- Final EditMode verification: `tmp/new-ui/deck-feedback-verified.xml` — **25/25 passed**, including 19 feedback/state tests and 6 existing official validation tests.
- Existing PlayMode save-popup/dropdown/deletion compatibility: `tmp/new-ui/deck-feedback-runtime.xml` — **3/3 passed**.
- Actual Unity popup renders: `tmp/new-ui/deck-feedback/card-limit-{1920,1280}.png` and `restrictions-{1920,1280}.png`; text-overflow assertions passed, and both resolutions were visually inspected.
- Independent read-only review identified one additional folder-obstruction issue; fixed and reviewed again with no further material findings.
- Temporary capture script removed from Assets; reproducible source retained under tmp. All UA scene hashes and existing font bytes preserved. No commit created.