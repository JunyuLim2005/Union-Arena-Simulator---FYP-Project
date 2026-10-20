# UA 公网公开房间与 Relay 联机设计企划

- 日期：2026-10-20
- 状态：设计已在对话中确认，待用户审阅书面版本
- 适用专案：Unity 6000.3.9f1、Netcode for GameObjects、Unity Transport
- 目标：在保留现有 LAN 模式的前提下，加入匿名登入、公开房间列表与 Relay 公网联机

## 1. 背景

专案目前已经具备一套可运行的双人联机架构：

- 使用 Netcode for GameObjects 与 Unity Transport。
- 采用 Client-Host 拓扑，由 Host 保存唯一权威 `MatchState`。
- Client 只提交 `MatchCommand`，并接收按玩家脱敏的 `PlayerSnapshot` 与事件。
- 已有牌组验证、Ready、场景同步、重复与过期命令防护，以及 Client 30 秒内重连机制。
- 现有 `UALanConnectionService` 通过 IP 与 Port 建立局域网连接。

本次工作不重写比赛规则或建立第二套线上协议，而是在现有房间协议之前增加 Unity Gaming Services（UGS）线上入口。玩家通过公开房间列表找到对手，实际网络数据由 Relay 转发，因此不需要公开本地 IP、公网 IP、设置路由器端口转发或关闭防火墙。

## 2. 已确认决策

1. 采用 Unity 官方 `com.unity.services.multiplayer` 相容版本提供的 Multiplayer Sessions/Lobby 与 Relay 能力。
2. 使用 Anonymous Authentication；第一版不建立 Email、Steam、Google 或其他正式账号系统。
3. 提供公开房间列表，玩家自行选择房间加入；第一版不做自动配对。
4. 继续采用现有 Client-Host 权威模型，不建立 Dedicated Server。
5. 房主离开或断线时结束房间，不实现 Host Migration。
6. 保留现有 LAN 模式；UGS 无法使用时，LAN 仍可独立运行。
7. Online 模式不会回退为直接公网 IP 连接。
8. Online Lobby 采用与现有 `UA Network Bootstrap` 相同的 UI 风格，但使用独立场景和独立线上生命周期。
9. 所有设计企划、实施计划、测试记录与最终报告使用中文。

## 3. 目标与非目标

### 3.1 目标

- 玩家进入线上大厅后自动完成 UGS 初始化与匿名登入。
- 玩家可以建立一个公开双人房间。
- 玩家可以刷新并浏览相容、尚可加入的公开房间。
- 玩家选择房间后，通过 Relay 建立 NGO Host/Client 连接。
- 连接成功后复用现有牌组验证、Ready、场景切换、比赛同步与隐私规则。
- 对房间满员、版本不相容、房主离开、UGS 失败与 Relay 超时提供明确且可恢复的行为。
- Online 与 LAN 使用同一套比赛 DTO、命令验证、Snapshot、Presenter 与 `MatchCore`。

### 3.2 非目标

- 自动配对、排名、赛季或排行榜。
- 好友系统、邀请通知、聊天或语音。
- 密码房、私人 Join Code 入口或观战席位。
- Host Migration、Dedicated Server 或服务器权威迁移。
- 跨进程重连；现有重连凭据仍只保存在运行中的 Client 进程。
- 重新设计战斗规则、卡牌效果、Snapshot 格式或比赛 UI。
- 在公开房间资料中保存 Relay 凭据、Authentication token、完整牌组或其他秘密资料。

## 4. 总体架构

```text
主菜单
├─ LAN 对战
│  └─ LAN 连接适配器：IP + Port
│
└─ 线上对战
   └─ UAOnlineSession
      ├─ Anonymous Authentication
      ├─ 公开 Session 查询／建立／加入
      └─ Relay 分配与连接

两种入口建立 NGO 连接后
        ↓
共用房间协议：牌组验证、Ready、场景切换
        ↓
现有 UANetworkCoordinator
        ↓
现有 Host 权威 MatchCore
        ↓
按玩家脱敏 Snapshot／事件
```

