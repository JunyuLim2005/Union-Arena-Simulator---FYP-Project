# Trigger 实际对局修复与场地区域 BP 栏设计

日期：2026-09-13  
分支：`trigger-effect`

## 1. 背景

目前 Trigger 领域逻辑已有单元测试，但实际对局中观察到血区卡公开后效果可能没有正常执行。已明确观察到 Raid 与 Draw 异常；由于所有 Trigger 共用血区公开、发动选择、排序、命令提交和快照同步流程，本次不能只修两种效果，必须验证完整公共链路和全部 Trigger 种类。

双方前线与能源线也缺少可直接读取的当前 BP 显示。

## 2. 目标

### 2.1 Trigger 公共流程

从真实卡库和真实攻击入口验证并修复以下完整流程：

1. 攻击或 Impact 伤害成立。
2. 血区卡公开。
3. 受伤玩家选择是否发动 Trigger。
4. 多张 Trigger 由受伤玩家决定处理顺序。
5. 每张 Trigger 执行立即效果或打开合法选择。
6. Trigger 卡进入正确区域。
7. 嵌套效果结束后继续处理剩余 Trigger。
8. 双方收到一致且符合隐藏信息规则的最新快照。

覆盖种类：Get、Draw、Active、赤/青/紫/黄/绿 Color、Special、Final、Raid。

### 2.2 Raid Trigger 选择

Raid Trigger 打开选择时始终提供：

- `Add to Hand`
- `Send to Sideline`

当能量、Body 等官方 Raid 条件全部满足时，再额外提供每个合法 Raid 方案。Body 可以位于自己的前线或能源线：

- Body 在前线：Raid 后留在原格。
- Body 在能源线：可选择留在能源线，或移到前线。
- 前线已满时，从能源线移到前线必须同时选择被替换的前线角色。

Trigger Raid 不支付 AP，但仍检查完整能量条件、正确 Body、Body 不能是印刷 Raid 角色，以及已有规则中的其他官方限制。提交前选择提交时由主机再次验证，失效选择不得改变状态。

若不 Raid：

- `Add to Hand`：该公开 Trigger 卡进入持有者手牌。
- `Send to Sideline`：该公开 Trigger 卡进入持有者 Outside Area。

### 2.3 BP 栏

以下双方区域的每个格子下方固定显示一个 BP 栏：

- Front Line
- Energy Line

显示规则：

- 空格、场地卡和其他非角色卡显示 `-`。
- 角色卡显示当前 BP。
- 当前 BP 高于印刷 BP：绿色。
- 当前 BP 低于印刷 BP：红色。
- 当前 BP 等于印刷 BP：蓝色。
- Raid 后，以最上层 Raid 角色卡的印刷 BP 作为新的比较基准。
- BP 栏属于格子而不是卡牌，不随 Rested 卡牌旋转；对手区域的文字也始终朝本地玩家方向。

## 3. 已知诊断证据

- Draw 与 Raid 的领域效果测试当前可以通过，说明效果函数并非全面缺失。
- 现有真实攻击链回归没有覆盖全部真实卡库 Trigger，因此无法证明实际对局入口、网络传输和 Presenter 更新正确。
- Raid 选择当前把编码后的选择 token 当作卡牌实例 ID 建立旧式 Effect Session。快照生成器无法从该 token 找到卡牌，导致按钮没有可靠的 `Add to Hand` 或 Raid 文案；这能解释 Raid 在实际画面上看似没有发动。
- 当前 Raid 领域枚举与处理器没有 `Send to Sideline` 分支。
- Draw 是无额外输入的立即效果。现有测试只断言领域状态，尚未覆盖真实攻击命令之后的玩家快照及手牌画面，因此仍需用端到端回归定位是在公共 Trigger 流程、快照发布还是画面重建处丢失。

## 4. 方案比较

### 方案 A：只补 Raid 文案与 Draw 单点测试

改动最小，但无法排除所有 Trigger 共用流程失效，也无法防止其他种类继续出现相同问题。不采用。

### 方案 B：修复公共 Trigger 链路，Raid 使用显式选项，BP 由权威快照提供

