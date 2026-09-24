# Selection、Sideline 与卡牌位置修复设计规格

## 目标

修复 Battle Scene 中四项相关问题：

1. Life Trigger 或 Special Trigger 进入卡牌选择时，不得向玩家显示内部 `legacy` 字样；
2. `UA44ST/EVA-1-105SR` 的退场时效果从 Sideline 登场角色后，使用方与对手方必须看到一致且正确的卡牌位置、尺寸和横置状态；
3. `UA44BT/EVA-1-075R` 在 Sideline 满足发动条件时，Sideline 区域显示金色可发动提示，并能通过 Selection panel 选择及确认发动；
4. Selection panel 展示场上角色候选时，同时显示该角色位于 `Front line` 或 `Energy line`。

实现必须沿用现有权威规则、快照、Selection panel 和卡牌视觉，不建立 UI 侧卡牌规则副本，也不新增专用网络协议。

## 问题 1：所有 Selection 文案隐藏内部 Legacy

`EffectSessionState` 的兼容构造器会为多个旧式权威会话设置内部 `StepId = "legacy"`。该值只用于内部状态兼容，任何玩家可见 UI 都不得直接显示 `Legacy`、`legacy`，也不得仅把内部值首字母大写后显示。

审计范围包括三条玩家可见路径：

- Selection panel 标题；
- 没有专用 Selection view 时使用的旧 fallback summary；
- Battle 状态栏中的 pending effect session 状态。

旧式会话按 `RuleId`／`EffectSessionKind` 显示以下精确文案：

| 会话种类 | Selection panel 标题 | Battle 状态文案 |
| --- | --- | --- |
| `HandLimit` | `Discard to hand limit` | `Discard to hand limit` |
| `LifeDamageSelection` | `Choose life cards` | 使用现有攻击步骤专用说明，例如 `Choose 2 life cards`，不再额外附加通用 `Legacy` |
| `LifeTriggerOrder` | `Trigger Effect` | `Choose trigger order` |
| `ActiveTriggerTarget` | `Choose an active trigger target` | `Choose an active trigger target` |
| `ColorTriggerTarget` | `Choose a color trigger target` | `Choose a color trigger target` |
| `SpecialTriggerTarget` | `Choose a special trigger target` | `Choose a special trigger target` |
| `RaidTriggerChoice` | 使用现有 Raid wizard 的分步标题 | `Choose a raid trigger effect` |
| 未知兼容会话 | `Choose cards` | `Choose cards` |

声明式会话继续优先使用现有明确的 step 文案，例如 `Choose a target`、`Discard cards`、`Order cards on top of the deck`。如果声明式 step id 未知，也必须采用安全的人类可读 fallback，而不能显示 `legacy`。

Selection panel 的说明与确认按钮继续按实际动作显示，例如手牌上限使用弃牌说明和 `Discard`，Trigger target 使用目标选择说明和 `Confirm`。本修复不更改内部 `StepId`、候选 token、命令类型或联网流程。

## 问题 2：EVA-1-105 登场后的本地卡牌位置

### 重现范围

在修改生产代码前，建立自动化 PlayMode 重现，驱动 `UA44ST/EVA-1-105SR` 的完整权威效果链：

1. 退场时抽两张；
2. 选择并弃置一张手牌；
3. 从 Sideline 选择符合条件的红色低费用「綾波 レイ」；
4. 选择登场到 Front line 或 Energy line；
5. 以使用方和对手方快照分别刷新 Presenter。

测试必须覆盖被选卡原本是 Sideline 顶牌和非顶牌两种顺序，并验证：

- 卡牌位于快照声明的槽位父节点；
- `RectTransform` 使用普通场上卡牌的锚点、尺寸和偏移；
- 卡牌为横置状态，但没有遗留 Sideline preview 的拉伸几何；
- 使用方与对手方呈现结果一致；
- 重复运行不会因帧序或对象复用产生间歇失败。

### 修复边界

只在红色测试能够捕获用户描述的错位后修改生产代码。修复应位于所有卡牌视觉复用都会经过的 Presenter 路径，确保 Sideline preview 转为普通场上卡牌时先恢复普通几何，再应用目标父节点、位置、缩放和横置角度。

不得为 EVA-1-105 增加专属位置补丁，不得改变其规则结算、目标合法性、槽位分配或对手快照。

## 问题 3：Sideline 可发动提示与选择

### 权威可发动判定

`UAMainActionAvailability` 在玩家自己的 Main Phase、无待处理决策／攻击／效果／Trigger 且对局仍进行时，继续通过 `EvaRedRuleRegistry.ActivateMain` 对深拷贝状态进行真实规则探测。

候选来源从 Front line 与 Energy line 扩展到玩家自己的 Sideline。`UA44BT/EVA-1-075R` 只有在其既有条件全部满足时才进入可发动列表，包括：

- 卡牌确实位于该玩家的 Sideline；
- 手牌至少两张；
- 满足打印能量需求；
- 至少有 1 AP 可支付；
- Front line 或 Energy line 至少有一个空位。

UI 不重复实现这些条件，只消费权威快照提供的可发动 instance id。

### 网络与隐私

