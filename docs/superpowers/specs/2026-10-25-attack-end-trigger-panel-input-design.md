# Trigger 后 Attack End 面板点击修复设计

日期：2026-10-25

## 问题

Player 1 的角色拥有 Attack End 效果。该角色攻击后，Player 0 先处理触发的 Trigger；Player 0 完成 Trigger 后，Player 1 能看到 Attack End 的 `Yes / No` 确认面板，但两个按钮没有悬停或按压反馈，鼠标点击也不会提交选择。公网、LAN 与本机模式都会复现。

现有规则测试已经证明权威状态机会先完成 Trigger，再为 Player 1 建立 `system.attack-end.activation` 会话。因此问题位于客户端呈现和 UI 输入链路，不修改 Attack End 队列、网络命令或服务器规则。

## 根因调查边界

当前 PlayMode 测试直接调用 `Button.onClick.Invoke()`，绕过了 Unity 的 `EventSystem`、`GraphicRaycaster`、层级遮挡与父级 `CanvasGroup`，所以即使真实鼠标无法点击，测试仍会通过。

修复前先用真实 UI 射线测试重现完整切换：

1. 本地客户端先收到由对手拥有的 Trigger 会话；本地不显示可操作的 Trigger 面板。
2. 下一份快照切换为本地拥有的 Attack End 可选会话。
3. 确认框显示后，通过 `GraphicRaycaster` 在 `Yes` 或 `No` 按钮中心发出指针点击。
4. 记录射线命中对象，并断言按钮确实被命中且只提交一个相应命令。

只有该测试以“射线未到达按钮”或“按钮未提交命令”的预期原因失败后，才修改生产代码。实际命中结果用来区分残留遮挡、错误层级和 `CanvasGroup` 交互状态，不凭猜测改动。

## 方案比较

### 方案 A：真实射线回归测试并修复确认框生命周期（采用）

保留现有 Attack End 专用 `Yes / No` 交互。测试覆盖从对手 Trigger 到本地 Attack End 的快照切换，并根据射线证据修复确认框显示时的输入不变量：可见内容可交互、可阻挡自身射线、位于同一 Canvas 的最前层，旧选择面板不再拦截输入。

优点是改动集中在共用确认面板或其调用生命周期，能直接覆盖用户实际点击路径，不改变游戏规则或网络协议。

### 方案 B：Attack End 改用普通 Option Selection 面板

可以避开当前确认框问题，但会扩大改动范围并改变既有 UI，仍不能解释其他确认框是否存在相同生命周期缺陷，不采用。

### 方案 C：Trigger 结束后强制关闭所有遮罩和面板

实现较快，但可能关闭仍然合法的动画、查看器或选择界面，是针对症状的全局清理，不采用。

## 组件与职责

- `UAEffectSessionPresenter`：继续负责识别 `system.attack-end.activation`、关闭与 Attack End 冲突的选择视图，并为本地会话显示确认框。
- `UAYesNoConfirmationDialog`：继续负责 `Yes / No` 视觉、回调和显示／隐藏生命周期；每次显示必须恢复真实指针点击所需的交互状态并置于所属 Canvas 的前层。
- `UACollapsiblePanel`：仅在射线证据证明其保存／恢复逻辑破坏确认框交互时修改；修复必须保持折叠、展开及调用方原始 `CanvasGroup` 状态恢复行为。
- `UABattlePresenterTests`：增加完整会话切换和真实 UI 射线测试，不能以 `onClick.Invoke()` 代替鼠标路径。

不新增管理器、网络 DTO、命令类型或新的面板实现。

## 状态流

```text
对手 Trigger 会话
    ↓ 对手完成处理，收到新快照
本地 Attack End activation 会话
    ↓ 关闭旧卡牌／选项视图
显示并前置 Yes / No 确认框
    ↓ GraphicRaycaster 命中按钮
Yes → ChooseOptionCommand
No  → CancelOptionalChoiceCommand
    ↓ 等待权威快照
隐藏确认框并继续 Attack End 流程
```

按钮提交后仍沿用现有 `awaitingAttackEndSnapshot` 防重机制。重复快照不得创建第二个确认框，也不得重复注册回调。

## 错误与生命周期处理

- 会话不属于本地玩家、不是可选单候选项或交互被禁用时，不显示 Attack End 确认框。
- 恢复、换局、对象禁用及会话切换会清除旧回调并关闭确认框。
- 隐藏的旧 Trigger／选项视图不能继续阻挡射线。
- 若测试发现具体遮挡对象，修复只作用于该对象的关闭或交互恢复路径，不执行全 Canvas 清理。
- 若测试发现父级 `CanvasGroup` 被错误恢复，修复保存／恢复不变量，并补一条针对该状态转换的窄测试。

## 测试设计

测试先行，并观察新增测试在生产修复前失败：

- 对手 Trigger 快照切换成本地 Attack End 快照后，`Yes` 按钮可被 `GraphicRaycaster` 命中并只发送一个 `ChooseOptionCommand`。
- 同一路径下，`No` 按钮可被命中并只发送一个 `CancelOptionalChoiceCommand`。
- 射线命中失败时，断言输出命中对象列表，作为定位透明遮挡或错误层级的证据。
- 重复 Attack End 快照只保留一个确认框。
- 对手拥有的 Attack End 会话仍不显示确认框。
- 恢复流程后真实指针仍可点击；提交后等待新快照期间不能重复提交。
- 既有 `UACollapsiblePanel`、网络 PlayMode 与 MatchCore 测试保持通过。

## 验收标准

- Player 0 完成 Trigger 后，Player 1 的 Attack End `Yes / No` 按钮具有正常悬停／按压反馈。
- 点击 `Yes` 或 `No` 会立即关闭面板并提交正确且唯一的命令。
- Player 1 不再卡在 Attack End 面板。
- 公网、LAN 与本机模式共用同一呈现修复，无模式专用分支。
- 权威 Attack End 和 Trigger 处理顺序保持不变。
