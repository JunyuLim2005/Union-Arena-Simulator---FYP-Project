# Task 3: blocking Creating-room modal

Status: implemented and verified against the authorized baseline; initial commit `ca90d540`, both approved review fixes committed as `6aa99e52`.

## Scope and baseline

Working directly in `C:\Users\Inori\Unity\FYP` on `codex/public-network`, starting at `a046447d` as requested. Task 3 is limited to the six files in the brief: UI, builder, verifier, their two test files, and the Online Lobby scene. The scene is rebuilt only through the authoritative builder.

Baseline supplied by controller: Networking PlayMode 917/917; Editor assembly 119/121 with two pre-existing Battle/Main Menu geometry failures (`{x: 0, y: -37}` expected versus `{x: 7, y: -70}` actual). These unrelated failures are explicitly authorized baseline exceptions.

Pre-existing dirty state was inspected before edits: `.superpowers/sdd` controller scratch, Addressables settings and deleted link XML/meta, Battle/Main Menu/Network Bootstrap scenes, and result XMLs. None is to be restored, staged, or committed. This report is requested scratch and remains unstaged.

## Test-first changes

Replaced `BackRemainsAvailableDuringCreateAndLeavesBeforeMenu` with `CreatingRoomOverlayBlocksAllControlsUntilCreationCompletes`. It asserts the reflected overlay field exists before use, verifies all browsing inputs/room rows/Back/Ready/Leave lock while Creating, invokes Back directly to prove the callback guard, then verifies successful creation hides the overlay and later Back leaves before entering the menu.

Added `FailedRoomCreationHidesOverlayAndRestoresBrowsingControls`, forcing `CreateGate.SetException(new InvalidOperationException("service detail"))` and checking Browsing, inactive overlay, restored inputs/room rows/Back, and `Unable to create the Relay connection`.

Extended `OnlineLobbyContainsNoIpOrPortControls` with serialized references, inactive/topmost/raycast-blocking/non-cancelable modal structure, progress containment, and exact title/message copy.

## Runner startup recovery

Initial sandbox command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Session `65484`, task-owned Unity PID `29004`, log `Logs/UnityTests-PlayMode-20261025T080436032Z.log`. Stalled at `Licensing is not yet initialized`; no fresh result XML. Elevated process inspection verified exact executable, project path, test assembly, and log path before stopping only PID 29004. Wrapper returned exit 1. This is a startup failure, not valid RED evidence. Subsequent Unity commands run elevated, as in Tasks 1–2.

## RED verification

### Networking PlayMode

Exact command, elevated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Session `38533`, Unity PID `20888`, runner exit `1`. Fresh XML: `Failed(Child)`, total `918`, passed `916`, failed `2`, duration `314.6213466` seconds. Exactly the two new modal tests fail on `Expected: not null / But was: null` for the absent `creatingRoomOverlay` reflected field. This is the expected missing-feature failure, not a null dereference or compile failure.

Log: `Logs/UnityTests-PlayMode-20261025T080552694Z.log`. Normal shutdown completed, `Temp/UnityLockfile` absent. XML snapshot: `.superpowers/sdd/online-lobby-task3-red-PlayMode.xml`.

### Editor

Exact command, elevated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Session `40367`, Unity PID `31284`, runner exit `1`. Fresh XML: `Failed(Child)`, total `121`, passed `118`, failed `3`, duration `136.1862481` seconds. `OnlineLobbyContainsNoIpOrPortControls` fails on the absent serialized overlay (`Expected: not null / But was: null`). The other failures are exactly the baseline `BattleSceneMatchesLocalMainExceptUiText` and `BattleWiringPassPreservesAuthoredLocalMainUi`, each with the same expected `{x: 0, y: -37}` / actual `{x: 7, y: -70}` mismatch.

Log: `Logs/UnityTests-EditMode-20261025T081151361Z.log`. Normal shutdown completed, `Temp/UnityLockfile` absent. XML snapshot: `.superpowers/sdd/online-lobby-task3-red-EditMode.xml`.

## Implementation

Added serialized `creatingRoomOverlay` and `creatingProgressText` references. `RenderState` drives active state solely from `UAOnlineSessionState.Creating`; `Update` cycles one to three dots using unscaled time. Back's interactable state and callback guard block Creating and duplicate menu navigation. Existing browsing/pending-operation/deck/row/Ready/Leave rules are retained.

