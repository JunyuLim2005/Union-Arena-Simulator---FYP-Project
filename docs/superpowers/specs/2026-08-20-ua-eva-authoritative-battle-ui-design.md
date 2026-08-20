# UA EVA 联网权威战斗 UI 改良设计规格

## 背景与目标

本设计继续在 `codex/ua-eva-network-impl` 分支实施。`network` 当前包含
`main` 的战斗 UI 代码及网络实施文档，而本 worktree 的联网权威实现尚未合并到
`network`。因此，BigImage 与 SelectionPanel 应继承 `main` 的既有交互语义，
再针对权威快照、隐私、重连与重复提交进行改良。

附件截图只用于说明当前显示问题。用户在对话中确认的行为与布局要求具有最高
优先级。

本次范围包括：

1. 将对手 AP 放到对手 Energy 区域正下方。
2. 修复 `UA44BT/EVA-1-084C` 登场后的卡牌选择面板，使其显示抽卡后的手牌卡图。
3. 恢复公开卡牌 Hover 时对左侧 BigImage 与效果文字的更新。
4. 修正玩家手牌区域，保证卡牌可辨认且不覆盖 Front Line 或 Energy Line。
5. 为双方提供上下对称的 Graveyard 与 Remove Area，并允许查看其中的公开卡牌。
6. 同时显示玩家与对手的牌库数量。

本设计取代
`docs/superpowers/specs/2026-08-20-battle-ui-ap-draw-design.md` 中关于对手 AP
固定坐标 `(-380, -275)` 与玩家手牌固定 Y 坐标 `-760` 的布局规定。旧规格的
AP 抽卡、血区横置和血区稳定性要求继续有效。

## 选定方案

采用“扩展联网权威 UI 链路并复用 `main` 显示组件”的方案。

- `PlayerSnapshot` 继续是联网场景的唯一显示状态来源。
- 保留 `main` 的 `UABattleDetailPanel`、`UACardSelectionModalUI`、
  `UACardSelectionOptionUI` 与 Viewer 视觉和交互习惯。
- 通过位于 Presentation 程序集中的小型接口和位于 `Assembly-CSharp` 中的适配器
  连接权威 Presenter 与旧显示组件。
- 不重新启用会本地修改对局状态的旧版 `UABattleCardUI` 或
  `UABattleManager` 逻辑。
- 不重写整个 Battle UI，也不维护第二份与 `main` 不同的卡牌选择界面。

## 组件边界

### 权威战斗 Presenter

`UABattlePresenter` 继续负责：

- 接收和版本校验 `PlayerSnapshot`；
- 协调双方场上卡牌视觉；
- 把本地玩家和对手的公开区域快照交给区域面板；
- 把可见 `DefinitionId` 绑定到卡牌 Hover Relay；
- 在恢复快照后重建当前可见状态。

Presenter 不直接引用 `UACardTemplate`、`UACardDatabase` 或旧版
`UABattleManager`。

### 卡牌显示解析适配器

Presentation 程序集提供只表达需求的接口，例如：

- 根据 `DefinitionId` 解析卡图；
- 根据 `DefinitionId` 请求显示卡牌详情；
- 打开、更新和关闭权威卡牌选择视图；
- 打开公开区域 Viewer。

`Assembly-CSharp` 中的适配器使用 `UACardDatabase` 解析
`UACardTemplate`，并调用 `UABattleDetailPanel.ShowDetail()` 与
`UACardSelectionModalUI`。这样可复用 `main` 行为，同时避免 Presentation
程序集反向依赖 `Assembly-CSharp`。

### 权威卡牌交互 Relay

`UAPresentedCardIntentRelay` 保留点击和拖拽命令转发，并增加 Hover 转发：

- 只有绑定了可见 `DefinitionId` 的卡牌才能请求显示详情；
- 隐藏手牌、未公开 Life 等只有 BackToken 的卡牌不产生详情请求；
- 本地手牌 Hover 保留 `main` 的放大和向上移动反馈；
- 场上卡牌 Hover 只更新详情，不改变位置、父节点或权威状态。

### SelectionPanel 权威适配模式

