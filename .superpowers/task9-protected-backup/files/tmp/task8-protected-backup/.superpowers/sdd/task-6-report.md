# Task 6 中文实施报告

工作分支 `codex/public-network`，起点 `a1c517db5776ca215df67f6f6879d3bac6eadebc`。原地实施，没有切换 branch/worktree。已读完整 Task 6 brief，使用 test-driven-development、ponytail 和 verification-before-completion；未运行 `dotnet build`。

## 范围与实现

新增 `UATutorialSpotlight`、`UATutorialTargetResolver`、`UATutorialOverlayUI`、`UATutorialOverlayUITests` 和对应 meta。Overlay/Spotlight 仅绑定 SceneBuilder 创建的 serialized refs，不在生产 `Awake` 创建 hierarchy；缺少必需 refs 会明确抛错。测试的 `CreateOverlay` helper 独立构造最小 UI。

四个 blocker 按 Left/Right/Top/Bottom 顺序，使用 target world corners 转到 overlay local space，洞外区域互不重叠，边框扩展 8 px。无目标、系统行动、动画锁、modal 使用全屏 blocker。coach 保持 24 px safe margin，覆盖 1920×1080、1600×900、1280×720。Continue 属于 coach 内部，先布置 coach 再计算洞，避免 coach 依据自身按钮位置每帧换边。

Resolver 固定区域使用 serialized refs；卡牌只以 `instance:` + TargetInstanceId 调用 presenter 的只读 `TryGetCardRect`，不暴露额外卡牌身份、不改变 visual 所有权。固定 refs 缺失明确失败，None/暂时未重建的 card visual 可返回 null。Owner 逐帧通过现有 resolver 重试，不逐帧 scene search。

Overlay 渲染 view 的英文 title/body/hint 和 `Tutorial {LessonNumber} / 8`。生产使用 Time.unscaledTime，测试注入 clock。六秒无有效操作显示 Hint，错误点击和同状态重渲染不重置 timer；Director 前进会 NotifyValidAction，不自动操作。shaded click 只显示 `Follow the highlighted step.`，不会提交 battle command。系统显示 `Opponent is taking a turn…`。Esc 切换暂停，按钮只有 `Resume`、`Restart Tutorial`、`Exit to Main Menu`；fatal/summary 忽略 Esc。Recovery 按钮为 `Retry Step`、`Restart Tutorial`、`Exit to Main Menu`；fatal 仅 Restart/Exit。Summary 使用 `Tutorial Complete`、`Play Again`、`Return to Main Menu`。固定 caption 由组件设置，避免依赖场景作者填英文。

Owner 在 Battle 加载时要求唯一 Overlay/Resolver，查找包含 inactive 场景 authoring root，并激活 tutorial overlay。集中 Resolve+Render，初次读取 host.CurrentView，订阅 ViewChanged/FeedbackRequested。Continue/Retry 走 Host，Pause/Resume 同步 Host.SetPaused，Restart/Exit/PlayAgain 走 owner。Update 使用 `host.Tick(presenter.AllowsInteraction && !overlay.IsBlockingModalVisible)`。所有 gameplay 仍由现有 Host/MatchCommandProcessor 权威驱动，没有复制规则、直接改 MatchState 或更改 LAN/Online/普通 Battle 的绑定。

父代理明确批准两个必要范围扩展：`UABattlePresenter.AllowsInteraction` 从 internal 扩为 public 只读，供 Assembly-CSharp owner 使用；`UATutorialBootstrapRuntimeOwnerTests.cs` 两个既有 Battle binding fixture 及必要 helper 补 Overlay/Resolver，以满足 require-one 新合约。除此之外 presenter 仅添加 `TryGetCardRect`。

## 测试命令与 runner