The authoritative builder creates a top-level 1920x1080 dark raycast-blocking overlay, 640x330 light Bootstrap-style modal, blue indeterminate dots, exact `Creating room` title and exact two-line message, with the brief's sizes/colors/positions. It binds both references, makes the overlay inactive and last sibling, and creates no Button/cancel/close/percentage/fake SDK stage.

The verifier requires both serialized references and validates the overlay is inactive, a direct UI child, topmost, raycast-blocking, and contains no Button. Existing validation is retained.

## GREEN verification

### Networking PlayMode GREEN

Exact command, elevated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Session `84031`, Unity PID `41164`, runner exit `0`, stdout `Unity PlayMode tests passed: 918`. Fresh XML: `Passed`, total `918`, passed `918`, failed `0`, duration `307.3351232` seconds. Both new modal tests pass, proving success hides the overlay and Back leaves before menu, forced creation failure hides the overlay/restores browsing controls/shows the stable Relay error, and Creating blocks all tested inputs/room rows/Back/Ready/Leave.

Log: `Logs/UnityTests-PlayMode-20261025T081508315Z.log`. Normal shutdown completed; `Temp/UnityLockfile` absent. XML snapshot: `.superpowers/sdd/online-lobby-task3-green-PlayMode.xml`.

### Editor GREEN

First post-implementation command (same elevated Editor command as RED), session `6472`, Unity PID `41324`, runner exit `1`: total `121`, passed `118`, failed `3`, duration `52.719623` seconds. The first invariant verifier runs before the builder tests and encountered the as-yet-unrebuilt scene's missing `creatingRoomOverlay` reference. All Online Lobby structure, English copy, serialized binding, invalid wiring and repeated-build tests passed and regenerated the scene. The other failures are the same two baseline Battle geometry failures. This initial pass is not claimed GREEN. Log: `Logs/UnityTests-EditMode-20261025T082105290Z.log`; normal shutdown/lock absent. Snapshot: `.superpowers/sdd/online-lobby-task3-green-initial-EditMode.xml`.

Rerun against the regenerated scene used the same exact elevated Editor command: session `86626`, Unity PID `29788`, runner exit `1`. Fresh XML: total `121`, passed `119`, failed `2`, duration `141.9317364` seconds. Only `BattleSceneMatchesLocalMainExceptUiText` and `BattleWiringPassPreservesAuthoredLocalMainUi` fail, with exactly the baseline expected `{x: 0, y: -37}` / actual `{x: 7, y: -70}` mismatch. `CurrentProjectPassesEveryCollectedInvariant`, all Online Lobby builder/binding/English-copy/idempotence tests and all eight invalid-Online-wiring cases pass. The full Editor assembly is not claimed GREEN; Task 3 and all Online checks are GREEN with the authorized unrelated baseline exceptions.

Log `Logs/UnityTests-EditMode-20261025T082459732Z.log` completed normal shutdown; `Temp/UnityLockfile` absent. Snapshot: `.superpowers/sdd/online-lobby-task3-green-EditMode.xml`.

### Explicit repeated builder

The required exact command was issued elevated:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

The supplied wrapper returned exit 0 immediately while CIM showed Unity PID `33724` still executing that method and the project lock remained. A second invocation piped to `Tee-Object` also returned immediately with active PID `6360` and no output file. Both batch processes subsequently exited and released the project lock; their real exit codes/output were not captured, so neither wrapper's 0 is treated as completion evidence.

For reviewable completion evidence, launched the same executable/method/flags with explicit wait and persistent log:

```powershell
$task3BuildProcess = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -executeMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate -quit -logFile C:\Users\Inori\Unity\FYP\Logs\Task3-OnlineLobby-TwiceBuild.log' -Wait -PassThru -WindowStyle Hidden
Write-Output "Authoritative twice-build Unity PID $($task3BuildProcess.Id) exit: $($task3BuildProcess.ExitCode)"
exit $task3BuildProcess.ExitCode
```

Elevated session `87742`, actual Unity PID `19636`, process and command exit `0`. Persistent log `Logs/Task3-OnlineLobby-TwiceBuild.log` contains two `UA Online Lobby scene and Build Settings built.` messages, `UA Online Lobby repeated build and validation passed.` at line 497, and successful batch shutdown/return code 0. Project lock absent after completion. This verifies byte-identical repeated build and the scene-reference/modal contract.

## Self-review and concerns

