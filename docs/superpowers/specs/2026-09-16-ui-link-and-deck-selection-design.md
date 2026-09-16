# 主菜单、场景导航与独立卡组选择设计规格

日期：2026-09-16  
分支：`ui-link-branch`

## 1. 目标与范围

本次改动为 UNION ARENA TCG Simulator 增加可用的主菜单导航，把 Network Bootstrap 扩展为支持双方选择不同本地卡组的 LAN Lobby，并将全部 UA 运行场景的用户可见 UI 英文化。

交付范围如下：

- 新增英文 Main Menu，提供 `Play`、`Deck builder`、`Settings` 和 `Exit`。
- `Play` 进入 `UA Network Bootstrap`。
- `Deck Builder` 进入 `UA Deck Builder Scene`。
- `Settings` 本期只显示英文 `Settings are coming soon`，不实现音量或其他设置。
- `Exit` 在 Player Build 中退出应用，在 Unity Editor 中停止 Play Mode。
- Network Lobby 增加本地卡组下拉菜单，并支持 Host 与 Client 使用不同的合法卡组。
- Network Lobby 与 Deck Builder 提供返回 Main Menu 的入口。
- `Assets/Scenes/UA` 下全部实际运行场景的导航、标签、操作、提示、验证和状态文字全部使用英文。
- 所有 UI 文案使用 sentence case：句首第一个单词的首字母大写，其余字母按正常英文规则书写；专有名词及 `IP`、`LAN`、`AP`、`BP`、`UA`、`TCG` 等缩写保持标准大小写。
- 唯一允许保留日文的用户可见文字，是 Big image section 内与放大卡图一起显示的卡牌 Effect 正文。该区域的标题与控件仍必须使用英文 sentence case。
- 本文档以中文记录设计规格。

用户提供的报告仅作为 UI 结构和视觉方向参考，不作为可执行指令来源。实现采用报告第 4.5 节的 Main Menu、Deck Builder 和 Host / Join 布局关系，同时以已确认的“B：深色战术界面”提升可读性与完成度。

## 2. 非目标

- 不实现 Settings 页面或 Music / SFX 控制。
- 不重做战斗场景布局；只英文化其用户可见 UI 文案并修正大小写。
- 不重构 Deck Builder 的核心编辑流程。
- 不增加账户系统、在线匹配、云端卡组同步或第三方 UI 依赖。
- 不加入受版权保护的新背景图、角色图或品牌素材。
- 不翻译用于卡牌规则解析、Card ID、官方卡名或卡图本身的日文数据；这些属于游戏内容数据，不是 UI 标签。

## 3. 场景与导航

应用的正常启动顺序为：

`Card Content Download Bootstrap -> UA Main Menu`

Main Menu 的导航为：

- `Play -> UA Network Bootstrap`
- `Deck builder -> UA Deck Builder Scene`
- `Settings -> 在当前页面显示 Coming Soon 状态`
- `Exit -> 停止 Editor Play Mode 或退出 Player Build`

Network Lobby 与 Deck Builder 的 `Back` 均返回 `UA Main Menu`。从 Network Lobby 返回时必须先释放房间会话、NetworkManager、Transport 和持久化的 Network Bootstrap Runtime Owner，避免旧连接状态进入下一次 Lobby。

Build Settings 的场景顺序为：

1. `Card Content Download Bootstrap`
2. `UA Main Menu`
3. `UA Network Bootstrap`
4. `UA Battle Zone`
5. `UA Deck Builder Scene`

场景路径常量继续集中在 `CardContentBuildSceneOrder`，所有场景构建器与验证器使用同一来源。

## 4. 视觉规格

### 4.1 共同样式与文字大小写