所有运行有界、串行，不并发启动 Unity。使用 native Windows PowerShell，Unity 6000.3.9f1，以及 unchanged `Tools/RunUnityTests.ps1`。完整程序集通过原始 shared runner 执行；focused 在 tmp 中复制该 runner，仅加 `-testFilter`。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase native-focused-red -TestFilter FYP.UA.Networking.Tests.UATutorialOverlayUITests -TimeoutSeconds 240
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-bounded-tests.ps1 -Platform PlayMode -Phase inactive-red -TestFilter FYP.UA.Networking.Tests.UATutorialBootstrapRuntimeOwnerTests -TimeoutSeconds 300
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-bounded-tests.ps1 -Platform PlayMode -Phase review-red -TestFilter FYP.UA.Networking.Tests.UATutorialOverlayUITests -TimeoutSeconds 300
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-bounded-tests.ps1 -Platform PlayMode -Phase layout-red -TestFilter FYP.UA.Networking.Tests.UATutorialOverlayUITests -TimeoutSeconds 300
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-bounded-tests.ps1 -Platform PlayMode -Phase layout-focused-green -TestFilter 'FYP.UA.Networking.Tests.UATutorialOverlayUITests|FYP.UA.Networking.Tests.UATutorialBootstrapRuntimeOwnerTests|FYP.UA.Networking.Tests.UABattlePresenterTests.FailedPublicArtLoadFallsBackToSleeveWithoutFallback' -TimeoutSeconds 300
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task6-bounded-tests.ps1 -Platform PlayMode -Phase verified-full-green -TimeoutSeconds 600
```

初次 sandbox Unity 停在 `Logs/UnityTests-PlayMode-20261029T114813841Z.log`：`[Licensing::Module] Licensing is not yet initialized.`。native inventory 验证后只停止任务拥有的 Unity PID 30992。sandbox timeout 清理还遇到 `Access to a CIM resource was not available to the client.`；保留原始证据，改用 native execution。shared runner 的 Start-Process -Wait 在 Unity 编译退出后仍等待进程树；确认无 Unity 后停止任务 PowerShell child PID 39352，让外层 finally 恢复保护文件。随后 task-local entry 将本次 invocation 的 Start-Process 等待收窄为 process.WaitForExit，并保留 handle；不改 shared runner。wrapper 以新 XML 的 total/passed/failed 独立判定成功；缺 XML、失败或 timeout 均返回失败，不相信 native PowerShell 偶尔在编译失败时返回的 0。

## RED/GREEN 证据

1. 首次有效 RED：`Logs/UnityTests-PlayMode-20261029T114927797Z.log`，production types 尚未写入。原始错误：

   ```text
   Assets\Tests\PlayMode\UATutorialOverlayUITests.cs(18,17): error CS0246: The type or namespace name 'UATutorialOverlayUI' could not be found (are you missing a using directive or an assembly reference?)
   Scripts have compiler errors.
   Exiting without the bug reporter. Application will terminate with return code 1
   ```

2. 初版 UI focused GREEN：`tmp/task6-focused-green-PlayMode.xml`，10/10。随后按 Task 7 边界改为 serialized refs，删除生产 hierarchy 创建逻辑。

3. inactive scene-authoring RED：`tmp/task6-inactive-red-PlayMode.xml`，11 total / 9 passed / 2 failed。`BattleLoadReplacesAuthorityAndRestartDisposesHost` 与 `MissingBattlePresentersDisableAuthorityAndClearDisposedHost` 均 `Expected: not null / But was: null`。观察失败后才让 owner 包含 inactive root 并激活 Overlay。

4. fixture 更正完整保留：`activity-red` 曾报 `CardUsageRestrictionPolicy does not contain a constructor that takes 2 arguments`，改用既有 Restrictions factory；`activity-red-valid` 的两个测试设置错误为模拟 now 没有在 SetUp 归零，以及尝试 Director 不允许的 EndFirstTurn AdvancePhaseCommand（revision 仍为 5）。只纠正测试设置/合法流程，没有放宽 gate。正确 owner integration 测试通过真实 Host 验证 Continue、错误 shaded click 不改 revision、Pause 阻止命令、Resume 恢复合法命令、PlayAgain/Exit 场景路由。

5. serialized authoring focused GREEN：`Logs/UnityTests-PlayMode-20261029T120152751Z.log`、`tmp/task6-authored-focused-green-PlayMode.xml`，23/23。

6. 首轮完整 Networking GREEN：`Logs/UnityTests-PlayMode-20261029T120245637Z.log`、`tmp/task6-full-green-PlayMode.xml`，994 total / 994 passed / 0 failed。

7. 自审回归 RED：`Logs/UnityTests-PlayMode-20261029T120854003Z.log`、`tmp/task6-review-red-PlayMode.xml`，14 total / 12 passed / 2 failed。`ComponentSetsTheExactEnglishControlCopy` 期望 `Continue`，实际 `<string.Empty>`；`RecoveryEscapeSurvivesHostRefreshAndResumeRestoresRecovery` 期望 `Resume`，实际 `Retry Step`。观察 RED 后只添加固定英文 caption，并仅在进入 Recovery 时关闭旧 Pause，重复 Host 渲染保留用户 Pause。

8. 上述修复 focused GREEN：`Logs/UnityTests-PlayMode-20261029T121031139Z.log`、`tmp/task6-final-focused-green-PlayMode.xml`，25/25。

9. 第二轮完整程序集：`Logs/UnityTests-PlayMode-20261029T121129383Z.log`、`tmp/task6-final-full-green-PlayMode.xml`，996 total / 995 passed / 1 failed。唯一失败为既有 `UABattlePresenterTests.FailedPublicArtLoadFallsBackToSleeveWithoutFallback`：

   ```text
   Expected log did not appear: [Warning] Regex: Failed to load card art 'tests/failing-public-face': Test sprite failure\.
   ```

   本任务没有改该 art loader/测试；所有 Task 6 UI/owner 用例通过。没有把这次完整运行称作全绿。

10. Continue-child layout RED：`tmp/task6-layout-red-PlayMode.xml`，15 total / 14 passed / 1 failed。`ContinueTargetKeepsCoachStableAndFocusAlignedAcrossRepeatedLayout` 期望 coach `(-936.00, 86.00, 0.00)`，实际 `(436.00, 86.00, 0.00)`。之后才把 coach 布置移到 target corners 计算前，并让 coach 子目标不决定 coach 换边。

11. 最终 focused GREEN：`Logs/UnityTests-PlayMode-20261029T121834484Z.log`、`tmp/task6-layout-focused-green-PlayMode.xml`，27/27，包括 15 UI、11 owner，以及上述曾失败的 existing art case。`NATIVE_ENTRY_EXIT_CODE=0`、`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。

