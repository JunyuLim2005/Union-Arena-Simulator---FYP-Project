# Final Review Fix Report

Date: 2026-08-28 (Asia/Kuala_Lumpur)
Branch: `codex/remote-card-art`
Starting HEAD: `78bb567d44c50399ab74906f2bfa0180a8955949`
Outcome: **DONE_WITH_CONCERNS**

## Changes

- `UABattlePresenter` now hides its owned extra-draw dialog on disable, clearing callbacks, and hides then destroys that exact detached dialog on destroy.
- `UAPhaseSectionUI` now applies the same disable/destroy ownership lifecycle to its phase-confirmation dialog.
- `UABattleManager.Update` no longer maps authoritative Space input directly to an extra-draw decision.
- `UABattleManager.DrawSingleCard` is now a no-op in authoritative presentation while retaining the existing non-authoritative draw path.
- Focused persistent-canvas PlayMode coverage verifies disable cleanup, stale-callback suppression, prompt restoration, owner-only destruction, and preservation of unrelated canvas UI for both controllers. A third focused test verifies authoritative `DrawSingleCard` emits no command.

`UAInMemoryMatchHost` scripted draws and the presenter's Yes callback were intentionally left unchanged.

## TDD evidence

The exact focused filter used for both RED and GREEN was:

```text
FYP.UA.Networking.Tests.UABattlePresenterTests.PersistentCanvasExtraDrawDialogFollowsPresenterLifecycle;FYP.UA.Networking.Tests.UABattlePresenterTests.PersistentCanvasPhaseDialogFollowsSectionLifecycle;FYP.UA.Networking.Tests.UABattlePresenterTests.AuthoritativeDrawSingleCardDoesNotEmitCommand
```

RED command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter '<exact filter above>' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\final-review-fix-red.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\final-review-fix-red.log'
```

RED result: **3 total, 0 passed, 3 failed, 0 skipped**. The two lifecycle tests failed because their detached dialogs remained active after owner disable. The authoritative draw test failed because it received one `DecideExtraDrawCommand`. Unity recorded exit code 2 in the log.

GREEN command:

```powershell
$arguments = @('-batchmode','-nographics','-projectPath','C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl','-runTests','-testPlatform','PlayMode','-testFilter','<exact filter above>','-testResults','C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\final-review-fix-green.xml','-logFile','C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\final-review-fix-green.log')
$process = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
exit $process.ExitCode
```

GREEN result: **3 total, 3 passed, 0 failed, 0 skipped**, process exit 0.

No broad suite was rerun, per instruction.

## Files

- `Assets/Script/Battle/UA/UABattleManager.cs`
- `Assets/Script/Battle/UA/UAPhaseSectionUI.cs`
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- `.superpowers/sdd/final-review-fix-report.md`

No scene, prefab, resource, or card-data file was modified.

## Cleanup

Both focused Unity runs deleted these tracked side-effect files; they were restored exactly from HEAD after each run:

- `Assets/AddressableAssetsData/link.xml`
- `Assets/AddressableAssetsData/link.xml.meta`

The generated `Assets/InitTestScene*.unity` test scene was removed automatically by Unity; an explicit asset search confirmed no generated temp scene or metadata remained. The pre-existing unstaged `.superpowers/sdd/progress.md` was preserved and excluded from this change.

## Self-review

- Dialog cleanup targets only the stored owned dialog reference; it does not search, disable, or destroy sibling canvas UI.
- `Hide` runs before destruction, so both callbacks are cleared even while Unity defers `Destroy` until frame end.
- Re-enable behavior remains snapshot/button driven: both tests reopen the prompt and successfully invoke a fresh callback before exercising destroy cleanup.
- The remaining `KeyCode.Space` branch is only the unchanged non-authoritative legacy draw shortcut.
- The authoritative manager contains no `RequestExtraDraw(true)` call after this change. The intentional scripted-host and presenter-confirmation calls remain present.
- `git diff --check` completed without errors. Only expected line-ending warnings were emitted by Git.

## Concerns

The prior full-suite audit in `.superpowers/sdd/task-6-ua-draw-report.md` still documents two unrelated EditMode scene/layout failures and two unrelated PlayMode Addressables failures. Those broad suites were intentionally not rerun for this narrowly scoped review fix, so this report retains `DONE_WITH_CONCERNS` even though all requested focused tests pass.
