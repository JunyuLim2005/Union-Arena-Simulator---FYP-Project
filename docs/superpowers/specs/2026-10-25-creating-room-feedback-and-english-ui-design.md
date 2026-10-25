# 创建房间反馈与英文 UI 统一设计

日期：2026-10-25

## 背景

线上大厅建立公开房间时，Unity Multiplayer Services 与 Relay 需要等待一段时间。
现有 `UAOnlineLobbyUI` 会停用大部分大厅控件，但没有明确显示“正在创建”，而且
“返回”仍可操作。玩家可能误以为点击没有生效，继而重复操作或离开场景。

项目其余主要运行场景已有英文 UI 审计，但 `UA Online Lobby` 被刻意排除；线上大厅
的场景文字、运行时状态与错误讯息仍为中文。Card Content Download Bootstrap 的场景
静态文字已经大致为英文，但 `CardDownloadView` 的运行时下载状态仍为中文，因此运行后
仍会出现中英文混用。

## 目标

- 创建房间期间给予明确、持续且不伪造百分比的进度反馈。
- 创建期间阻止所有其他大厅操作，包括返回、刷新、加入房间及编辑输入栏。
- 将所有玩家可见的界面标题、按钮、提示、状态与错误讯息统一为英文。
- 优先完整覆盖 `Card Content Download Bootstrap UI Link` 与 `UA Online Lobby`。
- 让场景重建后仍保持英文，不依赖一次性的 Scene YAML 手工修改。
- 保留现有 LAN 模式、Sessions + Relay 架构、Bootstrap 类视觉风格与英文句式规范。

## 非目标

- 不翻译卡牌名称、卡牌效果及其他印刷卡牌原文。
- 不翻译开发日志、代码注释、测试说明或编辑器专用诊断文字。
- 不建立可在运行时切换语言的本地化框架。
- 不为创建房间显示估算百分比，也不模拟无法从 SDK 取得的阶段进度。
- 不在创建期间提供取消按钮；中途取消可能留下迟到建立的 Session 或 Relay 资源。

## 方案比较

### 方案 A：修改权威来源并重建场景（采用）

同时修改 Scene Builder、运行时 UI 字符串和验证测试，再由 Builder 重建两个目标场景。
这是最小且可持续的方案；未来重复建场不会把英文覆盖回中文。

### 方案 B：直接修改场景 YAML

改动看似较快，但运行 Builder 后会被旧的构建文字覆盖，也无法覆盖运行时产生的状态与
错误讯息，因此不采用。

### 方案 C：建立完整本地化系统

可以支持日后切换语言，但当前产品要求是统一英文。引入语言表、Locale 管理与资源绑定
会扩大范围，因此不采用。

## 创建房间 UI 设计

采用用户选择的中央阻塞对话框（Bootstrap Modal 风格）：

- 全屏半透明深色遮罩位于大厅 Canvas 最上层，并接收 Raycast。
- 中央浅色 Modal 使用圆角面板、蓝色不确定进度指示器与清楚的文字层级。
- 标题：`Creating room`
- 说明：`Setting up the online session and Relay connection.`
- 提醒：`Please wait. Do not close the game.`
- 不显示关闭图标、取消按钮或百分比。

遮罩仅对应创建房间操作，不在普通自动刷新期间出现。创建状态的行为如下：

1. 玩家点击 `Create room`，名称与牌组验证通过。
2. Session 进入 `Creating`，立即显示遮罩并停用所有大厅控件，包括 `Back`。
3. 成功时 Session 进入 `InRoom`，遮罩关闭并显示 Waiting room 面板。
4. 失败或超时时 Session 返回 `Browsing`，遮罩关闭，在大厅状态区显示英文错误，并恢复
   可用控件。
5. 名称或牌组在本地验证失败时不进入 `Creating`，因此不会短暂闪现遮罩。

除遮罩的 Raycast 阻挡外，代码仍会把按钮设为不可交互，以覆盖键盘导航及未来新增输入
路径。创建中的重复点击会继续由 Session 状态与 `pendingOperations` 双重拒绝。

## 英文 UI 范围

### Online Lobby

权威场景文字由 `UANetworkSceneBuilder` 产生，并采用现有英文 sentence case 规范，例如：