卡牌类 `EffectSession` 使用 `main` 的 SelectionPanel 和卡牌选项 Prefab。
纯文字选项仍可使用文字效果面板。两者不得同时显示同一个会话。

适配模式以不可变视图数据工作：会话 ID、候选 Token、可见
`DefinitionId`、最少／最多选择数、是否可取消以及是否需要显示选择顺序。
SelectionPanel 只返回 Token；卡牌移动、抽牌、弃牌或效果结算全部由服务器完成。

### 双方权威区域面板

使用同一种区域面板组件分别呈现本地玩家与对手：

- Deck：只显示 `ZoneSnapshot.Count`；
- Graveyard：对应领域模型中的 `Outside`，显示数量并提供 `List` 按钮；
- Remove Area：显示数量并提供 `List` 按钮；
- Viewer 内容来自对应 `ZoneSnapshot.Cards` 的公开 `DefinitionId`；
- 不读取 `UABattleManager.DeckCount`、Graveyard 列表或 Remove 列表。

## BigImage 行为

以下公开卡牌 Hover 时必须调用与 `main` 相同的详情显示路径：

- 本地手牌；
- 双方 Front Line 与 Energy Line；
- 已公开 Life；
- 双方 Graveyard 与 Remove Area Viewer 中的卡牌；
- SelectionPanel 中的卡牌候选。

BigImage 显示卡图，详情区域显示卡名、BP、需要能量、AP 消耗、效果与 Trigger。
对手隐藏手牌、未公开 Life 和任何没有公开身份的卡牌不得触发更新。

Hover 只影响显示，不发送对局命令，也不改变快照投影。离开卡牌后不强制清空
BigImage，保持 `main` 最近一次公开卡牌详情的行为。

## SelectionPanel 行为

### 一般规则

- 只有 `PendingEffectSession.Owner` 是本地玩家且会话需要卡牌选择时才打开。
- 卡牌候选必须显示卡图；Hover 候选时更新 BigImage。
- 选择数量、确认按钮、取消按钮和选择顺序遵守权威会话约束。
- 提交后立即禁用该会话的交互，防止重复命令。
- 面板只在服务器快照清除会话或切换到新会话后关闭／重建。
- 非会话所有者看不到也不能操作该 SelectionPanel。
- 重连后若会话仍待处理，恢复快照必须重建同一个选择界面。

### `UA44BT/EVA-1-084C` 验收流程

`EVA-1-084C` 登场效果为先抽一张牌，再从自己的手牌选择一张放入
Graveyard。权威 UI 必须按以下顺序表现：

1. 服务器执行抽牌并创建弃牌 EffectSession。
2. 所有者快照包含抽牌后全部手牌的可见候选身份。
3. SelectionPanel 显示这些手牌的完整卡图。
4. Hover 任一候选时，BigImage 显示该卡详情。
5. 玩家必须且只能选择一张并提交。
6. 客户端只发送候选 Token；服务器验证并把目标卡移入 Graveyard。
7. 新快照确认会话完成后关闭面板，并更新手牌与 Graveyard 数量。

### Viewer 与强制选择的优先级

公开区域 Viewer 使用同一视觉面板的只读模式：没有确认按钮，只有关闭按钮。
若 Viewer 打开期间收到必须处理的本地 EffectSession，Viewer 自动关闭并让强制
选择取得焦点。普通 Viewer 不得覆盖或取消待处理效果。

## 布局规格

### 对手 AP

- `Opponent Action Points` 与对手 Energy 区域使用相同的布局参照。
- 文本位于对手 Energy 区域正下方并水平居中。
- 使用专用相对布局组件绑定对手 Energy 的 `RectTransform`，在布局刷新时根据其
  下边界和固定间距计算 AP 文本位置；不再写死截图像素坐标。
- Canvas 缩放或目标分辨率变化后，文本仍不得越过屏幕边缘或被裁切。

### 玩家手牌

- 玩家手牌使用底部 Hand Dock，而不是中心锚点加固定负 Y 坐标。
- 手牌卡图主体完整可见，且 Hand Dock 的上边界不得进入玩家 Front Line 或
  Energy Line 的卡位范围。