## 保护文件与提交边界

开始前记录 `git status --short`：已有 `.superpowers/sdd/progress.md`、Task 1–6 brief/report 变更，以及大量未跟踪 `tmp/task5-*` 证据。均不 stage。耐久备份 `tmp/task6-protected-backup/manifest.json` 共 2920 项，包含所有既有 scenes/meta、ProjectSettings、AddressableAssetsData、workflow 文件及根目录 TestResults XML。每次 runner 的 finally 按 SHA256 恢复并复验。某次无条件覆盖未改变的映射文件报 `The requested operation cannot be performed on a file with a user-mapped section open.`；立即 audit 确认仅 TestResults-PlayMode.xml 有实际差异并精确恢复。随后只复制缺失或 hash 不同文件，其他一律跳过，后续均 `PROTECTED_RESTORE=SHA256_MATCH`。

本报告路径原来有一份此前网络任务的 Task 6 报告，原件已保存在 manifest 的 `2133.bak`；最后一次 runner 恢复结束后，才按本次明确要求写入此中文报告。原报告另存 `tmp/task6-previous-report.md`。报告不提交。

自审检查了逐帧无 scene search、无规则复制/MatchState 直接写入、只读 visual lookup、serialized authoring 边界、事件绑定/解绑和 restart/dispose、唯一 inactive Overlay、Hint clock、暂停/恢复状态刷新、fatal/summary Esc、动画锁、Continue-child 稳定布局及三分辨率 safe bounds。生产不创建 Scene、BuildSettings 或 scene stub，也不改普通网络模式。

## Task 7 对接与 concerns

Task 7 仍须创建 inactive Overlay scene hierarchy、设置样式和绑定 refs；本任务未实现 scene authoring。Spotlight 的 blockers/border 和 overlay 的 coach 应为该 overlay root 的直接子对象；focus border Image/其装饰 Graphic 应 `raycastTarget=false`。serialized refs：

- Spotlight：`RectTransform[] blockers`，顺序 Left、Right、Top、Bottom；`RectTransform border`。
- Overlay：`UATutorialSpotlight spotlight`、`RectTransform coach`；TMP_Text `progress/title/body/hint/feedback`；Button `continueButton/resume/retry/restart/exit/playAgain`（每个 Button 内有一个 TMP_Text caption）。
- Resolver：`continueButton/phaseBar/energyLine/frontLine/nextPhaseButton/opponentLife/passBlockButton`。Owner 也会 BindContinueButton 到 Overlay 的 ContinueButtonRect。

