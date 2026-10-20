# Task 2 — Add the audio controller and cue-start hook

## Scope and implementation

Base commit: `a233338192bc0f0401ac1711439f0ec2f78fcb99` on `animation-branch`.

Used the explicitly requested `superpowers:test-driven-development` and `ponytail/full` skills. Read the adjacent Presentation implementation, test assembly definition, friend-assembly declaration, and animation tests. Presentation types are in the global namespace; tests use `FYP.UA.Networking.Tests`. No assembly changes or dependencies were necessary.

Added the specified `UABattleAudioController` implementation: separate 2D looping BGM and one-shot SFX sources, default volumes 0.25 and 0.8, BGM start on enable and both sources stopped on disable, Draw/Entry mappings, direct card-play method, and resettable task-scoped counters. The test configuration and observability members are the ones explicitly required by the brief.

Added `UACombatPreparedSequence.CueStarted`, cleared it in both completion/cancellation cleanup paths, appended optional `onCueStarted` to `Enqueue`, assigned it to the sequence, and invoked it immediately before the cue switch. No switch cases, animation routines, or existing callbacks were modified.

Added the three requested tests, with `try/finally` cleanup. The cue ordering test uses a missing Draw visual, expects its warning, checks `start:Draw` immediately after Enqueue, and checks the exact start/completion pair after the timed fallback. A three-second timeout prevents a regression from hanging the runner.

## Task files

- `Assets/Script/Network/Presentation/UABattleAudioController.cs` and Unity-generated `.meta`
- `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- `Assets/Tests/PlayMode/UABattleAudioTests.cs` and Unity-generated `.meta`

This report and test evidence remain local under `.superpowers/sdd` and are excluded from the implementation commit. User-owned dirty/untracked files are excluded.

## Commands and results

1. `git status --short`, `git branch --show-current`, `git log -1 --format=oneline`: recorded pre-existing user changes and verified branch/base. No applicable `AGENTS.md` was found.
2. Wrote only `UABattleAudioTests.cs` before any production edits using `apply_patch`.
3. RED command: `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'`. The sandbox attempt stalled at licensing initialization (`Logs/UnityTests-PlayMode-20261015T153938041Z.log`).
4. An initial elevated attempt (`Logs/UnityTests-PlayMode-20261015T154053029Z.log`) exited with code 1 while the sandbox run still locked the project. An elevated `Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'"` identified PID 15860 as the exact sandbox run. A guard checked its command line for the exact log name before `Stop-Process -Id 15860 -Force`; Unity Hub was left running.
5. Repeated the same RED command with approved elevated execution. `Logs/UnityTests-PlayMode-20261015T154145401Z.log` reports `CS0246` for the absent `UABattleAudioController` at test lines 23 and 55, and `CS1739` for absent `onCueStarted` at line 99. The log ends `Scripts have compiler errors` and Unity return code 1. This is the exact missing-feature failure prescribed by the brief; no test result XML is produced for compilation errors.
6. Added the prescribed controller and minimal hook using `apply_patch`.
7. GREEN command: `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'` with approved elevated execution. Exit 0, `Unity PlayMode tests passed: 686`; XML confirms 686 total, 686 passed, 0 failed, 0 skipped. All three new tests passed. Log: `Logs/UnityTests-PlayMode-20261015T154306291Z.log`; snapshot: `.superpowers/sdd/task-2-green-TestResults-PlayMode.xml`.
8. `git diff --check -- Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Script/Network/Presentation/UABattleAudioController.cs Assets/Tests/PlayMode/UABattleAudioTests.cs`: exit 0.
9. Before the TDD skill's required project-wide default test command, copied the user's existing dirty `TestResults-EditMode.xml` to `.superpowers/sdd/task-2-original-TestResults-EditMode.xml`. Both SHA256 hashes are `6E48C80323A94F9A50F89D3496FDFBF7E169E525C14904B0DBFCC4E6D4C33BB5`. Ran `& '.\Tools\RunUnityTests.ps1'` with approved elevated execution: exit 1, 902 total, 900 passed, 2 failed, 0 skipped. Log: `Logs/UnityTests-EditMode-20261015T154921471Z.log`; snapshot: `.superpowers/sdd/task-2-full-TestResults-EditMode.xml`. The two failures match Task 1's baseline exactly (listed below).
10. Copied final EditMode results to the snapshot, restored the original user result file with Copy-Item, and verified its original SHA256. Restored only initially clean Unity test-generated files using `git restore --worktree --` with these explicit paths: `Assets/AddressableAssetsData/AddressableAssetSettings.asset`, `Assets/Scenes/UA/UA Battle Zone.unity`, `Assets/Scenes/UA/UA Deck Builder Scene.unity`, `Assets/Scenes/UA/UA Main Menu.unity`, `Assets/Scenes/UA/UA Network Bootstrap.unity`, `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset`, `TestResults-PlayMode.xml`. Removed only the newly generated `Assets/Resources/UA-Cards/__pycache__/card_identity.cpython-311.pyc.meta` using apply_patch; the pre-existing `.pyc` and other user files remain.
11. `git add -- 'Assets/Script/Network/Presentation/UABattleAudioController.cs' 'Assets/Script/Network/Presentation/UABattleAudioController.cs.meta' 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UABattleAudioTests.cs' 'Assets/Tests/PlayMode/UABattleAudioTests.cs.meta'`: succeeded with approved elevated execution (index is read-only in the sandbox). `git diff --cached --stat` confirms exactly five Task 2 files, 221 insertions and 1 deletion. `git diff --cached --check`: exit 0. Git emits normal LF-to-CRLF conversion warnings for the new files.
12. `git commit --only -m 'feat: add UA battle audio controller' -- 'Assets/Script/Network/Presentation/UABattleAudioController.cs' 'Assets/Script/Network/Presentation/UABattleAudioController.cs.meta' 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UABattleAudioTests.cs' 'Assets/Tests/PlayMode/UABattleAudioTests.cs.meta'`: exit 0, commit `b36a0874`. `git show --stat --oneline HEAD` confirms only the intended five files. `--only` excludes any unrelated staged work.

