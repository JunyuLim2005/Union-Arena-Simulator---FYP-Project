# FYP 当前整体框架与组件职责

> 最后核对：2026-08-27  
> 工作目录：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`  
> 分支：`codex/remote-card-art`  
> 文档依据提交：`fc114801`  
> 当前部署目录：`D:\FYP`

本文档描述当前版本真正存在的 Scene、Unity Component、纯 C# 模块、下载目录、网络流程、战斗区域绑定、Windows 设置、构建流程与已知限制。

这里的“模块”指一组对外承担明确职责的代码；“Component”特指挂在 Unity GameObject 上的 `MonoBehaviour`。

---

## 1. 一句话架构总览

当前游戏可以看成六个主要模块：

1. **卡图启动模块**：启动 EXE 后检查 `Cards`，必要时从 GitHub Release 下载并激活 Addressables catalog。
2. **网络房间模块**：Host/Client 建立 LAN 连接、校验牌组、Ready、进入 Battle、断线重连。
3. **权威比赛核心模块**：Host 持有唯一真实 `MatchState`，处理所有玩家命令并生成每位玩家可见的 Snapshot。
4. **Battle 表现模块**：读取 Snapshot，把卡牌、区域数量、效果选择和状态显示在 Scene 中；不直接修改真实比赛状态。
5. **卡图显示模块**：把卡牌的 Addressables 地址异步加载成 Sprite，并负责缓存、引用计数、取消与释放。
6. **Editor 构建/验证模块**：生成或补齐 Scene 接线、验证 Build Settings、构建不包含原始卡图的 Windows Player。

核心数据流：

```text
玩家点击 UI
  -> UAInputCommandAdapter
  -> UANetworkCoordinator.Submit(command)
  -> Host MatchCommandProcessor
  -> MatchState 更新
  -> PlayerSnapshotBuilder 为每位玩家生成隐私过滤后的 Snapshot
  -> 网络发送 Snapshot
  -> UANetworkBattleBinding
  -> UABattlePresenter / UAEffectSessionPresenter
  -> Scene 中的卡牌、数量、按钮和 Modal 更新
```

卡图数据流：

```text
已激活的远程 Addressables catalog
  -> data/ua_cards_unity TextAsset
  -> CardContentData 严格验证并保存当前 JSON
  -> UACardDatabase（旧 Release 缺少该地址时退回 Resources JSON）
  -> 卡牌资料、效果文字和 ImageUrl
卡牌 DefinitionId
  -> UACardDatabase 找到卡牌资料和 ImageUrl
  -> UACardDefinitionArtResolverAdapter
  -> CardArtBinder
  -> CardSpriteProvider
  -> AddressableSpriteLoader
  -> 已激活的远程 Addressables catalog
  -> Cards/cache 中的 bundle
  -> Sprite 显示到卡牌 Image
```

---

## 2. Scene 与启动顺序

### 2.1 当前真实 Build Settings

当前 `ProjectSettings/EditorBuildSettings.asset` 实际内容如下：

| Build 状态 | 实际顺序 | Scene | 主要职责 |
|---|---:|---|---|
| Enabled | 0 | `Assets/Scenes/UA/Card Content Download Bootstrap.unity` | 唯一卡图启动 Scene；检查、下载、验证和激活卡图 |
| Enabled | 1 | `Assets/Scenes/UA/UA Network Bootstrap.unity` | LAN Host/Client、IP/Port、Ready、网络运行时对象 |
| Enabled | 2 | `Assets/Scenes/UA/UA Battle Zone.unity` | 网络 Battle UI、卡牌区域、效果选择、Snapshot 表现 |
| Enabled | 3 | `Assets/Scenes/UA/UA Deck Builder Scene.unity` | 牌组浏览、筛选、编辑与保存 |

### 2.2 Scene 顺序的唯一来源

`Assets/CardContent/Editor/CardContentBuildSceneOrder.cs` 是 Editor 自动化、Scene Builder 和 Build Verifier 的唯一顺序来源，并与 `EditorBuildSettings.asset` 保持一致。当前不存在 disabled Scene，也不得恢复已废弃的旧卡图 Bootstrap 条目。Card Content Scene 不得再次移动；后续调整必须同时更新规范常量、Build Settings 和独立测试期望。

### 2.3 正常 Player 启动流程

```text
WindowsPlayerResolution.Apply（Scene 载入前）
  -> 请求 1920x1080 ExclusiveFullScreen
  -> Scene 0：Card Content Download Bootstrap
  -> CardContentBootstrapper 开始 EnsureReadyAsync
  -> 已安装版本可用：加载本地 catalog
  -> 检查 GitHub latest manifest
  -> 无更新：直接 Ready
  -> 有更新：下载缺少的 bundles -> 校验 -> 激活 catalog
  -> 载入并验证 data/ua_cards_unity；catalog/JSON 成对成功后才提交 active records
  -> CardDownloadView 收到 Ready / ReadyWithOldVersion
  -> 载入 UA Network Bootstrap
  -> Host/Client Ready
  -> Host 授权切换 UA Battle Zone
