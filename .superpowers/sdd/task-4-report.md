# Task 4 — whole-project English UI audit

## Scope and implementation

Worked directly in `C:\Users\Inori\Unity\FYP`, on `codex/public-network`, starting at `6aa99e52` (`fix: stretch creating overlay and restore lobby back`). No worktree or branch switch.

Only intended source change: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`.

- Renamed the full-runtime CJK audit to `AllRuntimeSceneUiCopyIsEnglishExceptCardEffectBodies`.
- Removed the Online Lobby skip from both the CJK and sentence-case audits.
- Removed the obsolete Chinese-font and Chinese-copy/exempt-scene requirements.
- Added `OnlineLobbyUsesRequiredEnglishCopy`, asserting all eleven required English labels and absence of CJK/Hiragana/Katakana in the Online Lobby UI strings.
- Retained exactly the existing Battle and Deck Builder effect-body scene/path exclusions, including the serialized ownership tests. No broader exemption was introduced.
- Initial RED exposed the sentence-case rule rejecting the proper noun `Relay`. With controller approval, allowed only that exact proper noun in the helper and added the focused sentence case `Setting up the online session and Relay connection.`. Production copy remains unchanged.

Protected pre-existing state was preserved: `.superpowers` scratch/reports, Addressables settings and deleted `link.xml`/`.meta`, Battle/Main Menu/Network Bootstrap scene serialization changes, TestResults, and other user files. No unrelated file is to be staged. This report and XML snapshots are evidence only and are not part of the commit.

## Test-first evidence

Exact initial command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

First sandbox attempt: session `91631`, task-owned Unity PID `29700`, log `Logs/UnityTests-EditMode-20261025T103723466Z.log`. Stalled before tests at `Licensing is not yet initialized`; no valid test result. Elevated read-only process inspection verified executable `D:\Unity\6000.3.9f1\Editor\Unity.exe`, batchmode, exact project/log and MatchCore assembly arguments. Only that verified process was stopped, using identity guards and `Stop-Process -Id 29700 -Force`; wrapper returned exit `1`. The Hub helper was untouched. This is a startup failure, not RED evidence.

Retried the exact command elevated for Unity licensing. Session `92025`, actual runner exit `1`; fresh XML total `563`, passed `562`, failed `1`, skipped `0`, duration `10.4395731` seconds. Log: `Logs/UnityTests-EditMode-20261025T103855384Z.log`, normal shutdown. XML snapshot: `.superpowers/sdd/task-4-red-MatchCore-EditMode.xml`.

The single valid RED was `FYP.UA.Tests.EditMode.UAEnglishUiAuditTests.EveryActualSceneOwnedUiStringUsesSentenceCase`:

```text
Assets/Scenes/UA/UA Online Lobby.unity:
Canvas/Creating room overlay/Modal/Message:
Setting up the online session and Relay connection.
Please wait. Do not close the game.
Expected: <empty>
```

The required-English-copy and no-CJK scene audits passed on their first real run because Tasks 1–3 already generated the final English scenes. No Chinese-content RED is claimed or fabricated. The valid failure concerned the existing helper's proper-noun handling; it was fixed narrowly in the test utility before final verification.

## Authoritative rebuilds with waited process exits

The known asynchronous `RunUnityEditor.ps1` wrapper was not used as completion evidence. Both commands used the authoritative methods and equivalent batch flags, with explicit `Start-Process -Wait -PassThru -WindowStyle Hidden`, elevated for licensing. Exact commands:

```powershell
$task4BuildProcess = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -executeMethod FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.BuildTwiceAndValidate -quit -logFile C:\Users\Inori\Unity\FYP\Logs\Task4-DownloadBootstrap-TwiceBuild.log' -Wait -PassThru -WindowStyle Hidden
Write-Output "Task 4 Download builder waited exit: $($task4BuildProcess.ExitCode)"
exit $task4BuildProcess.ExitCode
```

Session `47898`, actual exit `0`, stdout `Task 4 Download builder waited exit: 0`. Log contains two `Card Content Bootstrap scene and Build Settings built.` messages (lines 447 and 476), followed by successful shutdown/return code 0. The method validates comparison-scene preservation, generated components/references/missing scripts and exact Build Settings order.

```powershell
$task4BuildProcess = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -executeMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate -quit -logFile C:\Users\Inori\Unity\FYP\Logs\Task4-OnlineLobby-TwiceBuild.log' -Wait -PassThru -WindowStyle Hidden
Write-Output "Task 4 Online Lobby builder waited exit: $($task4BuildProcess.ExitCode)"
exit $task4BuildProcess.ExitCode
```

Session `16638`, actual exit `0`, stdout `Task 4 Online Lobby builder waited exit: 0`. Log contains two build messages (lines 453 and 486) and `UA Online Lobby repeated build and validation passed.` (line 498), followed by successful shutdown/return code 0. This method compares first/second scene bytes, validates serialized roots/references, and checks all six expected scenes are enabled in exact order.

Before/after authoritative builds, SHA256 values were unchanged:

| File | SHA256 |
| --- | --- |
| Comparison Download Bootstrap | `7A36F0AFE4B5832F16641BC625F132715EAC6FD1B74A7BEB446A81D684D93758` |
| Download Bootstrap UI Link | `FA32656CDDA51010BEA05CBF9C62ACAEA39EE02C447D4FB1D651BE049F846DC1` |
| Online Lobby | `E8D46249C9393A602C5443EC41D72FE919F7EAA69C8D87E0EF280C8E0085872E` |
| EditorBuildSettings | `54E96D140450EFF8A5E317E1EEF99BD8CB227344D5590AEC62BEC95A122B1C18` |

Both target scenes and `ProjectSettings/EditorBuildSettings.asset` have no Git diff. Download scene hash identity with the initial generated scene also confirms its twice-build output is unchanged. No production scene hand edits were made.

## Final verification

All suite commands below ran elevated for licensing, with `Tools/RunUnityTests.ps1` using `Start-Process -Wait -PassThru -WindowStyle Hidden` internally. The project was never tested concurrently in multiple Unity Editors.

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Session `55785`: fresh XML `Passed`, total/passed `350/350`, failed/skipped `0/0`, duration `38.03386` seconds. Log `Logs/UnityTests-EditMode-20261025T104113443Z.log` completed normal shutdown. Snapshot `.superpowers/sdd/task-4-final-CardContent-EditMode.xml`. Elevated process inspection confirmed no test Editor and no project lock. The tool session still reported running after completion; subsequent elevated inventory showed no corresponding CardContent PowerShell wrapper either. Thus no actual runner exit/stdout is asserted for this one session. No user/Hub process was terminated. Controller accepted the completed XML, shutdown and absent process/lock evidence and instructed continuation.

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Session `76790`, actual exit `0`, stdout `Unity EditMode tests passed: 564`. XML `Passed`, total/passed `564/564`, failed/skipped `0/0`, duration `10.0460286` seconds. Log `Logs/UnityTests-EditMode-20261025T104302991Z.log`; snapshot `.superpowers/sdd/task-4-final-MatchCore-EditMode.xml`. All strengthened English/sentence-case/required-label tests and the focused Relay case passed. This is the GREEN after the valid audit-helper RED.

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Session `10282`, actual runner exit `1`. Fresh XML total `125`, passed `123`, failed `2`, skipped `0`, duration `76.3322893` seconds. Log `Logs/UnityTests-EditMode-20261025T104336702Z.log`, normal shutdown; snapshot `.superpowers/sdd/task-4-final-Editor-EditMode.xml`. Exactly the authorized two baseline failures remain:

- `FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleSceneMatchesLocalMainExceptUiText`
- `FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleWiringPassPreservesAuthoredLocalMainUi`

Both compare authored geometry and report expected anchored position `{x: 0, y: -37}` versus actual `{x: 7, y: -70}`. No Task 4 failure was introduced. Online Lobby structure, English copy, modal/reference verification and idempotency checks pass. The suite regenerated unrelated scenes/settings/font serialization; those changes were preserved unstaged as directed.

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Session `42906`, actual runner exit `1`. XML total `53`, passed `48`, failed `2`, skipped `3`, duration `6.7892775` seconds. Log `Logs/UnityTests-PlayMode-20261025T104530551Z.log`, normal shutdown; snapshot `.superpowers/sdd/task-4-final-CardContent-PlayMode.xml`. Exactly the authorized two navigation baseline failures remain:

- `FYP.CardContent.Tests.PlayMode.CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(Ready)`
- `FYP.CardContent.Tests.PlayMode.CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(ReadyWithOldVersion)`

Both expect `UA Network Bootstrap` but the actual configured destination is `UA Main Menu`. Counts and failure identities match the accepted Task 1 baseline; no unrelated navigation changes were made.

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Recovered completed evidence after the implementer's usage limit: `TestResults-PlayMode.xml` is `Passed`, total/passed `919/919`, failed/skipped `0/0`, duration `302.5255146` seconds, end time `2026-10-25 10:51:32Z`. Log `Logs/UnityTests-PlayMode-20261025T104611076Z.log` confirms `Test run completed. Exiting with code 0 (Ok). Run completed.` and normal shutdown. No live Unity Editor process or `Temp/UnityLockfile` remains. The recovered tool session's wrapper exit/stdout was not available; the XML and Unity's logged exit code are the completion evidence. No broad suites were rerun during recovery.

The brief's expectation that all five commands exit zero was not met: the Editor and CardContent PlayMode suites retain the four accepted baseline failures listed above, and CardContent PlayMode has three skipped tests. No claim of an entirely green five-suite run is made. CardContent EditMode has completed XML/shutdown evidence but no captured wrapper exit, as explained above.

## Final checks and self-review

Recovery re-read the exact brief, entire audit source, source diff, all six RED/final XML roots, failure identities and completed builder/Networking logs. Both Online Lobby skips are removed; all eleven labels and no-CJK coverage are present. `UiStrings` still exempts only the exact Battle and Deck Builder effect-body scene/path pairs, with their ownership checks retained. The only new sentence-case proper noun is the case-sensitive exact word `Relay`; no entire sentence, scene, arbitrary capitalized word or CJK exemption was added. No additional source change was needed during recovery.

Fresh lightweight checks:

- The brief's forbidden-copy `rg` over the two target scenes produced no matches, exit `1` (the expected no-match result).
- `git diff --check` scoped to the audit test, both target scenes and `ProjectSettings/EditorBuildSettings.asset` returned `0` with no errors.
- `git diff --exit-code HEAD` for both target scenes and `ProjectSettings/EditorBuildSettings.asset` returned `0`, confirming identity to the starting commit. All four recorded SHA256 values above were independently rechecked and match.
- `git status --short`, `git diff --stat` and the initially empty index were inspected. The source diff is limited to the requested audit changes (17 insertions, 26 deletions). All unrelated working-tree drift is preserved and excluded from staging.

Commit scope: only `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`, subject `test: enforce English runtime UI copy`. The generated target scenes need no commit because the authoritative rebuilds reproduced the existing bytes. This report remains an unstaged evidence artifact.

Created commit `01204d1f` (`test: enforce English runtime UI copy`), containing exactly one file with 17 insertions and 26 deletions. The initial sandbox staging attempt was denied writing `.git/index.lock`; elevated staging and commit both succeeded. Post-commit inspection confirmed the index is empty, the audit source and target scenes/Build Settings have no residual diff, and protected unrelated drift remains unstaged.

## Manual acceptance boundary

Automated: English scene audit, Download presentation tests, Online session/UI tests, builder idempotency and serialized-reference validation passed. This statement is limited to the relevant checks; the accepted unrelated failures and skipped tests are recorded above.

Manual Player check still required: create a public room against the development UGS environment, observe the blocking modal, then confirm success and forced-failure recovery. No live UGS Dashboard, dual-public-network Player, or manual Player acceptance was performed or claimed.