### 4.1 设计原则

- UGS 是外部系统，其不稳定或不可用不得扩散到 LAN 与规则层。
- Lobby/Session 负责发现和成员生命周期，Relay 负责公网传输，NGO 负责既有消息通道；三者不承载比赛规则。
- 线上模块只负责把双方带到“已建立 NGO 连接”的接缝。接缝之后继续使用现有房间与比赛流程。
- Online 与 LAN 不复制房间消息、命令、Snapshot 或重连协议。
- 不为每张卡建立 NetworkObject，也不以 Transform 作为权威状态。

## 5. 模块与接缝

### 5.1 `UAOnlineSession`

`UAOnlineSession` 是线上入口的深模块。其外部接口只表达玩家操作与可观察状态：

```text
InitializeAsync(displayName)
RefreshRoomsAsync()
CreateRoomAsync(roomName, selectedDeck)
JoinRoomAsync(roomId, selectedDeck)
LeaveAsync()
```

它对调用者隐藏以下实现细节：

- Unity Services 初始化与匿名登入。
- Session 查询、建立、加入、离开和房主删除。
- Session heartbeat 或 SDK 等价的存活维护机制。
- Relay allocation、连接资料与 Unity Transport 配置。
- 同一时间只允许一个建立、加入、刷新或离开操作。
- 超时、取消、部分成功清理和状态转换。
- 将 UGS/Relay 错误映射为稳定、可本地化的玩家错误。

UI 不直接调用 UGS SDK，也不读取 Relay 凭据。

### 5.2 `IUAOnlinePlatform`

UGS 是无法在本机测试中完整替代的外部依赖，因此在 `UAOnlineSession` 内部设置一个端口 `IUAOnlinePlatform`：

- 正式适配器：封装当前已解析版本的 Authentication、Sessions/Lobby 与 Relay SDK。
- 测试适配器：纯内存模拟房间查询、并发加入、满房、断线、超时和错误。

该端口属于线上模块的内部接缝，不暴露给 UI、房间协议或比赛层。测试通过 `UAOnlineSession` 的外部接口验证行为，不依赖正式 UGS 网络。

### 5.3 网络传输接缝

目前 `IUALanTransport` 同时包含 NGO 消息传输与 LAN 启动语义。实施时将其整理为连接方式中性的传输接缝：

- NGO 连接、断线、命令、Snapshot、拒绝、重连与房间消息事件只保留一份。
- LAN 适配器负责在启动前配置直接 IP/Port。
- Relay 适配器负责在启动前配置 Relay Server Data。
- 配置完成后，两者启动同一个 `NetworkManager`，并使用同一套 named messages。

不得为了 Online 模式复制 `UANetworkCoordinator` 或另建线上专用比赛 Coordinator。

### 5.4 共用房间协议

现有 `UANetworkRoomSession` 的牌组提交、摘要验证、Ready、Host 建立权威状态及场景切换逻辑继续共用。其连接启动部分与房间协议部分需要解耦，使房间协议不再假设连接一定来自 IP/Port。

连接来源只影响 NGO 启动前的配置；一旦 `NetworkManager` 报告双方已连接，LAN 与 Online 的后续行为必须一致。

### 5.5 不修改的模块

以下模块不因本功能改变协议或职责：

- `MatchCore` 与所有规则引擎。
- `MatchCommand`、Command Result、Network DTO 与 Mapper。
- `PlayerSnapshotBuilder` 与隐藏信息扫描。
- `UANetworkCoordinator` 的命令、Snapshot 和拒绝处理。
- `UABattlePresenter`、效果选择及战斗动画。

## 6. 建议文件结构

确切 SDK 类型以 Unity Package Manager 最终解析版本为准，但专案内职责维持以下结构：