```

---

## 3. 卡图下载与本地存储模块

### 3.1 `CardContentRuntimeOwner`

文件：`Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs`

职责：

- 是卡图系统的跨 Scene 持有者。
- 通过 `DontDestroyOnLoad` 在下载 Scene、网络 Scene 和 Battle Scene 之间存活。
- 全局只保留一个实例。
- 创建并持有：
  - `AddressablesCardContentBackend`
  - `CardContentCoordinator`
- Owner 被销毁时才 Dispose backend。
- Owner 被销毁时同时清除进程内的 `CardContentData`。
- 防止 Bootstrap Scene 切走后 catalog locator 被提前释放，导致 Battle 中 `images/...` key 消失。

它的接口很小：`GetOrCreate()` 返回唯一 Owner，其他调用者只需要取得 `Coordinator`。

### 3.2 `CardContentBootstrapper`

文件：`Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs`

挂载位置：卡图下载 Bootstrap Scene。

职责：

- `Start()` 自动调用 `Retry()`。
- 请求 `CardContentCoordinator.EnsureReadyAsync()`。
- 将进度转成 UnityEvent：
  - `ProgressChanged`
  - `Completed`
- 支持移动网络确认：`ConfirmMobileData()`。
- 支持下载失败后重试：`Retry()`。
- 新一代请求会取消上一代请求，避免连续点击 Retry 导致多个下载并发提交。
- Component 销毁时取消仍在执行的 operation。
- 正常 Player 使用 `CardContentRuntimeOwner` 的 Coordinator，不自己拥有 backend。

### 3.3 `CardContentCoordinator`

文件：`Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs`

它是卡图更新流程的主要深模块，调用者只需要使用 `EnsureReadyAsync()`，内部负责：

1. 读取 `active-version.json`。
2. 读取 `active-manifest.json`。
3. 检查当前版本记录是否完整一致。
4. 检查每个 bundle 是否仍存在于 Unity Cache。
5. 尝试载入当前已安装 catalog。
6. 从当前 catalog 载入并验证 `data/ua_cards_unity`；旧 catalog 没有此地址时允许 Resources 兼容兜底。
7. 从平台对应 URL 获取最新 manifest。
8. 比较 `ContentVersion`。
9. 计算缺少的 bundles。
10. 检查磁盘可用空间。
11. Android 使用移动数据时要求玩家确认。
12. 下载缺少的 bundles，并报告单 bundle/总 bytes 进度。
13. 校验 size/hash。
14. 下载和激活 catalog。
15. 载入并严格验证新 catalog 的 JSON 后，才提交新的 active version/manifest。
16. 新 JSON 无效时恢复旧 catalog/JSON 成对版本；恢复成功才返回 `ReadyWithOldVersion`。
17. 首次安装失败且没有完整 catalog/JSON 时返回 `FatalFirstInstallFailure`。

主要状态：

| `CardContentState` | 含义 |
|---|---|
| `Checking` | 检查本地版本和远端 manifest |
| `AwaitingMobileConsent` | Android 检测到移动数据，等待确认 |
| `InsufficientSpace` | 空间不足 |
| `Downloading` | 正在下载 bundle/catalog |
| `Validating` | 正在验证下载内容 |
| `Ready` | 最新或当前可用版本就绪 |
| `ReadyWithOldVersion` | 更新失败，但旧版本完整，可继续游戏 |
| `RetryableFailure` | 可重试失败 |
| `FatalFirstInstallFailure` | 第一次安装失败，无法进入游戏 |

### 3.4 `AddressablesCardContentBackend`

文件：`Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`

职责：

- 通过 UnityWebRequest 获取 manifest/catalog。
- 下载 Addressables bundles。
- 使用 manifest 中的 size、SHA-256、Hash128 等资料验证内容。
- 使用 Unity Cache 管理 bundle 文件。
- 把 catalog 先放入 staging，再原子地切换 active catalog artifact。
- 载入/替换 Addressables resource locator。
- 通过固定地址 `data/ua_cards_unity` 载入当前 catalog 的卡牌 `TextAsset`。
- 取消或失败时清理 staging，不提交不完整版本。
- Dispose 时释放自己持有的 catalog/location 生命周期。

### 3.5 平台 manifest 地址

文件：`Assets/CardContent/Runtime/Bootstrap/UnityRuntimeEnvironment.cs`

Windows：

```text
https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-windows.json
```

Android：

```text
https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-android.json
```

也就是说：

- 游戏代码仓库和卡图发布仓库是分开的。
- Player 每次启动访问 `latest` manifest。
- manifest 中的 catalog/bundle URL 应指向带 tag 的不可变 Release asset。
- 更新卡图时应发布新 tag 和新 manifest，而不是直接覆盖旧 tag 的文件。

### 3.6 Windows 下载目录

文件：`Assets/CardContent/Runtime/Storage/CardContentPaths.cs`

Windows Player：

```text
Application.dataPath = D:\FYP\FYP_Data
EXE 目录             = D:\FYP
卡图根目录           = D:\FYP\Cards
```

目录结构：

```text
D:\FYP\Cards\
├─ active-version.json       当前生效的 ContentVersion 及 catalog 记录
├─ active-manifest.json      当前生效 manifest 的本地副本
├─ catalogs\                 内容寻址的 catalog artifacts
├─ cache\                    Unity 当前写入的卡图 bundle Cache
└─ staging\                  下载/验证期间的临时文件
```

`CardContentStorageInitializer` 会：

- 创建根目录、`staging`、`catalogs`。
- Windows 创建 `cache`。
- 将 `Cards/cache` 注册为 Unity Cache。
- 设为 `Caching.currentCacheForWriting`。

因此用户删除整个游戏文件夹时，EXE 和 `Cards` 会一起删除；如果只删除 EXE，`Cards` 仍会保留。

### 3.7 Android 下载目录

Android 不使用 EXE 同级目录，而是：

```text
Application.persistentDataPath/CardContent
```

特点：

- 属于 App 私有 persistent storage。
- 正常卸载 App 时系统会移除。
- Android 不切换到 Windows portable Unity Cache 路径。
- Android manifest 与 Windows manifest 分开，不能混用 bundle。

### 3.8 `CardDownloadView`

文件：`Assets/CardContent/Runtime/UI/CardDownloadView.cs`

负责下载 Scene 的纯 UI 表现：

- `statusText`：当前阶段中文说明。
- `bundleText`：当前 bundle 名称。
- `bytesText`：已下载 / 总大小。
- `speedText`：MiB/s。
- `progressSlider`：整体下载比例。
- `mobileConsentPanel`：移动网络确认。
- `confirmButton`：确认使用移动网络。
- `retryButton`：失败后重试。
- `exitButton`：退出游戏。

当结果为 `Ready` 或 `ReadyWithOldVersion` 时，只请求一次：

```text
SceneManager.LoadSceneAsync("UA Network Bootstrap")
```

---

## 4. 卡图 Sprite 显示模块

### 4.1 `CardArtBinder`

文件：`Assets/CardContent/Runtime/Sprites/CardArtBinder.cs`

这是挂在具体卡牌 UI 上的 Component。

职责：

- 接收逻辑地址，例如 `images/UA44BT_EVA-1-001C`。
- 异步向共享 `CardSpriteProvider` 取得 Sprite lease。
- 新地址到来时取消旧请求。
- Component disable/destroy 时释放 lease。
- 防止旧异步请求晚返回后覆盖新卡图。
- 加载失败时报告错误，但不持有无效 lease。

### 4.2 `CardSpriteProvider`

文件：`Assets/CardContent/Runtime/Sprites/CardSpriteProvider.cs`

职责：

- 以 Addressables address 为 key 缓存正在加载/已经加载的 Sprite。
- 多个 UI 请求同一张卡图时共享同一个 load task/handle。
- 使用引用计数式 `CardSpriteLease`。
- 最后一个 lease Dispose 后才向 loader Release Addressables handle。
- 请求取消时处理“加载尚未完成”和“加载已经完成”两种情况，避免泄漏。

### 4.3 `AddressableSpriteLoader`

文件：`Assets/CardContent/Runtime/Sprites/AddressableSpriteLoader.cs`

职责：

- 执行 `Addressables.LoadAssetAsync<Sprite>(address)`。
- 把 Addressables handle 包装为系统内部 `SpriteHandle`。
- 在 Provider 最终释放时调用 Addressables Release。

### 4.4 卡图地址来源

`UACardDefinitionArtResolverAdapter` 从 `UACardDatabase` 读取卡牌定义和 `ImageUrl`。

规则：

- 正面卡：使用定义中的 `images/...` 地址。
- 隐藏卡/Deck：不暴露 DefinitionId，显示通用卡背。
- 顶牌预览只有公开的 Graveyard/Remove 使用正面地址。

---

## 5. Network Bootstrap Scene 的 Components

Scene：`Assets/Scenes/UA/UA Network Bootstrap.unity`

### 5.1 `UA Network Runtime` GameObject

主要 Components：

| Component | 职责 |
|---|---|
| `NetworkManager` | Unity Netcode for GameObjects 的网络生命周期 |
| `UnityTransport` | LAN IP/Port 传输 |
| `UANetworkBootstrapRuntimeOwner` | 创建房间、持有网络对象并跨 Scene 存活 |

### 5.2 `UANetworkBootstrapRuntimeOwner`

文件：`Assets/Script/UANetworkBootstrapRuntimeOwner.cs`

序列化引用：

- `networkManager`
- `unityTransport`
- `bootstrapUI`
- `evaRedDeckJson`
- `cardDatabase`

职责：

1. Singleton；重复实例会自毁。
2. `DontDestroyOnLoad`，从 Network Bootstrap 存活到 Battle。
3. 用 `EvaRedDeckLoader` 读取生产 EVA Red 牌组。
4. 创建 `UALanConnectionService`。
5. 创建 `UANetworkRoomSession`。
6. 把 session 绑定到 `UANetworkBootstrapUI`。
7. 每帧调用 `roomSession.Tick()`，推进重连超时等逻辑。
8. 监听 `SceneManager.sceneLoaded`。
9. 进入 `UA Battle Zone` 后寻找：
   - `UABattlePresenter`
   - `UAInputCommandAdapter`
   - `UAEffectSessionPresenter`
   - `UAInMemoryMatchHost`
10. 创建 `UANetworkBattleBinding`，禁用本地内存 Host，接管 Battle。
11. 发布当前 Snapshot，保证刚进入 Scene 就能恢复画面。

### 5.3 `UANetworkBootstrapUI`

文件：`Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs`

Scene 中主要 UI：

- IP / Hostname 输入框，默认 `127.0.0.1`。
- Port 输入框，默认 `7777`。
- `Host` 按钮。
- `Join` 按钮。
- `Ready` 按钮。
- `Status` TMP 文本。

职责：

- 验证 IP/hostname。
- 验证 Port 为 1–65535。
- 调用 `session.StartHost()` / `StartClient()`。
- `session.CanReady` 为 true 时启用 Ready。
- 显示连接、牌组校验、Ready、开始比赛、重连、错误状态。
- 自身不处理网络包，只是 Room Session 的 UI adapter。

### 5.4 `UACardDatabase`

GameObject：`UA Card Database`

职责：

- 加载 UA 卡牌 JSON 模板。
- 优先读取已验证的 `CardContentData` 远程 JSON；旧 Release 没有数据地址时读取 Resources JSON。
- 提供 `DefinitionId -> UACardTemplate` 查询。
- 给：
  - Deck loader
  - Battle detail panel
  - 卡图地址 resolver
  - Selection modal
  - Deck Builder
  使用。

---

## 6. LAN 网络模块

### 6.1 `UALanConnectionService`

文件：`Assets/Script/Network/Transport/UALanConnectionService.cs`

它是 NGO/UnityTransport 的低层 adapter。

职责：

- 配置 Host port。
- 配置 Client address/port。
- 启动 `NetworkManager.StartHost()` 或 `StartClient()`。
- 注册/注销 named message handlers。
- 将 byte payload 送入更高层 Coordinator/Room Session。
- Host 通过 NGO SceneManager 切换 Battle Scene。
- Client 停止后按保存的 address/port 发起重启。

当前 named messages：

| 名称 | 方向/用途 |
|---|---|
| `fyp.ua.command.v1` | Client -> Host，玩家命令 |
| `fyp.ua.snapshot.v1` | Host -> 指定玩家，过滤后的 Snapshot |
| `fyp.ua.rejection.v1` | Host -> Client，命令拒绝原因 |
| `fyp.ua.room.v1` | 房间握手、牌组、Ready、开始 |
| `fyp.ua.reconnect.v1` | 重连 grant/request/accept/reject/end |

### 6.2 `UANetworkRoomSession`

文件：`Assets/Script/Network/Transport/UANetworkRoomSession.cs`

职责：

- 管理 Host/Client 房间角色。
- 校验双方牌组 identity/hash。
- 只允许两个 seat。
- 管理 Ready 状态。
- 双方满足条件后由 Host 创建比赛状态。
- 创建 `UANetworkCoordinator`。
- 只允许 Host 请求载入准确 Scene 名称：`UA Battle Zone`。
- 暴露 `LocalPlayer`、`CanReady`、`StatusChanged`、`MatchStarting`。
- 把房间层和比赛命令层分开。

### 6.3 `UANetworkCoordinator`

文件：`Assets/Script/Network/Transport/UANetworkCoordinator.cs`

职责：

- Host 端：
  - 认证发送者属于哪个 seat。
  - 校验 match id、revision、action id。
  - 把命令送入 `MatchCommandProcessor`。
  - 为每位玩家分别生成 Snapshot。
  - 只把该玩家可见的数据发给该玩家。
- Client 端：
  - 序列化并发送命令。
  - 接收 Snapshot、rejection、recovery snapshot。
- 维护最新 Snapshot，Scene 重绑定时可立即恢复 UI。
- 断线时暂停整场比赛。
- Host 结束时进入安全结束状态，不做 Host migration。

### 6.4 重连机制

主要文件：

- `UAReconnectService.cs`
- `UAReconnectWire.cs`
- `UANetworkCoordinator.cs`

规则：

- token 为 16 bytes 随机值，以 32 字符 hex 传输。
- 当前有效期为 30 秒。
- token 单次使用，成功 rebind 后轮换 next token。
- Client 重启 NGO 连接后先保持未绑定状态。
- 正确 token 才能恢复固定 seat。
- 恢复后 Host 发送 recovery Snapshot。
- 超过 grace period 后比赛安全结束。

---

## 7. 权威比赛核心模块

目录：`Assets/Script/Network/Domain`

这个模块尽量不依赖 Unity UI，Host 是唯一权威状态来源。

### 7.1 `MatchState`

文件：`Domain/Model/MatchState.cs`

保存：

- MatchId、Revision。
- 两位玩家状态。
- Hand、Deck、Life、Outside/Graveyard、Removed。
- FrontLine、EnergyLine。
- AP、阶段、Active Player。
- Pending attack/block/effect session。
- 隐藏卡 identity token 和临时 reveal。
- Match finished/paused 等状态。

### 7.2 `MatchCommandProcessor`

文件：`Domain/Engine/MatchCommandProcessor.cs`

所有玩家操作的统一入口。

它负责：

- 命令 revision/idempotency 校验。
- 当前玩家/阶段/权限校验。
- 调用具体规则 Engine。
- 更新 MatchState。
- 生成 MatchEvent。
- 运行状态 invariant validator。

### 7.3 规则 Engines

| 模块 | 职责 |
|---|---|
| `MatchSetupEngine` | 初始牌组、洗牌、起手、Mulligan、先后手 |
| `UAPhaseEngine` | Phase 推进、AP、抽卡、回合结束、手牌上限 |
| `UAPlayEngine` | Character/Field/Event 支付与登场规则 |
| `UAAttackEngine` | Attack、Block、Life damage、战斗结算 |
| `UATriggerEngine` | Life/Active/Color/Special/Raid triggers |
| `EffectSessionEngine` | 多步骤选择、排序、optional choice |
| `UAPaymentValidator` | 支付是否合法 |
| `UAEnergyCalculator` | Energy 供应与颜色计算 |
| `EvaRedRuleRegistry` | EVA Red 卡牌 DefinitionId -> 规则实现 |

### 7.4 EVA 特定规则

当前规则文件包括：

- `EvaRules069To085.cs`
- `EvaRules093To100.cs`
- `EvaRulesStarterAndPromo.cs`

这些文件实现当前已登记 EVA Red 卡牌的 printed effects，而不是在 UI 内硬编码效果。

### 7.5 Snapshot 隐私

主要文件：

- `PlayerSnapshotBuilder.cs`
- `PlayerSnapshot.cs`
- `NetworkDtoMapper.cs`
- `SnapshotPrivacyScanner`

规则：

- 每位玩家收到不同 Snapshot。
- 自己手牌可见 DefinitionId。
- 对手隐藏卡只给 stable back token，不给真实 DefinitionId/InstanceId。
- reveal 有 audience 和生命周期。
- UI 只读取 Snapshot，不直接读取 Host MatchState。

---

## 8. Battle Scene 的总体 Components

Scene：`Assets/Scenes/UA/UA Battle Zone.unity`

主要运行时 Components：

| Component | 负责什么 | 不负责什么 |
|---|---|---|
| `UABattlePresenter` | Snapshot -> 卡牌 GameObject、状态文字、区域预览 | 不修改 MatchState，不发送网络包 |
| `UAInputCommandAdapter` | UI intent -> MatchCommand | 不自己判定最终规则结果 |
| `UAEffectSessionPresenter` | 权威 EffectSession -> 选择/排序 UI | 不自己执行卡牌效果 |
| `UANetworkBattleBinding` | Coordinator 与三个 Presenter/Adapter 的连接 | 不保存比赛规则状态 |
| `UAAuthoritativeZonePanelUI` | Deck/Graveyard/Remove 数量、按钮、完整查看 Modal | 不创建场上卡牌 visual |
| `UACardSelectionModalUI` | 显示完整卡牌列表、选择与详情 | 不决定可选卡，由 Snapshot/session 提供 |
| `UAAuthoritativeSelectionViewAdapter` | 将网络 EffectSession 转成旧 Selection Modal 可用请求 | 不修改比赛状态 |
| `UACardDefinitionArtResolverAdapter` | DefinitionId -> 卡牌资料、卡图地址、详情 | 不下载 bundle |
| `CardArtBinder` | Addressables address -> Sprite | 不知道 Zone 或规则 |
| `UAInMemoryMatchHost` | 旧/本地测试 Host | 网络 Battle 中被 Binding 禁用 |

---

## 9. `UANetworkBattleBinding` 如何接管 Battle

文件：`Assets/Script/Network/Presentation/UANetworkBattleBinding.cs`

进入 Battle Scene 后：

1. 禁用 `UAInMemoryMatchHost`。
2. 告诉 `UABattlePresenter` 当前 local player seat。
3. 配置 `UAInputCommandAdapter`，让所有 intent 调用 `coordinator.Submit()`。
4. Presenter 进入 recovery 状态。
5. 暂停输入和效果 UI。
6. 订阅：
   - `SnapshotReceived`
   - `RecoverySnapshotReceived`
   - `ConnectionStatusChanged`
7. 如果 Coordinator 已缓存 Snapshot，立即应用。
8. 正常 Snapshot：
   - 先 Apply events
   - 再 Apply snapshot
   - 未暂停/未结束时恢复输入
9. 断线/暂停/结束：
   - Presenter 进入 recovery
   - 禁止 effect interaction
   - 禁止 input

这保证 UI 永远跟随权威 Snapshot，而不是本地预测后直接改 Scene。

---

## 10. `UABattlePresenter` 区域职责

文件：`Assets/Script/Network/Presentation/UABattlePresenter.cs`

### 10.1 序列化区域引用

玩家：

- `playerHand`
- `playerLife`
- `playerRevealedLife`
- `playerFrontLine`
- `playerEnergyLine`
- `playerDeck`
- `playerOutside`
- `playerRemoved`

对手：

- `opponentHand`
- `opponentLife`
- `opponentRevealedLife`
- `opponentFrontLine`
- `opponentEnergyLine`
- `opponentDeck`
- `opponentOutside`
- `opponentRemoved`

其他引用：

- `inputAdapter`
- `effectSessionPresenter`
- `cardPrefab`
- `definitionArtResolverProvider`
- `cardDetailPresenterProvider`
- local/opponent AP text
- match status text
- event log text
- pass block button
- AP draw button
- local/opponent zone panel provider

### 10.2 普通卡牌区域

以下区域继续按 Snapshot 中每张卡 reconciliation：

- Hand
- Life / Revealed Life
- FrontLine
- EnergyLine
- Raid layers
- Face-down attachments

Presenter 复用已有 visual，而不是每个 Snapshot 全部 Destroy/Create。

visual key 优先使用 InstanceId；隐藏卡使用 back token。

### 10.3 Deck 顶牌规则

双方 Deck：

- `ZoneSnapshot.Count <= 0`：不显示卡背。
- `Count > 0`：只显示一个通用卡背。
- key 为 `deck-back:{side}`，双方不会共用同一个 GameObject。
- Front 关闭、Back 开启。
- 不使用真实 DefinitionId，不泄露牌顶身份。
- `CanvasGroup.blocksRaycasts = false`。
- `CanvasGroup.interactable = false`。
- Deck Tile 没有“查看全部”按钮。

### 10.4 Graveyard / Outside 顶牌规则

双方 Graveyard 对应 Snapshot 字段：`Outside`。

- 只读取 `zone.Cards.LastOrDefault()`。
- 也就是 Snapshot 最后一张卡作为顶牌。
- 显示正面卡图。
- 顶牌 visual 是实际 Graveyard Tile 的直接子对象。
- 顶牌本身不拦截 raycast，点击由 Tile Button 接收。
- 数量由 `UAAuthoritativeZonePanelUI` 显示，不由顶牌数量推算。
- 点击打开完整 Graveyard Definition 列表。

### 10.5 Remove 顶牌规则

与 Graveyard 相同，但读取 `Removed`：

- 只显示 `Cards.LastOrDefault()`。
- 正面显示。
- 点击 Tile 查看完整 Remove Area。
- 数量继续使用权威 `ZoneSnapshot.Count`。

### 10.6 顶牌为什么会跟随 Component

`PlaceZonePreview()`：

1. `visual.transform.SetParent(root, false)`。
2. root 就是实际 Tile `RectTransform`。
3. preview 使用 parent-relative stretch：
   - `anchorMin = (0,0)`
   - `anchorMax = (1,1)`
   - offsets = 0
4. local scale = 1，local rotation = identity。
5. `SetAsFirstSibling()`，所以位于 Label/Count 后方。

因此：

- Presenter 没有保存固定 screen position。
- Tile 移动、LayoutGroup 重排或 Canvas 缩放时，顶牌随父 Component 移动。
- 1920×1080 只作为 Canvas reference resolution，不是顶牌硬编码坐标。

### 10.7 visual 从顶牌返回普通区域

顶牌 stretch 会改变原卡牌 RectTransform。

为避免同一个 visual 回到 Hand/Field 后仍然 stretch，Presenter 会：

- 第一次进入 preview 前保存 normal geometry。
- 保存 anchorMin、anchorMax、pivot、offsetMin、offsetMax。
- 回到普通 card reconciliation 时恢复 geometry。
- 恢复 `CanvasGroup.blocksRaycasts/interactable = true`。
- 从 preview 转为 Raid/attachment layer 时同样恢复。

### 10.8 顶牌退休

每次 Snapshot 会建立 desired visual keys。

- Zone 变空时旧顶牌不在 desired set。
- Presenter 将其从当前区域退休/隐藏。
- `Count` 与 `Cards` 列表允许不同；例如 Count=4 但 Cards 因隐私为空，数量仍显示 4。

---

## 11. 六个真实 Zone Component 接线

接线来源：`UANetworkSceneBuilder.EnsureAuthoritativeZonePanels()`。

| Presenter 字段 | 实际 RectTransform | Scene fileID | 显示/点击规则 |
|---|---|---:|---|
| `playerDeck` | 玩家 Deck Tile | `1470720104` | 卡背、数量、不可点击 |
| `playerOutside` | 玩家 Graveyard Tile | `221811786` | 正面顶牌、数量、点击完整列表 |
| `playerRemoved` | 玩家 Remove Tile | `1476452185` | 正面顶牌、数量、点击完整列表 |
| `opponentDeck` | `Opponent Deck Zone` | `388752800` | 卡背、数量、不可点击 |
| `opponentOutside` | `Opponent Graveyard Zone` | `1080793101` | 正面顶牌、数量、点击完整列表 |
| `opponentRemoved` | `Opponent Remove Zone` | `1826596403` | 正面顶牌、数量、点击完整列表 |

### 11.1 当前 Tile 位置由谁负责

`UANetworkSceneBuilder` 负责创建/镜像 Tile 的 authored RectTransform：

- 玩家 Deck anchor：`(0.75, 0.48)`
- 玩家 Graveyard anchor：`(0.75, 0.30)`
- 玩家 Remove anchor：`(0.25, 0.30)`
- 对手三个 Tile 由对应玩家 Tile 镜像生成。

Presenter 只接收 Tile reference，不重新计算这些位置。

如果以后要移动 UI：

- 修改 Tile Component/Builder layout。
- 不要在 `UABattlePresenter` 添加屏幕坐标。
- 不要在卡牌 visual 上硬编码 World Position。

### 11.2 Legacy Zone Component

Scene 中仍存在：

- `UABattleZonePanelUI`：旧 BattleManager 驱动的 Zone Panel。
- `Opponent Outside Area`
- `Opponent Removed Area`

当前网络模式中：

- 玩家旧 `UABattleZonePanelUI` 已 `enabled = false`。
- 新的 `UAAuthoritativeZonePanelUI` 接管数量和 Modal。
- Presenter 的 opponent Outside/Removed 已绑定到新的可见 Tile。
- 旧 `Opponent Outside Area` / `Opponent Removed Area` 不是当前顶牌 root。

后续不要再次把 Presenter 接回旧区域，否则会重现“数量正确但实体卡出现在旧位置”的问题。

---

## 12. `UAAuthoritativeZonePanelUI` 负责什么

文件：`Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs`

它与 `UABattlePresenter` 的分工：

| 行为 | 负责模块 |
|---|---|
| 创建/移动顶牌 visual | `UABattlePresenter` |
| Deck/Graveyard/Remove 数量文字 | `UAAuthoritativeZonePanelUI` |
| Graveyard/Remove Button listener | `UAAuthoritativeZonePanelUI` |
| 完整列表数据 | `UAPublicZonePanelView` |
| 打开完整卡牌 Modal | `UACardSelectionModalUI` |

序列化字段：

- `panelKey`：`Player` 或 `Opponent`。
- `modalUI`。
- 三个 count TMP text。
- Graveyard Button。
- Remove Button。

`Apply(UAPublicZonePanelView)` 会：

- 更新 DeckCount。
- 更新 GraveyardCount。
- 更新 RemovedCount。
- 保存 Graveyard/Removed 的 DefinitionId 列表。
- 如果 Modal 当前正在显示此 panel，刷新 Modal 内容。

点击行为：

```text
Player:graveyard  -> Player Graveyard
Player:removed    -> Player Remove Area
Opponent:graveyard -> Opponent Graveyard
Opponent:removed   -> Opponent Remove Area
```

---

## 13. 输入与效果 Components

### 13.1 `UAInputCommandAdapter`

文件：`Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`

职责：把 UI intent 转成强类型 MatchCommand。

支持：

- 初始化/Mulligan。
- AP 抽卡。
- Play Character/Field/Event。
- Raid。
- Move between zones。
- Advance Phase。
- Attack/Block/Pass Block。
- 选择 Life damage 卡。
- 手牌上限处理。
- Life trigger 排序。
- Effect option/cards/order。
- Optional effect cancel。
- Drag/drop intent。

安全规则：

- `InputEnabled=false` 时不发送。
- 使用最近 Snapshot 检查 presentation key。
- 不知道卡片类型或本地资料不完整时拒绝 intent，而不是猜测。
- 最终规则判断仍由 Host `MatchCommandProcessor` 完成。

### 13.2 `UAEffectSessionPresenter`

文件：`Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`

职责：

- 只显示属于 local player 的 `EffectSessionSnapshot`。
- 管理候选 token。
- 支持单选、多选、顺序选择、optional cancel。
- 固定数量达到后自动提交。
- 对卡牌选择使用 `IUAEffectCardSelectionView` / Selection Modal。
- 提交后暂时禁用交互，等待下一份权威 Snapshot。
- Recovery/断线时禁用交互。

---

## 14. Canvas 与分辨率设置

### 14.1 Battle Canvas

`UANetworkSceneBuilder.EnsureBattlePassBlockButton()` 确保 CanvasScaler：

```text
uiScaleMode         = ScaleWithScreenSize
referenceResolution = 1920 x 1080
screenMatchMode     = MatchWidthOrHeight
matchWidthOrHeight  = 0.5
```

这控制 UI 缩放，不等于把每个 Zone 固定在屏幕坐标。

### 14.2 Windows Runtime Resolution

文件：`Assets/Script/WindowsPlayerResolution.cs`

在任何 Scene 载入前：

```csharp
Screen.SetResolution(1920, 1080,
    FullScreenMode.ExclusiveFullScreen);
