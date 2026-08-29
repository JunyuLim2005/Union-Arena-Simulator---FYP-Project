# Task 1 Report: Stable Attack States and Block-Yes Command

## Implementation summary

- Assigned explicit, append-only integer values to every `AttackStep`, preserving
  `None = 0` through `AttackEnd = 7` and adding the four required attack-flow
  states at 8 through 11.
- Appended `MatchCommandType.BeginBlockSelection` and added the payload-free
  `BeginBlockSelectionCommand`.
- Added stable protocol value `MatchCommandWireType.BeginBlockSelection = 22`.
- Mapped the command in domain-to-wire and wire-to-domain switches, and accepted
  its no-payload wire shape using the existing `AdvancePhase`/`PassBlock` pattern.
- Added stability and serialization round-trip regression tests, including the
  command in the complete supported-command round-trip matrix.

## Files changed

- `Assets/Script/Network/Domain/Model/MatchState.cs`
- `Assets/Script/Network/Domain/Commands/MatchCommand.cs`
- `Assets/Script/Network/Transport/NetworkDtos.cs`
- `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- `Assets/Tests/EditMode/EffectSessionTests.cs`
- `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- `.superpowers/sdd/task-1-report.md`

## RED evidence

The tests were written before production changes. The required commands were
run immediately afterwards:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Exact command output for both invocations was empty; each process returned
exit code `1`. The first EditMode log recorded a successful Unity test-run
exit but no `TestResults-EditMode.xml` was left for the wrapper to read. The
PlayMode log reached the known baseline failures: two `UA44BT/EVA-1-084C`
Addressables-key failures and the destroyed `UAYesNoConfirmationDialog`
order-dependent failure.

The expected RED condition was compilation failure because the tests referenced
the four absent `AttackStep` values, `BeginBlockSelectionCommand`, and
`MatchCommandWireType.BeginBlockSelection`. The Unity runner/result-file fault
prevented a valid compiler diagnostic from being captured, so RED is not
verified by executable evidence.

## GREEN evidence

The same required focused commands were attempted after the implementation.
They again produced no stdout and exited with code `1` before creating fresh
Unity result files. To isolate the runner failure, both suites were invoked
directly with explicit result and log paths:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform EditMode -assemblyNames 'FYP.UA.MatchCore.Tests' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-Task1-EditMode-Green.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\UnityTests-Task1-EditMode-Green.log'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -assemblyNames 'FYP.UA.Networking.Tests' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-Task1-PlayMode-Green.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\UnityTests-Task1-PlayMode-Green.log'
```

Exact output from each direct command (both returned exit code `0`, but neither
created its result XML) was:

```text
unable to open database file
unable to open database file
Failed to delete database file C:/Users/Inori/AppData/Local/Unity/Caches/CurlRequestCache.db
windows exception 0x80000003 at address 0x00007FFB2A153F94
Obtained 20 stack frames
...
0x00007ffb2b6bc501 (Unity) CurlFileCache::Instance
0x00007ffb2b6ba583 (Unity) CurlFileCacheCleanup
0x00007ffb2ac6c699 (Unity) CurlRequestInitialize
0x00007ffb2affc4bc (Unity) UnityMain
```

Thus no fresh GREEN pass count is available. The original focused PlayMode
baseline remains 259/262, with only the three documented unrelated failures.

## Self-review

- Confirmed all prior `AttackStep` values remain their original numeric values
  and the four new states have the exact required values.
- Confirmed the new domain command has no payload fields and is appended rather
  than inserted into `MatchCommandType`.
- Confirmed wire value 21 remains `CancelOptionalChoice`, new value 22 is
  `BeginBlockSelection`, and all three mapper seams are present.
- Confirmed the tests assert the protocol-value boundary and exercise command
  serialization/deserialization.
- `git diff --check` reported no whitespace errors.

## Concerns

Fresh Unity verification is blocked by the external shared Unity Curl cache
database at `C:/Users/Inori/AppData/Local/Unity/Caches/CurlRequestCache.db`.
The failure occurs during Unity startup before test execution/results. I did
not alter that user-profile cache. The test runner also deleted the two tracked
default `TestResults-*.xml` files; I restored exactly those two files from
`HEAD`.

## Commit

`feat: add authoritative block decision protocol` (final SHA recorded in the
task delivery message).