既有 art warning 测试曾有一次完整运行未出现预期 warning，随后定向通过；原始失败保留，没有通过修改 unrelated 测试或放宽断言掩盖。最终完整结果、保护哈希和 commit 记录如下。

## 最终完整验证与恢复审计

最终完整 Networking：`Logs/UnityTests-PlayMode-20261029T122005413Z.log`，`tmp/task6-verified-full-green-PlayMode.xml`，997 total / 997 passed / 0 failed / 0 skipped。`Unity PlayMode tests passed: 997`、`NATIVE_ENTRY_EXIT_CODE=0`、`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。全部 15 UI、11 owner 和既有 Presenter/Host/LAN/Online/in-memory smoke 等 Networking cases 通过；此前一次失败的 art warning case 本次完整也通过。最终 focused/full GREEN 后没有源码或测试修改。

最终写此报告前，对完整 2920 项原始 manifest 逐项比较：`DIFFERENCES=0`。新增 scene/meta、ProjectSettings、Addressables 文件数量 `NEW_PROTECTED_FILES=0`。原报告按明确路径要求替换，原件已另存；除此之外全部受保护文件一致。根 XML 原始/最终 SHA256：

- PlayMode：`9B3A97B8284D1F1C9FE81414DD09B7C2FF3D6D749B2A891EE0F601603738636F`
- EditMode：`519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D`

无已知剩余 Task 6 runtime 缺陷。Task 7 authoring/样式/scene verifier 仍是后续任务；本提交不会让尚未 authoring 的 Battle scene 自动获得 tutorial UI。既有 art warning 的间歇失败已保留完整证据，最后定向和完整运行均通过。

## Commit 与最终清单

Commit：`caca38e4b778b8edfc2d7b688936394b930a0423`，`feat: add tutorial spotlight and coach overlay`。11 files / 726 insertions / 4 deletions。`git diff --cached --check` 通过，cached scope 与 `tmp/task6-staged-scope.txt` 的 11 项逐一匹配后提交：三个新 runtime 类型与其 meta、新 UI 测试与其 meta、presenter、owner，以及已批准的既有 owner fixture。没有 stage/提交报告、workflow、tmp、XML、Scene、ProjectSettings 或 Addressables。

提交后 index 为空；git diff --quiet 对源码/测试、两份根 XML、ProjectSettings、Scenes、Addressables 返回 0，输出 POST_COMMIT_SOURCE_TEST_PROTECTED=CLEAN。根 XML 的两份 SHA256 再次匹配上述原值。工作区仅保留原 workflow 修改、本报告和未跟踪证据，没有待提交的源码修改。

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


Review fix 完整 GREEN：`Logs/UnityTests-PlayMode-20261029T123640554Z.log`，`tmp/task6-review-full-green-PlayMode.xml`，997 total / 997 passed / 0 failed / 0 skipped；输出 `Unity PlayMode tests passed: 997`、`NATIVE_ENTRY_EXIT_CODE=0`、`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。源码/测试在 focused GREEN 后无其他改动。

写入本节前对本轮 2921 项新 manifest 全量复验，`DIFFERENCES=0`、`NEW_PROTECTED_FILES=0`。全部 scenes/meta、ProjectSettings、Addressables、XML、既有 workflow 与当前报告精确恢复；仅在最后 runner 完成后追加报告。原始两份根 XML SHA256 仍匹配上一节。

Review fix commit：`7555578f8bd66197c6b565c77ee3ad1c807e77de`，`fix: show tutorial wait copy during animation`。仅提交 `Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs` 与 `Assets/Tests/PlayMode/UATutorialOverlayUITests.cs`，2 files / 4 insertions / 1 deletion；`git diff --cached --check` 通过。此前因 automatic approval review usage limit 未执行的 commit 已在续接后完成，没有重跑任何测试。续接重新读取 XML/root attrs 和 stdout/stderr：focused 26/26、full 997/997，0 failed/0 skipped。保护审计排除按要求追加的本报告后 2920 项全部一致，`DIFFERENCES=0`、`PROTECTION_MATCH=TRUE`；报告既有 append 已确认存在，未重复追加。没有提交 report/tmp/XML/scene。
