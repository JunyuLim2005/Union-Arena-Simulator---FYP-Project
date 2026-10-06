# 角色卡登场动画设计

## 目标

为角色卡从手牌、Sideline 或 Removed 进入前线、能源线或 Raid 叠层的过程增加清晰可见的“滑入定格”动画，同时保持现有规则结算、网络权威状态和界面流程不变。

## 范围

### 包含

- 角色卡从手牌进入前线或能源线。
- 角色卡从 Sideline 进入前线或能源线。
- 角色卡从 Removed 进入前线或能源线。
- Raid 角色卡从来源区域叠放到已有角色上。
- 本地玩家与对手玩家的上述登场。
- 同一 revision 有多张角色登场时逐张演出。

### 不包含

- Field 与 Event 卡。
- 前线与能源线之间的移动。
- 同一区域内的槽位调整或向左补位。
- 仅由已有 Raid 层重排造成的视觉变化。
- 重连恢复时补播历史动画。
- 修改角色登场、Raid、效果、费用、槽位或其他领域规则。

## 演出规格

### 滑入定格

每张角色的完整演出约 1.2 秒：

1. 使用角色正面建立视觉代理。
2. 代理从来源区域中心加速滑向目标槽位。
3. 抵达时放大至约 108%。
4. 缩回 100%，在目标位置产生一次短暂落地闪光。
5. 代理消失，同时显示权威快照中的真实角色卡。

本地手牌来源位于画面下方，对手手牌来源位于画面上方。对手打出的角色从动画开始就显示正面，不等待落地才公开。

Sideline 与 Removed 来源使用各自区域的中心位置。即使来源卡不是该区域当前显示的最上方卡，也从区域中心建立正面代理，保证动画不会因找不到实体来源卡而缺失。

### Raid

Raid 登场只移动最上方的 Raid 卡代理。原有 Body 始终留在目标槽位，动画结束后由权威快照中的 Raid 叠层继续显示，不让 Body 跟随 Raid 卡移动。

### 多张登场

同一 revision 有多张角色登场时，按权威快照中的目标玩家、区域和槽位稳定排序后逐张播放。不同角色的代理不得同时重叠演出。

## 识别规则

新增独立的 `UAEntryAnimationPlanner`，输入前一份已接受快照、当前快照、本地玩家座位和同 revision 的角色登场事件信号，输出角色登场 cue。公开前线与能源线快照只为 Character 填充 `PrintedBP`，Planner 以 `PrintedBP.HasValue` 作为现有权威角色类型信号，不新增卡牌数据库依赖。

普通登场只在以下条件全部成立时生成 cue：

- 当前快照中的目标卡为 `Character`。
- 目标位于 FrontLine 或 EnergyLine。
- 前一快照中同一实例位于 Hand、Outside（Sideline）或 Removed，或者对手隐藏手牌数量减少且出现一个新的公开角色。
- 该实例在前一快照的 FrontLine 与 EnergyLine 中均不存在。

Raid 登场以快照中新出现的 Raid 顶层为目标。若 Raid 实例在前一快照的本地 Hand、Outside 或 Removed 中可见，可直接以实例迁移确认；若来源是对手隐藏手牌，则必须同时存在与当前快照同 revision 的 `RaidPerformed` 事件。旧事件不得驱动新快照动画。

`CardPlayed(character)` 事件可用于确认从手牌进行的普通角色登场，但具体角色、目标区域和槽位仍以权威快照差异为准。Sideline 或 Removed 的效果登场不依赖 `CardPlayed`。

前线与能源线之间的移动、同区域槽位变化、恢复快照以及 MatchId 变化均不得生成登场 cue。

## 数据流

1. 客户端收到命令事件，并在 Presenter 中记录同 revision 的 `CardPlayed(character)` 或 `RaidPerformed` 表现信号。
2. Presenter 收到下一份权威快照。
3. `UAEntryAnimationPlanner` 比较前后快照，确认角色来源、目标和稳定播放顺序；新 Raid 顶层本身就是动画目标。
4. Presenter 在重绘前记录来源区域的屏幕位置。
5. Presenter 正常应用权威快照并建立目标角色视觉。
6. Controller 从目标视觉建立正面代理，将代理放到记录的来源位置，并暂时隐藏目标实体卡。
7. Entry cue 进入现有统一动画队列，并排在同 revision 的 Draw cue 之前。
8. 每张角色完成“滑入、放大、定格闪光”后，恢复其目标实体卡。
9. 全部 Entry cue 完成后，继续 Draw cue；相关动画全部完成后才显示最新效果 Panel。

