# RAID 触发面板、叠放显示与能力状态设计

日期：2026-09-14

## 背景

当前 RAID 相关流程存在四类问题：

1. 场上的 RAID body 与顶层 RAID 卡存在偏移，遮挡 BP；背面附属卡也以错层方式显示。
2. 血区公开 RAID 卡后，效果选择没有立即显示。玩家点击 Graveyard、Remove 等区域后，正式选择窗口才与旧式白色候选按钮同时出现。
3. `UA44ST/EVA-1-105SR` 的退场效果链也会延迟显示，并出现没有文字的白色选项。
4. RAID 卡通过普通登场进入场上时，仍会发动或获得位于 `[レイド]` 及其下方的 RAID 专属效果。

## 已确认的根因

- `RaidTriggerChoice` 当前把“加入手牌、送入场外、目标 body、是否移动、替换目标”编码在同一个最终候选 token 中，但展示层没有将这些候选转换为分步交互。
- `UAEffectSessionPresenter` 只把 `eva.085.on-play.option` 路由到现有 `multi effect panel`。其他 Option 会话及 `RaidTriggerChoice` 会退回旧式候选按钮，因此产生白色选项。
- 正式 panel 与其他区域窗口的层级处理不一致，导致已有待处理会话可能被遮挡，直到另一个区域窗口改变 UI 层级。
- `UABattlePresenter` 使用固定偏移渲染所有 `RaidLayers` 和 `FaceDownAttachments`，因此下层卡会露出并遮挡顶卡信息。
- 域模型已有 `CardState.RaidAbilitiesEnabled`，正常 RAID 登场会将它设为 `true`，普通登场保持 `false`；但规则注册中心调用登场时、退场时、持续能力和攻击结束能力时，没有按具体能力是否属于 RAID 专属效果统一检查该状态。

## 目标

- 仅复用现有 `multi effect panel` 和 `selection panel` 完成问题中的所有选择。
- 保留服务器现有 RAID 候选 token、服务器候选校验和网络协议。
- 让 RAID 触发按玩家理解的步骤展示，且任何时刻只显示当前需要的一个 panel。
- 让 RAID body 和所有背面附属卡在场上完全重叠。
- 在卡下列表中正确区分公开 RAID body 与隐藏附属卡的查看权限。
- 将 `[レイド]` 位置规则落实为所有已实现 RAID 卡都遵守的统一能力门禁，同时允许未来卡牌在 `[レイド]` 上方拥有普通登场也可用的效果。

## 非目标

- 不创建第三种效果选择 panel。
- 不修改服务器的 RAID token 格式或新增网络 DTO。
- 不通过解析日文效果文本来决定运行时规则。
- 不顺带重构与本问题无关的卡牌效果。

## 设计

### 1. RAID 触发的分步展示

服务器继续产生现有的完整 `RaidTriggerChoice` 候选 token。客户端展示层从候选集合中推导可用步骤，但只有最后一步完成时才提交原始完整 token。

流程如下：

1. 血区公开 RAID 卡后，立即用 `multi effect panel` 显示：
   - `RAID`
   - `加入手牌`
   - `不发动触发，送入场外`
2. 只有候选集合中至少存在一个合法 RAID body 时才显示 `RAID`。没有合法 body 时只显示后两个选项。
3. 玩家选择 `RAID` 后，用 `selection panel` 显示所有合法 body。每个 body 只显示一次，不因“留在能量线”或“移到前线”生成重复卡片。
4. 玩家选择前线 body 时，直接找到并提交对应的“留在当前前线”的完整 token。
5. 玩家选择能量线 body 时，用 `multi effect panel` 显示：
   - `留在能量线`
   - `移到前线`
6. 玩家选择“留在能量线”时，提交对应完整 token。
7. 玩家选择“移到前线”且前线未满时，提交无需替换目标的完整 token。
8. 玩家选择“移到前线”且前线已有 4 张卡时，用 `selection panel` 选择一张前线角色送入 Remove 区，再提交包含替换目标的完整 token。