```text
Assets/Script/Network/Online/
  UAOnlineSession.cs
  UAOnlineModels.cs
  IUAOnlinePlatform.cs
  UgsOnlinePlatformAdapter.cs

Assets/Script/Network/Presentation/
  UAOnlineLobbyUI.cs
  UAOnlineRoomRowView.cs

Assets/Scenes/UA/
  UA Online Lobby.unity

Assets/Tests/EditMode/
  UAOnlineSessionTests.cs

Assets/Tests/PlayMode/
  UAOnlineLobbyUITests.cs
  UAOnlineRelayIntegrationTests.cs
```

若房间列可以由 `UAOnlineLobbyUI` 内部的小型绑定结构完成，则不单独建立 `UAOnlineRoomRowView`；不为未来可能出现的第三种连接模式预建额外工厂或注册系统。

## 7. 公开房间资料模型

公开房间显示资料：

| 字段 | 显示 | 说明 |
|---|---|---|
| 房间名称 | 是 | 房主输入，去除首尾空白并限制长度 |
| 房主显示名称 | 是 | 匿名玩家本次运行使用的显示名称 |
| 当前人数／上限 | 是 | 固定上限 2 人 |
| 房间状态 | 是 | 等待玩家、连接中或对战中 |
| Relay 区域 | 是 | 例如亚洲或 SDK 返回的区域名称 |
| 建立时间 | 否 | 用于稳定排序与诊断 |
| Session ID | 否 | 加入目标，不作为玩家凭据显示 |
| 构建版本 | 否 | 过滤不相容 Build |
| 网络协议版本 | 否 | 过滤 DTO／消息协议不相容版本 |
| 规则版本 | 否 | 过滤规则语义不相容版本 |
| 卡牌目录版本 | 否 | 过滤卡牌资料不相容版本 |

公开属性不得包含：

- 本地 IP 或公网 IP。
- Authentication access token。
- Relay allocation、Join Code 或其他连接凭据。
- 完整牌组、对手隐藏卡牌或重连 token。

UGS 正式适配器可以在服务端查询中使用可索引版本字段；无论服务端是否已经过滤，Client 加入前仍须再次验证完整相容性。

## 8. 状态模型

### 8.1 UI／本地生命周期

```text
未初始化
→ 初始化服务
→ 匿名登入
→ 浏览大厅
→ 建立中／加入中
→ 等待对手与牌组验证
→ 等待双方 Ready
→ 启动比赛
→ 对战中
→ 离开／结束
→ 浏览大厅
```

任一异步操作失败时进入可恢复错误状态；完成清理后返回浏览大厅，而不是保留半连接对象。

### 8.2 对外房间状态

```text
Creating
→ WaitingForPlayer
→ ValidatingDecks
→ WaitingForReady
→ InMatch
→ Closing
```

只有 `WaitingForPlayer` 且人数小于 2 的相容房间可以加入。`ValidatingDecks` 之后房间立即停止接受第三方加入；`InMatch` 可以从公开查询结果隐藏。

状态更新由 Host 提交，Client 不得自行把房间改为可加入或对战中。

## 9. 玩家流程

### 9.1 进入线上大厅

1. 玩家从主菜单选择“线上对战”。
2. 载入 `UA Online Lobby`。
3. `UAOnlineSession` 初始化 Unity Services，并以匿名身份登入。
4. 若本次运行没有显示名称，产生 `玩家-XXXX`；允许玩家在尚未建立或加入房间时修改。
5. 读取当前有效牌组与卡牌目录版本。
6. 查询公开房间，显示相容且可加入的项目。

Authentication 或查询失败时显示明确错误及重试按钮；返回主菜单始终可用。

### 9.2 建立房间

1. 验证房间名称与已选择牌组。
2. 锁定建立、加入、刷新和牌组选择控件。
3. 通过 `UAOnlineSession` 建立公开双人 Session，并要求 Relay 网络。
4. UGS 适配器取得 Host 所需的 Relay 配置并配置 Unity Transport。
5. 启动 NGO Host。
6. 发布相容版本、人数、区域和 `WaitingForPlayer` 状态。
7. 进入等待画面并维持 Session 存活。

若第 3 步之后任一步失败，必须停止已启动的 NGO、删除 Host Session 并清除 Relay 状态，然后恢复大厅操作。

