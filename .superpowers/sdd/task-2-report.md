# Task 2 report: target-phase wire protocol and input adapter

Status: DONE.

Commit: `165fbd4a02f81a1783e4d241d25d3fc0331f77c9` — `feat: transport selected match phase`.

Base: `15330506fe77e8f188669fe6a9fa93155b6ace20`; existing branch `codex/public-network`. No branch or worktree was created.

## Implementation

- Appended `MatchCommandWireType.SelectPhase = 23`, retaining all wire values 1–22.
- Appended nullable `TargetPhase` with JSON name `targetPhase`, order 16, and null omission. Existing field order is unchanged.
- Added serialization, reconstruction, and payload validation for `SelectPhaseCommand`. Validation requires a defined `UAPhase` other than Start or Draw before nullable-value access.
- Exposed `UAInputCommandAdapter.CurrentSnapshot` as a getter and added `RequestSelectPhase(UAPhase)` through the existing `Emit` path. `RequestAdvancePhase()` and its callers are unchanged.
- Added the exact append-only/Main round-trip and single-command/Attack input tests requested by the brief, included Attack in the existing every-command field comparer, and added four trust-boundary rejection cases (missing, Start, Draw, undefined 999). The existing adapter canonical-state test also asserts snapshot identity.
- Used test-driven-development and ponytail skills: test edits and observed missing-feature failure preceded all production edits; no helper abstractions, dependencies, or unrelated changes were added.

## Task files

1. `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
2. `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
3. `Assets/Script/Network/Transport/NetworkDtos.cs`
4. `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
5. `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`

Exactly these five files are committed (83 insertions, 1 deletion). This report is task scratch and is excluded.

## Exact TDD evidence

### RED

Before production edits, only the two Task 2 test files were changed. The exact requested command ran using the previously approved external Unity workflow, because Task 1 had already established that sandbox licensing cannot initialize:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Log: `Logs/UnityTests-PlayMode-20261023T224559456Z.log`.

Expected missing-feature compiler output:

```text
Assets\Tests\PlayMode\NetworkDtoRoundTripTests.cs(85,51): error CS0117: 'MatchCommandWireType' does not contain a definition for 'SelectPhase'
Assets\Tests\PlayMode\NetworkDtoRoundTripTests.cs(111,61): error CS0117: 'MatchCommandWireType' does not contain a definition for 'SelectPhase'
Assets\Tests\PlayMode\UABattlePresenterTests.cs(6108,21): error CS1061: 'UAInputCommandAdapter' does not contain a definition for 'RequestSelectPhase'
Assets\Tests\PlayMode\UABattlePresenterTests.cs(6128,33): error CS1061: 'UAInputCommandAdapter' does not contain a definition for 'CurrentSnapshot'
Scripts have compiler errors.
Exiting without the bug reporter. Application will terminate with return code 1
```

The process wrapper initially remained waiting after Unity emitted its exit diagnostics. Before GREEN, an external `Get-Process Unity -ErrorAction SilentlyContinue` confirmed no Unity editor process was still running. No process was terminated. The wrapper subsequently completed with exit code **1**, matching the observed missing-feature diagnostics. No test XML is produced on this compiler failure.

### GREEN

After production edits, the same external command ran:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Log: `Logs/UnityTests-PlayMode-20261023T224720840Z.log`.

Exit code: **0**. Exact stdout:

```text
Unity PlayMode tests passed: 898
```

`TestResults-PlayMode.xml` confirms `result="Passed" total="898" passed="898" failed="0" skipped="0"`. All seven new SelectPhase cases passed:

- `EverySupportedCommandRoundTrips(FYP.UA.MatchCore.SelectPhaseCommand)`
- `SelectPhaseRejectsMissingOrInvalidWireTarget(null)`
- `SelectPhaseRejectsMissingOrInvalidWireTarget(0)`
- `SelectPhaseRejectsMissingOrInvalidWireTarget(5)`
- `SelectPhaseRejectsMissingOrInvalidWireTarget(999)`
- `SelectPhaseUsesAppendOnlyWireValueAndPreservesTarget`
- `InputAdapterSendsOneSelectPhaseCommandWithTarget`

The strengthened `InputAdapterEmitsIntentWithoutMutatingCanonicalState` snapshot-identity assertion also passed.

### Whitespace and commit verification

```powershell
git diff --check -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git add -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git diff --cached --check
git diff --cached --stat
git commit --only -m "feat: transport selected match phase" -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git show --format=fuller --stat HEAD
git diff --cached --name-only
```

All commands exited 0. Both whitespace checks emitted no output. Staged stat and final commit both contain exactly the five Task 2 files; the post-commit staged list is empty. Git index writes used approved external execution because the sandbox makes `.git` read-only.

## Self-review

- Compared the production diff against all interfaces and exact enum/JSON order values in the brief.
- Confirmed deserialization calls payload validation before `TargetPhase.Value`, and shared validation also rejects unsafe outgoing envelopes.
- Confirmed nullable short-circuit validation rejects a missing target without throwing.
- Confirmed new adapter requests use `Emit`, retaining existing input-enabled and sink checks.
- Confirmed the new wire field is omitted for old commands, retaining their serialized shape.
- `git diff --check` over the five Task 2 paths exited 0 with no output before final verification.
- Verified the current branch and empty pre-existing staged list.
- Verified all 898 assembly cases pass, final commit contains exactly the five scoped files, and no unrelated changes were staged.

## Concerns

No implementation concerns identified. Existing obsolete TextMeshPro and unused-event compiler warnings appear in the RED log; they are outside this change.

Pre-existing changes to `.plastic/*`, `.vscode/settings.json`, `Assets/Scenes/UA/UA Battle Zone.unity`, the NotoSansJP SDF font asset, `FYP.slnx`, test-result files, and `.superpowers` scratch files are preserved and remain unstaged. Running the requested runner regenerated `TestResults-PlayMode.xml`; it is excluded from the implementation commit. Unity also marked `ProjectSettings/ProjectSettings.asset` modified during the run; `git diff -- ProjectSettings/ProjectSettings.asset` shows no content diff and only an LF-to-CRLF warning. It was left untouched and unstaged. Temporary InitTestScene files produced by Unity were removed automatically by the completed runner.