Source diff reviewed against each supplied requirement; browsing, pending-operation, invalid-deck, room-row, Ready and Leave rules are unchanged. No SDK calls, fake stages, cancel/close controls or new abstractions/dependencies were introduced. `git diff --check` on the five scoped source/test files and generated scene passed. Build Settings has no diff.

Programmatic YAML audit against HEAD: exactly 20 new blocks, no removed blocks, and exactly two changed existing blocks: UI MonoBehaviour `208495409` receives two serialized references; Canvas RectTransform `208495413` receives the overlay child link. Every previous scene `m_Text`/`m_text` value is retained, including Task 2 English copy. Scene diff is 571 inserted lines, with no deletion or manual YAML edit. Repeated authoritative builder validation is recorded above.

Known plan geometry concern: the exact brief requests a fixed 1920x1080 overlay; the existing CanvasScaler uses reference 1920x1080 and MatchWidthOrHeight=0.5. At aspect ratios other than 16:9, this fixed rectangle can leave uncovered screen edges. All lobby controls are still state-locked while Creating. The controller was informed and explicitly directed continuing with the exact brief, recording the concern here for review rather than expanding scope. No alternative aspect-ratio coverage is claimed.

Additional exact-rule edge case reported to controller for review: `ReturnAsync` clears `returningToMenu` after `RunAsync`'s final `RenderState`, without another `RefreshControls`. With the prescribed `!returningToMenu` Back rule, a failing menu-return callback that leaves this UI visible can leave Back visually disabled until a later state/refresh event. Create failure restoration is independently covered and does not use `returningToMenu`. No out-of-scope navigation error recovery change was made.

Full fresh GREEN evidence for Task 3 and scene review are recorded above. The two documented pre-existing Editor geometry failures remain outside Task 3 scope. No test runner is left waiting: all full test sessions returned their actual exits; the explicit waitable builder returned 0; both async wrapper-launched builder processes ended before the waitable builder began. Final elevated process inspection showed only Unity Hub helper PID `5428` (`D:\Unity\Unity Hub\resources\unity.exe serve`), with no test/builder/interactive Editor and no project lock.

No protected files were manually changed/restored/staged. Unity test activity retains unrelated scene serialization, Addressables drift/deletions and result XML changes, all excluded. A transient dynamic font asset change observed during testing resolved through later Unity activity; no manual restoration was performed. No task-specific live service call, manual UI screenshot or non-16:9 visual validation was performed.

Skills: TDD required both recorded expected RED suites before production edits; Ponytail kept the change within existing UGUI/TMP/builder patterns; verification-before-completion required fresh XML/log/process evidence and scoped diff review. No skill caused a permission pause or unimplemented in-scope work.

## Commit

Exact Task 3 allowlist:

- `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- `Assets/Scenes/UA/UA Online Lobby.unity`

Exact staging and commit commands, elevated:

```powershell
git add -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "feat: block online lobby while creating a room"
```

Reviewed exact staged names/stat and source/test/scene diffs. `git diff --cached --check` returned 0. Exactly six files, 700 insertions and 5 deletions. Commit command returned 0 and created `ca90d540` — `feat: block online lobby while creating a room`. `git show --stat --oneline HEAD` confirms exactly the six files above. Post-commit index is empty; no scoped Task 3 working diff remains. Report, snapshots, all unrelated scene/Addressables/result/controller changes remain unstaged and excluded.

## Approved follow-up: resolve both product-requirement findings

The user explicitly approved resolving both Important plan-mandated findings in favor of product requirements: truly fill the Canvas at every aspect ratio, and restore Back after a failed menu-return callback. This supersedes the original fixed overlay geometry and authorizes the minimal recovery refresh. Work starts from `ca90d540` in the same workspace/branch, with the same protected-file and staging exclusions.

### Fix tests before production edits

Extended `OnlineLobbyContainsNoIpOrPortControls` to require exact anchors `(0,0)` / `(1,1)` and zero lower/upper offsets. Added four `CreatingOverlayVerifierRejectsIncompleteCanvasStretch` cases to separately corrupt each anchor/offset and require a stretch-contract verifier failure; each case reopens the saved scene without saving its corruption.

Added `FailedMenuReturnRestoresBackAndAllowsRetry`: pauses the first menu-return action, checks duplicate calls stay blocked, then fails it while the UI remains visible and requires Back to re-enable and invoke a retry. Automatic room refresh is disabled in the fixture so it cannot accidentally mask stale Back state.

Focused RED uses direct Unity with `Start-Process -Wait` and unique persistent XML/log files. No production fix is made until the regressions fail for the expected reasons. Exact commands/results and subsequent full GREEN/authoritative rebuild evidence follow.

### Fix RED: Back recovery

Exact elevated command:

```powershell
$task3FixRed = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -runTests -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests -testFilter FYP.UA.Networking.Tests.UAOnlineLobbyUITests.FailedMenuReturnRestoresBackAndAllowsRetry -testResults C:\Users\Inori\Unity\FYP\.superpowers\sdd\online-lobby-task3-fixes-red-PlayMode.xml -logFile C:\Users\Inori\Unity\FYP\Logs\Task3-Fixes-Red-PlayMode.log' -Wait -PassThru -WindowStyle Hidden
Write-Output "Task 3 fixes PlayMode RED Unity PID $($task3FixRed.Id) exit: $($task3FixRed.ExitCode)"
exit $task3FixRed.ExitCode
```

Session `13378`, Unity PID `34168`, actual process/command exit `2`. Fresh XML: total `1`, passed `0`, failed `1`, duration `0.5898516` seconds. `FailedMenuReturnRestoresBackAndAllowsRetry` fails at Back `Expected: True / But was: False` after callback failure. This confirms the stale control-state bug. Normal Unity shutdown; lock absent. XML/log paths are in the exact command above.

### Fix RED: builder and verifier stretch contract

Exact elevated command:

```powershell
$task3FixRed = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -runTests -testPlatform EditMode -assemblyNames Assembly-CSharp-Editor -testFilter FYP.UA.EditorTests.UANetworkSceneBuilderTests.OnlineLobbyContainsNoIpOrPortControls;FYP.UA.EditorTests.UANetworkSceneBuilderTests.CreatingOverlayVerifierRejectsIncompleteCanvasStretch -testResults C:\Users\Inori\Unity\FYP\.superpowers\sdd\online-lobby-task3-fixes-red-EditMode.xml -logFile C:\Users\Inori\Unity\FYP\Logs\Task3-Fixes-Red-EditMode.log' -Wait -PassThru -WindowStyle Hidden
Write-Output "Task 3 fixes EditMode RED Unity PID $($task3FixRed.Id) exit: $($task3FixRed.ExitCode)"
exit $task3FixRed.ExitCode
```

Session `91570`, Unity PID `16076`, actual process/command exit `2`. Fresh XML: total `5`, passed `0`, failed `5`, duration `4.0605124` seconds. Builder assertion fails on expected anchorMin `(0,0)` / actual `(0.5,0.5)`. All four verifier regression cases (`anchorMin`, `anchorMax`, `offsetMin`, `offsetMax`) fail because they expect `InvalidOperationException` and the old verifier throws none. All are expected missing-contract failures; there is no compile/runtime setup error. Normal Unity shutdown; lock absent.

### Minimal production fixes after RED

Builder uses the existing `StretchToParent` helper for the overlay and initializes its dimensions to zero. This produces anchors `(0,0)` / `(1,1)`, zero offsets and centered pivot, so the overlay follows the Canvas bounds. Modal child sizes/positions/copy, inactive/topmost/raycast/no-button rules remain unchanged.

Verifier checks all four anchor/offset vectors and throws `Creating-room overlay must stretch to fill its Canvas with zero offsets.` on any mismatch, in addition to every prior modal and reference invariant.

`ReturnAsync` clears `returningToMenu` then calls `RefreshControls` in `finally`, guarded by Unity's `this != null` for destroyed UI. This restores the current state's controls after failed navigation without bypassing the Creating guard or duplicate-return guard. No other state behavior or input rules change.

Initial explicit-setter implementation passed an authoritative twice-build (session `68840`, Unity `43960`, exit `0`, `Logs/Task3-Fixes-OnlineLobby-TwiceBuild.log`). The final code reuses the existing helper; its fresh authoritative builder and full GREEN verification follow.

### Final fix authoritative twice-build

Exact elevated command:

```powershell
$task3FixBuild = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -executeMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate -quit -logFile C:\Users\Inori\Unity\FYP\Logs\Task3-Fixes-OnlineLobby-TwiceBuild-Final.log' -Wait -PassThru -WindowStyle Hidden
Write-Output "Task 3 fixes authoritative final twice-build Unity PID $($task3FixBuild.Id) exit: $($task3FixBuild.ExitCode)"
exit $task3FixBuild.ExitCode
```

Session `28149`, actual Unity PID `25408`, actual process/command exit `0`. `Logs/Task3-Fixes-OnlineLobby-TwiceBuild-Final.log` contains `UA Online Lobby repeated build and validation passed.` at line 489 and successful process return code 0 at line 517. Project lock absent after completion. This verifies the final helper-based builder, exact serialized stretch/modal contracts and byte-identical repeat builds before the full tests run.

Scene diff against `ca90d540` has exactly three property replacements on overlay RectTransform: anchorMin `(0.5,0.5)` to `(0,0)`, anchorMax `(0.5,0.5)` to `(1,1)`, and sizeDelta `(1920,1080)` to `(0,0)`. Anchored position stays zero. No modal child geometry, copy, references, hierarchy, topmost order or raycast properties change. No manual YAML edit. `git diff --check` on all six scoped files passes; Build Settings has no diff.

### Fix full GREEN Networking

Exact elevated command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Session `84777`, Unity PID `5676`, actual runner exit `0`, stdout `Unity PlayMode tests passed: 919`. Fresh XML: `Passed`, total `919`, passed `919`, failed `0`, duration `305.367359` seconds. The new Back-recovery test and both existing Creating success/failure tests pass. Log `Logs/UnityTests-PlayMode-20261025T102615587Z.log` completed normal shutdown; lock absent. Snapshot: `.superpowers/sdd/online-lobby-task3-fixes-green-PlayMode.xml`.

### Fix full GREEN Editor

Exact elevated command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Session `81219`, Unity PID `34484`, actual runner exit `1`. Fresh XML: total `125`, passed `123`, failed `2`, duration `72.890966` seconds. All four new stretch-verifier cases, the builder's exact stretch assertions, `CurrentProjectPassesEveryCollectedInvariant` and all other Online tests pass. Only the same authorized baseline `BattleSceneMatchesLocalMainExceptUiText` and `BattleWiringPassPreservesAuthoredLocalMainUi` fail, with unchanged expected `{x: 0, y: -37}` / actual `{x: 7, y: -70}` mismatch. No Task 3 failure remains; the full Editor assembly is not claimed entirely GREEN.

Log `Logs/UnityTests-EditMode-20261025T103155970Z.log` completed normal shutdown; lock absent. Snapshot: `.superpowers/sdd/online-lobby-task3-fixes-green-EditMode.xml`.

### Fix self-review and commit

Both initial Important findings are resolved: the overlay's exact stretch contract is generated and verified, and failed return attempts restore Back immediately and allow retry. Existing Creating locking/success/failure tests remain passing. Duplicate-return suppression is tested while the callback is pending. The destroyed-object guard prevents UI access after a successful scene transition destroys the component.

Reviewed the production/test diff and the authoritative generated scene diff. No existing test requirement is removed or weakened. Modal child layout/copy, topmost/raycast/no-button invariants and other controls/row rules are unchanged. The scene still has exactly three property replacements and no other change. Build Settings remains unchanged. All six scoped files pass `git diff --check`. No manual scene or unrelated file edits/restorations are performed; protected drift stays excluded.

Full Networking is GREEN 919/919; Editor is 123/125 with exactly the authorized two baseline failures; authoritative twice-build completed with waited exit 0. No unresolved Task 3 finding remains. Final elevated process inspection found only Unity Hub helper PID `5428`, with no batch/interactive Editor and no project lock. All runners returned their actual exits; none is lingering.

Exact elevated staging/commit commands:

```powershell
git add -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "fix: stretch creating overlay and restore lobby back"
```

Reviewed staged names/stat: exactly the six allowed files, 89 insertions and 5 deletions. `git diff --cached --check` returned 0. Commit returned 0 and created `6aa99e52e4f6a0082711283c4d6f1f889d85c197` — `fix: stretch creating overlay and restore lobby back`. `git show --stat --oneline HEAD` confirms exactly these six files. Post-commit index is empty and all six scoped working diffs are empty. Controller scratch, this report, XML snapshots/results, protected Addressables drift/deletions and unrelated scenes are excluded and preserved unstaged. No branch/worktree switch.

The former full-screen and Back-recovery concerns are resolved by this follow-up. Remaining concern is only the already-authorized two unrelated Editor geometry baseline failures; no full-assembly Editor success is claimed.