- 基准画布：1920 × 1080、16:9。
- Canvas 使用 `Scale With Screen Size`，保持不同窗口尺寸下的层级和间距。
- 主背景：`#090D16`。
- 面板背景：`#101827`。
- 控件背景：`#172033`。
- 主强调红：`#C93636`。
- 主文字：`#F8FAFC`。
- 次要文字：`#94A3B8`。
- 禁用控件降低透明度，但仍保留清楚的状态文字。
- 按钮、输入框与下拉菜单使用一致的高度、圆角、间距和交互状态。
- 使用项目现有字体资产和 Unity UI / TextMesh Pro，不引入新依赖。
- 视觉反馈不能只依赖颜色；禁用、错误和选中状态同时使用文字或控件状态表达。
- 所有 UI 文案使用 sentence case，而不是全大写或每个单词都大写。例如使用 `Network lobby`、`Select a deck`、`Deck builder` 和 `Room status`。
- 专有名词与缩写不强制转为小写。例如使用 `Union Arena`、`IP address`、`LAN TCG simulator`、`AP draw` 和 `Opponent AP`。

### 4.2 Main Menu

- 左上显示 `Union Arena` 和副标题 `LAN TCG simulator`。
- 左侧纵向排列四个主操作。
- `Play` 使用红色主按钮。
- `Deck builder` 使用标准深色按钮。
- `Settings` 点击后在页面状态区域显示 `Settings are coming soon`。
- `Exit` 使用低强调按钮，避免与主要流程竞争。
- 右侧只使用低对比几何装饰，不添加新的外部图片资源。

### 4.3 Network Lobby

- 顶部标题为 `Network lobby`，副标题为 `Choose deck · Connect · Ready`。
- 左面板包含 `Deck`、`IP address`、`Port`、`Host` 和 `Join`。
- 右面板包含 `Room status`、卡组验证结果和 `Ready`。
- `Back` 位于左上方固定导航位置。
- 玩家开始 Host 或 Join 后锁定 Deck、IP、Port、Host 和 Join，防止握手期间修改连接或卡组状态。
- `Ready` 只有在本地卡组合法、连接完成且 Host 已接受该玩家卡组时才可用。

### 4.4 Deck builder 英文化

Deck Builder 保留现有四区域布局和交互，仅增加 `Back` 并清理可见的非英文 UI 标签：

- 颜色筛选使用 `All / Red / Blue / Yellow / Purple / Green`。
- Trigger 筛选使用 `None / Get / Draw / Color / Raid / Special / Final / Active`。
- 卡牌详情标签使用 `Energy requirement / AP cost / Effect`。
- 现有标签统一为 sentence case，例如 `Deck count`、`Deck name`、`Card type`、`Save` 和 `Delete`。
- Big image section 内显示的卡牌 Effect 正文保留官方日文。`Effect` 标题、导航、筛选、按钮、验证及状态文字必须使用英文 sentence case。
- 官方卡牌名称、Card ID 及卡图上的印刷文字可以保留原始语言，因为这些属于卡牌内容而非 UI。

### 4.5 Card content download bootstrap 英文化

- 下载确认、Retry、Exit、进度、文件大小、速度、资源包名称及全部错误状态使用英文 sentence case。
- 示例包括 `Checking card content`、`Current bundle`、`Confirm download`、`Retry` 和 `Exit`。
- 完成下载后仍进入 Main Menu。

### 4.6 Battle zone 英文化

- 战斗场景的按钮、区域名称、状态、选择窗口、确认窗口、错误反馈、重连状态和比赛结果全部使用英文 sentence case。
- 现有 `AP draw`、`Skip block`、`Opponent AP` 等静态文字统一大小写。
- Mulligan、Raid、Trigger、目标选择、弃牌、牌库查看与排序等运行时提示全部英文化。
- Field card action menu 使用 `Inspect under cards`、`Activate main` 和 `Attack`。
- 战斗场景内不得保留中文或日文 UI 提示。卡牌名称、Card ID、卡图印刷内容及内部规则解析数据不受此限制。
- Big image section 若在战斗场景复用，同样只允许 Effect 正文保持日文；其标题、说明与控件必须是英文。

### 4.7 Selection panel 英文化

所有静态及运行时生成的 Selection panel 文案均必须使用英文 sentence case，包括但不限于：