本地向导状态由当前 Effect Session 的 ID 和候选指纹绑定。会话消失、ID 变化、候选变化、玩家失去操作权或比赛重置时，立即关闭两个 panel 并清除向导状态，防止旧回调提交到新会话。

展示层只允许选择服务器快照已经给出的组合，不自行制造 token。最终提交仍由服务器现有的候选集合验证，因此不会扩大客户端权限。

### 2. Effect Session 的统一 panel 路由

- 所有 `EffectChoiceKind.Option` 会话在存在 Option view provider 时统一交给现有 `multi effect panel`。
- 所有卡牌选择或排序会话统一交给现有 `selection panel`；`RaidTriggerChoice` 由上述分步适配器接管。
- 旧式 `sessionRoot` 候选按钮不再渲染已经由这两个正式 panel 接管的会话。
- `multi effect panel` 和 `selection panel` 每次打开时都提升到当前 Canvas 的最上层。
- 打开新步骤前先关闭上一种正式 panel，保证同一时刻只有一个选择面板可见和可交互。
- Option 标题和选项文字由规则 ID、步骤 ID 与候选显示文字映射；无法识别的非空显示文字仍可原样展示，不产生空白按钮。

### 3. EVA-1-105 退场效果链

`UA44ST/EVA-1-105SR` 真正以 RAID 状态登场并退场后，沿用现有服务器效果链，但展示固定为：

1. `selection panel`：从手牌选择 0 或 1 张送入场外。
2. 若已送出手牌且存在合法目标，`selection panel`：从场外选择 0 或 1 张必要能量 1 以下的红色〈绫波 レイ〉。
3. 若选择登场目标，`multi effect panel`：选择前线或能量线。

该流程不显示旧式白色候选按钮。没有合法目标或玩家选择不继续时，效果正常结束，不保留 Pending/Completed Effect Session。

### 4. 场上叠放与卡下列表

场上叠放规则：

- 顶层 RAID 卡保持主要可交互视觉。
- RAID body 的局部坐标为 `(0, 0)`，置于顶层 RAID 卡下方。
- 所有 `FaceDownAttachments` 的局部坐标也为 `(0, 0)`，置于 RAID 顶卡下方。
- 不再使用任何垂直错层偏移表达卡下数量；数量通过“卡下列表”查看。
- 叠层本身不接收点击，避免抢占顶层卡的操作。

卡下列表规则：

- 每个 RAID body 和每张背面附属卡各显示一个列表项，因此数量可确认。
- RAID body 是公开信息，对双方都显示正面。
- `FaceDownAttachments` 由该卡控制者查看时显示正面。
- `FaceDownAttachments` 由对方查看时只显示卡背，不显示或泄露 Definition ID、详情悬停内容及正面图片。
- 继续复用现有 `selection panel` 的只读查看模式，不新增卡下专用 panel。

### 5. RAID 专属能力门禁

`RaidAbilitiesEnabled` 继续作为“这张顶卡是否真正通过 RAID 登场”的权威状态。血区的 `[レイド]` Trigger 是卡牌进入场上前的触发处理，不受该字段限制。

每条已实现的卡牌规则需要显式声明其各类能力是否位于 `[レイド]` 及其下方。规则注册中心在分派对应能力前统一应用声明与 `RaidAbilitiesEnabled` 检查。门禁覆盖：

- 登场时能力
- 起动 Main 能力
- 攻击时与攻击结束时能力
- 退场时能力
- BP 修正
- Impact、Block 等关键字
- Trigger 选择保护等持续效果

不得采用“只要是 RAID 卡就禁用全部效果”的整卡判断。未来像 `UA48BT/KGD-1-009` 这类在 `[レイド]` 上方已有普通效果、下方另有 RAID 专属效果的卡，规则实现必须分别标记：上方效果无需 RAID 状态，下方效果要求 RAID 状态。

