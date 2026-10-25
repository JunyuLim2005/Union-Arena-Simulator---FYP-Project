# Task 1 report: atomic target-phase domain command

Status: DONE

Commit: `15330506` — `feat: select a later match phase` (exactly the five implementation/test files listed below).

## Implementation

- Appended `MatchCommandType.SelectPhase`, preserving every existing enum value, and added `SelectPhaseCommand(UAPhase targetPhase)` with its immutable `TargetPhase` property.
- Extracted the existing advance preconditions into `ValidateAdvanceRequest`, preserving validation order for both single-step and target-phase advancement.
- Added `UAPhaseEngine.AdvanceTo` using the existing `Advance` transitions. It accepts only later Move/Main/Attack/End targets, stops for required input, preserves Main-exit cleanup, and performs End settlement/turn handoff when End is selected.
- Added processor dispatch for the new command and reused `PhaseAdvanced` events with the existing before/after phase payload. The processor's deep-clone/commit transaction keeps the whole jump within one revision.
- Added the exact requested tests (11 cases) covering target selection, Main cleanup, End handoff, hand-limit interruption, invalid targets without mutation, pending ExtraDraw rejection, and one-revision/event behavior.

## Files

1. `Assets/Script/Network/Domain/Commands/MatchCommand.cs`
2. `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`
3. `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
4. `Assets/Tests/EditMode/PhaseProgressionTests.cs`
5. `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`

Work remained in the existing checkout on `codex/public-network`. No branch or worktree was created. Only the five files above are included in the implementation commit.

## TDD evidence

### RED

Only the two test files were changed before RED. Production code was untouched until the missing-feature compiler diagnostics were observed.

Exact command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

The initial sandbox run could not initialize Unity licensing, so it was stopped and the same command was rerun outside the sandbox. This startup-only attempt is not counted as RED. Startup log: `Logs/UnityTests-EditMode-20261023T223733310Z.log`.

Actual RED run: process exit code **1**. No stdout was emitted by the runner because it exits immediately on Unity's nonzero code. Diagnostic output in `Logs/UnityTests-EditMode-20261023T223941255Z.log`:

```text
Assets\Tests\EditMode\MatchCommandProcessorTests.cs(27,41): error CS0246: The type or namespace name 'SelectPhaseCommand' could not be found (are you missing a using directive or an assembly reference?)
Assets\Tests\EditMode\PhaseProgressionTests.cs(145,55): error CS0117: 'UAPhaseEngine' does not contain a definition for 'AdvanceTo'
Assets\Tests\EditMode\PhaseProgressionTests.cs(164,55): error CS0117: 'UAPhaseEngine' does not contain a definition for 'AdvanceTo'
Assets\Tests\EditMode\PhaseProgressionTests.cs(179,55): error CS0117: 'UAPhaseEngine' does not contain a definition for 'AdvanceTo'
Assets\Tests\EditMode\PhaseProgressionTests.cs(203,55): error CS0117: 'UAPhaseEngine' does not contain a definition for 'AdvanceTo'
Assets\Tests\EditMode\PhaseProgressionTests.cs(223,55): error CS0117: 'UAPhaseEngine' does not contain a definition for 'AdvanceTo'
Assets\Tests\EditMode\PhaseProgressionTests.cs(236,55): error CS0117: 'UAPhaseEngine' does not contain a definition for 'AdvanceTo'
Scripts have compiler errors.
Exiting without the bug reporter. Application will terminate with return code 1
```

Expected reason confirmed: both newly specified production interfaces were missing, rather than an unrelated compilation or test failure.

### GREEN

After adding only the specified production implementation, the exact same command ran outside the sandbox:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Exit code: **0**.

Exact stdout:

```text
Unity EditMode tests passed: 564
```

Log: `Logs/UnityTests-EditMode-20261023T224130320Z.log`.

`TestResults-EditMode.xml` reports `result="Passed" total="564" passed="564" failed="0" inconclusive="0" skipped="0"`. All 11 new cases are present and Passed. Existing single-step phase tests also passed within this assembly run.

Whitespace validation:

```powershell
git diff --check -- 'Assets/Tests/EditMode/PhaseProgressionTests.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs' 'Assets/Script/Network/Domain/Commands/MatchCommand.cs' 'Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs'
```

Exit code **0**, no output.

## Self-review

- Compared the final production diff against the brief: shared rejection precedence, forward-order mapping, interruption handling, End settlement, dispatch placement, and event payload match the specification.
- Verified the phase switch and its side effects were reused without duplication.
- Verified the command-type append leaves existing numeric values intact.
- Verified the test result contains all requested new cases and the whole MatchCore assembly passes.
- Reviewed the staged file list before committing; unrelated user changes and generated test results are excluded.

## Concerns

No implementation concerns. Unity test startup required sandbox escalation for licensing. The completed RED runner lingered waiting for helper process shutdown; its missing-feature diagnostics were captured before any production edits, and its eventual exit code was 1. GREEN completed normally with exit code 0.

Pre-existing changes in `.plastic/*`, `.vscode/settings.json`, `Assets/Scenes/UA/UA Battle Zone.unity`, the NotoSansJP SDF font asset, `FYP.slnx`, and `TestResults-PlayMode.xml` were preserved and left unstaged. The regenerated `TestResults-EditMode.xml` is also left unstaged. The report itself is not included in the five-file implementation commit.
