# Task 8：完整 Tutorial PlayMode 验收

状态：验证中，未提交。

## 范围和保护

在 `C:\Users\Inori\Unity\FYP`、`codex/public-network` 原地工作，起点 `34ad9f979ec7ea693f215580fda2884cbd9ad49f`，未切换 branch/worktree。初始状态保存为 `tmp/task8-initial-status.txt`、`tmp/task8-initial-head.txt`。此前 `.superpowers/sdd` 工作流改动和 `tmp/task5-*`/`task6-*`/`task7-*` 全部保留，不纳入提交。

建立 `tmp/task8-protected-backup/manifest.json`，保护1467个既有 tracked scene/meta、ProjectSettings、Addressables、根 TestResults XML、字体、workflow/Tools文件，逐项保存原始字节和 SHA256。每次有界runner在 finally 逐项恢复并验证 `PROTECTED_RESTORE=SHA256_MATCH`。runner只使用新 `tmp/task8-*` 输出，不覆盖既有workflow/tmp。报告在所有runner结束后才正式写入，不提交报告/tmp/XML。

## 测试路径

新增 `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs` 与 meta，三个 UnityTest：

- `BootstrapThroughEightLessonsSummaryRestartAndExitUsesRealUi`：实际 `SceneManager.LoadSceneAsync("UA Tutorial Bootstrap")` 经生产owner进入实际 `UA Battle Zone`。实际 Continue、Phase Selection Menu、End确认、卡牌输入adapter、卡牌点击relay、Field Card Action Menu/Attack、生产 Card Selection Modal 的 token对应卡牌及Confirm、Block Confirmation/No和Yes、blocker点击、Summary/Play Again、Pause/Exit。按钮和卡牌操作前以实际 EventSystem raycast验证第一命中属于目标，确保玩家能触达；不以 `Button.onClick.Invoke` 绕过UI遮挡。移动/出牌经与拖放相同的 `ReportDropIntent` adapter进入规则链。
- 每个合法玩家规则命令之前，通过场景已配置的 `UAInputCommandAdapter`发送另一个命令，断言revision不变且可见feedback精确为 `Follow the highlighted step.`，并检查gate denial不会产生Recovery。两个Continue为无规则命令的介绍导航，input按要求关闭，断言其真实按钮可达、完整English coach、revision仍为3。
- 逐步检查八课English title/body及 `Tutorial n / 8`。通过真实controller的running状态断言 `presenter.AllowsInteraction=false`、input关闭；条件式逐帧等待控制恢复，未使用sleep或人为时间推进。系统turn/trigger同样锁input。
- 开始手牌固定069、069、071、074、080、094、100；Life首084；draw前两张085、074。实际normal draw得到085，Draw Trigger的RevealedLife是084，trigger后074总数2。BP1000的第一张069挡BP2000后同一instance进入Outside。完成到revision36/课8Summary，并全程断言 `UAMatchResultDialog.IsShowing=false`。
- Play Again后真实重载Battle、新MatchId、revision3，逐项比较同一初始手牌、Life与完整Deck顺序；Pause/Exit真实载入 `UA Main Menu`并销毁DontDestroyOnLoad owner。
- `RealProcessorRejectionsShowRecoveryThenFatalOnlyRestartAndExit`：仅故障注入调用host私有Submit边界，仍由真实 `MatchCommandProcessor`处理missing-instance命令，绝不写MatchState；3次本方拒绝得到Recovery、Retry不回退revision并归还控制；对手拒绝得到精确 `Tutorial cannot continue.`，仅 `Restart Tutorial`、`Exit to Main Menu` 可见，停止automation，并验证Restart/Exit。
- `EntryAnimationLocksPlayerUntilPresentationCompletes`：实际生产scene出牌Entry动画正在运行时拒绝player interaction，动画完成后 `AllowsInteraction`和input恢复且revision不变。

测试只读取state用于初始牌序与restart比较，不修改state，不复制规则脚本，不添加test-only production branch。

## RED与最小修复

