# Task 3 — Choose battle phase from popup menu

Spec: `.superpowers/sdd/task-3-brief.md`. Branch: `codex/public-network`; worked in place. Used test-driven-development, ponytail, verification-before-completion, diagnosing-bugs. No dependencies/worktree added.

## Scope and implementation

Only these files belong in the implementation commit:

- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- `Assets/Script/Battle/UA/UARuleManager.cs`
- `Assets/Script/Battle/UA/UAPhaseSectionUI.cs`

Reviewed/retained the inherited uncommitted implementation. CanSelectPhase accepts only later local phases through End. Runtime Start sets Select Phase. The Canvas-hosted horizontal DRAW/MOVE/MAIN/BATTLE/END menu clones project buttons, refreshes legality/current-phase highlight, toggles closed and closes on outside clicks. MAIN/BATTLE submit SelectPhaseCommand immediately. END alone opens the existing collapsible confirmation with title Phase confirmation and description End the current turn?, using match/revision/seat/target IDs or a local phase ID. Snapshot revalidation, No, hidden-menu guards, disable/destroy cleanup prevent stale submissions. Local selection uses NextPhase for each intermediate phase, preserves End refresh/Draw side effects, and advances End back to Draw.

Coverage includes menu order/layout/direct targets, End Yes/No, blocked inputs, stale snapshots, Canvas ownership, disable/destroy/recovery/new-match callbacks, stable IDs, local traversal, runtime scene label.

## RED and root-cause repair

Pre-recovery TestResults-PlayMode.xml, inspected before changes: **907 total / 904 passed / 3 failed**:

1. CollapsibleConfirmationPhaseUsesStableAuthoritativeOrLocalId(False): NRE because local confirmation never opened.
2. LocalSelectionTraversesIntermediatePhasesAndEndReturnsToDraw: no phases observed instead of Move/Main.
3. SceneHasAuthoritativePresentationWiringAndNoMissingScripts: read serialized Next phase instead of Select Phase.

The test rewrite removed original ambient authoritative-adapter isolation. Local tests could therefore use the scene manager's authoritative path and observe a newly allocated rule that was not the active singleton. One shared scope now clears the ambient adapter, initializes/asserts a fresh rule singleton, and restores previous adapter/Instance in finally. The scene test waits a frame for runtime Start. No scene asset edit was used to pass the label assertion.

A fresh sandbox pre-fix command did not reach tests: licensing IPC failed and Unity native-crashed (Logs/UnityTests-PlayMode-20261024T170334465Z.log, wrapper exit 1). Unity/WerFault exited naturally; only verified orphan licensing client PID35056 from that run was terminated to release the wrapper. Existing XML is the functional RED evidence, not that environment crash. Later checks ran elevated.

## GREEN

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

**Exit 0; 907 total / 907 passed / 0 failed / 0 skipped**, XML Passed; UTC 2026-10-24 17:09:12Z–17:14:16Z. Log: Logs/UnityTests-PlayMode-20261024T170841233Z.log. All three recovery failures pass; local log records Move/Main/Battle/End/Draw.

## Scene builder

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Wrapper exit 0. Because GUI Unity returns early from that wrapper, actual Unity completion was independently verified with the same method:

```powershell
$taskBuilder = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList @('-batchmode','-nographics','-projectPath','C:\Users\Inori\Unity\FYP','-executeMethod','FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate','-quit','-logFile','C:\Users\Inori\Unity\FYP\Logs\Task3-SceneBuilder-20261025.log') -Wait -PassThru -WindowStyle Hidden
$taskBuilder.ExitCode
```

**Actual Unity exit 0**; durable log Logs/Task3-SceneBuilder-20261025.log also explicitly reports return code 0. The method builds twice and validates singleton wiring/exact build-scene order.

Battle scene SHA256 before and after builder is identical to the supplied original:

```text
2470FB221C7E4025F66E8DC2502881CF9B5AB1AEB2E9DE398DC6420BF5349069
```

Builder generated an additional unstaged change to Assets/Scenes/UA/UA Network Bootstrap.unity; left untouched, excluded from staging. Existing Battle scene, .plastic, .vscode/settings.json, font, solution, ProjectSettings, XML and other task/report changes are not restored or staged. Test runner removed its temporary InitTestScene assets itself.

## Diff check and self-review

```powershell
git diff --check -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Battle/UA/UARuleManager.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs'
```

Exit 0/no output before staging. Self-review checked all seven steps: obsolete per-click-confirm assertions replaced by menu coverage; RED recorded; local forward guard exists; menu layout/style/position/highlight/legality and End-only confirmation match spec; lifecycle/stale callback cases covered; full GREEN and real builder exit recorded; only specified three files staged. Ambient state restoration uses finally. No additional production edits were needed for the three recovery failures. This report is intentionally uncommitted.