### 9.3 加入房间

1. 玩家点击可加入房间。
2. 锁定建立、加入、刷新和牌组选择控件。
3. 再次验证房间仍存在、未满员且版本相容。
4. 加入 Session；由 UGS 适配器取得成员可用的 Relay 连接资料。
5. 配置 Unity Transport 并启动 NGO Client。
6. NGO 连接成功后提交现有牌组身份与 CardId 清单。
7. Host 通过现有规则验证牌组，双方进入 Ready 流程。

房间已满、关闭或状态改变时，Client 离开任何已取得的 Session 成员资格、清理 NGO，并刷新公开列表。

### 9.4 开始比赛

1. 两端牌组都通过验证。
2. 双方点击 Ready。
3. Host 建立唯一权威 `MatchState`。
4. Host 将公开房间标记为 `InMatch` 并停止新成员加入。
5. 继续使用现有 NGO 场景同步载入 `UA Battle Zone`。
6. 比赛期间 Lobby/Session 只维持成员与 Relay 生命周期，不参与规则结算。

## 10. 线上大厅 UI

### 10.1 视觉规则

`UA Online Lobby` 使用独立场景，但视觉沿用现有 `UA Network Bootstrap`：

- 相同背景、标题层级、字体、字号体系、颜色、面板与按钮样式。
- 复用现有字体、Sprite、材质与可复用 UI 资源。
- 沿用牌组下拉选单、状态文字和返回按钮的视觉位置关系。
- 不建立与 Bootstrap 冲突的第二套视觉语言。

### 10.2 浏览画面

```text
Union Arena Online
────────────────────────────────
玩家名称                 牌组选择

房间名称                 [建立房间]
                         [刷新列表]

┌────────────────────────────────┐
│ 房间名称  房主  人数  区域  加入 │
│ EVA-01    Aki   1/2   亚洲  [加入]│
└────────────────────────────────┘

状态：已连接线上服务

[返回主菜单]
```

列表约每 5 秒自动刷新，并提供手动刷新。自动刷新不得打断玩家正在进行的建立、加入、离开或名称输入操作。

### 10.3 等待画面

- 房间名称与 Relay 区域。
- 双方玩家显示名称。
- 双方牌组验证状态。
- 双方 Ready 状态。
- 当前连接／等待状态。
- 离开房间按钮。

建立、加入或离开期间禁用会产生竞争请求的按钮，并显示可辨识的处理中状态。操作成功或失败后必须结束 loading，不允许永久卡在“正在连接 Host”。

## 11. 错误处理与清理

### 11.1 玩家可见错误

稳定错误至少包含：

- 无法初始化线上服务。
- 匿名登入失败。
- 无法取得房间列表。
- 房间已经关闭。
- 房间已经满员。
- 游戏版本不相容。
- 卡牌资料版本不相容。
- 无法建立 Relay。
- 无法连接房主。
- 连接超时。
- 房主已经离开。
- 线上服务暂时不可用。

底层 SDK exception 只写入经过清理的诊断日志；玩家 UI 显示稳定中文讯息，不直接显示 token、内部 URL 或完整 stack trace。

### 11.2 超时与并发

- 同一 `UAOnlineSession` 同一时间只执行一个改变成员关系的操作。
- 建立、加入与 NGO 连接必须有有限超时；超时后进入统一清理流程。
- 自动刷新在建立、加入、离开和启动比赛期间暂停。
- 多人同时争夺最后席位时，以 UGS 原子加入结果为准；失败者收到“房间已满”并刷新列表。
- 重复点击离开、场景销毁回调和断线回调共享同一个幂等清理任务。

具体超时秒数在实施计划中集中为内部常量并由自动化测试覆盖，不暴露为第一版玩家设置。

### 11.3 清理顺序

统一清理顺序为：

1. 禁止新的 UI 操作与房间命令。
2. 停止或关闭 NGO，解除网络事件订阅。
3. Client 离开 Session；Host 删除／关闭 Session。
4. 停止 heartbeat 或 SDK 等价的存活任务。
5. 清除 Relay 与线上房间本地状态。
6. 恢复浏览大厅或返回主菜单。