## 组件职责

### `UAEntryAnimationPlanner`

- 只负责快照差异与登场 cue 规划。
- 只生成 Character 登场。
- 区分 Hand、Outside、Removed 与 Raid 来源。
- 过滤场上移动、补位、新对局与恢复快照。
- 为多张登场提供稳定顺序。

### `UACombatAnimationController`

- 在现有 cue 类型中增加 `Entry`。
- 复用现有代理创建、队列、完成与取消机制。
- 执行约 1.2 秒的滑入、108% 落地放大、回弹与闪光。
- 不重新判断角色规则或 Raid 合法性。

### `UABattlePresenter`

- 缓存同 revision 的角色登场与 Raid 事件信号。
- 在重绘前记录来源区域坐标。
- 在重绘后提供目标角色视觉并隐藏真实卡牌。
- 使用 `deferredEntrySequence` 管理实体卡恢复和 Panel 延后。
- 保证 Entry → Draw → Panel 的表现顺序。
- 在完成、取消、Disable、新对局和恢复路径中清理代理与隐藏状态。

## Panel 与规则顺序

登场动画只延后视觉呈现，不改变服务器完成命令和产生效果 session 的规则顺序。

- 同 revision 新产生的登场效果 Panel 在 Entry cue 完成前隐藏。
- 若同 revision 还产生 Draw cue，顺序为 Entry → Draw → Panel。
- 多张角色登场时，全部 Entry cue 完成后才显示最新 Panel。
- 不额外改变输入合法性；服务器继续作为唯一权威。
- 只恢复最新已接受快照中的 Panel，不得重新打开已经过期的 Panel。

## 异常与恢复

- 找不到来源卡牌实体时，从来源区域中心建立代理，不跳过动画。
- 找不到目标角色视觉或 Controller 不可用时，立即显示权威实体卡并恢复最新 Panel，避免永久隐藏。
- 动画取消时立即销毁代理并显示所有被隐藏的目标实体卡。
- Presenter Disable 时清理代理和隐藏状态；重新启用后直接显示最新权威画面。
- 新对局、MatchId 变化和恢复快照必须清空事件缓存、延迟序列与隐藏卡牌。
- 重连不补播历史登场动画。

## 测试

### Planner

- 手牌角色进入前线。
- 手牌角色进入能源线。
- Sideline 角色进入前线或能源线。
- Removed 角色进入前线或能源线。
- Raid 顶层角色进入已有 Body。
- 对手隐藏手牌减少并公开角色。
- 同 revision 多张角色稳定排序。
- Field、Event、前线与能源线互移、补位、重复快照、旧 revision、新对局和恢复均不产生 cue。

### Controller

- 代理从指定来源坐标滑到目标槽位。
- 落地阶段放大后回到 100%。
- 落地闪光可见。
- 单张总时长约 1.2 秒。
- 多张 cue 逐张而非同时播放。
- Raid 只移动顶层代理，Body 不移动。
- 完成与取消均清理代理。

### Presenter

- 本地手牌从下方、对手手牌从上方进入。
- 对手代理从动画开始显示正面。
- Sideline 与 Removed 使用正确区域起点。
- 目标实体在代理播放期间隐藏，完成后恢复。
- Entry → Draw → Panel 顺序正确。
- 多张登场全部完成后才显示 Panel。
- 无目标视觉的 fallback 不会留下隐藏卡或旧 Panel。
- Cancel、Disable、新对局和恢复不会残留代理、隐藏卡或事件缓存。

### 完整验证

- `FYP.UA.MatchCore.Tests` 相关 EditMode 测试。
- 完整 `FYP.UA.Networking.Tests` PlayMode 测试。
- Windows Player 构建审计。
- 保护部署至 `D:\FYP`，不得修改 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`。

## 验收标准

- 本地和对手角色从手牌登场时都能清楚看到约 1.2 秒滑入定格动画。
- 角色从 Sideline 或 Removed 登场时从对应区域滑入。
- Raid 只移动最上方 Raid 卡，Body 保持原位。
- 对手角色动画开始即显示正面。
- 多张角色逐张演出。
- 登场效果 Panel 必须在全部相关登场与抽卡动画结束后出现。
- 场上移动、槽位补位和重连恢复不误播登场动画。
- 动画完成、取消或恢复后不会残留代理或隐藏实体卡。
- 战斗规则、费用、效果、Raid 合法性、Trigger、Panel 内容与服务器结算顺序保持不变。
