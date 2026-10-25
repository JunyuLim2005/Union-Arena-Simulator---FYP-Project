# Trigger 后 Attack End 面板点击修复实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 修复对手 Trigger 处理完成后，本地玩家可见但无法点击 Attack End `Yes / No` 面板的问题。

**Architecture:** 保留现有权威规则、命令和专用确认框。先用 Unity `GraphicRaycaster` 重现从对手 Trigger 会话切换到本地 Attack End 会话的真实鼠标路径；射线结果确定首个失效的 UI 边界后，只在确认框／可折叠面板生命周期恢复该边界的交互不变量。

**Tech Stack:** Unity 6000.3.9f1、C#、uGUI `EventSystem` / `GraphicRaycaster`、NUnit PlayMode、现有 `FYP.UA.Networking.Tests` 与 `FYP.UA.MatchCore.Tests`。

**Spec:** `docs/superpowers/specs/2026-10-25-attack-end-trigger-panel-input-design.md`

## Global Constraints

- 在 `codex/public-network` 分支实施。
- 文档使用中文；运行时现有英文 `Attack end effect / Activate this effect? / Yes / No` 不变。
- 不修改服务器 Attack End／Trigger 顺序、网络 DTO、命令类型或会话所有权规则。
- 不新增 UI 管理器、依赖或模式专用分支；公网、LAN、本机复用同一呈现路径。
- 必须先观察新增真实射线测试因当前缺陷失败，再修改生产代码。
- 当前未提交的 `TestResults-EditMode.xml` 不纳入任何提交。

## Review Focus

- 对手 Trigger 紧接本地 Attack End：新确认框必须位于可点击层，真实射线能到达按钮。
- `Yes` 与 `No` 两条路径：分别只发送一个 `ChooseOptionCommand` 或 `CancelOptionalChoiceCommand`。
- 相同 Attack End 快照重复到达：只能保留一个确认框和一组有效回调。
- 恢复／重新启用后再次显示：按钮与父级 `CanvasGroup` 必须重新可交互且可接收射线。
- 会话属于对手或提交后等待快照：不得显示可操作框或重复提交。

---

### Task 1: 用真实射线定位并修复确认框输入生命周期

**Files:**

- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:1669`
- Reuse: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:10960` 的 `PointerClick`
- Modify: `Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs:59`
- Modify only if RED evidence identifies its state restoration: `Assets/Script/Network/Presentation/UACollapsiblePanel.cs:138`
- Inspect without changing unless evidence points there: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:1023`

**Interfaces:**

- Consumes: `UAEffectSessionPresenter.ApplySnapshot(EffectSessionSnapshot, PlayerId, PlayerSnapshot)`、`UAYesNoConfirmationDialog.Show(...)`、`GraphicRaycaster.Raycast(...)`、`UAInputCommandAdapter.Configure(...)`。
- Produces: Attack End 确认框每次显示时满足“按钮可交互、内容阻挡自身射线、遮罩／内容层级正确、根节点位于 Canvas 最前层”的不变量；不新增公开接口。

- [ ] **Step 1: 写从对手 Trigger 切换到本地 Attack End 的失败测试**

在 `UABattlePresenterTests` 增加 Unity PlayMode 测试 `OpponentTriggerThenLocalAttackEndAcceptsRealPointerClicks`：

1. 用现有 fixture 创建带 `GraphicRaycaster` 的 Canvas 与 `EventSystem`，配置本地座位为 Player 1。
2. 应用 Player 0 拥有的 Trigger `EffectSessionSnapshot`，断言本地没有可操作 Attack End 对话框。
3. 应用 Player 1 拥有、`RuleId == "system.attack-end.activation"` 的可选单候选会话。
4. 等待一帧完成布局；用现有 `PointerClick` 点击 `Yes Button` 的 `RectTransform`。
5. 断言射线命中按钮，并且命令列表恰好包含一个 `ChooseOptionCommand`，候选 token 与快照一致。
6. 在同一测试的独立 fixture 重走流程并真实点击 `No Button`，断言只产生一个 `CancelOptionalChoiceCommand`。

将 `PointerClick` 的失败消息补充为当前射线命中对象的有序名称列表。该信息只用于测试诊断，不进入生产日志。

- [ ] **Step 2: 运行 PlayMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 新测试失败；失败原因必须是射线没有到达 `Yes Button`／`No Button`，或射线到达后没有产生命令。若失败源于 fixture、布局尺寸或缺少 `EventSystem`，先修正测试环境并重跑，不能把测试基础设施错误当成产品根因。

- [ ] **Step 3: 从 RED 结果确定首个失效 UI 边界**

按命中列表从上到下检查：

- 若旧 Trigger／选择面板先命中，确认其 `Close()` 后的 `CanvasGroup.blocksRaycasts` 与 active 状态；修复其既有关闭路径。
- 若确认框内容未命中，检查 `UAYesNoConfirmationDialog.Show` 后 `yesButton/noButton.interactable`、Panel `CanvasGroup.interactable/blocksRaycasts`、背景遮罩与 sibling 顺序。
- 若状态由折叠／恢复转换破坏，检查 `UACollapsiblePanel` 捕获、抑制和恢复的值；只修复该状态转换。

把根因记录在测试断言消息附近的一行注释或提交说明中，不保留临时生产日志。

- [ ] **Step 4: 实施最小生产修复**

在首个失效边界恢复既有不变量：

- `UAYesNoConfirmationDialog.Show` 必须在绑定新回调并显示后，让两个可见按钮可交互，使 Panel 的 `CanvasGroup` 可交互且阻挡射线，并在完成操作状态更新后 `SetAsLastSibling()`。
- 仅当 Step 3 证明 `UACollapsiblePanel` 错误保存／恢复状态时，修改其 `ApplyCurrentState` / `SetInteraction`；保持调用方原始 alpha、active、interactable 与 blocksRaycasts 的恢复语义。
- 不通过关闭整个 Canvas、禁用所有遮罩或绕过 `GraphicRaycaster` 来使测试通过。

- [ ] **Step 5: 补齐生命周期与所有权回归断言**

扩展现有 `AttackEndActivationUsesEnglishYesNoAndRecovers` 或新增窄测试，覆盖 Review Focus：

- 重复同一 Attack End 快照只存在一个 `UAYesNoConfirmationDialog`。
- 恢复快照后以真实指针点击仍只发送一个命令。
- 对手拥有的 Attack End 会话不显示对话框。
- 第一次点击后等待权威快照期间，第二次真实点击不会再提交。

- [ ] **Step 6: 运行 GREEN 验证**

依次运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: 两个程序集均为零失败；新增真实射线测试通过，既有 `ActiveTriggerFinishesBeforeOpposingAttackEndDecisionOpens` 继续通过。若测试脚本仅在解析 XML 时退出非零，直接检查对应 XML 的 `test-run failed="0"` 与目标 testcase 结果，并在交付说明中区分脚本解析错误和测试失败。

- [ ] **Step 7: 检查差异并提交**

```powershell
git diff --check
git status --short
git diff -- Assets/Tests/PlayMode/UABattlePresenterTests.cs Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs Assets/Script/Network/Presentation/UACollapsiblePanel.cs Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs
git add -- Assets/Tests/PlayMode/UABattlePresenterTests.cs Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs Assets/Script/Network/Presentation/UACollapsiblePanel.cs Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs
git commit -m "fix: restore attack end panel pointer input"
```

只暂存实际修改的生产文件和测试；明确排除 `TestResults-EditMode.xml`、日志以及未涉及的候选文件。