第一次sandbox运行卡在Unity licensing，确认task-owned Unity PID后停止，让finally完成恢复；此运行不计RED。之后一律使用native Windows PowerShell和单个有界Unity进程。

fixture迭代的早期失败（不计production RED）：课5刚发布时ExtraDraw尚未自动消费，改为等待 `PendingDecision==null`；新激活UI需要首个render frame后才可raycast；真实scene使用Card Selection Modal而非inline候选fallback，因此改为定位实际modal和token卡牌/Confirm。未降低最终验收断言。

真实RED：`tmp/task8-red-ui-PlayMode.xml`，2 total / 1 passed / 1 failed。Recovery/Fatal/Restart/Exit通过，完整八课在Summary前后的强制动画检查失败：

```text
real presentation must lock input during animation
Expected: True
But was:  False
```

同时完整流程cleanup稳定复现真实Unity fake-null错误（`tmp/task8-red-boundary-PlayMode.xml`与red-ui均有）：

```text
MissingReferenceException: The object of type 'UAFieldCardActionMenu' has been destroyed but you are still trying to access it.
UAFieldCardActionMenu.Hide () (at Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs:82)
UABattlePresenter.ClearReadOnlyInspection () (at Assets/Script/Network/Presentation/UABattlePresenter.cs:349)
UABattlePresenter.OnDisable () (at Assets/Script/Network/Presentation/UABattlePresenter.cs:236)
```

补上Entry定向回归与running动画强断言后的真实RED：`tmp/task8-red-animation-PlayMode.xml`，3 total / 0 passed / 3 failed，三例均精确失败：

```text
running animation must block tutorial commands
Expected: False
But was:  True
```

根因：`UABattlePresenter.AllowsInteraction`原来只检查 `animationInteractionDeferred`；该flag只为ReturnToDeck设置true，其他实际Entry/Draw/Block及queued deferred presentation没有到达host readiness边界。正确边界应检查所有 `HasDeferredAnimations()` 和实际 `combatAnimation.IsPlaying`，并由已有host Tick在它们清除后恢复控制，不引入可能滞留的新flag。生命周期的 `fieldActionMenu?.Hide()` 使用CLR null语义，会对已销毁Unity对象调用方法。

只改 `Assets/Script/Network/Presentation/UABattlePresenter.cs`：AllowsInteraction新增一行检查全部deferred/running动画；OnDestroy/OnDisable/ClearReadOnlyInspection三处改为Unity `!= null` guard。总计4 insertions / 3 deletions。未改scene、builder、规则、director、host、adapter或其他runtime。

## 原生命令与结果

全部有效测试用：

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter FYP.UA.Networking.Tests.UATutorialFullFlowTests -Phase red-animation -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter FYP.UA.Networking.Tests.UATutorialFullFlowTests -Phase green -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase full-green -TimeoutSeconds 600
```

wrapper复用 `Tools/RunUnityTests.ps1`，focused时仅临时副本增加 `-testFilter`。每轮native `Start-Process -WindowStyle Hidden`、bounded WaitForExit，完成后检查XML的actual total/passed/failed及finally hash。

Focused GREEN：`tmp/task8-green-PlayMode.xml`，`Logs/UnityTests-PlayMode-20261029T174331780Z.log`：**3 total / 3 passed / 0 failed**，native entry exit0、VERIFIED_EXIT_CODE0、SHA256_MATCH。完整路径22.517675秒，Entry回归2.234914秒，Recovery/Fatal1.828662秒。没有任意sleep。

完整Networking：待填写。

## 自审和限制

所有玩家规则仍走生产MatchCommandProcessor。静态怀疑的PassBlock target并未要求production修复：真实Block Confirmation动态dialog位于可触达层，主路径真实No/Yes按钮raycast均通过，不以猜测修改resolver。

Headless日志中有既有card art catalog address缺失warning（例如 `images/UA44BT_EVA-1-069C`）；本任务验证scene/UI交互、规则和动画生命周期，不将headless测试冒充卡图视觉验收。没有改Addressables或下载/生成卡图。

最终保护audit、allowlist和commit待填写。