## TDD evidence

RED was observed before production implementation, with only the missing type and optional callback API preventing compilation. GREEN: all 686 tests in the prescribed networking PlayMode assembly passed, including `ControllerUsesSeparateLoopingBgmAndSfxSources`, `DrawAndEntryCuesMapToTheSelectedSounds`, and `MissingVisualDrawNotifiesStartBeforeCompletion`.

The three tests catch a shared or improperly configured audio source, a missing/wrong Draw or Entry mapping or unintended Attack mapping, and a missing, delayed, duplicated, or reversed cue-start notification. They exercise real Unity components and generated in-memory clips, with no mocks.

Full default EditMode failures (also present in Task 1):

- `FYP.UA.EditorTests.UANetworkSceneBuilderTests.LeftDetailPanelContainsVisibleScrollableEffectText`: expected greater than 0.0f, actual 0.0f.
- `FYP.UA.Tests.EditMode.UAEnglishUiAuditTests.EveryActualSceneOwnedUiStringUsesSentenceCase`: `Assets/Scenes/UA/UA Battle Zone.unity`, `Canvas/Root_Horizontal_Layout/Right_Battle_Field/Player_Field_Area/Information/Energy Remaining`, text `Your Energy: `.

Neither unrelated UI failure was changed as part of Task 2.

## Self-review

Compared controller implementation line by line with the brief. Reviewed the animation diff: the sole addition inside the cue loop is `current.CueStarted?.Invoke(cue.Cue)` immediately before the existing switch. Optional-parameter ordering preserves existing positional and named callers. Both Take methods release the new callback. No presenter, scene, audio-import, or animation changes beyond Task 2 were introduced. Unity-generated metadata must accompany both new scripts.

## Final verification and concerns

Status: DONE_WITH_CONCERNS. Commit: `b36a0874` (`feat: add UA battle audio controller`). All Task 2 requirements and prescribed RED/GREEN verification are complete. Full EditMode verification remains red solely on the two existing UI failures listed above. The prescribed inactive-root cue-mapping test causes two Unity warnings, `Can not play a disabled audio source`, while verifying counters. This is not an audible playback assertion; runtime source configuration is checked by the separate enable/lifecycle test. Batch execution also reports no AudioListener and existing obsolete TextMeshPro/unused-event compiler warnings. No claim of pristine logs or audible playback is made. Presenter/scene wiring and listening validation remain Task 3 work.