为全部 Trigger 增加真实攻击链回归；根据首个失败层修复公共路径。Raid 选择使用明确、可显示且可验证的候选资料。Card Snapshot 直接提供印刷 BP 与当前 BP，Presenter 只负责显示。

优点是数据权威、测试边界清楚，客户端不需要自行读取卡库再重复计算 BP。推荐采用。

### 方案 C：Presenter 从 DefinitionId 和 Modifiers 自行计算 BP

可减少快照字段，但 Presenter 需要额外卡库依赖，并复制领域 BP 计算规则；以后新增持续效果时容易显示错误。不采用。

## 5. 设计

### 5.1 Trigger 回归矩阵

每种 Trigger 至少通过一次真实卡库卡牌和真实攻击命令触发。测试同时检查：

- 公开卡身份与所属玩家正确。
- 发动选择和排序只允许受伤玩家操作。
- 命令经过 DTO 往返后保持原意。
- 立即效果在排序命令后已经反映到权威状态与玩家快照。
- 选择型效果显示合法候选并能提交。
- Trigger 卡最终进入手牌、Outside Area、前线或其他规则指定区域。
- 多 Trigger 与嵌套效果结束后能继续处理，不会卡在旧 Session。
- 双方快照不会泄漏卡组、手牌等隐藏信息。

除普通未阻挡伤害外，再覆盖一次 Impact 造成的多点伤害及多 Trigger 排序，验证共用流程。

### 5.2 Raid 选项模型

扩充 `RaidTriggerChoice`，加入 `SendToSideline`。Raid Session 的候选不再依赖把编码 token 伪装成卡牌 ID 来生成文案，而是显式生成：

- 稳定的不透明 token，供命令提交。
- 明确的显示文案。
- Raid 目标卡的公开 DefinitionId（仅合法且本来就公开的场上卡）。

界面沿用现有 Effect Session 选择窗口，不重做其他 UI。按钮直接点击即提交单一选择。

### 5.3 Draw 与其他立即 Trigger

Draw、Get、Final 等立即效果不创建多余确认窗口。发动顺序提交后，由主机一次性更新领域状态、推进 Trigger Check 并发布新快照。若端到端测试显示快照或 Presenter 没有接收同一修订后的变化，则修复公共命令完成/快照发布路径，而不是在客户端模拟抽牌。

### 5.4 BP 权威数据

公开场上 Card Snapshot 增加：

- `PrintedBP`
- `CurrentBP`

数值由领域层现有卡牌定义与 BP modifier 规则计算。Raid 卡取最上层定义。字段经过 DTO 映射，并对双方场上公开角色可见；非角色使用空值，Presenter 显示 `-`。

### 5.5 BP 栏画面

Presenter 为四个场地区域的每个格子维护一个独立 Badge：背景、边框和居中文字。Badge 固定在格子坐标下方，不作为卡牌子节点。每次收到 Snapshot 时按 `Slot` 更新：

- 无角色：`-`，使用中性文字色。
- `CurrentBP > PrintedBP`：绿色。
- `CurrentBP < PrintedBP`：红色。
- 相等：蓝色。

实现复用现有字体和主题颜色，不新增第三方依赖。重连、恢复快照、卡牌移动、Raid、退场及效果到期都通过同一个 Reconcile 入口刷新，避免残留旧 BP。

## 6. 验证

- MatchCore EditMode：全部 Trigger 的真实攻击链、规则限制、失效选择与快照内容。
- Adapter/EditMode：真实卡库的 Trigger 分类、印刷 BP 与 Raid Body。
- Networking PlayMode：Raid 三类按钮、命令往返、Draw 后手牌画面、双方八个场上格子的 BP 文本/颜色/朝向及重连恢复。
- 完整现有 EditMode、真实卡库 Adapter 与 Networking PlayMode 回归。
- 最终检查仅包含本任务文件，不提交 Unity 测试副作用文件或未跟踪的 `FYP.zip`。

## 7. 非目标

- 不重做卡牌效果动画或其他战斗 UI。
- 不改变已确认的各色 Trigger 规则。
- 不修改非 UA 网络权威战斗流程。
