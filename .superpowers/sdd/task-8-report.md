# Task 8：真实 Tutorial 全流程 PlayMode 验收

状态：**DONE**。最终 exact reviewed-source 完整套件 GREEN；已提交 `a85970099cc29e53aadab7201b32b8cecb2b5229`（`test: cover complete EVA tutorial flow`）。

## 范围与保护

在 `C:\Users\Inori\Unity\FYP` 的 `codex/public-network` 原地完成，基线 `34ad9f979ec7ea693f215580fda2884cbd9ad49f`，没有切换 branch 或 worktree。只提交新增的 `UATutorialFullFlowTests.cs`/meta，以及三个负责教程 presentation readiness 的 runtime 文件。没有提交 scene、ProjectSettings、Addressables、其他测试、workflow、报告、tmp 或 XML。

前一轮已有保护清单 `tmp/task8-protected-backup/manifest.json`。救援开始后重新按当前字节建立 `tmp/task8-salvage-protected-backup/manifest.json`，共 **3,820 项**，包含原有场景/meta、ProjectSettings、Addressables、字体、根 XML、Tools、`.superpowers/sdd` 和已有 tmp 文件。runner 使用新的 `task8-salvage-*` 入口和输出，finally 只从新的保护清单恢复，逐项校验 SHA256。旧 workflow/report/tmp 字节均保留；原有同名 Task 8 报告另在 fresh backup 中保存，正式报告仅在所有 runner 结束后有意更新。

所有有效 Unity 运行均为 native Windows PowerShell、`Start-Process -WindowStyle Hidden`、单个有界 Unity 进程。救援首个 sandbox 运行停在 licensing，没有发现测试或生成有效 XML，不计 RED。核对 Win32_Process 的实际 task-owned Unity PID5800、parent20980 和 projectPath 后停止它，等 finally 输出 `PROTECTED_RESTORE=SHA256_MATCH` 才以 require_escalated 启动原生复核。日志中的 Player connection 21044 不是 Unity 进程号。

## 三个真实验收测试

- `BootstrapThroughEightLessonsSummaryRestartAndExitUsesRealUi`：从实际 `UA Tutorial Bootstrap` 经生产 owner 进入 `UA Battle Zone`，逐步操作真实 Continue、Phase Selection Menu、End confirmation、与拖放同一 `ReportDropIntent` adapter、卡牌点击 relay、Field Card Action Menu/Attack、Card Selection Modal 的 token 卡牌和 Confirm、Block Confirmation/No/Yes、blocker、Summary/Play Again、Pause/Exit。按钮与卡牌操作先用 EventSystem raycast 证明目标是首个可触达命中，不用 `Button.onClick.Invoke` 绕开遮挡。每次目标可达断言同时选一张整个高亮矩形外的真实非目标手牌，断言raycast顶层不是任一 Battle card relay；若顶层是Spotlight遮罩，从真实top hierarchy派发pointer点击，检查精确反馈和revision不变；modal遮挡分支也检查revision不变，无有效采样直接失败。
- 每个合法玩家规则命令之前，经场景配置的 adapter 发送另一个错误命令，检查 revision 不变、可见反馈精确为 `Follow the highlighted step.`，且 gate denial 不变成 Recovery。两个 Continue 是无规则命令的介绍导航，仍验证真实按钮可达、英语 coach 和 revision3。
- 八课逐步断言完整 English title/body 和 `Tutorial n / 8`；真实 controller 正在运行时，教程 readiness 与 input 都必须为 false；以条件式逐帧等待归还控制，不加入 sleep、不人为推进时间。system turn 和 trigger 同样锁住输入。
- 起始手牌 069、069、071、074、080、094、100，Life 首084，Deck 前两张085、074；实际 normal draw 得085，Draw Trigger 显示084，并令074手牌总数为2。
- 第一张069的同一 instance 从 Energy 移入 Front，BP1000；第八课按 `PendingAttack.AttackerInstanceId` 定位正在攻击的对手卡，精确断言该攻击者 BP2000，而不是任意前排有一张 BP2000；真实 blocker 点击后该069 instance 进入 Outside。
- 到 revision36/第八课 Summary，始终没有 Match Result popup。Play Again 真实重载 Battle、新 MatchId、revision3，并比较起始 hand/Life/完整Deck顺序；Pause/Exit 载入实际 Main Menu，销毁 persistent Tutorial owner。
- `RealProcessorRejectionsShowRecoveryThenFatalOnlyRestartAndExit`：故障注入仅越过 host 私有 Submit 边界，让真实 MatchCommandProcessor 处理 missing-instance 命令，不写 MatchState。三次本方 processor rejection 显示 Recovery；Retry 保留 revision 并恢复控制。对手 rejection 显示精确 `Tutorial cannot continue.`，仅 Restart Tutorial / Exit to Main Menu 可见，停止 automation，再验证 Restart/Exit。
- `EntryAnimationLocksPlayerUntilPresentationCompletes`：实际场景 Entry 运行时，教程 readiness/input 都锁住，完成后两者恢复且 revision 不变。