每一步必须允许前一步未完成或已经完成，确保部分初始化也能安全清理。

## 12. 断线与重连

### 12.1 Client 暂时断线

- Host 沿用现有行为暂停需要 Client 输入的比赛流程，并保留 30 秒重连窗口。
- Online Client 在当前 Session 成员关系仍有效时重新取得／恢复 Relay 连接配置，重新启动 NGO Client，并提交现有进程内的重连凭据。
- 重连成功后由 Host 发送该玩家当前私有 Snapshot 与 EffectSession，不能从旧大厅资料恢复比赛状态。
- 重连期间不回到公开房间列表，也不允许其他玩家占用该席位。
- 关闭 Client 进程会失去进程内重连凭据，第一版不支持跨进程恢复。

### 12.2 Client 超时

超过 30 秒或 Session/Relay 已无法恢复时，Host 按现有安全结束规则结束比赛并关闭房间。Client 清理线上状态后返回大厅。

### 12.3 Host 断线

- Client 立即停止比赛输入，不成为新 Host。
- Client 显示“房主已断线，对局已结束”。
- Client 清理 NGO 和 Session 成员关系后返回线上大厅。
- Host heartbeat 过期后，UGS 移除或关闭公开房间；列表刷新不得继续显示为可加入。

## 13. 安全与隐私

- 玩家不输入、查看或分享 IP；Online UI 不包含 IP/Port 控件。
- Relay 凭据只存在于 UGS 适配器与 Unity Transport 配置过程，不进入公开房间 DTO。
- Authentication token、Relay 资料、重连 token 不写入日志、状态文字或异常报告。
- UGS Player ID 作为平台身份使用，不直接作为比赛内可信命令身份；比赛身份仍由 Host 根据 NGO 连接映射。
- Client 不能自报 playerId、房间状态、Ready 对手状态或比赛结果。
- 牌组验证与 Snapshot 脱敏继续由现有 Host 权威流程执行。
- 房间名称与显示名称在显示前进行长度、控制字元与空白验证；第一版只把它们当纯文字，不支持富文本标记。
- 版本字段在查询时过滤、加入前再验证，避免旧 Client 进入不相容比赛。

## 14. Unity 与部署配置

- 将专案连接到专用 Unity Cloud Project。
- 启用 Anonymous Authentication、Multiplayer Sessions/Lobby 与 Relay。
- 通过 Unity Package Manager 安装与当前 Unity 6 版本相容的 `com.unity.services.multiplayer`；不同时接入已弃用的旧独立 Relay 路径。
- 开发与正式展示使用不同的 UGS Environment，避免测试房间污染正式列表。
- Build 必须包含 `UA Online Lobby`，同时保留 `UA Network Bootstrap` LAN 场景。
- 云端专案识别由 Unity Project Settings 管理；Git 不保存玩家 token 或运行时 Relay 凭据。
- 若 UGS 尚未正确连结或服务未启用，Online 入口显示配置错误，但 LAN 入口继续可用。

## 15. 测试策略

### 15.1 EditMode

通过 `UAOnlineSession` 外部接口与内存平台适配器测试：

- 初始化与匿名登入成功／失败。
- 房间名称、显示名称与公开资料验证。
- 相容版本过滤与加入前二次验证。
- 建立、查询、加入、离开和 Host 删除房间。
- 房间满员、房间消失与两名玩家并发加入最后席位。
- 建立或加入部分成功后的幂等清理。
- heartbeat 生命周期。
- 单一异步操作约束、取消和超时。
- Host／Client 断线状态转换。
- 玩家错误映射与敏感日志扫描。

### 15.2 PlayMode

