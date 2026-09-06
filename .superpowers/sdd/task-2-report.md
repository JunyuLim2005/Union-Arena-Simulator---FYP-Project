# Task 2 report: field-card yellow action menu

## Implementation

- Added `UAFieldCardActionMenu`, a runtime `RectTransform` with a
  `HorizontalLayoutGroup` and three gold buttons: `Inspect Under Cards`
  (`查看卡下`), `Activate Main` (`发动效果`), and `Attack` (`攻击`).  It replaces
  click listeners for each display, positions itself above its selected card,
  and closes after a click outside both the menu and selected card.
- Changed ordinary `UAInputCommandAdapter.ReportCardClick` handling to publish
  `CardClicked`; direct blocker selection remains unchanged. Added
  `RequestActivateMain` and conservative `CanRequestAttack` gating.
- Wired `UABattlePresenter` to select safe, visible top cards only from the
  latest Front/Energy snapshot and show applicable actions. Activating and
  attacking only emit their command after their button is clicked.
- Added the two requested PlayMode tests. The fixture uses a rect-backed card
  prefab because the menu contract deliberately accepts a `RectTransform`
  target.

## Test commands and results

`Tools/RunUnityTests.ps1` has no `-TestFilter` parameter, so the focused
commands used Unity's native `-testFilter` option.

RED:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task2-PlayMode-RED.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task2-PlayMode-RED.log'
```

Result: failed 1/1 as expected. The direct click emitted
`ActivateMainCommand` (`Expected: <empty>; But was: <ActivateMainCommand>`).

Focused GREEN:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task2-PlayMode-GREEN-Main.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task2-PlayMode-GREEN-Main.log'
```

Result: passed 1/1, failed 0.

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task2-PlayMode-GREEN-Attack.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.AttackButtonSendsOneDeclareAttackCommand' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task2-PlayMode-GREEN-Attack.log'
```

Result: passed 1/1, failed 0.

Full affected assembly:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task2-PlayMode-FULL.xml' -assemblyNames 'FYP.UA.Networking.Tests' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task2-PlayMode-FULL.log'
```

Result: passed 309/309, failed 0, skipped 0. `git diff --check` produced no
diff errors.

## Files changed

- `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta`
- `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

## Self-review

- Ordinary field clicks no longer emit attack or activate-main commands.
- Blocker selection remains an adapter-local direct command path.
- Attack availability verifies input, match, turn, phase, pending state,
  pending attack, local control, Front Line, active orientation, and visible
  Character type.
- Presenter lookup only accepts an authoritative, visible top card associated
  with a safe presentation key; it never uses a hidden layer as a menu target.
- No scene, prefab, DTO, MatchState, rule, or dependency files were changed.

## Concerns

- The `OpenUnderCards` callback is deliberately a no-op seam in this task;
  Task 3 supplies the read-only, privacy-filtered under-card viewer.
- Unity generated test-result XML and unrelated existing workspace changes
  remain unstaged.