所有 state 读取仅用于初始顺序与 restart 比较；不直接修改规则状态，不复制 tutorial 规则脚本，也不加入 test-only production branch。

## RED、根因和最小修正

早期 fixture 迭代的不正确等待/modal定位没有计入 production RED：课5需要等 ExtraDraw 消费完；新 UI 需要首个 render frame才可 raycast；生产场景实际使用 Card Selection Modal，最终定位真实 token 卡牌与 Confirm，未降低断言。

原始真实 RED `tmp/task8-red-ui-PlayMode.xml` 为 **2 total / 1 passed / 1 failed**，完整流报 `real presentation must lock input during animation`。`tmp/task8-red-animation-PlayMode.xml` 为 **3 / 0 / 3**，全部报 `running animation must block tutorial commands; Expected False, But True`。同时清理真实 scene 稳定出现：

```text
MissingReferenceException: The object of type 'UAFieldCardActionMenu' has been destroyed but you are still trying to access it.
UAFieldCardActionMenu.Hide() ... UAFieldCardActionMenu.cs:82
UABattlePresenter.ClearReadOnlyInspection() ... UABattlePresenter.cs:349
UABattlePresenter.OnDisable() ... UABattlePresenter.cs:236
```

保留有 RED 依据的三个 Unity fake-null guard：OnDestroy、OnDisable、ClearReadOnlyInspection 的 `fieldActionMenu?.Hide()` 改成 `if (fieldActionMenu != null) fieldActionMenu.Hide()`。

前一轮把全部 deferred / running 动画条件直接并入全局 `AllowsInteraction`，focused `tmp/task8-green-PlayMode.xml` 的 **3 / 3 / 0** 通过，但其所谓 `full-green` 文件实际是 **1000 / 997 / 3**，不能称 GREEN。三个原始失败如下：

1. `UABattlePresenterTests.BindingDoesNotReopenInteractionDuringReturnAnimation`，5244行，Return完成后 `Expected True, But False`。
2. `UABattlePresenterTests.ReturnAnimationFreezesSourceDeckCountPanelAndInput`，5202行，同一恢复失败。
3. `UALanFullMatchAcceptanceTests.DamageTwoThenImpactOneChoosesOneOriginalLifeAfterWonBlock`，`DealThreeLifeThroughLan:1167 -> FlushClientOnly:754`，`No client message was queued for match command; Expected True, But False`。

救援 fresh native RED `tmp/task8-salvage-native-red-PlayMode.xml` 为 **6 / 3 / 3**，精确复现上述三项；教程三项通过。LAN 不是 flaky 或 baseline：其 setup 同步提交多次 Entry/Draw revision 后立刻经 boundInput RequestAttack；全局新锁经 `UANetworkBattleBinding.RefreshInteractionAvailability` 关掉 input，导致命令未排队。Return 的 controller PlayQueue 在 `completion?.Invoke()` 之后才把 runner 置 null；完成回调先清 deferred flag、再用全局 AllowsInteraction 恢复 input 时，新的 IsPlaying 条件仍为 true，input 留在 false。

