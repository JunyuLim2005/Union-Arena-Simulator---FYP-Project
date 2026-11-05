
## 独立 review Important 修复：动画锁等待文案

独立 review 指出：`UATutorialOverlayUI.Draw` 的等待 body 仅检查 `current.InputBlocked`，而真实动画期间 Host.CurrentView 可仍是 player step；`Host.Tick(false)` 不会改变该 view，因此关闭 spotlight hole / 隐藏 Hint 后仍可能显示玩家指令。核查现有 Draw、SetPresentationReady 和 Host.Tick 后确认 finding 成立。使用 receiving-code-review 与 test-driven-development，先补 RED，再最小 GREEN。

只在 `AnimationLockClosesHoleAndRestoresTheCurrentTarget` 补两条行为断言：`SetPresentationReady(false)` 后 body 必须是 `Opponent is taking a turn…`；恢复 true 后必须还原 `Play this card to your Energy Line.`。没有改 Host、规则、scene 或测试数量。

Native Windows PowerShell 命令（review wrapper 仍调用 unchanged `Tools/RunUnityTests.ps1`，focused 只在 tmp runner 加 testFilter）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-review-bounded-tests.ps1 -Platform PlayMode -Phase red -TestFilter FYP.UA.Networking.Tests.UATutorialOverlayUITests -TimeoutSeconds 300
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-review-bounded-tests.ps1 -Platform PlayMode -Phase focused-green -TestFilter 'FYP.UA.Networking.Tests.UATutorialOverlayUITests|FYP.UA.Networking.Tests.UATutorialBootstrapRuntimeOwnerTests' -TimeoutSeconds 300
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-review-bounded-tests.ps1 -Platform PlayMode -Phase full-green -TimeoutSeconds 600
```

RED：`Logs/UnityTests-PlayMode-20261029T123345970Z.log`，`tmp/task6-review-red-PlayMode.xml`，15 total / 14 passed / 1 failed，`VERIFIED_EXIT_CODE=1`。原始错误：

```text
FYP.UA.Networking.Tests.UATutorialOverlayUITests.AnimationLockClosesHoleAndRestoresTheCurrentTarget
Expected string length 26 but was 35. Strings differ at index 0.
Expected: "Opponent is taking a turn…"
But was:  "Play this card to your Energy Line."
```

观察 RED 后，仅将等待判定改为 `(current.InputBlocked || !presentationReady) && !current.ShowContinue && !IsBlockingModalVisible`，保留 introduction 与 modal 的原有分支，恢复 ready 时自然还原 current.Body。

Focused GREEN：`Logs/UnityTests-PlayMode-20261029T123521464Z.log`，`tmp/task6-review-focused-green-PlayMode.xml`，26 total / 26 passed / 0 failed（15 UI + 11 owner）。`Unity PlayMode tests passed: 26`、`NATIVE_ENTRY_EXIT_CODE=0`、`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。

本轮开始前再次记录 status 为 `tmp/task6-review-initial-status.txt`；重新建立耐久保护备份 `tmp/task6-review-protected-backup/manifest.json`，2921 项，保留当前中文报告及父代理的新 workflow 状态。每次 run 在 finally 精确恢复并比较 SHA256，避免使用上一轮原始备份覆盖新状态。报告待最后 runner 结束后追加，不提交 report/tmp/XML。

自审：改动只影响动画锁时的 coach body；原有系统等待、Continue introduction、Pause/Recovery/fatal/Summary 状态以及解锁后原步骤 body 均保留。没有复制规则、改变 Host.Tick、提交命令、修改 scene，源码/测试只有上述两处文件。
