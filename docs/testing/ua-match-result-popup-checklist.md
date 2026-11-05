# Match Result Popup 验收记录

日期：2026-10-28
分支：`codex/public-network`
起始提交：`0b4b94e4068618943ef73aeff412c2cb374d0f25`

## 实施提交

1. `737e19be` `fix: preserve authored collapse controls`
2. `b548b622` `feat: add match result dialog`
3. `562fd068` `feat: present terminal match results`
4. `51c3501b` `feat: return match results to source lobby`
5. `09469dfc` `feat: build match result popup`
6. `11b39618` `fix: tolerate destroyed battle dialogs`

Task 5 提交严格只包含 Battle Scene、Scene Builder、Build Verifier、两组 Editor 测试及英文 UI 审计六个计划路径。完整回归发现的 Unity fake-null 生命周期修复独立放在 `11b39618`，没有混入 Task 5 提交。

## 自动化验证

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| Builder focused | PASS | `Task5BuilderGreen.xml`：`1/1` |
| Match Result Verifier fault matrix | PASS | `Task5VerifierGreen.xml`：`6/6`；覆盖缺少 Presenter 引用、重复 Dialog、错误 backdrop、错误 collapse caption、初始 active、非最后 sibling |
| 既有 Battle Verifier matrix | PASS | `Task5BattleVerifierGreen.xml`：`14/14` |
| Battle Builder 最终双构建 | PASS | Unity exit `0`；`Logs/MatchResultPopup-FinalBuilder.log` 记录 `Exiting batchmode successfully now!` |
| Battle Scene byte idempotency | PASS | 执行前后 SHA-256 均为 `AFF0D36E45B9A96D21489A24D47EDA19FD5696CD7825DA00430958750E8D27DA` |
| 完整 EditMode | PASS | PowerShell 7 wrapper exit `0`；`1084/1084`，失败 `0`，跳过 `0`；`Logs/UnityTests-EditMode-20261028T071029888Z.log` |
| 完整 Networking PlayMode | PASS | wrapper exit `0`；`954/954`，失败 `0`，跳过 `0`；`Logs/UnityTests-PlayMode-20261028T050818479Z.log` |
| Task 5 目标 diff | PASS | `git diff --cached --check` 无输出；提交 `09469dfc` 精确六个路径 |
| 最终 working-tree diff check | PASS | `git diff --check HEAD` 无 whitespace error；只有受保护文件的 CRLF 提示 |
| 暂存区 | PASS | 最终 `git diff --cached --name-only` 为空 |

曾以 Windows PowerShell 5.1 执行的完整 EditMode 已产生 `1084/1084` Passed XML，但其 `Get-Content` 将 Unity UTF-8 星号测试名误解码，导致 wrapper 在测试结束后的 XML 解析阶段退出 `1`。该次不作为最终成功命令；上表采用随后 PowerShell 7 的同套件退出 `0` 结果。

## 生命周期回归与 TDD 证据

完整 PlayMode 首次暴露 Result Dialog 先销毁时的 Unity fake-null 问题：`UABattlePresenter.OnDisable` 在退订静态 Panel 事件前抛出 `MissingReferenceException`，造成后续测试连锁污染。修复过程保留以下 RED／GREEN 证据：

- `DestroyedResultDialogDoesNotLeakPresenterPanelHandlers`：RED `0/1`，GREEN `1/1`。
- `ResetAndReconcileTolerateDestroyedAttackEndDialog`：Reset 与 reconcile 路径分别真实 RED，最终 GREEN `1/1`。
- `SelectionAdapterCloseToleratesDestroyedModal`：先校准为已打开 viewer 状态，真实 RED `0/1`，GREEN `1/1`。
- 完整套件由 `889/951`、`951/952`、`950/953` 逐步收敛，最终 `954/954`。

修复只把 Unity Object 的 `?.` 假空判断改为 Unity-safe `!= null`，未改变 Match 规则、动画顺序或命令路由。

## Build Settings

顺序保持为以下七个 Scene：

1. `Card Content Download Bootstrap UI Link`
2. `UA Main Menu`
3. `UA Settings`
4. `UA Network Bootstrap`
5. `UA Online Lobby`
6. `UA Battle Zone`
7. `UA Deck Builder Scene`