因此撤销全局 getter 的扩宽，完整恢复普通/LAN 的既有语义；不改 completion 恢复代码，不加 queue/mode mutable flag。新增只读 `UABattlePresenter.AllowsTutorialInteraction = AllowsInteraction && !HasDeferredAnimations() && !combatAnimation.IsPlaying`（含 Unity null guard），仅教程使用。教程自动动作和玩家命令必须共用此边界：

- `UATutorialBootstrapRuntimeOwner.Update`：overlay presentation readiness 和 host.Tick 参数。
- `UATutorialMatchHost.BattleView.AllowsInteraction`：该类是 host 文件中的 **private sealed class**，只由此 host 的 public constructor 实例化，LAN/Online binding 未共享它。Host.Tick 在判断 presentationReady 前先 RefreshInteraction，SubmitPlayer 也读该 view，因此只改 owner 会重新开启教程 input，这一行必须同步接入。
- 普通 `UANetworkBattleBinding.RefreshInteractionAvailability` 继续读未扩宽的 `AllowsInteraction`。

这就是在原 brief 单文件边界之外扩成三个 runtime 文件的精确原因，已由协调者授权：同一只读教程就绪契约需要两个教程调用者，无附带重构或 test-only flag。

先以新 getter 仅 alias 原 AllowsInteraction 的状态跑 contract RED：`tmp/task8-salvage-contract-red-PlayMode.xml` **6 / 3 / 3**；两个 Return 和 LAN 全部 Passed，三个教程全部在 `Observe:302` 报 `running animation must block tutorial commands; Expected False, But True`。然后仅给教程 getter 加动画条件，fresh focused `tmp/task8-salvage-focused-green-PlayMode.xml` **6 / 6 / 0**，证明该窄边界同时解决教程漏锁和三项扩宽回归。

## 原生命令和精确结果

```powershell
$taskFocusedFilter = 'FYP.UA.Networking.Tests.UABattlePresenterTests.BindingDoesNotReopenInteractionDuringReturnAnimation;FYP.UA.Networking.Tests.UABattlePresenterTests.ReturnAnimationFreezesSourceDeckCountPanelAndInput;FYP.UA.Networking.Tests.UALanFullMatchAcceptanceTests.DamageTwoThenImpactOneChoosesOneOriginalLifeAfterWonBlock;FYP.UA.Networking.Tests.UATutorialFullFlowTests'
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter $taskFocusedFilter -Phase salvage-native-red -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter $taskFocusedFilter -Phase salvage-contract-red -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter $taskFocusedFilter -Phase salvage-focused-green -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase salvage-full-green -TimeoutSeconds 600
```

wrapper复用未改动的 `Tools/RunUnityTests.ps1`，focused仅对新临时副本注入 testFilter。每轮读取实际 XML total/passed/failed；不以 native entry 退出0代替测试通过。focused final打印 `Unity PlayMode tests passed: 6`、`VERIFIED_EXIT_CODE=0` 和 `PROTECTED_RESTORE=SHA256_MATCH`。final focused XML duration52.3899391秒；原始首轮full duration326.9807098秒，实际有3失败。

最终 exact reviewed-source：`tmp/task8-salvage-reviewed-full-green-PlayMode.xml` **1000 total / 1000 passed / 0 failed / 0 skipped**，duration 342.8471133 秒；日志 `Logs/UnityTests-PlayMode-20261030T051320156Z.log`。native entry exit0、VERIFIED_EXIT_CODE0、PROTECTED_RESTORE=SHA256_MATCH。五个source SHA256与focused后记录逐项匹配。保护最终审计与提交如下。

## 限制

headless 日志仍有既有 card art address warning（例如 `images/UA44BT_EVA-1-069C`）。此任务验证真实 scene/UI触达、规则和动画生命周期，不把 headless PlayMode 冒充卡图视觉验收。没有改 Addressables、卡图、scene/builder 或联网规则。