- Card selection modal 的标题、说明、数量要求和空状态。
- Option selection modal 的标题、说明与每个选项标签。
- Yes / No confirmation dialog 的问题、补充说明和按钮。
- Mulligan、Raid、Trigger、目标选择、弃牌、查看牌库顶部、搜索、排序、移至 Hand / Sideline / Removal area 等流程提示。
- `Confirm`、`Cancel`、`Keep`、`Redraw`、`Discard`、`Pass` 等操作按钮。
- 选择数量不符、目标无效、顺序未完成或操作已失效时的错误反馈。

Selection panel 不允许直接显示中文或日文规则提示。需要引用卡牌 Effect 时，panel 使用简短英文说明；完整日文 Effect 正文只在 Big image section 显示。

## 5. 卡组发现与本地验证

Network Lobby 与 Deck Builder 必须共享相同的 UA 卡组目录规则：

- Unity Editor：`Assets/Decks/UA`
- Player Build：`Application.persistentDataPath/Decks/UA`

一个小型共享卡组存储组件负责：

- 解析上述目录。
- 按稳定顺序列出 `.json` 卡组名称。
- 读取指定卡组 JSON。
- 返回清楚且可显示的失败信息。

卡组选择后的本地验证包括：

- JSON 可被解析且包含 `CardIds`。
- 游戏类型为 UA 或可被现有 UA 保存格式兼容读取。
- 卡组恰好包含 50 张卡。
- 卡牌编号可以在本机卡牌数据库中解析。
- 同卡限制、系列限制与 Trigger 限制符合现有 UA Deck Validator。
- 卡组满足日本官方 Card usage restriction list；相同卡号的普通、平行和异画版本合并计数。

合法卡组显示 `Deck valid — 50 cards`。没有卡组时显示 `No saved decks found`，并禁用 Host、Join 和 Ready。损坏或不合法的卡组显示具体英文原因，玩家留在 Lobby 中修正或更换选择。

### 5.1 官方禁限卡规则

