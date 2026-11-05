# Task 1 report — Ordered Match Setup and Fixed EVA Deck Order

Status: DONE (implementation, verification, and Unity metadata complete; runner environment caveat documented below).

Commit: `8d1029b4` — `feat: add deterministic EVA tutorial setup`

Base: `aa601b6a`. Worked in-place on `codex/public-network`; no branch/worktree changes.

## Implementation

- Added `MatchSetupEngine.CreateOrdered(string, EvaRedDeckDefinition, EvaRedDeckDefinition, int)`.
- Existing `Create` delegates to private `CreateCore(..., shuffle: true)`; ordered setup delegates with `shuffle: false`. Only the original two initial shuffle calls are conditional. Existing argument validation, instance creation, dealing, pending mulligans, and redraw behavior remain unchanged.
- Added `UATutorialDeckOrder.CreatePlayerZero` and `CreatePlayerOne`, with all eleven public EVA card-ID constants and both exact 16-card prefixes from the brief, including the literal star in `UA44BT/EVA-1-080SR★`.
- Arrangement copies the source occurrences, removes one exact ordinal match for each prefix occurrence, appends the untouched remainder in source order, requires 50 cards, and uses the existing canonicalizer/catalog. Null source and missing required cards throw the specified exceptions.
- Added the two requested tests. The exact-zone test additionally verifies player one's opening hand, Life, and two top-deck cards, covering both complete prefixes through the real setup/mulligan flow.

## Committed files

1. `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`
2. `Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs`
3. `Assets/Tests/EditMode/UATutorialDeckOrderTests.cs`
4. `Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs.meta`
5. `Assets/Tests/EditMode/UATutorialDeckOrderTests.cs.meta`

The parent explicitly authorized the two adjacent Unity `.cs.meta` companions after confirming this repository tracks them. No other generated metadata was committed.

## TDD RED evidence

Read and followed `C:/Users/Inori/.codex/skills/test-driven-development/SKILL.md`. Wrote both test methods before any production changes.