## 最终审查与额外复核

第一轮窄契约完整套件 `tmp/task8-salvage-full-green-PlayMode.xml` 实际为 **1000 / 999 / 1**，duration332.5540302秒，三个原始回归和三个教程均通过；唯一新失败是 `UABattlePresenterTests.FailedPublicArtLoadFallsBackToSleeveWithoutFallback`：

```text
Expected log did not appear: [Warning] Regex: Failed to load card art 'tests/failing-public-face': Test sprite failure\.
```

没有将它称为 GREEN 或无依据归为 baseline。已追踪该测试10795–10796行：DeferredArtLoader.Fail之后只 `yield return null`，而其12009行的 TaskCompletionSource 使用 `RunContinuationsAsynchronously`。`CardSpriteProvider.AcquireAsync` 到 `CardArtBinder.BindLoadedSpriteAsync` 的 warning/finally 需要异步 continuation，单帧不能保证已完成；底层 `CardArtBinderTests.Bind_same_address_retries_after_the_previous_load_failed` 对同一情况等待 `!binder.IsLoading`。本任务runtime没有改该加载路径；为遵守提交范围，没有改其他测试或卡图runtime。

对失败测试及成功加载 sibling 的定向复核 `tmp/task8-salvage-art-focused-PlayMode.xml` 为 **2 / 2 / 0**，duration1.7679023秒。之后完整复核 `tmp/task8-salvage-final-full-green-PlayMode.xml` 为 **1000 / 1000 / 0**，duration336.2641053秒。保留全部失败和成功证据，记录一次观测到的异步warning时序风险，不隐藏失败。

requesting-code-review 的独立只读审查发现一项 Important：原先只证明 intended target 可达，没有直接证明非目标 Battle UI 被挡住。按 receiving-code-review 核对实际 `UATutorialSpotlight` 的四块 raycast blocker及高层modal关系后，在新增测试 `AssertReachable` 增加 `AssertNonTargetBlocked`：实际错误手牌位置 raycast，排除整个 intended/focus 矩形，断言顶层非任何 Battle card relay；只向真实top hierarchy发Spotlight点击并验证feedback，所有路径revision不变，无可用非目标不允许skip。高层modal路径不点可能关闭modal的背景，只验证真实Battle卡被挡住。原有正确目标可达和错误adapter gate断言全部保留。

实际复审已关闭Important，允许范围内未发现其他新增Critical/Important/Minor。没有把静态review当作运行证据。新增断言后focused `tmp/task8-salvage-mask-focused-green-PlayMode.xml` 为 **3 / 3 / 0**，duration28.0825023秒，`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。随后再次完整运行，最终必须以下方 exact reviewed-source XML 为准，不沿用修改前1000/1000。该最终源码SHA256另存 `tmp/task8-salvage-reviewed-source-hashes.json`。

新增复核命令同一wrapper：

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FailedPublicArtLoadFallsBackToSleeveWithoutFallback;FYP.UA.Networking.Tests.UABattlePresenterTests.ResolvableAuthoritativeCandidateBindsPublicFaceArt' -Phase salvage-art-focused -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase salvage-final-full-green -TimeoutSeconds 600
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter 'FYP.UA.Networking.Tests.UATutorialFullFlowTests' -Phase salvage-mask-focused-green -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-salvage-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase salvage-reviewed-full-green -TimeoutSeconds 600
```

## 最终保护与提交清单

最终保护证据：`tmp/task8-salvage-final-protection.json`。runner finally先恢复全部 3820 项并逐项SHA256_MATCH；之后正式报告是唯一有意更新的保护路径（清单含 2 项对应条目）。其余 3818 项最终复查 **0 mismatch**；五个 reviewed source SHA256全部一致。`git diff --check`无空白错误；新meta GUID只出现一次。