- `Online lobby`
- `Player name`
- `Select a deck`
- `Room name`
- `Create room`
- `Public rooms`
- `Refresh`
- `No joinable rooms`
- `Host`、`Players`、`Status`、`Region`
- `Waiting room`
- `Room players`
- `Ready`、`Leave room`、`Back`

`UAOnlineLobbyUI`、`UAOnlineBootstrapRuntimeOwner`、`UAOnlineSession` 与
`UgsOnlinePlatformAdapter` 产生的玩家可见状态及错误也改为英文，包括初始化、查询、
建立、加入、牌组验证、Ready、重连、离开与对局结束路径。自动产生的玩家名称前缀改为
`Player-`，区域显示改为 `Automatic (QoS)`。

### Card Content Download Bootstrap

`CardContentBootstrapSceneBuilder` 继续作为静态 Scene Copy 的权威来源，
`CardDownloadView` 负责运行时状态。两者统一使用英文，例如：

- `Checking card image resources...`
- `Mobile data detected. Confirm to start downloading.`
- `Not enough storage space to download card content.`
- `Downloading card image resources...`
- `Current bundle: ...`
- `Validating card image resources...`
- `Card content is ready.`
- `Update failed. Using the installed card content.`
- `Card content update failed. Please retry.`
- `The first installation requires card content. Please retry.`
- `Details: ...`
- `Confirm download`、`Retry`、`Exit`

下载速度、已下载容量、总容量与实际 Bundle 名称保持原本数据格式，不做翻译或改写。

### 保留原文

卡牌详情面板与牌组构筑详情面板中的日文卡牌名称和卡牌效果继续保留。英文审计只豁免
这两个已精确绑定的卡牌原文区域，不再豁免整个 Online Lobby 场景。

## 权威来源与场景更新

- `Assets/Script/Editor/UANetworkSceneBuilder.cs`：Online Lobby 场景结构、英文静态文字与
  创建中遮罩。
- `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`：遮罩状态、控件锁定与英文运行时
  文字。
- `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`、`Assets/Script/Network/Online/`：线上
  状态、错误及预设玩家名称。
- `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`：Download Bootstrap
  静态文字。
- `Assets/CardContent/Runtime/UI/CardDownloadView.cs`：下载运行时状态与错误文字。
- 两个目标 Scene 必须通过各自 Builder 生成或规范化，不直接把 Scene YAML 当作唯一来源。

不新增通用 Localization Service，也不引入新的第三方套件。

## 测试设计

实施采用测试先行：

1. 新增创建状态 UI 测试，先证明当前缺少遮罩且 `Back` 仍可操作。
2. 验证 `Creating` 时遮罩启用、所有操作不可用；`Browsing`、`InRoom` 或错误恢复后遮罩
   关闭且相应控件恢复。
3. 更新 Online Lobby Builder 测试，要求英文标签、遮罩绑定及重复建场结果稳定。
4. 更新 `CardDownloadViewTests` 与 Download Bootstrap Builder 测试，所有玩家可见预期
   文字改为英文。
5. 修改 `UAEnglishUiAuditTests`：移除整个 Online Lobby 的豁免，只保留两个精确的卡牌
   原文正文路径豁免。
6. 扫描所有 Build Settings 运行场景的 `Text`、`TMP_Text`、输入提示与 Dropdown 选项，
   确认不存在中文 UI。
7. 运行相关 EditMode、PlayMode、两次建场稳定性验证及完整英文 UI 审计。

## 验收标准

- 创建房间开始后一个画面帧内出现阻塞 Modal。
- Modal 存在期间，鼠标与键盘都无法触发大厅其他操作，包括返回。
- 成功进入 Waiting room 后 Modal 自动消失。
- 创建失败时 Modal 自动消失，错误以英文显示，玩家可以重试。
- Download Bootstrap 与 Online Lobby 的静态及运行时 UI 不再出现中文。
- 所有运行场景的玩家可见 UI 通过英文审计；仅卡牌名称与效果原文保留日文。
- 重复运行两个 Scene Builder 不会恢复中文，也不会产生非确定性的场景差异。
- LAN、房间查询、建立／加入、Relay、牌组验证与下载行为保持不变。
