# Task 1 report: Render an independent solid frame

Status: DONE_WITH_CONCERNS

## Implementation

- Replaced the face `Outline` component with a reusable child `Image` named `ActionableOutline`.
- The frame spans the visual with 5-pixel outward offsets, sits at sibling index zero, does not receive raycasts, and uses the required blue/gold colors. `None` or a missing graphic face disables the owned frame.
- Reasserted sibling index zero when reusing the frame. Presenter reconciliation brings its marker children forward between snapshots, so the frame must restore its required ordering when it is re-enabled.
- Updated the PlayMode assertions to verify frame geometry, color, raycast behavior, and reuse across snapshot reconciliation.

## TDD evidence

- RED: the protected `TestResults-PlayMode.xml` currently records 423 total, 422 passed, and 1 failed. The failed case is `MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally`, at the assertion that expects `ActionableOutline` before production code creates it. The task handoff described an earlier RED count of 415 passed / 8 failures; that count does not match the current artifact.
- The first candidate implementation then failed a fresh PlayMode result at the first-child assertion: expected sibling index 0, got 2. Presenter reconciliation moves marker children to the front after the first snapshot; the reused frame previously did not restore its position. This was fixed by restoring the frame's sibling index in `EnsureBorder` on reuse.
- GREEN: not verified after the fix. The prescribed script removes and overwrites `TestResults-PlayMode.xml`, which was explicitly protected, so focused and full assembly runs used temporary result paths under `%TEMP%\FYP-task1-playmode-verification`. Both Unity attempts hit LicensingClient IPC refusal, timed out waiting for `LicenseClient-Inori`, reported licensing initialization failure, and produced no result files. The full-run Unity process was stopped after the licensing failure.

## Verification and self-review

- `rg` boundary check: the component creates only the solid child frame; no `Outline` or `effectDistance` implementation remains in the component.
- `git diff --check`: passed (Git emitted line-ending warnings for unrelated files).
- Reviewed the diff against the brief. Existing presenter state logic is untouched, and only the two requested Task 1 source/test files are included in the implementation commit.

## Files changed

- `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

The required report is saved at `.superpowers/sdd/task-1-report.md` and is not part of the implementation commit.

## Concerns

- GREEN remains unverified because Unity could not initialize licensing. Do not treat this as a passing test run. The fixed code has not yet been rerun successfully.
- The pre-existing RED evidence differs from the failure count in the handoff, as described above.