现有 `ActivatableMainInstanceIds` 表示 Main Phase 可发动来源，不再限制来源必须位于两条场线。DTO 校验和隐私扫描允许其中的 id 指向查看者自己、身份公开的 Front line、Energy line 或 Sideline 卡牌。

对手快照不得获得本地玩家的可发动 id。不得暴露隐藏区域身份；Sideline 本身为公开区域，因此传输其 instance id 不增加新的隐藏信息。

### Sideline 金框

当本地玩家 Sideline 中至少一张卡的 instance id 位于权威可发动列表时，本地 Sideline 按钮／区域显示与场上可发动角色相同的金色提示。以下情况必须立即清除提示：

- 没有可发动 Sideline 卡；
- 离开 Main Phase；
- 不是本地玩家回合；
- 出现待处理决策、攻击、效果或 Trigger；
- 输入暂时禁用、恢复流程开始或对局结束。

对手 Sideline 不显示该提示。

### Selection panel 行为

点击本地 Sideline 后沿用现有 Selection panel 展示全部 Sideline 卡牌：

- 当前可发动卡排在最前，其他卡保持原有稳定顺序；
- 可发动卡可以选中，其他卡只供查看且不可选；
- 一次最多选择一张；
- 选择后按 `Confirm` 才发送 `ActivateMainCommand`；
- `Cancel`／关闭不发送命令；
- 快照变化时，已打开的 Sideline panel 使用最新列表、排序和可选状态刷新；
- 若确认前该卡已失去资格，服务器继续按既有权威规则拒绝命令，客户端等待下一快照恢复可操作状态。

没有任何可发动卡时，Sideline 仍保持原有只读查看功能。

## 问题 4：Selection panel 显示场线位置

对权威卡牌选择候选，快照构建器根据候选 instance id 的当前权威 `CardZone` 生成玩家可见位置文案：

```text
Front line
Energy line
```

只对当前位于 Front line 或 Energy line 的角色候选显示位置。手牌、牌库、Life、Sideline、Remove area、选项候选和无公开身份的候选不显示这两个标签。

位置文案复用现有候选 `DisplayText` 的网络字段，不新增 DTO 字段。`UAEffectSessionPresenter` 将该文案传入 `UAEffectCardCandidate`，`UACardSelectionOptionUI` 在卡图下方显示单行位置标签。标签不得遮挡卡图或改变候选卡的选择 token、排序、选择数量和确认行为。

若同名或同卡号角色同时位于两条场线，标签必须按 instance id 对应的真实区域分别显示，不能仅按 definition id 推断。

## 组件边界

预计修改以下现有职责范围：

- `UAMainActionAvailability`：把 Sideline 纳入权威 Main Phase 可发动来源；
- `PlayerSnapshot`、DTO 校验与隐私扫描：允许本地可发动来源位于公开 Sideline；
- `UABattlePresenter` 与 `UAAuthoritativeZonePanelUI`：向本地 Sideline viewer 提供有序卡牌、可发动状态、金框和确认回调；
- `UABattleUiContracts`：让公开区域 viewer 项目保留 instance id、definition id 和可发动状态；
- `UACardSelectionModalUI`、`UACardSelectionOptionUI`：支持只读与可选择项目混排、确认发动，以及候选位置标签；
- `PlayerSnapshotBuilder`、`UAEffectSessionPresenter`：通过现有 `DisplayText` 投影 Front/Energy 位置；
- `UAEffectSessionPresenter`、`UABattlePresenter`：集中生成与会话类型匹配的玩家可见 Selection／状态文案，绝不显示内部 `legacy`；
- 相关 EditMode、PlayMode 与联网 DTO 测试。

不得新增第三套 Selection panel，不得在 UI 中写死 EVA-075 卡号或发动条件，也不得修改玩家现有的字体资源改动。

## 验收与测试

自动化验证至少覆盖：

1. 所有旧式 `EffectSessionKind` 的标题和状态文案符合映射矩阵，生产 UI 不再显示 `Legacy`／`legacy`；
2. EVA-105 完整退场链在 Sideline 顶牌／非顶牌及 Front/Energy 目的地中，双方视角的场上几何一致且正确；
3. 满足与不满足各项条件的 EVA-075 分别进入或不进入可发动列表；
4. 可发动 Sideline id 能通过 DTO round trip，不能出现在对手快照，伪造的非公开／非本地 id 被拒绝；
5. 本地 Sideline 金框只在当前确实存在可发动卡时显示；
6. Sideline Selection panel 显示全部卡牌、可发动卡优先、不可发动卡不可选，且只有选择后按 `Confirm` 才发送发动命令；
7. panel 打开期间收到新快照会刷新排序和资格；
8. 同卡号角色分处 Front/Energy 时分别显示正确位置标签；
9. 非场线候选不显示错误的位置标签；
10. 现有场上角色可发动金框、普通 Sideline 只读查看、Selection token 隐私和其他卡牌效果继续通过回归测试。

另需加入生产代码审计，禁止任何玩家可见文案直接由 `StepId = "legacy"` 生成；测试 fixture、协议字段和内部兼容状态中的字面值不属于违规。