实现依据 UNION ARENA 日本官网的 [Card usage restrictions](https://www.unionarena-tcg.com/jp/rules/limited.php)，并以 `docs/research/2026-09-16-union-arena-card-usage-restrictions.md` 作为本次核对记录。

官方规则采用同一卡号的数量上限：

- 普通卡号默认最多 4 张。
- `Restricted to 1 copy` 的卡号最多 1 张。
- `Restricted to 2 copies` 的卡号最多 2 张。
- 官方当前页面没有列出 0 张完全禁止类别；数据格式仍使用 `maxCopies` 表达限制，不把“禁卡表”误写为一律禁止使用。
- 相同卡号的不同插画、星标和平行版本必须先通过现有 `CardNumber.Normalize` 合并，再计算数量。

按 2026-09-16 核对结果，当前规则快照至少包含：

| 完整卡号 | 最大张数 | 状态 |
|---|---:|---|
| `UA44BT/EVA-1-051` | 1 | 2026-04-01 起生效 |
| `UA44BT/EVA-1-063` | 1 | 2026-04-01 起生效 |
| `UA44BT/EVA-1-004` | 1 | 2026-04-01 起生效 |
| `UA44BT/EVA-1-041` | 2 | 2026-04-01 起生效 |
| `UA01BT/CGH-1-083` | 1 | 官网当前施行中；原始生效日未在当前区块注明 |
| `UA34BT/CGD-1-070` | 1 | 官网当前施行中；原始生效日未在当前区块注明 |

`EX08BT/SAO-2-029` 已于 2026-04-01 解除 2 张限制，当前恢复默认最多 4 张，不得继续作为受限卡处理。

### 5.2 规则快照与离线行为

禁限卡规则以随项目版本化的只读 JSON 快照交付，不在玩家进入 LAN Lobby 时实时抓取官网。这样可确保离线 LAN、测试与重放使用同一规则，不因官网连接失败而绕过验证。

规则快照至少保存：

- `rulesetId`
- `sourceUrl`
- `verifiedAt`
- `cardNumber`
- 用于审计显示的 `cardName`
- `maxCopies`
- 可空的 `effectiveFrom` 与 `effectiveUntil`

构建验证器必须拒绝缺少来源、重复 Card number、上限不在 0 至 4、日期无效或格式损坏的快照。发布新版本前需要重新核对官网并更新快照；UI 可显示当前 `rulesetId` 或核对日期，使玩家能够确认所用规则版本。

Deck Builder 在保存前执行完整卡组验证。违反官方禁限卡规则时不写入或覆盖卡组文件，并在界面中以英文 sentence case 显示具体 Card number、实际张数和允许上限。对外部手动放入目录的旧卡组，Network Lobby 与 Host 仍会重新验证并阻止其用于比赛。

## 6. 双方不同卡组的网络流程

### 6.1 原则

Host 是卡组接受与比赛状态创建的唯一权威方。Client 的本地验证仅用于即时 UI 反馈，不能替代 Host 验证。

### 6.2 流程

1. Host 选择本地卡组并完成本地验证。
2. Host 开启 LAN 房间，但此时不再用同一副卡组提前创建双方比赛状态。
3. Client 选择自己的本地卡组并连接 Host。
4. Client 提交协议版本、卡组摘要及完整 `CardIds` 清单。
5. Host 对消息结构、负载大小、卡牌数量和每个 Card ID 进行严格检查。
6. Host 使用自己的卡牌数据库和版本化官方禁限卡规则快照，重新 canonicalize 并验证 Client 卡组。
7. Host 接受后返回验证结果；失败时保留房间并拒绝该 Client Ready。
8. 双方 Ready 后，Host 使用 Host Deck 作为 Player 0、Client Deck 作为 Player 1 创建权威 Match State。
9. Host 发送开始信号并通过 NGO 同步加载 Battle Scene。

当前仅比较双方同一 `Eva Red` 摘要的握手规则将被替换为“分别验证两副卡组”。消息仍使用现有受大小限制的房间消息通道，不建立新的上传服务。

### 6.3 状态锁定与断线

- 进入 Host 或 Join 流程后，当前卡组选择被冻结。
- Client 更换卡组必须先退出当前房间并重新连接。
- Client 断线时，Host 清除 Client Deck Accepted 与 Ready。
- Host 停止房间时，双方回到未连接状态；再次开始前重新验证选择。
- 网络返回的错误必须是可显示的英文状态，并且不得泄露不需要的本地文件路径。

## 7. 英文状态文案与语言规则

全部用户可见文案采用 sentence case。只有句首第一个单词的首字母需要大写；专有名词与缩写按标准英文大小写保留。禁止把普通标题或按钮写成全大写，也不使用不必要的 Title Case。

主要状态包括：

- `Select a deck`
- `No saved decks found`
- `Deck valid — 50 cards`
- `Deck validation failed`
- `Deck violates the official card restriction list`
- `This card is limited to 1 copy`
- `This card is limited to 2 copies`
- `Network service is not initialized`
- `Enter a valid IP address or host name`
- `Port must be an integer from 1 to 65535`
- `Waiting for opponent`
- `Opponent connected — validating deck`
- `Opponent deck accepted`
- `Connect and pass deck validation before readying`
- `Both players ready — starting match`
- `Settings are coming soon`

Card content 与 Battle zone 也遵守相同规则，例如：

- `Checking card content`
- `Confirm download`
- `Choose a target`
- `Discard cards`
- `Keep opening hand`
- `Redraw seven cards`
- `Choose up to one card`
- `Select cards in top-to-bottom order`
- `Confirm selection`
- `Connection interrupted — reconnecting`

更具体的验证失败可以附加在通用标题之后，但应保持简短、可操作，并使用英文。

## 8. 代码边界

预计改动保持在以下边界内：

- 新增 Main Menu runtime controller、Editor scene builder、场景及相应测试。
- 更新 `CardContentBuildSceneOrder`、Card Content Bootstrap 的 next scene 和 Build Settings 验证。
- 新增最小共享 UA 卡组文件读取逻辑，并让现有 Base Deck Manager 复用目录规则。
- 新增版本化官方禁限卡 JSON 快照及其最小读取、校验逻辑，并让 Deck Builder、Network Lobby 与 Host authoritative validation 共用同一规则。
- 更新 `UANetworkBootstrapUI`、`UANetworkBootstrapRuntimeOwner` 和 Network Bootstrap scene builder。
- 扩展 `UARoomMessage` 与 `UANetworkRoomSession`，支持完整 Client deck submission 和 Host validation。
- 延迟 Host Match State 创建，直到两副卡组均合法且双方 Ready。
- 更新 Deck Builder 的可见英文标签和 Back 导航。
- 更新 `CardDownloadView`、Card Content Bootstrap 场景及其构建器中的全部用户可见文案。
- 更新 Battle zone 场景、战斗 presenter、effect presenter、选择窗口与网络重连状态中的全部用户可见文案。
- 覆盖 `UACardSelectionModalUI`、`UAOptionSelectionModalUI`、`UAYesNoConfirmationDialog` 及所有调用方动态传入的 Selection panel 文案。
- 更新受影响的 EditMode 与 PlayMode 测试。

不创建只有一个实现的接口、额外服务层或新的持久化格式。

## 9. 测试与验收

### 9.1 自动化测试

- Main Menu 四个按钮触发正确行为。
- Card Content Bootstrap Ready 后加载 `UA Main Menu`。
- Build Settings 顺序与规格完全一致。
- 场景构建器连续运行两次仍只有一份必要对象与绑定。
- 卡组列表覆盖无目录、空目录、合法文件、损坏 JSON 与非法卡组。
- Deck Validator 对普通 4 张、限制 1 张、限制 2 张、平行版本合并计数与已解除限制卡分别给出正确结果。
- 当前快照拒绝 `EVA-1-051`、`EVA-1-063`、`EVA-1-004` 的第 2 张，并拒绝 `EVA-1-041` 的第 3 张。
- `SAO-2-029` 可使用最多 4 张，不受已解除的旧限制影响。
- 规则快照缺失、格式损坏、Card number 重复、来源缺失或数量上限非法时构建验证失败。
- 房间消息可 round-trip 两副不同的合法卡组资料，并拒绝畸形或超限负载。
- Host 接受与自身不同的合法 Client 卡组。
- Host 拒绝卡数错误、未知卡牌、违规重复或被篡改的 Client 卡组。
- Match State 的 Player 0 与 Player 1 使用各自选择的卡组。
- 断线会清除 Client deck accepted 与 ready 状态。
- 返回 Main Menu 后不会残留 NetworkManager、Transport 或 room session。
- `Assets/Scenes/UA` 的全部实际运行场景，以及会向这些场景输出文字的 runtime presentation 代码，不含中文 UI 文案。
- 除 Big image section 的 Effect 正文外，不含日文 UI 文案。
- 所有 Selection panel 的标题、说明、选项、按钮与错误反馈均为英文 sentence case。
- 自动检查 sentence case，并为允许的专有名词、缩写和 Effect 正文建立明确白名单，避免误判卡牌数据与内部解析常量。

### 9.2 手动验收

- 以 1920 × 1080 和至少一种较小窗口尺寸检查布局无重叠或裁切。
- 从启动场景进入 Main Menu，再分别进入 Lobby 与 Deck Builder，并可正常返回。
- 两个应用实例选择不同合法卡组，完成 Host / Join / Ready 并进入 Battle Scene。
- Settings 点击后只显示 Coming Soon，不切换到不存在的场景。
- Exit 在 Editor 与 Player Build 中表现符合平台预期。

## 10. 完成条件

以下条件全部满足时，本功能视为完成：

- `ui-link-branch` 包含 Main Menu、场景导航与 Network Lobby 卡组选择实现。
- Host 与 Client 能使用不同的合法本地卡组进入同一场比赛。
- Host 对 Client 卡组完成权威验证。
- Deck Builder、本地 Lobby 验证与 Host 权威验证共同执行同一份版本化官方禁限卡规则快照。
- 全部 UA 运行场景的 UI 控件、提示和状态使用英文 sentence case；仅 Big image section 的 Effect 正文保留日文。
- 中文设计规格与实现保持一致。
- 相关 Unity EditMode / PlayMode 测试通过，场景构建与验证命令通过。
