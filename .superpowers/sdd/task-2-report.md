# Task 2: Online Lobby English copy

Status: DONE_WITH_CONCERNS. All Task 2 Online copy assertions pass; full Editor suite retains two pre-implementation Battle geometry failures.

## Scope and implementation

Worked directly on `codex/public-network` in `C:\Users\Inori\Unity\FYP` as instructed, starting at HEAD `5794ba2b`. No branch switch or worktree was created.

Applied the exact English copy from `.superpowers/sdd/task-2-brief.md`:

- Builder static labels, title, placeholders, column captions, room defaults, and buttons.
- Lobby view refresh/retry, empty states, initialization, region, input/service errors, all room phases and the shared status mapping (including reconnection and unknown-status fallback).
- All twelve Session and Adapter error mappings, the Adapter region constant, and its late host-left fallback.
- Owner generated display-name prefix, initialization, deck selection/validation, cleanup retry and incomplete-battle messages.
- Updated the five existing test files' English expectations and fixtures. Renamed shared-status and platform-error tests to say English. Preserved Chinese user names/deck names and diagnostic assertions/comments.

The production changes are string literals only. A structural comparison that erases C# quoted strings from each old/new production file confirmed the five files otherwise match. No localization framework, dependency, layout, color, GameObject name, protocol, UGS environment, Session/Relay flow, card names or effect text was changed.

## Exact intended commit files