## 受保护状态

所有恢复均来自本任务开始时建立的 `.superpowers/sdd/match-result-popup-protected/` 精确字节副本。本任务没有使用 HEAD 或猜测字节修复任何历史上不可恢复的 dirty-file 事件。

| 文件 | 最终 SHA-256 | 与本任务备份一致 |
| --- | --- | --- |
| `.superpowers/sdd/progress.md` | `2AAF41138E4B31674E26F4D722A9CF33742A6B231B26A01F6F253ED0BF80AAB1` | 是 |
| `Assets/AddressableAssetsData/AddressableAssetSettings.asset` | `8EC9683E57B45C945FA7948428AA343EBE18C1D60F9413414C3333B49D333759` | 是 |
| `ProjectSettings/ProjectSettings.asset` | `67485375CE4FDBB1B7FB87E654F559C243E7F353518C91FDBBA34A1B2DCA0148` | 是 |
| `TestResults-EditMode.xml` | `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D` | 是 |
| `TestResults-PlayMode.xml` | `617740983E5FE55DA257B21C4FEFADEBF7F006DF40E388E76E5ADD3B4238F70A` | 是 |
| `TestResults-CardArt-Merged-EditMode.xml` | `2245376372F2F0EEA77A9D67080FA96CCFBDDCD89DA78A740445D6B3F5E5BB1E` | 是 |
| `TestResults-CardArt-Merged-PlayMode.xml` | `FEA6E2E95FA934330EC82668FCB9E7532A13D865BF9640F65DB666825724AFC6` | 是 |

既有 Main Menu、Network Bootstrap、Online Lobby Scene 及其他用户文件仍保持 unstaged；Task 6 未覆盖或提交它们。

## Windows Player 人工验收

本轮没有可观察、可操作的双 Windows Player 流程。以下项目不可由自动化测试推断为人工通过：

| # | 项目 | 人工状态 | 自动化证据边界 |
| --- | --- | --- | --- |
| 1 | Winner 看到绿色 `VICTORY`；loser 看到红色 `DEFEAT` | **BLOCKED — requires interactive Windows Player** | Presenter perspective 与精确文案测试通过 |
| 2 | 最终动画完成后才出现 Modal | **BLOCKED — requires interactive Windows Player** | deferred-animation PlayMode 测试通过 |
| 3 | Overlay 阻挡卡牌、阶段、选择与确认输入 | **BLOCKED — requires interactive Windows Player** | terminal interaction lock 测试通过 |
| 4 | `View Battlefield` 最小化为 `Match result · Victory/Defeat` | **BLOCKED — requires interactive Windows Player** | Collapsible Panel 状态测试通过 |
| 5 | 最小化与展开均不恢复 Command | **BLOCKED — requires interactive Windows Player** | Presenter `AllowsInteraction` 与 terminal binding 测试通过 |
| 6 | `Expand` 恢复同一个结果且不重复 | **BLOCKED — requires interactive Windows Player** | 相同 operation idempotency 测试通过 |
| 7 | Online 先离开 cloud session，再进入 `UA Online Lobby` | **BLOCKED — requires interactive Windows Player** | Online cleanup／Scene 顺序测试通过 |
| 8 | LAN 先释放 room／NetworkManager，再进入 `UA Network Bootstrap` | **BLOCKED — requires interactive Windows Player** | LAN cleanup／Scene 顺序测试通过 |
| 9 | 双击 Return 只执行一次 cleanup 与一次 Scene request | **BLOCKED — requires interactive Windows Player** | Dialog single-flight 与 owner guard 测试通过 |
| 10 | 1280×720、1600×900、1920×1080，Windowed／Borderless 无裁切 | **BLOCKED — requires interactive Windows Player** | 无可替代的自动化视觉证据 |

## 审查状态

已完成目标 diff、规格、测试、Scene hierarchy 与提交范围的直接复核。请求的独立代码审查子代理因账户 usage limit 无法返回结果，因此独立审查状态为 **BLOCKED**，未伪装为通过。当前自动化证据全部通过；发布级视觉与真实 Online／LAN 操作验收仍取决于上表的双 Player 人工检查。
