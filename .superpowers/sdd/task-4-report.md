# Task 4 Report: Action-menu lifecycle and full regression

## Result

Implemented and verified action-menu lifecycle cleanup for stale selections,
recovery, blocked snapshots, new-match reset, presenter disable, and destroy.
The lifecycle regression test covers removal of the selected field card,
`BeginRecovery()`, a snapshot with `PendingDecision`, and
`Presenter.enabled = false`.

## TDD evidence

### RED

Command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks'
```

Result: exit code 1. The Unity result recorded the new test as failed at the
stale-selection assertion:

```text
Expected: False
But was:  True
```

This was the intended RED: after revision 2 removed the selected card, the
action menu remained active.

### GREEN

Command (same focused command):

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks'
```

Result: exit code 0; runner output was `Unity PlayMode tests passed: 312`.
The project runner executed the complete Networking PlayMode assembly despite
the filter argument; the result XML recorded 312 passed and 0 failed.

## Full validation

Command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Result: exit code 0; `Unity PlayMode tests passed: 312` (312 passed, 0
failed).

Command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Result: exit code 0; `Unity EditMode tests passed: 338` (338 passed, 0
failed).

Command:

```powershell
git diff --check
git status --short
```

Result: `git diff --check` emitted no whitespace errors. Git emitted only its
existing LF-to-CRLF conversion warnings for mixed-worktree files. The status
contains the three planned Task 4 files plus pre-existing user/generated
changes; only the three planned files are staged for the Task 4 commit.

## Files changed

- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
  - Hides the menu on `BeginRecovery`, new-match reset, `OnDisable`, and
    `OnDestroy`.
  - Revalidates the selected menu target after accepted snapshots and hides it
    for stale cards, recovery/input blocking, pending decision/effect/trigger,
    and completed matches; otherwise it recomputes the current actions.
- `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
  - Exposes read-only visibility and selected-card state to let the presenter
    safely revalidate and refresh the existing menu.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
  - Adds `FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks` and a
    helper for asserting the menu root.

## Self-review

- No DTO, scene, prefab, state, rule, or dependency changes were made.
- Cleanup is idempotent through the existing `Hide()` implementation.
- Snapshot refresh uses the authoritative latest card state and rebinds the
  existing menu callbacks, preventing stale actions after a valid snapshot.
- The test asserts `activeSelf == false` at every required lifecycle boundary.
- `git diff --check` is clean.

## Concerns

- `RunUnityTests.ps1` currently runs the full selected assembly even when a
  `-TestFilter` is supplied; this made the focused command report 312 tests,
  but the target test was present and passed in that run.
- Unity writes `TestResults-*.xml` and other generated/editor files in this
  worktree. They were preserved and excluded from the scoped commit.
