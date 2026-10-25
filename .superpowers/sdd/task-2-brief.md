### Task 2: Online Lobby 静态与运行时文案全英文

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- Modify: `Assets/Tests/PlayMode/UAOnlineSessionTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
- Modify: `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/Network/Online/UAOnlineSession.cs`
- Modify: `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs`
- Modify: `Assets/Scenes/UA/UA Online Lobby.unity`

**Interfaces:**
- Consumes: 现有 `UAOnlineSessionState`、`UAOnlineErrorCode`、`UAOnlineRoomStatus` 和房间状态字符串。
- Produces: Online Lobby 的稳定英文静态文字、运行时状态、区域、牌组验证与错误讯息；网络行为不变。

- [ ] **Step 1: 更新 Online Lobby 测试预期，形成 RED**

在 `UANetworkSceneBuilderTests` 把 Builder 恢复标题的预期与 finally 恢复值改为
`Online lobby`。牌组名称 `牌组甲`／`牌组乙` 属于用户资料，可保留以证明用户输入不会被翻译。

在 `UAOnlineSessionTests` 的错误映射 TestCase 使用：

```csharp
[TestCase(UAOnlineErrorCode.InitializationFailed, "Unable to initialize online services")]
[TestCase(UAOnlineErrorCode.SignInFailed, "Anonymous sign-in failed")]
[TestCase(UAOnlineErrorCode.QueryFailed, "Unable to retrieve the room list")]
[TestCase(UAOnlineErrorCode.RoomClosed, "The room is closed")]
[TestCase(UAOnlineErrorCode.RoomFull, "The room is full")]
[TestCase(UAOnlineErrorCode.IncompatibleVersion, "Game or card data versions are incompatible")]
[TestCase(UAOnlineErrorCode.RelayFailed, "Unable to create the Relay connection")]
[TestCase(UAOnlineErrorCode.ConnectionFailed, "Unable to connect to the host")]
[TestCase(UAOnlineErrorCode.Timeout, "Connection timed out")]
[TestCase(UAOnlineErrorCode.HostLeft, "The host disconnected. The match has ended.")]
[TestCase(UAOnlineErrorCode.ServiceUnavailable, "Online services are temporarily unavailable")]
[TestCase(UAOnlineErrorCode.InvalidInput, "The name or deck is invalid")]
```

在 `UAOnlineLobbyUITests` 精确替换：

```text
没有已储存的牌组 -> No saved decks
正在连接线上服务 -> Connecting to online services
无法初始化线上服务 -> Unable to initialize online services
刷新 -> Refresh
重试 -> Retry
等待玩家 -> Waiting for player
房间已经满员 -> The room is full
无法取得房间列表 -> Unable to retrieve the room list
自动（QoS） -> Automatic (QoS)
验证牌组 -> Validating decks
等待 Ready -> Waiting for ready
房间状态更新中 -> Updating room status
```

把 `SharedRoomStatusIsDisplayedAsStableChinese` 改名为
`SharedRoomStatusIsDisplayedAsStableEnglish`，并使用以下 source／expected：

```csharp
[TestCase("Host connected — waiting for opponent", "Waiting for opponent")]
[TestCase("Connecting to host", "Connecting to host")]
[TestCase("Opponent connected — validating deck", "Validating opponent deck")]
[TestCase("Connected — waiting for host to validate deck", "Waiting for host deck validation")]
[TestCase("Host ready — waiting for opponent", "Ready — waiting for opponent")]
[TestCase("Ready — waiting for host", "Ready — waiting for host")]
[TestCase("Opponent deck accepted", "Opponent deck accepted")]
[TestCase("Deck accepted — ready available", "Deck accepted — ready is available")]
[TestCase("Client ready", "Opponent is ready")]
[TestCase("Both players ready — starting match", "Both players are ready — starting match")]
[TestCase("Host authorized match — waiting for scene synchronization", "Waiting for battle scene synchronization")]
[TestCase("Host scene failed to start — both players remain in room", "Battle scene failed to load. Please ready up again.")]
[TestCase("Client disconnected", "Opponent disconnected")]
[TestCase("Host disconnected", "Host disconnected")]
[TestCase("untrusted SDK details", "Updating room status")]
```

同步把 `UANetworkBuildVerifierTests` 和 `UANetworkBootstrapTests` 的区域预期改为
`Automatic (QoS)`，满员／关闭预期改为 `The room is full`／`The room is closed`。

- [ ] **Step 2: 运行 Online 相关测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: exit 非 0；失败由当前中文 Online Lobby／Session／Adapter 实际值与英文预期不一致导致。

- [ ] **Step 3: 把 Online Lobby Builder 静态文字改为英文**

在 `UANetworkSceneBuilder.BuildOnlineLobby` 使用以下精确 copy：

```text
线上大厅 -> Online lobby
玩家名称 -> Player name
牌组 -> Deck
选择牌组 -> Select a deck
房间名称 -> Room name
我的房间 -> My room
建立房间 -> Create room
公开房间 -> Public rooms
刷新 -> Refresh
暂无房间 -> No rooms available
房主 -> Host
人数 -> Players
状态 -> Status
区域 -> Region
等待房间 -> Waiting room
自动分配 -> Automatic
房间玩家 -> Room players
等待玩家 -> Waiting for player
等待准备 -> Waiting for ready
准备 -> Ready
离开房间 -> Leave room
正在连接线上服务 -> Connecting to online services
返回 -> Back
```

保留 GameObject 名称、布局、色彩与 Scene Build Settings 顺序不变。

- [ ] **Step 4: 把 Session 与 Adapter 错误改为相同英文映射**

在 `UAOnlineSession.Message` 与 `UgsOnlinePlatformAdapter.Message` 分别使用完整 switch：

```csharp
switch (code)
{
    case UAOnlineErrorCode.InitializationFailed:
        return "Unable to initialize online services";
    case UAOnlineErrorCode.SignInFailed:
        return "Anonymous sign-in failed";
    case UAOnlineErrorCode.QueryFailed:
        return "Unable to retrieve the room list";
    case UAOnlineErrorCode.RoomClosed:
        return "The room is closed";
    case UAOnlineErrorCode.RoomFull:
        return "The room is full";
    case UAOnlineErrorCode.IncompatibleVersion:
        return "Game or card data versions are incompatible";
    case UAOnlineErrorCode.RelayFailed:
        return "Unable to create the Relay connection";
    case UAOnlineErrorCode.ConnectionFailed:
        return "Unable to connect to the host";
    case UAOnlineErrorCode.Timeout:
        return "Connection timed out";
    case UAOnlineErrorCode.HostLeft:
        return "The host disconnected. The match has ended.";
    case UAOnlineErrorCode.ServiceUnavailable:
        return "Online services are temporarily unavailable";
    case UAOnlineErrorCode.InvalidInput:
        return "The name or deck is invalid";
    default:
        throw new ArgumentOutOfRangeException(nameof(code));
}
```

同时把 Adapter 的 `Region` 常量改为 `Automatic (QoS)`，并把晚到 host-left fallback
字符串改为 `The host disconnected. The match has ended.`。

- [ ] **Step 5: 把 Owner 与 Lobby View 运行时文案改为英文**

`UAOnlineBootstrapRuntimeOwner` 使用以下精确文案：

```text
玩家- -> Player-
无法初始化线上服务 -> Unable to initialize online services
请先返回房间列表 -> Return to the room list first
无法读取牌组 -> Unable to read the deck
牌组有效 — {count} 张卡 -> Deck valid — {count} cards
无法验证牌组 -> Unable to validate the deck
离开房间超时或失败，正在重试 -> Leaving the room timed out or failed. Retrying.
牌组无效 — {card} 最多可放 {count} 张 -> Deck invalid — {card} allows at most {count} copies
牌组不符合规则 -> The deck does not meet the rules
战斗场景网络组件不完整，对局已结束 -> Battle scene networking is incomplete. The match has ended.
```

`UAOnlineLobbyUI` 的一般 copy 使用：

```text
刷新 -> Refresh
重试 -> Retry
没有已储存的牌组 -> No saved decks
没有可加入的房间 -> No joinable rooms
正在连接线上服务 -> Connecting to online services
自动（QoS） -> Automatic (QoS)
名称或牌组无效 -> The name or deck is invalid
线上服务暂时不可用 -> Online services are temporarily unavailable
```

并替换状态方法：

```csharp
private static string RoomStatus(UAOnlineRoomStatus value) => value switch
{
    UAOnlineRoomStatus.Creating => "Creating",
    UAOnlineRoomStatus.WaitingForPlayer => "Waiting for player",
    UAOnlineRoomStatus.ValidatingDecks => "Validating decks",
    UAOnlineRoomStatus.WaitingForReady => "Waiting for ready",
    UAOnlineRoomStatus.InMatch => "In match",
    _ => "Closing"
};
```

```csharp
private static string SharedRoomStatus(string value) => value switch
{
    "Not connected" => "Not connected",
    "Host connected" or "Host connected — waiting for opponent" =>
        "Waiting for opponent",
    "Connecting to host" => "Connecting to host",
    "Opponent connected — validating deck" => "Validating opponent deck",
    "Connected — waiting for host to validate deck" =>
        "Waiting for host deck validation",
    "Host ready — waiting for opponent" => "Ready — waiting for opponent",
    "Ready — waiting for host" => "Ready — waiting for host",
    "Opponent deck accepted" => "Opponent deck accepted",
    "Deck accepted — ready available" => "Deck accepted — ready is available",
    "Client ready" => "Opponent is ready",
    "Both players ready — starting match" =>
        "Both players are ready — starting match",
    "Host authorized match — waiting for scene synchronization" =>
        "Waiting for battle scene synchronization",
    "Host scene failed to start — both players remain in room" =>
        "Battle scene failed to load. Please ready up again.",
    "Client disconnected" => "Opponent disconnected",
    "Host disconnected" => "Host disconnected",
    "Client disconnected — waiting for reconnect" =>
        "Opponent disconnected — waiting for reconnection",
    "Connection interrupted — reconnecting" =>
        "Connection interrupted — reconnecting",
    "Restoring match" => "Restoring match",
    "Reconnected" => "Reconnected",
    "Host disconnected — match ended" =>
        "Host disconnected — match ended",
    "Reconnect timed out — match ended safely" =>
        "Reconnection timed out — match ended safely",
    "Host ended the match" => "Host ended the match",
    "Validating decks" or "Waiting for ready" or "Waiting for player" => value,
    _ => "Updating room status"
};
```

- [ ] **Step 6: 运行 Online 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: 两个命令 exit 0；输出对应 `tests passed:`，Online 文案断言全部通过。

- [ ] **Step 7: 提交 Online Lobby 英文化**

```powershell
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Script/UAOnlineBootstrapRuntimeOwner.cs' 'Assets/Script/Network/Online/UAOnlineSession.cs' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Tests/PlayMode/UAOnlineSessionTests.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "feat: make online lobby UI English"
```

---