- Online Lobby 使用与 Bootstrap 相同的字体、颜色、按钮和面板资源。
- 房间列表建立、清空、刷新、排序与加入按钮状态。
- Loading 时按钮锁定，失败后恢复可操作状态。
- 空房间列表、查询失败、满房与版本不相容显示。
- Relay 配置完成前不得启动 NGO。
- NGO 连接后执行现有牌组验证、Ready 和场景同步。
- 退出线上大厅时没有残留 `NetworkManager`、Session 操作或事件订阅。
- 回归现有 `UANetworkCoordinatorTests`、`UANetworkBootstrapTests` 与 LAN 完整对局验收测试。

### 15.3 UGS 整合测试

真实 UGS 测试独立于一般自动化测试运行，避免 CI 或离线开发依赖云端：

- 使用开发 Environment 建立与查询公开 Session。
- 两个匿名玩家加入同一 Relay Session。
- 验证第三位玩家无法加入。
- 验证 Host 关闭后 Session 不再可加入。
- 验证所有资源在测试结束后清理。

### 15.4 实机验收

使用两个不在同一局域网的 Windows Build：

1. 两端不输入 IP，也不设置端口转发。
2. Host 建立公开房间。
3. Client 从公开列表看到房间并加入。
4. 双方通过 Relay 完成牌组验证与 Ready。
5. 双方进入 `UA Battle Zone` 并完成至少一局 Host 权威对战。
6. Client 在 30 秒内暂时断线并恢复当前 Snapshot 与 EffectSession。
7. Host 断线后 Client 停止输入、显示结束原因并返回大厅。
8. 检查 UI、公开资料和日志不包含 IP、Authentication token、Relay 凭据、重连 token 或对手隐藏卡牌身份。
9. 再执行一轮 LAN 对战，确认 UGS 不可用时 LAN 仍可独立运行。

自动化测试不得替代跨网络实体双机验收；最终报告分别记录自动证据与人工实机结果。

## 16. 实施顺序

实施计划应按以下顺序拆分，以便每一阶段都有可验证结果：

1. 安装并验证 UGS Multiplayer Services 包与 Cloud Project 配置。
2. 建立 `UAOnlineSession`、外部接口模型、UGS 端口与内存测试适配器。
3. 实现公开房间查询、建立、加入、离开、版本过滤和清理。
4. 整理传输接缝，将直接 IP 配置与共用 NGO 消息传输分离。
5. 接入 Relay，同时复用现有牌组验证、Ready、场景切换和 Coordinator。
6. 建立 `UA Online Lobby` 场景，并复用 Bootstrap 视觉资源。
7. 接入 Client 重连、Host 断线结束与 Session 生命周期。
8. 完成自动化回归、UGS 开发环境整合测试、Windows Build 与跨网络实机验收。

不得在 Relay 连接尚未稳定前加入自动配对、好友、聊天、密码房或 Host Migration。

## 17. 完成定义

本功能只有在以下条件全部满足时才算完成：

- 匿名玩家可以建立、浏览并加入公开双人房间。
- 玩家不需要知道或公开任何 IP，也不需要设置端口转发。
- 房间列表只显示相容且可加入的房间，并正确显示房名、房主、人数、区域和状态。
- 满房、对战中、关闭或版本不相容的房间不能加入。
- Relay 连接完成后复用现有牌组验证、Ready、比赛协议与权威规则。
- Online 与 LAN 不存在两套比赛 DTO 或 Coordinator。
- 所有失败路径都能结束 loading，并安全清理 Session、Relay 与 NGO 状态。
- Client 30 秒内重连仍恢复当前脱敏 Snapshot；Host 断线结束房间且不迁移 Host。
- UGS 不可用时 LAN 模式仍能独立建立并完成对战。
- 自动化测试、UGS 整合测试和跨网络实体双机验收分别留下证据。
- 日志与公开资料不泄露 IP、token、Relay 凭据、完整私有牌组或隐藏卡牌身份。

## 18. 后续扩充条件

以下功能只有在本企划完成并通过实体跨网络验收后才重新设计：

- 自动配对与技能分级。
- 私人 Join Code 或密码房。
- 好友与邀请。
- Dedicated Server 或 Host Migration。
- 观战与比赛记录服务。

这些扩充不得预先增加第一版接口或资料字段；出现明确需求时再建立独立设计企划。