```

编译条件：

```text
UNITY_STANDALONE_WIN && !UNITY_EDITOR
```

因此：

- Windows Player 执行。
- Unity Editor 不执行。
- Android 不执行。

### 14.3 Player Settings

`ProjectSettings/ProjectSettings.asset` 当前关键值：

| 设置 | 当前值 |
|---|---:|
| `defaultScreenWidth` | 1920 |
| `defaultScreenHeight` | 1080 |
| `resizableWindow` | 0 |
| `fullscreenMode` | 0 = ExclusiveFullScreen |
| `defaultScreenOrientation` | 4，Android 原设置保持 |
| `androidDefaultWindowWidth` | 1920 |
| `androidDefaultWindowHeight` | 1080 |
| `androidFullscreenMode` | 1，未被 Windows 修改 |

### 14.4 当前实机限制

代码和 Player Settings 都请求 ExclusiveFullScreen，但当前测试机器日志出现：

```text
SetFullscreenState failed
fallback to FullscreenWindow
```

这表示显卡/显示环境拒绝 exclusive mode，不代表代码没有请求。

仍需在支持独占全屏的本地显示环境进行人工验收。

---

## 15. Editor Scene Builder 与 Verifier

### 15.1 `UANetworkSceneBuilder`

文件：`Assets/Script/Editor/UANetworkSceneBuilder.cs`

菜单功能：

- 建立 Network Bootstrap Scene。
- 确保 Battle Pass Block/AP Draw Button。
- 补齐权威 Zone Panels。
- 绑定 Selection/Detail adapters。
- 绑定 Presenter 六个 Zone roots。
- 配置 CanvasScaler 和相对布局。

重要：它会改写 Scene YAML。不要为了单一引用随意运行整个 Builder；运行前后必须做 Scene hash/diff 审计。

### 15.2 `UANetworkBuildVerifier`

文件：`Assets/Script/Editor/UANetworkBuildVerifier.cs`

检查：

- 必需 Scene 顺序与 enabled 状态。
- Network Bootstrap 的 NetworkManager/Transport/Owner/UI/Database。
- Battle Presenter 必需 serialized references。
- 六个 Zone roots。
- 牌组与规则覆盖。
- package versions。
- Build 后 Scene/Component invariants。

### 15.3 `CardContentPlayerBuildVerifier`

文件：`Assets/CardContent/Editor/CardContentPlayerBuildVerifier.cs`

Windows 入口：

```text
FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows
```

输出：

```text
Build/CardContentVerification/Windows/CardContentVerification.exe
Build/CardContentVerification/Reports/windows-build-audit.json
```

验证 Player 不包含：

- `Assets/Resources/UA-Cards/images` 原始卡图。
- RemoteContent 原始 PNG/JPG。
- 发布用 `cards-*.bundle`。
- 不应跟 Player 一起打包的卡图发布产物。

当前最终 HEAD build audit：

- Succeeded。
- 0 errors。
- 0 warnings。
- source assets：2959。
- packed paths：11。
- build files：363。
- forbidden entries：0。

---

## 16. GitHub Release 卡图发布模块

主要 Editor 文件：

- `CardContentPublisher.cs`
- `CardContentManifestBuilder.cs`
- `CardContentCatalogRewriter.cs`
- `CardSourceArchiveTool.cs`
- `CardContentGroupConfigurator.cs`

### 16.1 发布输出

`CardContentPublisher` 构建 Windows/Android 两个平台的不可变 Release payload：

- 平台 catalog。
- manifest 中的 catalog hash 和完整 bundle 清单。
- 只包含当前 tag 新增/变更身份的 bundles；未变更项继承原 Release URL。
- `addressables-content-state-windows.bin` 与 `addressables-content-state-android.bin`。
- `content-manifest-windows.json`。
- `content-manifest-android.json`。

### 16.2 玩家更新卡图时的正确流程

```text
python Assets/Resources/UA-Cards/download_images.py
  -> [4] 增量图片发布，或 [5] 强制全量图片校验
  -> 自动获取 latest 前序 manifest（v2 同时获取双平台 content state），保存 baseline 与 receipt
  -> 爬取所有系列到 ua_cards_cloud.json
  -> 身份同步生成对齐的 ua_cards_unity.json
  -> 原子同步 RemoteContent 图片和 data/ua_cards_unity.json
  -> 生成/更新 cards-data 与图片 Addressables groups
  -> v1 前序执行完整本地迁移构建；v2 前序使用 BuildContentUpdate
  -> Rewriter 保留未变更 bundle 的历史 URL，为新增/变更项写入当前 tag URL
  -> ManifestBuilder 生成 v2 完整清单，但 payload 只复制新增/变更身份
  -> 本地 ValidateOnly
  -> 操作员输入完全一致的大写 PUBLISH
  -> 发布新的不可变 GitHub Release tag
  -> 将 manifest 作为该 Release asset
  -> latest 指向新 Release
  -> 玩家下次启动自动检查 ContentVersion，下载并验证 catalog/JSON/图片 bundle