1. `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
2. `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
3. `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
4. `Assets/Tests/PlayMode/UAOnlineSessionTests.cs`
5. `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
6. `Assets/Script/Editor/UANetworkSceneBuilder.cs`
7. `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
8. `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`
9. `Assets/Script/Network/Online/UAOnlineSession.cs`
10. `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs`
11. `Assets/Scenes/UA/UA Online Lobby.unity` (regenerated only by the authoritative builder through Editor tests).

This report and result snapshots are controller scratch and must remain unstaged.

## TDD: RED before implementation

Changed only the five test files first. All production files were still unchanged for both RED runs.

### Initial sandbox licensing attempt

Exact command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Sandbox runner session `25802` stalled before tests at `Licensing is not yet initialized`. Log: `Logs/UnityTests-PlayMode-20261025T074049357Z.log`. No XML was produced. Elevated read-only process inspection identified PID `6320` as this exact task's batchmode Unity, with the exact project/log arguments; there was no interactive Editor, only Hub helper PID `5428`.

After parent authorization, terminated only verified task-owned PID `6320` using `Stop-Process -Id 6320 -Force` behind exact executable, batchmode, project and log identity guards. No user Editor or Hub helper was terminated. The remaining lock file was released: exclusive `File.Open(... FileAccess.Read, FileShare.None)` succeeded. No lock was manually deleted. The runner returned exit `1` after termination. Retried the requested test command escalated to permit Unity licensing.

### Networking PlayMode RED

Exact command, escalated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Runner session `48843`; Unity PID `33460`; runner exit `1`. XML: total `917`, passed `876`, failed `41`, skipped `0`, duration `304.9876314` seconds. All failures were English-copy mismatches: `23` in `UAOnlineLobbyUITests`, `18` in `UAOnlineSessionTests`. No unrelated PlayMode failures.

Log: `Logs/UnityTests-PlayMode-20261025T074209911Z.log`.

Snapshot: `.superpowers/sdd/online-lobby-task2-red-PlayMode.xml`.

Representative exact failures:

```text
Expected: "Automatic (QoS)"; actual: "自动（QoS）"
Expected: "No saved decks"; actual: "没有已储存的牌组"
Expected: "Connecting to online services"; actual: "正在连接线上服务"
Expected: "Waiting for opponent"; actual: "等待对手加入"
Expected: "Updating room status"; actual: "房间状态更新中"
Expected: "Unable to initialize online services"; actual: "无法初始化线上服务"
Expected: "The host disconnected. The match has ended."; actual: "房主已断线，对局已结束"
```

The log completed normal Unity shutdown (including package-manager shutdown), runner exited, and `Temp/UnityLockfile` was absent before the next launch.

### Editor RED

Exact command, escalated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Runner session `92515`; Unity PID `39088`; runner exit `1`. XML: total `121`, passed `115`, failed `6`, skipped `0`, duration `74.5966537` seconds.

Four expected copy failures:

- `OnlineLobbyBuilderRestoresAuthoredTitleInExistingScene`: expected `Online lobby`, actual `线上大厅`.
- Three `UnknownJoinFailureRechecksPublicRoomBeforeMappingError` cases: expected `The room is full` or `The room is closed`, actual Chinese messages.

Two unrelated failures already occurred before any production edits:

- `BattleSceneMatchesLocalMainExceptUiText`.
- `BattleWiringPassPreservesAuthoredLocalMainUi`.

Both compare Battle UI geometry with local main: expected anchored position `{x: 0, y: -37}` versus actual `{x: 7, y: -70}`. The supplied baseline was 121/121 with PlayMode round-trip evidence, but this fresh RED run after the full PlayMode suite showed these two failures. They were not changed or suppressed.

Log: `Logs/UnityTests-EditMode-20261025T074757074Z.log`.

Snapshot: `.superpowers/sdd/online-lobby-task2-red-EditMode.xml`.

Normal log shutdown completed and `Temp/UnityLockfile` was absent.

## GREEN verification

### Networking PlayMode GREEN

Exact command, escalated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Runner session `58594`; Unity PID `17520`; runner exit `0`, with stdout `Unity PlayMode tests passed: 917`. Fresh XML: `Passed`, total `917`, passed `917`, failed `0`, skipped `0`, duration `307.5297584` seconds. Every prior English-copy RED case passed; all other Networking cases remained passing.

Log: `Logs/UnityTests-PlayMode-20261025T075013885Z.log`.

Snapshot: `.superpowers/sdd/online-lobby-task2-green-PlayMode.xml`.

Log completed normal shutdown and the runner exited before starting Editor GREEN.

### Editor GREEN

Exact command, escalated:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Runner session `91078`; Unity PID `17504`; runner exit `1`. Fresh XML: total `121`, passed `119`, failed `2`, skipped `0`, duration `73.8517845` seconds. All four copy failures from RED now pass. The only remaining failures are the exact same two pre-implementation Battle geometry assertions described above, with the same `{x: 0, y: -37}` versus `{x: 7, y: -70}` mismatch.

The following Online tests passed:

- All three `UnknownJoinFailureRechecksPublicRoomBeforeMappingError` cases.
- `OnlineLobbyBuilderRestoresAuthoredTitleInExistingScene`.
- `OnlineLobbyBuildSettingsRetainTheSceneAssetGuid`.
- `OnlineLobbyContainsNoIpOrPortControls`.
- `OnlineLobbyDeckCaptionShowsSelectedDeckAfterBind`.
- `OnlineLobbyReusesLanVisualsAndSerializesIdentically`.
- All eight `InvalidOnlineLobbyWiringFailsClosed` cases.

The tests invoked the authoritative `BuildOnlineLobby` / `BuildOnlineLobbyTwiceAndValidate` builder paths to regenerate the scene. No scene YAML was manually edited. After the runner completed, the final Online Lobby diff has exactly 31 replaced `m_Text` / `m_text` values and no other changes; the zero-context diff was audited programmatically. There are no Han characters or escaped Unicode values left in its text fields. `git diff --exit-code -- ProjectSettings/EditorBuildSettings.asset` returned `0`, confirming build-scene settings/order stayed unchanged. The repeated-builder byte comparison passed.

Log: `Logs/UnityTests-EditMode-20261025T075600675Z.log`.

Snapshot: `.superpowers/sdd/online-lobby-task2-green-EditMode.xml`.

Normal log shutdown completed; runner returned exit `1` and `Temp/UnityLockfile` was absent. No lingering runner is claimed for any completed RED/GREEN run in this task.

## Self-review

- Read the scoped source/test diff and compared the supplied exact copy with each mapping.
- Confirmed Session and Adapter retain their full twelve-case switch and `ArgumentOutOfRangeException` default.
- Confirmed shared status inputs retain network-domain strings and only displayed text/pass-through values change as required.
- Confirmed original comments/developer diagnostics remain intact; a Han-character scan of the five production files finds only original comments.
- Confirmed production changes are confined to string literal contents; control flow and identifiers are unchanged.
- `git diff --check` exited `0`; Git emitted existing LF/CRLF conversion notices for unrelated dirty files.
- Audited the generated Online Lobby scene: exactly 31 text-value changes, no layout/color/GameObject/wiring changes, and no build-settings diff.
- All tests requested by the brief were run in RED and after implementation. Full PlayMode is GREEN; all Online Editor tests are GREEN, while the two unrelated pre-implementation geometry assertions keep the full Editor assembly red.
- Commit staging and verification are recorded below.

## Concerns and protected state

No unrelated files were manually edited, restored, staged or committed. Unity test activity produced additional serialization drift in `UA Battle Zone.unity`, `UA Network Bootstrap.unity`, and expanded the pre-existing `UA Main Menu.unity` drift; these are excluded. Pre-existing Addressables settings/deletions, result XMLs, controller scratch and all other unrelated state are preserved.

The full Editor assembly is not claimed GREEN: the two unchanged pre-implementation Battle geometry failures remain. Fixing Battle UI geometry is outside this copy-only task and protected scope. PlayMode is fully GREEN. The initial sandbox licensing problem was recovered by terminating only the verified task-owned batch Editor and rerunning escalated; all requested verification runs then exited normally.

## Commit verification

Commit: `a046447d` — `feat: make online lobby UI English`.

Staged only the eleven files listed above with the brief's exact `git add -- ...` allowlist. `git diff --cached --check` returned `0`. Reviewed staged names/stat and the scoped source/scene diffs: exactly eleven files, `197` insertions and `197` deletions, all copy/expectation/name changes. No protected files or scratch/report were staged.

Exact commit command:

```powershell
git commit -m "feat: make online lobby UI English"
```

Command exited `0`. `git show --stat --oneline HEAD` confirms only the eleven Task 2 files in the commit. Post-commit `git diff --cached --name-only` is empty; the Task 2 files have no remaining working diff. All unrelated drift, Addressables deletions/settings, result XMLs and controller scratch remain unstaged.

Final elevated process inspection found only Unity Hub helper PID `5428` at `D:\Unity\Unity Hub\resources\unity.exe` (`serve`); no test Editor or interactive Editor remained, and `Temp/UnityLockfile` was absent. Completed runner exit codes are accurately reported above; no task was left waiting on a lingering wrapper.

Skills used: TDD required recorded English-copy RED before production changes; Ponytail kept the implementation to existing string literals without new abstractions/dependencies; verification-before-completion required fresh test/XML evidence and scoped staged-diff review. No skill caused a permission pause or unimplemented in-scope work.