- Hover 后卡牌向上放大，但不得被屏幕底边裁切。
- 手牌增加时优先压缩间距或在限定范围内缩放，不得把整排手牌推入场地区域。
- 场景布局测试应验证区域边界关系，而不是继续锁定单一 `anchoredPosition.y`。

### 双方 Deck、Graveyard 与 Remove Area

- 玩家区域位于下方；对手对应区域沿战场水平中轴镜像到上方。
- 双方均显示 Deck、Graveyard 与 Remove Area 数量。
- Graveyard 与 Remove Area 均显示 `List` 入口并可打开 Viewer。
- Deck 不提供查看内容的入口。
- 上下区域在相同 Canvas 缩放下保持相同尺寸、水平位置与到中轴的镜像距离。

## 数据流与状态规则

```text
服务器 MatchState
→ 面向玩家且经过隐私裁剪的 PlayerSnapshot
→ UABattlePresenter / UAEffectSessionPresenter
→ Assembly-CSharp 显示适配器
→ BigImage / SelectionPanel / 双方区域面板
```

- 所有数量来自最新快照的 `ZoneSnapshot.Count`。
- Graveyard 与 Remove Area 的公开身份来自快照中的 `CardSnapshot.DefinitionId`。
- Deck 只使用数量，绝不尝试解析内容。
- UI 不预测效果结果；命令发送后等待新快照。
- 普通快照 Revision 必须严格递增；旧快照不能重新打开已完成的面板。
- 新 Match ID 必须清空旧会话、详情绑定、Viewer 数据与卡图缓存。

## 异常与隐私处理

- 可见 `DefinitionId` 找不到卡图时，显示占位图和卡号，候选仍可选择，避免
  UI 阻塞对局。
- 候选 Token 为空或重复时，不创建无效选项，记录明确错误，并保持提交为
  fail-closed。
- 候选没有公开 `DefinitionId` 时，不显示卡面或详情；不得使用 Token 反推出身份。
- SelectionPanel 缺少必要场景引用时，场景验证失败并报告缺失引用。
- Viewer 打开后若对应区域因新快照变化，应刷新为最新公开内容或在区域为空时
  显示空列表，不保留过期卡牌。
- 等待服务器确认或连接恢复期间，提交按钮保持不可交互。

## 测试策略

实施遵循 TDD：每项生产修改前先加入能稳定复现缺失行为的失败测试。

### PlayMode／Presenter 测试

- `EVA-1-084C` 会话显示抽卡后的全部手牌候选卡图，并要求选择一张。
- SelectionPanel 候选 Hover 更新 BigImage 和详情文字。
- 本地公开手牌与双方公开场上卡 Hover 有效。
- 对手隐藏手牌和未公开 Life 不会泄露卡图或详情。
- 提交期间禁止重复命令；服务器清除会话后面板关闭。
- 旧快照不会重新打开已完成会话；恢复快照会重建未完成会话。
- 双方 Deck、Graveyard 与 Remove Area 数量分别来自对应玩家快照。
- 双方 Graveyard／Remove Viewer 只显示对应公开卡牌。
- 强制效果选择会取代已打开的普通 Viewer。

### Editor／场景测试

- 对手 AP 的布局参照是对手 Energy，且几何位置位于其正下方。
- 玩家 Hand Dock 与 Front／Energy 区域边界不重叠。
- 玩家与对手的 Deck、Graveyard、Remove Area 上下镜像。
- 双方区域数量文字、`List` 按钮、SelectionPanel 适配器与详情适配器均已绑定。
- 场景迁移连续执行两次不会产生重复面板、按钮或累计坐标偏移。

### 规则与隐私回归

- 保留 `EVA-1-084C` 先抽一张再弃一张的权威规则测试。
- 保留 SnapshotPrivacyScanner 对隐藏手牌、Life 和候选身份的扫描。
- 保留现有 AP 抽卡、血区横置、血区稳定性、断线恢复和全局网络验证测试。

完成实现后，助手只运行与代码验证有关的 EditMode、PlayMode 和场景验证测试。
根据用户要求，不自动生成 Player Build，也不创建 ZIP；最终实体 Build 与压缩由用户
自行执行。