提交allowlist固定为新增FullFlow cs/meta、UABattlePresenter、Tutorial Host、Tutorial Bootstrap owner五个文件。`git diff --cached --name-only`与allowlist五项完全一致，`git diff --cached --check`通过后提交。commit：`a85970099cc29e53aadab7201b32b8cecb2b5229`；parent仍为基线 `34ad9f979ec7ea693f215580fda2884cbd9ad49f`，branch仍为 `codex/public-network`。提交仅五项、430 insertions/6 deletions；报告/tmp/XML/workflow均未提交。提交后index为空，五个reviewed source物理SHA256仍全部MATCH。

## 正式审查补充：错误输入必须产生本次新反馈

正式 Task 8 review 发现一项 Important：旧 `Wrong()` 仅检查当前可见 feedback label，前一步真实遮罩点击已可能留下同样的 `Follow the highlighted step.`；如果本次错误 adapter action 静默返回，旧文字仍可令断言通过。这是验收覆盖缺口，不能沿用此前绿色结果。

仅修改 `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`：`Wrong` 改为 coroutine，每次 action 前临时订阅公开 `host.FeedbackRequested`，只记录本次订阅期间的事件 count/text；执行 action 并观察一个 Unity frame后，要求恰好 **1** 个新事件、事件文本精确为 `Follow the highlighted step.`。同时保留可见 label、revision 不变和 Recovery 关闭的断言。订阅在 `try/finally` 中无条件取消，四个 caller 都 `yield return Wrong(...)`；既有 Life modal 前的 render frame并入该观察帧，没有任意 sleep。前面的遮罩点击不在本次订阅窗口内，不能计入新事件。

新的 fresh 保护清单 `tmp/task8-feedback-protected-backup/manifest.json` 共 **3,789 个规范化且不重复路径**，以本次 follow-up 开始时的当前字节保存原有 workflow/report/tmp/受保护资产。runner只使用新的 `task8-feedback-*` 入口和输出，不使用旧 finally 清单，不覆盖旧报告和证据。仅在所有 runner finally 完成后有意追加本报告。

原生 Windows PowerShell命令：

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-feedback-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter 'FYP.UA.Networking.Tests.UATutorialFullFlowTests' -Phase feedback-focused-green -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-feedback-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase feedback-full-green -TimeoutSeconds 600
```

Focused：`tmp/task8-feedback-focused-green-PlayMode.xml` **3 total / 3 passed / 0 failed / 0 skipped**，duration27.4969013秒；native exit0、VERIFIED_EXIT_CODE0、PROTECTED_RESTORE=SHA256_MATCH。新的 exact test source SHA256另存 `tmp/task8-feedback-reviewed-source-hash.json`。

完整：`tmp/task8-feedback-full-green-PlayMode.xml` **1000 total / 1000 passed / 0 failed / 0 skipped**，duration 339.1708548 秒；日志 `Logs/UnityTests-PlayMode-20261030T052853378Z.log`。native exit0、VERIFIED_EXIT_CODE0、PROTECTED_RESTORE=SHA256_MATCH。exact test source SHA256与focused后的记录一致。

按协调者明确的SDD流程，完整GREEN/保护匹配后先仅提交该test，再由root基于新commit的updated review-package完成正式复审；本追加记录不提前宣称正式复审通过。follow-up提交与最终保护证据如下。


最终保护：`tmp/task8-feedback-final-protection.json`。runner先恢复全部 3789 项并逐项SHA256_MATCH；之后本报告为唯一有意追加路径（1 项）。其余 3788 项最终 **0 mismatch**，exact test source SHA256仍MATCH。

follow-up commit：`59fc38f25af16c696bfc003b7a42486d03aabfd6`，message精确为 `test: require fresh tutorial rejection feedback`；parent `a85970099cc29e53aadab7201b32b8cecb2b5229`。cached allowlist确认仅`Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`，`git diff --cached --check`通过；提交1文件、23 insertions/10 deletions。报告/tmp/XML未提交，提交后index为空、exact test源SHA256仍MATCH。正式复审由root基于此新增commit继续执行。