```

菜单 4 只下载新卡、图片 URL 已改变、或本地缺失/无效的图片。菜单 5 会重新下载并校验全部当前卡图，但相同 bytes 不会被替换。两种模式都保留单次爬取暂时遗漏的旧卡，不自动删除旧图或 `.meta`。

`STEIN_GATE` 是 schema-v1 lineage root。首个 schema-v2 Release 会执行完整的本地迁移构建，但只上传新增/变更的 `(Name, Hash128, Sha256, SizeBytes)` 身份；已有玩家预计为拆分后的 UAPR 下载约 **192 MB**，这不是本轮离线测试的实测流量。UAPR groups 命名为 `cards-uapr-<work>`，原有 `images/<CardId>` 地址不变。后续 Release 使用 `ContentUpdateScript.BuildContentUpdate`；菜单 5 的全量图片校验不会改变这一构建策略。

菜单 4 和 5 均自动获取并记录 latest baseline：`CardContentPublish/.runs/<tag>.baseline`。schema-v2 receipt 的 `PreviousTag` 与 `BaselineHashes` 固定前序，重跑不会悄悄改用更新的 latest。每个阶段保存 source、Addressables、baseline 和 payload hash，全部匹配才可从 `source-synced`、`built` 或 `validated` 继续。确认前取消会保留已验证 payload、baseline 和 receipt；只有完全一致的大写 `PUBLISH` 才发布一次，成功后删除本次本地 baseline 与 receipt，保留 payload。

**永远不要删除旧 Release。** 当前 manifest 的 `PreviousContentVersion` 指向前序，但其中每项 bundle 可以归属于更早的 tag；未变更项保留原始 URL，不重复上传。`TotalBytes` 是完整清单总字节数，不等于本次上传量或玩家增量下载量。不要覆盖、复用或改写已发布 tag；回滚也需要创建新的不可变 Release。

运行时使用 `Cards/staging/<Name>.<Sha256>.part` 保留中断下载；重试发送 HTTP Range，验证 206 的 Content-Range，服务器忽略 Range 返回 200 时从零重试一次。完成后先校验 size/SHA-256，再导入 `Name + Hash128` 对应的 Unity cache，确认注册成功后才删除 `.part`。保留 `D:\FYP\Cards`，可用以下只读命令诊断：

```powershell
Get-ChildItem -LiteralPath 'D:\FYP\Cards\staging' -Filter '*.part' -File -ErrorAction SilentlyContinue | Select-Object Name, Length, LastWriteTime
$manifest = Get-Content -LiteralPath 'D:\FYP\Cards\active-manifest.json' -Raw | ConvertFrom-Json
$manifest | Select-Object SchemaVersion, ContentVersion, PreviousContentVersion, TotalBytes
$manifest.Bundles | Select-Object Name, SizeBytes, @{Name='OwnerTag'; Expression={ ($_.Url -split '/releases/download/')[1].Split('/')[0] }}, Url
```

完整操作说明与离线验证证据见 `docs/card-content-publishing.md` 和 `docs/card-content-verification.md`。下次经明确授权并指定新 tag 后，人工入口仍为 `python Assets/Resources/UA-Cards/download_images.py`；本轮仅离线验证，未运行真实菜单 4/5、爬取、内容构建或发布。

效果文字会随 `ua_cards_unity.json` 更新并通过 `UACardDatabase` 提供给现有 UI/网络适配器，但它仍只是资料，不会自动变成可执行比赛规则。

---

## 17. Windows Player 部署目录

当前结构：

```text
D:\FYP\
├─ Cards\
├─ D3D12\
├─ FYP_BurstDebugInformation_DoNotShip\
├─ FYP_Data\
├─ MonoBleedingEdge\
├─ FYP.exe
├─ FYP.zip
├─ UnityCrashHandler64.exe
├─ UnityPlayer.dll
└─ WinPixEventRuntime.dll
```

当前最终部署依据 HEAD：`fc114801`。

staging 与部署版 `Assembly-CSharp.dll` SHA-256 已核对一致。

### 17.1 部署 allowlist

只允许替换：

- `D3D12`
- `FYP_BurstDebugInformation_DoNotShip`
- `FYP_Data`
- `MonoBleedingEdge`
- `FYP.exe`
- `UnityCrashHandler64.exe`
- `UnityPlayer.dll`
- `WinPixEventRuntime.dll`

不允许移动或覆盖：

- `D:\FYP\Cards`
- `D:\FYP\FYP.zip`

### 17.2 当前备份

```text
D:\FYP-player-backup-20260827-024119263
D:\FYP-player-backup-20260827-033651625
```

在完成人工验收前不要删除。

### 17.3 当前 Cards 保护证据

```text
文件数：230
总大小：3,508,435,605 bytes
active-version.json SHA-256：
D616B9656B350579FD801165EDF4C394F8F60DDB92AC7F06B7A283C12D5122A7
```

---

## 18. 测试分层

### 18.1 CardContent Tests

验证：

- manifest 严格 schema/RFC8259。
- 路径和平台 normalization。
- staging/atomic commit。
- size/hash 校验。
- fallback/first install。
- RuntimeOwner 跨 Scene 生命周期。
- Sprite lease/cancellation/retry。
- Public catalog 真实 key。
- build 不含原始卡图。

### 18.2 Network Domain EditMode Tests

验证：

- setup/mulligan/phase/AP。
- play/payment/attack/block/triggers。
- EVA printed rules。
- hidden information/privacy。
- command idempotency/revision。
- DTO strict shapes。
- reconnect token/grace。

### 18.3 Presenter PlayMode Tests

验证：

- Snapshot reconciliation。
- Hand/Field/Life visuals。
- Deck/Graveyard/Remove top preview。
- Component parent-following。
- Label/Count sibling order。
- preview 不拦截点击。
- preview -> normal zone geometry restore。
- preview -> Raid/attachment layer restore。
- top -> empty retirement。
- recovery 与 interaction enable/disable。

### 18.4 Scene Builder/Verifier Tests

验证：

- Builder 连续运行两次不应产生重复对象。
- Scene exact serialized references。
- 六个 visible Tile wiring。
- Canvas/layout contracts。
- Build Settings 和必要 Component。

---

## 19. 当前验证状态与已知问题

### 19.1 已确认正常

- 六个 Zone 顶牌 root 精确接到实际 visible Tile。
- Deck 只显示一张卡背且不接收点击。
- Graveyard/Remove 只显示最后一张公开卡。
- 顶牌跟随父 Component，不使用屏幕坐标。
- visual 返回普通 Zone 或 layer 时恢复 geometry。
- `...001C` 网络重连测试已隔离 Addressables 依赖并通过。
- Windows Player build verifier 成功。
- 最终部署 Player 启动日志没有 InvalidKey/missing images/card-art load failure。
- `D:\FYP\Cards` 在两次部署前后完全不变。

### 19.2 自动化仍非全绿

Presenter：`44/46`

- 两项失败都来自当前测试环境找不到：
  - `images/UA44BT_EVA-1-084C`

Networking：`245/248`

- 同样两项 `084C`。
- 一项 Build Settings/Scene order mismatch。

EditMode 之前完整结果：`539/541`

- disabled-scene invariant。
- responsive layout authored row Y mismatch。

这些失败必须单独修复或明确豁免，不能声称整个集成测试全绿。

### 19.3 人工验收仍未完成

需要两台 Player 或两个独立客户端实际进入 Battle，验证：

1. 双方 Deck：一张卡背、数量正确、不可点击。
2. 双方 Graveyard：只显示最后一张正面卡，数量正确。
3. 双方 Remove：只显示最后一张正面卡，数量正确。
4. 点击 Graveyard/Remove 打开完整列表。
5. Label/Count 不被顶牌遮挡。
6. 移动/缩放 Component 时顶牌跟随。
7. 旧 `Opponent Outside Area` / `Opponent Removed Area` 不再出现实体卡。
8. 支持的本地显示环境中验证 ExclusiveFullScreen。
9. 保存真实截图并补入 `online_photo.md`。

---

## 20. 后续修改时应该改哪里

| 需求 | 首要修改位置 | 不应该改的位置 |
|---|---|---|
| 移动 Deck/Graveyard/Remove | Scene Tile RectTransform / `UANetworkSceneBuilder` | `UABattlePresenter` 屏幕坐标 |
| 改顶牌显示规则 | `UABattlePresenter.ReconcileTopPreview` | Zone Panel count 逻辑 |
| 改数量/点击完整列表 | `UAAuthoritativeZonePanelUI` | `CardArtBinder` |
| 改卡图下载流程 | `CardContentCoordinator` / backend seam | Battle UI |
| 改卡图本地目录 | `CardContentPaths` | `CardArtBinder` |
| 改 GitHub manifest URL | `UnityRuntimeEnvironment` | Scene |
| 改 Host/Client 传输 | `UALanConnectionService` | MatchState |
| 改 Ready/房间规则 | `UANetworkRoomSession` | Battle Presenter |
| 改比赛规则 | Domain Engine / EVA rule registry | UI Button listener |
| 改 Snapshot 隐私 | `PlayerSnapshotBuilder` / DTO mapper | Presenter 猜测隐藏卡 |
| 改玩家操作 | `UAInputCommandAdapter` + MatchCommand | 直接修改 Scene 卡牌 |
| 改 Windows 分辨率 | `WindowsPlayerResolution` + PlayerSettings | Android 设置 |
| 改 Scene 顺序 | BuildSceneOrder + EditorBuildSettings + Builders + Verifier + Tests | 只改一个 YAML 条目 |

---

## 21. 绝对不要再次踩的坑

1. **不要把卡图重新放回 Resources 或 Player build。** 这会让 EXE/Player 体积再次膨胀。
2. **不要删除 `D:\FYP\Cards` 来测试更新。** 这是 3.5 GB 已验证缓存。
3. **不要把 Presenter 重新接到 `Opponent Outside Area` 或 `Opponent Removed Area`。** 它们是旧区域。
4. **不要给顶牌写固定屏幕坐标。** 顶牌必须是 Tile Component 的 child。
5. **不要让顶牌 Image 拦截 raycast。** 点击必须落到 Graveyard/Remove Tile Button。
6. **不要只按 `ZoneSnapshot.Cards.Count` 显示数量。** 隐私 Snapshot 可能只给 Count，不给完整 Cards。
7. **不要在 Client 本地直接修改 MatchState。** 命令必须发送给 Host。
8. **不要让 Bootstrap Scene 销毁 card-content backend。** Catalog 必须由 `CardContentRuntimeOwner` 跨 Scene 持有。
9. **不要混用 Windows 和 Android manifest/catalog/bundle。** 两个平台资源分开。
10. **不要运行 Scene Builder 后直接提交。** 先检查四个 Scene/BuildSettings hash 和 YAML diff。
11. **Unity 6000.3.9f1 测试不要加 `-quit`。** 可能在 Test Runner 写 XML 前退出。
12. **测试后检查 `Assets/AddressableAssetsData/link.xml` 和 `.meta`。** Unity 测试会自动删除它们。
13. **不要清理用户字体脏修改。** `NotoSansJP-VariableFont_wght SDF.asset` 是受保护修改。
14. **不要把 DXGI fallback 写成 ExclusiveFullScreen 验收通过。** 代码请求与硬件实际接受是两件事。
15. **不要声称全套测试通过。** 当前仍有明确记录的 084C、Scene order 和 responsive layout 门。

---

## 22. 当前 Git 与部署状态

功能提交：

```text
fc834ba7 fix: bind public zone top previews to components
2731931b fix: restore card geometry after zone previews
fd9d16c3 fix: wire card previews to visible zone tiles
8312b2fd feat: enforce Windows exclusive 1080p resolution
fc114801 fix: restore preview visuals across presenter paths
```

当前未自动执行：

- merge 到 main/network branch。
- push GitHub。
- 删除 Player backups。
- 删除 `D:\FYP\Cards`。
- 完整双人视觉验收。

`online_photo.md` 保存了本轮详细构建、部署、Cards hash、备份与测试证据。