当前已实现 RAID 卡的处理：

- `UA44BT/EVA-1-080`：`[レイド]` 位于第一项，后续起动 Main 与退场时效果均要求 RAID 状态。
- `UA44ST/EVA-1-105SR`：`[レイド]` 位于第一项，2 回 Block 与退场时效果均要求 RAID 状态。
- `UAPR/EVA-1-079UR`：`[レイド]` 位于第一项，卡下数量带来的 BP、Impact、Trigger 保护、攻击结束能力及登场时附加能力均要求 RAID 状态。

普通登场的 RAID 卡保持 `RaidAbilitiesEnabled == false`。真正 RAID 登场及血区 Trigger RAID 成功后保持 `true`。

退场时判断必须使用卡离场前的 RAID 状态。若退场效果因其他 Effect Session 或攻击结算而排队，队列项需要保存该次离场事件是否满足 RAID 门禁，不能在 RAID stack 拆分后从独立顶卡的重置状态重新推断。

## 异常与恢复

- RAID 向导若无法从快照候选中唯一找到下一步所需的完整 token，应关闭向导、记录明确错误，并等待新的权威快照；不得提交猜测 token。
- 重复 token、空 token 或同一目标产生矛盾组合时视为无效快照数据，不显示不可验证选项。
- 玩家提交一步后，当前 panel 暂时禁用，直到收到新快照或命令被拒绝，防止重复点击。
- 取消只在服务器会话本身允许取消时提供；血区 RAID Trigger 的三项结果不是客户端取消操作。
- 比赛重置、组件禁用和对象销毁时关闭两个 panel，清理回调和本地向导状态。

## 测试计划

### EditMode

- RAID Trigger 始终包含加入手牌与送入场外结果。
- 有合法 body 时提供 RAID 候选；无合法 body 时展示层不提供 RAID 入口。
- 服务器拒绝不在原始候选集合中的最终 token。
- 验证前线 body、能量线留场、能量线移到未满前线、能量线移到已满前线并替换四种完整 token。
- 普通登场与 RAID 登场分别验证 EVA-1-080、EVA-1-105、UAPR/EVA-1-079UR 的所有 RAID 专属能力。
- 使用测试规则验证 `[レイド]` 上方能力在普通登场时仍可生效。
- EVA-1-105 真正 RAID 后退场，即使效果排队也完整执行；普通登场后退场不执行。
- 查看者快照继续遵守背面附属卡的身份隐私。

### PlayMode

- RAID 向导按 `multi effect panel → selection panel → multi effect panel → selection panel（仅需要替换时）` 顺序展示。
- 无合法 body 时首个 `multi effect panel` 只有“加入手牌”和“不发动触发，送入场外”。
- 每一步只显示一个 panel；快照切换、拒绝、重置后无残留窗口或不可操作状态。
- EVA-1-105 退场链只使用两个指定 panel，不生成白色候选按钮。
- RAID body 与所有背面附属卡在场上的局部坐标完全相同。
- 卡下列表中 RAID body 对双方显示正面；附属卡对控制者显示正面、对方显示卡背，且对方不能通过悬停看到详情。

### 回归验证

- 先运行新增及受影响的定向 EditMode/PlayMode 测试。
- 再运行完整 EditMode 与 PlayMode 测试。
- 不修改或覆盖工作区中已有的 `Assets/Resources/UA-Cards/ua_cards_cloud.json` 与 `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset` 用户改动。

## 完成标准

- 四项用户问题均可通过自动化测试复现并验证修复。
- 不新增 panel，所有相关交互只使用现有 `multi effect panel` 与 `selection panel`。
- 网络协议与服务器 RAID token 校验保持兼容。
- 普通登场不会启用任何被声明为 `[レイド]` 及其下方的效果。
- 完整 EditMode 与 PlayMode 测试通过，且工作区原有用户修改保持不变。