Required command:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
```

The initial sandbox run stalled at licensing initialization (`Logs/UnityTests-EditMode-20261029T050305811Z.log`). It was bounded/stopped, and its initially clean result XML was restored. An orphaned PowerShell process was identified by its exact test-runner command line (PID 1824) and stopped; no unrelated Unity process was killed.

Retried the same runner through the native executable outside the sandbox:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

`Logs/UnityTests-EditMode-20261029T050503056Z.log` records:

- CS0117: `MatchSetupEngine` does not contain `CreateOrdered`.
- CS0103: `UATutorialDeckOrder` does not exist in the current context.
- The consequent unresolved-array-type CS0030.
- `Scripts have compiler errors.`
- `Application will terminate with return code 1`.

The process wrapper did not finish promptly after the logged failure, so it was stopped and XML restored before GREEN. RED is the missing APIs specified by the brief, rather than a test assertion failure; no production code was added until these compiler diagnostics were observed.

## GREEN evidence and exact commands

After the production implementation, ran the required native child command above using the native Windows PowerShell executable as the command host. Wrapped each run in `try/finally` with `[System.IO.File]::ReadAllBytes` / `WriteAllBytes` to preserve the pre-existing tracked XML.

First GREEN: `Logs/UnityTests-EditMode-20261029T050746291Z.log`.

- Unity completed all 575 tests: passed 575, failed 0, skipped 0.
- Unity log: `Test run completed. Exiting with code 0 (Ok). Run completed.`
- The unchanged PowerShell runner exited 1 afterward because PowerShell 5's default `Get-Content` encoding misdecoded UTF-8 Japanese card-ID test names and failed the XML cast. This was a wrapper error after successful tests, not a MatchCore failure.

Final GREEN used the same unchanged runner in a native Windows PowerShell host with UTF-8 scoped to that host:

```powershell
$ErrorActionPreference = 'Stop'
$PSDefaultParameterValues['Get-Content:Encoding'] = 'UTF8'
$taskResultPath = Join-Path (Get-Location) 'TestResults-EditMode.xml'
$taskResultBytes = [System.IO.File]::ReadAllBytes($taskResultPath)
try {
    & '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
    [xml]$taskResults = Get-Content -Raw $taskResultPath
    Write-Output ('RESULT: total={0}, passed={1}, failed={2}' -f $taskResults.'test-run'.total,$taskResults.'test-run'.passed,$taskResults.'test-run'.failed)
    $taskResults.SelectNodes('//test-case[contains(@fullname,"UATutorialDeckOrderTests")]') | ForEach-Object {
        Write-Output ('{0}: {1}' -f $_.name,$_.result)
    }
} finally {
    [System.IO.File]::WriteAllBytes($taskResultPath, $taskResultBytes)
    Write-Output ('XML restored byte-identically: ' + [System.Linq.Enumerable]::SequenceEqual([byte[]]$taskResultBytes,[byte[]][System.IO.File]::ReadAllBytes($taskResultPath)))
}
```

Host: `C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe`, outside the sandbox for licensing access. Final log: `Logs/UnityTests-EditMode-20261029T050910582Z.log`.

Final command exit: **0**. Output:

```text
Unity EditMode tests passed: 575
RESULT: total=575, passed=575, failed=0
OrderedSetupDealsExactTutorialZones: Passed
TutorialOrderPreservesExactSourceMultiset: Passed
XML restored byte-identically: True
```

`git diff --quiet -- TestResults-EditMode.xml` returned 0 immediately before staging/commit. The XML was never staged. `git diff --cached --check` passed before commit; staged contents were exactly the five listed Task 1 files.

## Self-review

- Compared production changes to the brief: signatures, exact constants/prefixes, ordinal extraction, null/missing-card/size checks, stable remainder, canonicalization, and initial-shuffle seam match.
- Reviewed the `MatchSetupEngine` diff: no validation/deal/mulligan logic changes, and existing public `Create` signature is preserved.
- Full MatchCore assembly verification includes existing shuffle-seed and mulligan regression tests, with all 575 cases passing.
- Both new tests pass, both players' full tutorial prefixes are verified, and the exact 50-card source multiset is retained.
- No unrelated code, scene, asset, shared runner, or protected workflow-bookkeeping edits were staged or committed.

## Concerns and remaining state

- The stock Windows PowerShell 5 runner needs UTF-8 decoding for this suite's Japanese names. This task deliberately leaves the shared runner unchanged; the scoped UTF-8 command resolves verification without changing task scope.
- Unity compilation logs include existing unused-event warnings in PlayMode presenter tests; they are outside Task 1.
- Unity generated `Assets/Script/Network/Domain/Tutorial.meta` for the new folder. It remains untracked, as the parent specifically allowed only the two adjacent `.cs.meta` files and prohibited other generated metadata in this commit.
- The two tests requested in the brief verify successful deterministic setup and multiset preservation. Negative validation branches and remainder/hash properties were reviewed against the exact required implementation rather than expanded into additional tests.
- `.superpowers/sdd/progress.md` and `.superpowers/sdd/task-1-brief.md` retain their pre-existing working changes. This report is intentionally uncommitted workflow bookkeeping.

## Follow-up: Unity folder metadata

The parent subsequently confirmed that this repository tracks Unity folder metadata and explicitly requested the remaining generated folder companion. Added `Assets/Script/Network/Domain/Tutorial.meta` in separate commit `02bce9c1` — `chore: track EVA tutorial folder metadata`. The implementation commit `8d1029b4` was not amended.

`git diff --cached --check` passed before this follow-up commit. No C# changed, so no additional Unity run was needed. The earlier note that `Tutorial.meta` remains untracked is superseded by this follow-up.

After the metadata commit, `git status --short` showed exactly:

```text
 M .superpowers/sdd/progress.md
 M .superpowers/sdd/task-1-brief.md
 M .superpowers/sdd/task-1-report.md
```

All Task 1 code and required Unity metadata are committed. Only the three designated workflow files remain modified.
