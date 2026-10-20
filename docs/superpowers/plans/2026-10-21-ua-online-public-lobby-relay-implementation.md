# UA 公网公开房间与 Relay 联机实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在完整保留现有 LAN、Host 权威比赛协议与 30 秒重连规则的前提下，加入匿名登入、公开房间列表以及 Unity Relay 公网联机。

**Architecture:** `UAOnlineSession` 是线上入口的深模块，只向 UI 暴露初始化、刷新、建立、加入、重连和离开；内部 `IUAOnlinePlatform` 隔离 UGS Sessions 2.4.1，并允许测试使用内存实现。UGS 的 `WithRelayNetwork()` 自动启动 NGO 后，现有传输与房间协议通过 `AttachHost/AttachClient` 附着到同一个 `NetworkManager`，继续共用牌组验证、Ready、场景同步、命令、Snapshot 与重连协议。

**Tech Stack:** Unity 6000.3.9f1、C#、Netcode for GameObjects 2.7.0、Unity Multiplayer Services 2.4.1、Unity Transport 2.7.4、Authentication 3.8.0、Unity Test Framework/NUnit、uGUI/TextMeshPro。

## Global Constraints

- 保留 `UA Network Bootstrap` LAN 场景与 IP/Port 流程；UGS 未配置或不可用时，LAN 仍可独立运行。
- Online 只能经 Multiplayer Sessions + Relay 连接，不提供直接公网 IP、端口转发或 Online-to-LAN 回退。
- 固定 `"com.unity.services.multiplayer": "2.4.1"` 与 `"com.unity.transport": "2.7.4"`；不得同时接入旧独立 Relay/Lobby 路径。
- 使用 Anonymous Authentication；开发环境名集中为 `development`。
- 公开房间固定两人，只显示房名、房主、人数、状态和区域；只允许加入相容、`WaitingForPlayer` 且未满的房间。
- Host 权威架构不变；不修改 MatchCore、比赛命令、Snapshot 格式或隐藏信息规则。
- Host 离开或断线结束房间；不实现 Host Migration、Dedicated Server、自动配对、好友、聊天、密码房或跨进程重连。
- UGS Sessions 拥有 Online NGO 生命周期；Online 清理调用 Session `DeleteAsync`/`LeaveAsync`，不得直接调用 `NetworkManager.Shutdown()`。
- 建立、加入与重连上限 15 秒，离开上限 10 秒，列表每 5 秒自动刷新；同一时间只允许一个成员关系操作。
- 房名为去除首尾空白后的 1–32 个可显示字符，显示名为 1–20 个；拒绝控制字元和 `<`、`>`。
- Online Lobby 是独立场景，视觉复用现有 Bootstrap 的字体、背景、颜色、面板和按钮样式。
- 公开资料与日志不得包含本地/公网 IP、Authentication token、Relay allocation/join code、重连 token、完整牌组或隐藏卡牌。
- 所有设计、实施记录、测试清单与最终验收报告使用中文；玩家可见 Online 状态与错误使用中文。

---

## 文件与职责

| 文件 | 动作 | 职责 |
|---|---|---|
| `Assets/Script/Network/Online/UAOnlineModels.cs` | 新建 | 状态、相容性、房间摘要、成员资格、错误与输入验证 |
| `Assets/Script/Network/Online/IUAOnlinePlatform.cs` | 新建 | `UAOnlineSession` 与 UGS 的唯一内部端口 |
| `Assets/Script/Network/Online/FYP.UA.Online.asmdef` | 新建 | 让 Online 目录成为引用 Networking 的独立程序集，避免移动既有 asmdef |
| `Assets/Script/Network/Online/UAOnlineSession.cs` | 新建 | 串行异步操作、超时、状态转换、附着与幂等清理 |
| `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs` | 新建 | Authentication、Sessions 与 Relay SDK 映射 |
| `Assets/Script/Network/Transport/UALanConnectionService.cs` | 修改 | 中性化消息传输，并附着 UGS 已启动的 NGO |
| `Assets/Script/Network/Transport/UANetworkCoordinator.cs` | 修改 | 附着角色、外部重连、重连凭据补发 |
| `Assets/Script/Network/Transport/UANetworkRoomSession.cs` | 修改 | 附着入口与稳定房间阶段；LAN 行为不变 |
| `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs` | 新建 | 列表、建立/加入、Ready、离开与 loading |
| `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs` | 新建 | 组合网络、UGS、牌组和 UI 生命周期 |
| `Assets/Script/UI/UAMainMenuUI.cs` | 修改 | 增加 Online 按钮，保留 LAN 与牌组入口 |
| `Assets/Script/Editor/UANetworkSceneBuilder.cs` | 修改 | 复用 Bootstrap 视觉 helper 生成 Online Lobby |
| `Assets/Script/Editor/UAMainMenuSceneBuilder.cs` | 修改 | 生成并绑定 Online 按钮 |
| `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs` | 修改 | 加入 Online Lobby 的固定顺序 |
| `Assets/Script/Editor/UANetworkBuildVerifier.cs` | 修改 | 验证版本、场景、引用与隐私边界 |
| `Assets/Tests/PlayMode/UAOnlineModelsTests.cs` | 新建 | 资料和相容性测试 |
| `Assets/Tests/PlayMode/UAOnlineSessionTests.cs` | 新建 | 内存平台的线上生命周期测试 |
| `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs` | 新建 | 列表及 loading 控件测试 |
| `docs/testing/ua-online-relay-demo-checklist.md` | 新建 | 云端、双公网和 LAN 回归证据 |

### Task 1: Online 资料契约与输入边界

**Files:**
- Create: `Assets/Script/Network/Online/UAOnlineModels.cs`
- Create: `Assets/Script/Network/Online/IUAOnlinePlatform.cs`
- Create: `Assets/Script/Network/Online/FYP.UA.Online.asmdef`
- Create: `Assets/Tests/PlayMode/UAOnlineModelsTests.cs`
- Modify: `Assets/Tests/PlayMode/FYP.UA.Networking.Tests.asmdef`

**Interfaces:**
- Consumes: `CancellationToken`、`Task`。
- Produces: `UAOnlineCompatibility`、`UAOnlineRoomInfo`、`UAOnlineMembership`、状态/错误 enums、`UAOnlineInput.TryNormalizeName` 与 `IUAOnlinePlatform`。

- [ ] **Step 1: 写失败测试**

```csharp
[TestCase("  EVA-01  ", 32, "EVA-01")]
[TestCase("玩家-1234", 20, "玩家-1234")]
public void NameValidationTrimsValidPlainText(
    string source, int maximum, string expected)
{
    Assert.That(UAOnlineInput.TryNormalizeName(source, maximum,
        out string normalized), Is.True);
    Assert.That(normalized, Is.EqualTo(expected));
}

[TestCase("")]
[TestCase("<b>room</b>")]
[TestCase("line\nbreak")]
public void NameValidationRejectsEmptyRichTextAndControls(string source)
{
    Assert.That(UAOnlineInput.TryNormalizeName(source, 32, out _), Is.False);
}

[Test]
public void CompatibilityKeyIsStableAndEveryFieldParticipates()
{
    var value = new UAOnlineCompatibility(
        "1.0.0", 1, "rules-jp-1", "cards-2026-10");
    Assert.That(value.Key,
        Is.EqualTo("1.0.0|1|rules-jp-1|cards-2026-10"));
    Assert.That(value.IsCompatibleWith(new UAOnlineCompatibility(
        "1.0.0", 2, "rules-jp-1", "cards-2026-10")), Is.False);
}

[Test]
public void RoomIsJoinableOnlyWhileCompatibleWaitingAndNotFull()
{
    var compatibility = new UAOnlineCompatibility(
        "1.0.0", 1, "rules-jp-1", "cards-2026-10");
    var room = new UAOnlineRoomInfo("id", "Room", "Host", 1, 2,
        UAOnlineRoomStatus.WaitingForPlayer, "asia", compatibility,
        DateTimeOffset.UnixEpoch);
    Assert.That(room.CanJoin(compatibility), Is.True);
    Assert.That(new UAOnlineRoomInfo("id", "Room", "Host", 2, 2,
        UAOnlineRoomStatus.WaitingForPlayer, "asia", compatibility,
        DateTimeOffset.UnixEpoch).CanJoin(compatibility), Is.False);
}
```

- [ ] **Step 2: 运行并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 编译失败，包含 `UAOnlineCompatibility` 或 `UAOnlineInput` 不存在。

- [ ] **Step 3: 实作最小完整契约**

```csharp
public enum UAOnlineSessionState
{
    Uninitialized, Initializing, Browsing, Creating, Joining,
    InRoom, Reconnecting, Leaving
}

public enum UAOnlineRoomStatus
{
    Creating, WaitingForPlayer, ValidatingDecks,
    WaitingForReady, InMatch, Closing
}

public enum UAOnlineErrorCode
{
    InitializationFailed, SignInFailed, QueryFailed, RoomClosed,
    RoomFull, IncompatibleVersion, RelayFailed, ConnectionFailed,
    Timeout, HostLeft, ServiceUnavailable, InvalidInput
}

public sealed class UAOnlineCompatibility
{
    public UAOnlineCompatibility(string buildVersion,
        int networkProtocolVersion, string rulesVersion,
        string cardCatalogVersion);
    public string BuildVersion { get; }
    public int NetworkProtocolVersion { get; }
    public string RulesVersion { get; }
    public string CardCatalogVersion { get; }
    public string Key { get; }
    public bool IsCompatibleWith(UAOnlineCompatibility other);
}

public sealed class UAOnlineRoomInfo
{
    public UAOnlineRoomInfo(string id, string name, string hostName,
        int playerCount, int maxPlayers, UAOnlineRoomStatus status,
        string region, UAOnlineCompatibility compatibility,
        DateTimeOffset created);
    public string Id { get; }
    public string Name { get; }
    public string HostName { get; }
    public int PlayerCount { get; }
    public int MaxPlayers { get; }
    public UAOnlineRoomStatus Status { get; }
    public string Region { get; }
    public UAOnlineCompatibility Compatibility { get; }
    public DateTimeOffset Created { get; }
    public bool CanJoin(UAOnlineCompatibility local);
}

public sealed class UAOnlineMembership
{
    public UAOnlineMembership(UAOnlineRoomInfo room, bool isHost);
    public UAOnlineRoomInfo Room { get; }
    public bool IsHost { get; }
}

public sealed class UAOnlineException : Exception
{
    public UAOnlineException(UAOnlineErrorCode code, string message,
        Exception innerException = null);
    public UAOnlineErrorCode Code { get; }
}

public static class UAOnlineInput
{
    public static bool TryNormalizeName(
        string value, int maximumLength, out string normalized);
}
```

`TryNormalizeName` 固定执行 `Trim()`、长度、`char.IsControl`、`<`、`>` 检查。`Key` 以四字段和 `|` 固定顺序组成，不使用 locale 格式。

由于既有 `FYP.UA.Networking.asmdef` 位于 `Transport` 子目录，不能覆盖同层的 `Online`，新增：

```json
{
  "name": "FYP.UA.Online",
  "rootNamespace": "FYP.UA.Networking",
  "references": [
    "FYP.UA.MatchCore",
    "FYP.UA.Networking"
  ],
  "autoReferenced": true
}
```

测试 asmdef 增加 `FYP.UA.Online`。`IUAOnlinePlatform` 虽是 Online 模块的概念内部端口，但因跨 asmdef 注入必须使用 public C# 可见性；UI 仍不得直接调用它。`UAOnlineMembership` 同样为 public immutable type。完整签名：

```csharp
public interface IUAOnlinePlatform
{
    event Action<IReadOnlyList<string>> ActivePlayerNamesChanged;
    bool HasActiveSession { get; }
    bool IsHost { get; }
    string ActiveSessionId { get; }
    Task InitializeAsync(string environmentName, string displayName,
        CancellationToken token);
    Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(
        UAOnlineCompatibility compatibility, CancellationToken token);
    Task<UAOnlineMembership> CreateRoomAsync(string roomName,
        string displayName, UAOnlineCompatibility compatibility,
        CancellationToken token);
    Task<UAOnlineMembership> JoinRoomAsync(string roomId,
        string displayName, UAOnlineCompatibility compatibility,
        CancellationToken token);
    Task<UAOnlineMembership> ReconnectAsync(
        string roomId, CancellationToken token);
    Task UpdateHostRoomAsync(UAOnlineRoomStatus status,
        bool isLocked, CancellationToken token);
    Task LeaveAsync(CancellationToken token);
}
```

- [ ] **Step 4: 运行 GREEN**

Run: 同 Step 2。

Expected: `UAOnlineModelsTests` 全部 PASS，既有 Networking tests 不退化。

- [ ] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Online/UAOnlineModels.cs' 'Assets/Script/Network/Online/IUAOnlinePlatform.cs' 'Assets/Script/Network/Online/FYP.UA.Online.asmdef' 'Assets/Tests/PlayMode/UAOnlineModelsTests.cs' 'Assets/Tests/PlayMode/FYP.UA.Networking.Tests.asmdef'
git commit -m "feat: define online room contracts"
```

### Task 2: 中性 NGO 传输、附着与房间阶段

**Files:**
- Modify: `Assets/Script/Network/Transport/UALanConnectionService.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkRoomSession.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`

**Interfaces:**
- Consumes: 现有 named messages 与 `NetworkManager` 状态。
- Produces: `IUANetworkTransport`、`AttachHost/AttachClient`、外部重连 handler、`UARoomPhase`、`PhaseChanged`、`RefreshReconnectGrant`。

- [ ] **Step 1: 写附着和时序失败测试**

```csharp
[Test]
public void AttachedHostUsesExistingNgoWithoutStartingLanAgain()
{
    var transport = new FakeRoomTransport { IsHost = true };
    using var room = CreateRoomSession(transport);
    Assert.That(room.AttachHost(), Is.True);
    Assert.That(transport.AttachHostCalls, Is.EqualTo(1));
    Assert.That(transport.StartHostCalls, Is.Zero);
    Assert.That(room.Phase, Is.EqualTo(UARoomPhase.WaitingForPlayer));
}

[Test]
public void AttachedClientSubmitsDeckWhenNgoWasAlreadyConnected()
{
    var transport = new FakeRoomTransport { IsClient = true };
    using var room = CreateRoomSession(transport);
    Assert.That(room.AttachClient(), Is.True);
    transport.RaiseConnected(transport.ServerClientId);
    Assert.That(transport.RoomMessagesToServer.Single().Kind,
        Is.EqualTo(UARoomMessageKind.Deck));
}

[Test]
public void AcceptedDeckRefreshesReconnectGrantAfterLateHandlerAttach()
{
    var transport = new FakeRoomTransport { IsHost = true };
    using var room = CreateRoomSession(transport);
    room.AttachHost();
    transport.RaiseConnected(9);
    transport.RaiseRoomMessage(9, ValidClientDeckMessage());
    Assert.That(transport.ReconnectMessages.Count(item =>
        item.Message.Kind == UAReconnectMessageKind.Grant), Is.EqualTo(2));
}

[Test]
public void ExternalReconnectHandlerOwnsOnlineRestart()
{
    var transport = new FakeNetworkTransport { IsClient = true };
    bool requested = false;
    transport.ExternalReconnectHandler = () => requested = true;
    using var coordinator = CreateClientCoordinator(transport);
    transport.RaiseDisconnected(transport.ServerClientId);
    Assert.That(requested, Is.True);
    Assert.That(coordinator.IsMatchEndedSafely, Is.False);
}
```

- [ ] **Step 2: 运行 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 编译失败，包含 `AttachHost`、`UARoomPhase` 或 `IUANetworkTransport` 未定义。

- [ ] **Step 3: 中性化传输并实现幂等附着**

全域将 `IUALanTransport` 改名 `IUANetworkTransport`，保留原发送方法并增加：

```csharp
bool AttachHost();
bool AttachClient();
void SetExternalReconnectHandler(Func<bool> handler);
```

`UALanConnectionService.AttachHost/AttachClient` 不调用 NGO start：

```csharp
public bool AttachHost()
{
    if (disposed || networkManager == null || !networkManager.IsHost)
        return false;
    role = ConnectionRole.Host;
    ownsNetworkLifecycle = false;
    if (!Hook()) return false;
    foreach (ulong id in networkManager.ConnectedClientsIds)
        OnClientConnected(id);
    return true;
}

public bool AttachClient()
{
    if (disposed || networkManager == null || !networkManager.IsClient)
        return false;
    role = ConnectionRole.Client;
    ownsNetworkLifecycle = false;
    if (!Hook()) return false;
    if (networkManager.IsConnectedClient)
        OnClientConnected(NetworkManager.ServerClientId);
    return true;
}
```

LAN `StartHost/StartClient` 设 `ownsNetworkLifecycle=true`。`Dispose()` 仅在该值为 true 时 shutdown；附着模式只 Unhook。`RestartClient()` 优先调用已登记外部 handler，未登记才执行现有 LAN 地址重启。

- [ ] **Step 4: 加入 Coordinator 附着、阶段及重连 grant 补发**

`UANetworkCoordinator.AttachHost()` 成功时 `AssignHostSeat()`；`AttachClient()` 设置“正在连接房主”。增加：

```csharp
internal bool RefreshReconnectGrant(ulong connectionId)
{
    if (disposed || !transport.IsHost ||
        !seatsByConnection.TryGetValue(connectionId, out PlayerId player) ||
        player.Value != 1)
        return false;
    ReconnectGrant grant = reconnectService.Issue(
        player, TimeSpan.FromSeconds(30));
    return transport.SendReconnect(connectionId,
        UAReconnectMessage.Grant(grant.Token));
}
```

`UANetworkRoomSession` 和 `IUANetworkBootstrapSession` 增加：

```csharp
public enum UARoomPhase
{
    NotConnected, WaitingForPlayer, ValidatingDecks,
    WaitingForReady, InMatch, Closed
}

UARoomPhase Phase { get; }
event Action<UARoomPhase> PhaseChanged;
bool AttachHost();
bool AttachClient();
```

同时在 `UANetworkRoomSession` 暴露 `public const int RoomProtocolVersion = 1`，并让 `UARoomMessage.Version` 的默认值引用该常量。转换固定为：Host attach→`WaitingForPlayer`；远端连接→`ValidatingDecks`；双方牌组通过→`WaitingForReady`；建立 state 前→`InMatch`；Dispose→`Closed`。Host 验证合法 Deck 后调用 `coordinator.RefreshReconnectGrant(sender)`，确保 UGS 先连线、Client 后注册 handler 时仍取得有效 token。

- [ ] **Step 5: 运行 GREEN 与 LAN 回归**

Run: 同 Step 2。

Expected: 新测试、`UANetworkCoordinatorTests`、`UANetworkBootstrapTests`、`UALanFullMatchAcceptanceTests`、`UAReconnectTests` 全部 PASS。

- [ ] **Step 6: 提交**

```powershell
git add -- 'Assets/Script/Network/Transport/UALanConnectionService.cs' 'Assets/Script/Network/Transport/UANetworkCoordinator.cs' 'Assets/Script/Network/Transport/UANetworkRoomSession.cs' 'Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs'
git commit -m "refactor: attach room protocol to existing ngo sessions"
```

### Task 3: `UAOnlineSession` 状态机、超时与清理

**Files:**
- Create: `Assets/Script/Network/Online/UAOnlineSession.cs`
- Create: `Assets/Tests/PlayMode/UAOnlineSessionTests.cs`

**Interfaces:**
- Consumes: Tasks 1–2 的平台与房间接口、`EvaRedDeckDefinition`。
- Produces: 初始化、刷新、建立、加入、重连、离开、状态/房间/错误事件。

- [ ] **Step 1: 用内存平台写失败测试**

测试 fake 必须记录调用、可用 `TaskCompletionSource` 暂停，并让 `LeaveAsync` 清除 active membership：

```csharp
[Test]
public async Task InitializeAndRefreshExposeOnlyCompatibleJoinableRooms()
{
    var platform = new FakeOnlinePlatform();
    platform.Rooms.Add(CompatibleWaitingRoom("new", createdSeconds: 2));
    platform.Rooms.Add(CompatibleFullRoom("full"));
    platform.Rooms.Add(IncompatibleRoom("old"));
    using var online = CreateOnlineSession(platform);
    await online.InitializeAsync("玩家-1234");
    await online.RefreshRoomsAsync();
    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
    Assert.That(online.Rooms.Select(room => room.Id),
        Is.EqualTo(new[] { "new" }));
}

[Test]
public async Task CreateAttachesHostWithoutCallingLanStart()
{
    var platform = new FakeOnlinePlatform();
    var room = new FakeBootstrapSession();
    using var online = CreateOnlineSession(platform, _ => room);
    await online.InitializeAsync("Host");
    await online.CreateRoomAsync("EVA Room", ValidDeck());
    Assert.That(room.AttachHostCalls, Is.EqualTo(1));
    Assert.That(room.StartHostCalls, Is.Zero);
}

[Test]
public async Task JoinRevalidatesAndCleansPartialMembershipOnAttachFailure()
{
    var platform = new FakeOnlinePlatform();
    platform.Rooms.Add(CompatibleWaitingRoom("room"));
    var room = new FakeBootstrapSession { AttachClientResult = false };
    using var online = CreateOnlineSession(platform, _ => room);
    await online.InitializeAsync("Client");
    Assert.ThrowsAsync<UAOnlineException>(() =>
        online.JoinRoomAsync("room", ValidDeck()));
    Assert.That(platform.LeaveCalls, Is.EqualTo(1));
    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
}

[Test]
public async Task MembershipOperationsSerializeAndLeaveIsIdempotent()
{
    var platform = new FakeOnlinePlatform { PauseCreate = true };
    using var online = CreateOnlineSession(platform);
    await online.InitializeAsync("Host");
    Task create = online.CreateRoomAsync("Room", ValidDeck());
    Assert.ThrowsAsync<InvalidOperationException>(() =>
        online.JoinRoomAsync("other", ValidDeck()));
    platform.ReleaseCreate();
    await create;
    await Task.WhenAll(online.LeaveAsync(), online.LeaveAsync());
    Assert.That(platform.LeaveCalls, Is.EqualTo(1));
}

[Test]
public void TimedOutCreateCleansMembershipAndReturnsToBrowsing()
{
    var platform = new FakeOnlinePlatform { NeverCompleteCreate = true };
    using var online = CreateOnlineSession(platform,
        operationTimeout: TimeSpan.FromMilliseconds(20));
    Assert.ThrowsAsync<UAOnlineException>(async () =>
    {
        await online.InitializeAsync("Host");
        await online.CreateRoomAsync("Room", ValidDeck());
    });
    Assert.That(platform.LeaveCalls, Is.EqualTo(1));
    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
}
```

- [ ] **Step 2: 运行 RED**

Run: Task 2 Step 2 的命令。

Expected: 编译失败，包含 `UAOnlineSession` 不存在。

- [ ] **Step 3: 实作固定公开表面与单一操作闸门**

```csharp
public sealed class UAOnlineSession : IDisposable
{
    public const string EnvironmentName = "development";
    public static readonly TimeSpan MembershipTimeout =
        TimeSpan.FromSeconds(15);
    public static readonly TimeSpan LeaveTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

    public UAOnlineSession(IUAOnlinePlatform platform,
        UAOnlineCompatibility compatibility,
        Func<EvaRedDeckDefinition, IUANetworkBootstrapSession> roomFactory);
    internal UAOnlineSession(IUAOnlinePlatform platform,
        UAOnlineCompatibility compatibility,
        Func<EvaRedDeckDefinition, IUANetworkBootstrapSession> roomFactory,
        TimeSpan membershipTimeout, TimeSpan leaveTimeout);

    public UAOnlineSessionState State { get; }
    public IReadOnlyList<UAOnlineRoomInfo> Rooms { get; }
    public IReadOnlyList<string> PlayerNames { get; }
    public IUANetworkBootstrapSession RoomSession { get; }
    public string DisplayName { get; }
    public event Action<UAOnlineSessionState> StateChanged;
    public event Action<IReadOnlyList<UAOnlineRoomInfo>> RoomsChanged;
    public event Action<IReadOnlyList<string>> PlayerNamesChanged;
    public event Action<UAOnlineErrorCode, string> ErrorRaised;
    public Task InitializeAsync(string displayName,
        CancellationToken token = default);
    public Task RefreshRoomsAsync(CancellationToken token = default);
    public Task CreateRoomAsync(string roomName, EvaRedDeckDefinition deck,
        CancellationToken token = default);
    public Task JoinRoomAsync(string roomId, EvaRedDeckDefinition deck,
        CancellationToken token = default);
    public Task ReconnectAsync(CancellationToken token = default);
    public Task LeaveAsync(CancellationToken token = default);
    public bool TryBeginReconnect();
    public void Dispose();
}
```

用一个 `SemaphoreSlim(1,1)` 串行成员操作。Refresh 在闸门忙碌或不是 Browsing 时直接返回，不排队打断建立/加入。timeout 一律使用 linked token + `CancelAfter`，映射为稳定中文 `UAOnlineException`。

- [ ] **Step 4: 实作进入房间、阶段同步与幂等清理**

建立/加入共用流程：验证输入 → platform create/join → Client 再执行 `membership.Room.CanJoin(compatibility)` → 建立 room bridge → attach → 订阅 phase → InRoom。失败执行：

```csharp
private async Task CleanupAsync(CancellationToken token)
{
    IUANetworkBootstrapSession room = roomSession;
    roomSession = null;
    if (room != null)
    {
        room.PhaseChanged -= HandleRoomPhaseChanged;
        room.Dispose();
    }
    if (platform.HasActiveSession)
        await platform.LeaveAsync(token);
    activeRoomId = null;
}
```

Host phase 映射：WaitingForPlayer→`(WaitingForPlayer,false)`；ValidatingDecks→`(ValidatingDecks,true)`；WaitingForReady→`(WaitingForReady,true)`；InMatch→`(InMatch,true)`。Client 不更新公开属性。重复 Leave 共用同一 Task。

订阅 `platform.ActivePlayerNamesChanged` 并复制成只读 `PlayerNames`；离开时清空。稳定中文错误映射固定为：InitializationFailed→“无法初始化线上服务”、SignInFailed→“匿名登入失败”、QueryFailed→“无法取得房间列表”、RoomClosed→“房间已经关闭”、RoomFull→“房间已经满员”、IncompatibleVersion→“游戏或卡牌资料版本不相容”、RelayFailed→“无法建立 Relay”、ConnectionFailed→“无法连接房主”、Timeout→“连接超时”、HostLeft→“房主已断线，对局已结束”、ServiceUnavailable→“线上服务暂时不可用”、InvalidInput→“名称或牌组无效”。

- [ ] **Step 5: 运行 GREEN**

Run: Task 2 Step 2 的命令。

Expected: `UAOnlineSessionTests` 与全部 Networking PlayMode tests PASS。

- [ ] **Step 6: 提交**

```powershell
git add -- 'Assets/Script/Network/Online/UAOnlineSession.cs' 'Assets/Tests/PlayMode/UAOnlineSessionTests.cs'
git commit -m "feat: add online session lifecycle"
```

### Task 4: 固定套件并实现 UGS 2.4.1 适配器

**Files:**
- Modify: `Packages/manifest.json`
- Modify: `Packages/packages-lock.json`
- Modify: `Assets/Script/Network/Online/FYP.UA.Online.asmdef`
- Modify: `Assets/Tests/PlayMode/FYP.UA.Networking.Tests.asmdef`
- Create: `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`

**Interfaces:**
- Consumes: Core/Authentication、`MultiplayerService.Instance`、Sessions 与 `WithRelayNetwork()`。
- Produces: `UgsOnlinePlatformAdapter : IUAOnlinePlatform`；`LeaveAsync` 是 Online NGO 唯一关闭入口。

- [ ] **Step 1: 先更新 verifier 失败测试**

```csharp
private static Dictionary<string, string> ExpectedPackages() => new()
{
    ["com.unity.netcode.gameobjects"] = "2.7.0",
    ["com.unity.services.multiplayer"] = "2.4.1",
    ["com.unity.transport"] = "2.7.4",
    ["com.unity.multiplayer.playmode"] = "1.3.3",
    ["com.unity.multiplayer.tools"] = "2.2.6"
};
```

增加 `WrongMultiplayerServicesVersionFailsClosed`，传 `2.4.0` 时断言错误包含 `2.4.1`。

- [ ] **Step 2: 运行 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: verifier 指出缺少 Multiplayer 2.4.1 或 Transport 2.7.4。

- [ ] **Step 3: 固定并解析套件**

`manifest.json` 增加/修改：

```json
"com.unity.services.multiplayer": "2.4.1",
"com.unity.transport": "2.7.4"
```

让 Unity 更新 lock；确认传递版本为 Authentication 3.8.0、Core 1.18.0。`FYP.UA.Online.asmdef` 增加 `Unity.Services.Multiplayer`、`Unity.Services.Core`、`Unity.Services.Authentication`；tests asmdef 增加 `Unity.Services.Multiplayer`。不修改既有 Networking asmdef 的依赖，确保 LAN 程序集不依赖 UGS。

- [ ] **Step 4: 实作 SDK 映射**

properties 固定：

```csharp
["compatibility"] = new SessionProperty(compatibility.Key,
    VisibilityPropertyOptions.Public, PropertyIndex.String1),
["status"] = new SessionProperty("WaitingForPlayer",
    VisibilityPropertyOptions.Public, PropertyIndex.String2),
["region"] = new SessionProperty("自动（QoS）",
    VisibilityPropertyOptions.Public, PropertyIndex.String3),
["hostName"] = new SessionProperty(hostName,
    VisibilityPropertyOptions.Public)
```

初始化：

```csharp
var options = new InitializationOptions();
options.SetEnvironmentName(environmentName);
await UnityServices.InitializeAsync(options);
if (!AuthenticationService.Instance.IsSignedIn)
    await AuthenticationService.Instance.SignInAnonymouslyAsync();
```

建立：

```csharp
var options = new SessionOptions
{
    Type = "ua-online-v1",
    Name = roomName,
    MaxPlayers = 2,
    IsPrivate = false,
    IsLocked = false,
    SessionProperties = PublicProperties(compatibility, displayName),
    PlayerProperties = new Dictionary<string, PlayerProperty>
    {
        ["displayName"] = new PlayerProperty(displayName,
            VisibilityPropertyOptions.Public)
    }
}.WithRelayNetwork();
activeSession = await MultiplayerService.Instance.CreateSessionAsync(
    options, token);
```

查询：

```csharp
var options = new QuerySessionsOptions
{
    Count = 50,
    FilterOptions = new List<FilterOption>
    {
        new(FilterField.MaxPlayers, "2", FilterOperation.Equal),
        new(FilterField.AvailableSlots, "0", FilterOperation.Greater),
        new(FilterField.StringIndex1, compatibility.Key,
            FilterOperation.Equal),
        new(FilterField.StringIndex2, "WaitingForPlayer",
            FilterOperation.Equal)
    },
    SortOptions = new List<SortOption>
    {
        new(SortOrder.Descending, SortField.CreationTime)
    }
};
```

适配器定义 `private const string SessionType = "ua-online-v1"`，建立与 Join options 都使用该值。加入用 `JoinSessionByIdAsync(roomId, joinOptions, token)`；重连用 `ReconnectToSessionAsync(roomId, new ReconnectSessionOptions { Type = SessionType }, token)`；人数为 `MaxPlayers - AvailableSlots`。Host 更新 `IsLocked` 与 String2 后 `SavePropertiesAsync()`。MPS 2.4.1 的 public `ISession.Network` 不公开 QoS 实际选区，因此第一版区域栏诚实显示 `自动（QoS）`，不透过 internal API 或旧 Relay SDK 猜测具体机房。

每次设置 `activeSession` 时订阅 `PlayerJoined`、`PlayerHasLeft`、`PlayerPropertiesChanged`，从 `activeSession.Players` 的 public `displayName` property 建立按 joined time/PlayerId 稳定排序的名称列表并触发 `ActivePlayerNamesChanged`；Leave 前解除订阅。Sessions SDK 自己维护 session 存活与 network handler，不另写 heartbeat loop。

离开固定为：

```csharp
ISession session = activeSession;
activeSession = null;
if (session == null) return;
if (session.IsHost)
    await session.AsHost().DeleteAsync();
else
    await session.LeaveAsync();
```

错误只上抛稳定 code 与中文讯息；日志只记录操作名、异常类型和服务 error code。

- [ ] **Step 5: 运行 GREEN**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 套件解析成功，verifier、Online tests 与 LAN tests 全 PASS。

- [ ] **Step 6: 提交**

```powershell
git add -- 'Packages/manifest.json' 'Packages/packages-lock.json' 'Assets/Script/Network/Online/FYP.UA.Online.asmdef' 'Assets/Tests/PlayMode/FYP.UA.Networking.Tests.asmdef' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs'
git commit -m "feat: integrate multiplayer sessions relay"
```

### Task 5: Runtime 组合、房间状态与线上重连

**Files:**
- Create: `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/Network/Online/UAOnlineSession.cs`
- Modify: `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs`
- Modify: `Assets/Script/Network/Transport/UALanConnectionService.cs`
- Modify: `Assets/Tests/PlayMode/UAOnlineSessionTests.cs`
- Modify: `Assets/Tests/PlayMode/UAReconnectTests.cs`

**Interfaces:**
- Consumes: `UACardDatabase`、`UADeckFileStore`、`EvaRedDeckLoader`、`NetworkManager` 与 Tasks 2–4。
- Produces: 场景 owner；UGS reconnect 后复用现有 token/snapshot 协议。

- [ ] **Step 1: 写状态同步和重连失败测试**

```csharp
[Test]
public async Task HostPhaseLocksPublicSessionBeforeMatch()
{
    var platform = new FakeOnlinePlatform();
    var bridge = new FakeBootstrapSession();
    using var online = CreateOnlineSession(platform, _ => bridge);
    await online.InitializeAsync("Host");
    await online.CreateRoomAsync("Room", ValidDeck());
    bridge.RaisePhase(UARoomPhase.ValidatingDecks);
    await platform.WaitForUpdateAsync();
    Assert.That(platform.LastUpdate,
        Is.EqualTo((UAOnlineRoomStatus.ValidatingDecks, true)));
}

[Test]
public async Task ClientDisconnectReconnectsSessionThenReattachesNgo()
{
    var platform = new FakeOnlinePlatform();
    var bridge = new FakeBootstrapSession();
    using var online = CreateOnlineSession(platform, _ => bridge);
    await online.InitializeAsync("Client");
    await online.JoinRoomAsync("room", ValidDeck());
    Assert.That(online.TryBeginReconnect(), Is.True);
    await platform.WaitForReconnectAsync();
    Assert.That(platform.ReconnectCalls, Is.EqualTo(1));
    Assert.That(bridge.AttachClientCalls, Is.EqualTo(2));
}

[Test]
public async Task HostLossReturnsClientToBrowsingWithoutMigration()
{
    var platform = new FakeOnlinePlatform
    {
        ReconnectException = new UAOnlineException(
            UAOnlineErrorCode.HostLeft, "房主已断线，对局已结束")
    };
    using var online = CreateJoinedOnlineSession(platform);
    online.TryBeginReconnect();
    await online.WaitForIdleAsync();
    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
    Assert.That(platform.LeaveCalls, Is.EqualTo(1));
}
```

- [ ] **Step 2: 运行 RED**

Run: Task 2 Step 2 的命令。

Expected: `TryBeginReconnect` 行为测试失败。

- [ ] **Step 3: 连接外部异步重连**

`TryBeginReconnect()` 只有 InRoom、Client、无进行中 reconnect 时返回 true，并启动内部捕获异常的流程：Reconnecting → platform reconnect → `RoomSession.AttachClient()` → InRoom；失败则 cleanup、发 `HostLeft/ConnectionFailed` 中文错误并回 Browsing。

owner 建立 connection service 后：

```csharp
connectionService.SetExternalReconnectHandler(
    () => onlineSession != null && onlineSession.TryBeginReconnect());
```

Coordinator 继续持有旧 `clientReconnectToken` 与最后 revision；NGO 再连接后现有 `RequestSnapshot` 恢复私有 Snapshot/EffectSession。

- [ ] **Step 4: 实作 Runtime Owner**

owner 序列化 `NetworkManager`、`UAOnlineLobbyUI`、`UACardDatabase` 和 restriction snapshot，复用 `UANetworkBootstrapRuntimeOwner` 的牌组读取/验证规则。compatibility 使用：

```csharp
string contentVersion = new FYP.CardContent.ActiveContentStore()
    .Load()?.ContentVersion ?? "builtin-ua-cards-v1";
new UAOnlineCompatibility(
    Application.version,
    UANetworkRoomSession.RoomProtocolVersion,
    "ua-restrictions-jp-v1",
    contentVersion)
```

`ua-restrictions-jp-v1` 随 restriction snapshot 内容变更时必须显式升级；内建卡表使用 `builtin-ua-cards-v1`，下载内容使用已安装 `ActiveContentVersion.ContentVersion`。不能用时间或随机值。返回主菜单必须先 await `LeaveAsync()` 再载入场景；owner/transport 不直接 shutdown Online NGO。

显示名称若为空，由 owner 在本次运行建立一次 `玩家-` 加四位数字的名称，并传给 `InitializeAsync`；只有 Browsing 状态允许修改。房间中的双方名称来自 `PlayerNamesChanged`，不从 NGO ClientId 推导。

- [ ] **Step 5: 运行 GREEN**

Run: Task 2 Step 2 的命令。

Expected: Online tests、`UAReconnectTests` 与 `RealNgoHostDropDuringMatchEndsClientWithoutMigration` PASS。

- [ ] **Step 6: 提交**

```powershell
git add -- 'Assets/Script/UAOnlineBootstrapRuntimeOwner.cs' 'Assets/Script/Network/Online/UAOnlineSession.cs' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs' 'Assets/Script/Network/Transport/UALanConnectionService.cs' 'Assets/Tests/PlayMode/UAOnlineSessionTests.cs' 'Assets/Tests/PlayMode/UAReconnectTests.cs'
git commit -m "feat: connect online rooms to shared match flow"
```

### Task 6: Bootstrap 风格 Online Lobby UI

**Files:**
- Create: `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
- Create: `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- Modify: `Assets/Script/Network/Presentation/FYP.UA.Presentation.asmdef`

**Interfaces:**
- Consumes: `UAOnlineSession`、现有 `DeckSelectionResult` 与牌组选择模式。
- Produces: 房间列表、建立/刷新/加入、Ready/离开、状态与错误显示；无 IP/Port 控件。

- [ ] **Step 1: 写 UI 失败测试**

```csharp
[UnityTest]
public IEnumerator RoomRowShowsAllRequiredColumns()
{
    UAOnlineLobbyUI ui = CreateUi();
    ui.RenderRooms(new[] { CompatibleWaitingRoom("room") });
    Transform row = ui.RoomListRoot.GetChild(0);
    Assert.That(row.Find("Room Name").GetComponent<TMP_Text>().text,
        Is.EqualTo("Room"));
    Assert.That(row.Find("Host Name").GetComponent<TMP_Text>().text,
        Is.EqualTo("Host"));
    Assert.That(row.Find("Players").GetComponent<TMP_Text>().text,
        Is.EqualTo("1/2"));
    Assert.That(row.Find("Status").GetComponent<TMP_Text>().text,
        Is.EqualTo("等待玩家"));
    Assert.That(row.Find("Region").GetComponent<TMP_Text>().text,
        Is.EqualTo("asia"));
    yield return null;
}

[UnityTest]
public IEnumerator BusyLocksControlsAndErrorUnlocksThem()
{
    UAOnlineLobbyUI ui = CreateUi();
    ui.RenderState(UAOnlineSessionState.Joining);
    Assert.That(ui.CreateButton.interactable, Is.False);
    Assert.That(ui.RefreshButton.interactable, Is.False);
    Assert.That(ui.DeckDropdown.interactable, Is.False);
    ui.RenderError(UAOnlineErrorCode.RoomFull, "房间已经满员");
    ui.RenderState(UAOnlineSessionState.Browsing);
    Assert.That(ui.CreateButton.interactable, Is.True);
    Assert.That(ui.StatusText.text, Is.EqualTo("房间已经满员"));
    yield return null;
}

[Test]
public void OnlineLobbyContainsNoIpOrPortControls()
{
    string[] names = CreateUi().GetComponentsInChildren<Transform>(true)
        .Select(item => item.name).ToArray();
    Assert.That(names, Has.None.Contains("IP").IgnoreCase);
    Assert.That(names, Has.None.Contains("Port").IgnoreCase);
}
```

- [ ] **Step 2: 运行 RED**

Run: Task 2 Step 2 的命令。

Expected: 编译失败，`UAOnlineLobbyUI` 不存在。

- [ ] **Step 3: 实作一个 UI 类**

Presentation asmdef 增加 `FYP.UA.Online` 引用。不用额外 `UAOnlineRoomRowView`；克隆序列化 `rowTemplate`。API：

```csharp
public void Bind(UAOnlineSession session,
    IReadOnlyList<string> deckNames,
    Func<string, DeckSelectionResult> selectDeck);
public void RenderRooms(IReadOnlyList<UAOnlineRoomInfo> rooms);
public void RenderState(UAOnlineSessionState state);
public void RenderError(UAOnlineErrorCode code, string message);
```

Browsing 包含 Player Name、Deck、Room Name、Create、Refresh、五栏列表与 Back；InRoom 包含房名、区域、双方玩家名称、验证/Ready 状态、Ready 与 Leave。`Update()` 只在 Browsing、没有编辑名称、距上次 ≥5 秒且没有 refresh 时启动刷新。所有 async click handler 用 `try/finally` 结束 loading；查询失败时原位置显示“重试”按钮，Back 始终可用。

- [ ] **Step 4: 运行 GREEN**

Run: Task 2 Step 2 的命令。

Expected: UI tests、空列表、满房、错误恢复和无 IP/Port 断言 PASS。

- [ ] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Script/Network/Presentation/FYP.UA.Presentation.asmdef'
git commit -m "feat: add public online room lobby ui"
```

### Task 7: 场景、主菜单、Build 顺序与 verifier

**Files:**
- Create: `Assets/Scenes/UA/UA Online Lobby.unity`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- Modify: `Assets/Script/UI/UAMainMenuUI.cs`
- Modify: `Assets/Scenes/UA/UA Main Menu.unity`
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`

**Interfaces:**
- Consumes: scene builder 的现有视觉 helper。
- Produces: Online 场景、菜单按钮、确定六场景顺序与静态验证。

- [ ] **Step 1: 先改 exact-order 与结构测试**

统一期望：

```csharp
new[]
{
    "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
    "Assets/Scenes/UA/UA Main Menu.unity",
    "Assets/Scenes/UA/UA Network Bootstrap.unity",
    "Assets/Scenes/UA/UA Online Lobby.unity",
    "Assets/Scenes/UA/UA Battle Zone.unity",
    "Assets/Scenes/UA/UA Deck Builder Scene.unity"
}
```

新增断言：Online 场景各一个 `NetworkManager`、`UnityTransport`、owner、UI、Canvas、EventSystem；无 IP/Port；Main Menu 恰有一个 Online Battle Button；Online/LAN 的背景、字体、按钮 ColorBlock 与 panel sprite 相同。

- [ ] **Step 2: 运行 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: exact-order、Online scene 或 Main Menu Online button 测试 FAIL。

- [ ] **Step 3: 实作常量、入口和可重复 builder**

```csharp
public const string OnlineLobbyScenePath =
    "Assets/Scenes/UA/UA Online Lobby.unity";
```

放在 LAN Bootstrap 后、Battle 前。`UAMainMenuUI` 新增 `onlineBattleButton` 与 `onlineLobbySceneName = "UA Online Lobby"`，click 使用既有安全加载 helper。

`UANetworkSceneBuilder` 新增 `BuildOnlineLobby()` 与 `BuildOnlineLobbyTwiceAndValidate()`；复用现有视觉 helper 建 Browse/Waiting panels、row template、NetworkManager + UnityTransport、owner 与全部引用。第二次生成后比较 scene bytes，并检查 missing script/duplicate component。

- [ ] **Step 4: 扩充 verifier 失败关闭规则**

验证六场景顺序、Online 组件数量、serialized refs、套件版本、公开模型不含 `byte[]`/token/Relay/IP/port 字段。required tests 加入：

```text
NameValidationRejectsEmptyRichTextAndControls
RoomIsJoinableOnlyWhileCompatibleWaitingAndNotFull
JoinRevalidatesAndCleansPartialMembershipOnAttachFailure
MembershipOperationsSerializeAndLeaveIsIdempotent
AcceptedDeckRefreshesReconnectGrantAfterLateHandlerAttach
ClientDisconnectReconnectsSessionThenReattachesNgo
OnlineLobbyContainsNoIpOrPortControls
```

- [ ] **Step 5: 生成并运行 GREEN**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UAMainMenuSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: builders 可重复；scene order、菜单、Online 场景、UI audit 与 verifier 全 PASS。

- [ ] **Step 6: 提交**

```powershell
git add -- 'Assets/Scenes/UA/UA Online Lobby.unity' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UAMainMenuSceneBuilder.cs' 'Assets/Script/UI/UAMainMenuUI.cs' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/CardContent/Editor/CardContentBuildSceneOrder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs'
git commit -m "feat: add online lobby scene and menu entry"
```

### Task 8: 全量回归、真实 UGS 与中文验收记录

**Files:**
- Create: `docs/testing/ua-online-relay-demo-checklist.md`
- Modify only when verification proves a defect: Tasks 1–7 already listed files

**Interfaces:**
- Consumes: 自动化、Unity Cloud Project、development environment、两个不同公网的 Windows Build。
- Produces: 可复现证据；未执行的云端/实机项目不得写成通过。

- [ ] **Step 1: 建立中文验收文件**

```markdown
# UA Online Relay 验收记录

## 测试环境
| 项目 | 实际值 |
|---|---|
| Git commit | 未执行 |
| Unity | 6000.3.9f1 |
| UGS Environment | development |
| Host 网络 | 未执行 |
| Client 网络 | 未执行 |

## 自动化证据
| 命令 | 结果 | 证据 |
|---|---|---|
| Networking PlayMode | 未执行 | TestResults-PlayMode.xml |
| EditMode | 未执行 | TestResults-EditMode.xml |
| Build Verifier | 未执行 | Logs 对应日志 |

## 双公网验收
| 场景 | 通过标准 | 结果 |
|---|---|---|
| 公开房间 | 显示房名、房主、1/2、状态、区域 | 未执行 |
| Relay | 不输入 IP、不转发端口即可加入 | 未执行 |
| 房间流程 | 牌组验证、Ready、进入 Battle Zone | 未执行 |
| 权威对局 | 完成一局，Client 不产生权威 MatchState | 未执行 |
| Client 重连 | 30 秒内恢复 Snapshot 与 EffectSession | 未执行 |
| Host 断线 | 结束并回大厅，无 Host Migration | 未执行 |
| 隐私 | UI、properties、日志无敏感值 | 未执行 |
| LAN 回归 | UGS 不可用时完成一局 | 未执行 |
```

- [ ] **Step 2: 跑完整自动化**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

Expected: 四命令 exit 0，XML 无 failed test，builders/verifier 无 exception。把日期、commit、通过数和证据路径写入清单。

- [ ] **Step 3: 配置 development 环境**

连接专用 Unity Cloud Project，启用 Anonymous Authentication、Multiplayer Sessions 与 Relay，并选择 `development`。临时断开 Cloud Project 时 Online 显示中文配置错误，LAN 仍可进入。不得提交 Dashboard key、token 或 authentication cache。

- [ ] **Step 4: 执行双公网实机验收**

Host 建房 → Client 从列表加入 → 双方验证/Ready → 完成一局 → Client 30 秒内断网恢复 → Host 断线 → Client 回大厅 → 关闭 UGS 后完成一局 LAN。记录 build hash、网络类型、实际讯息与结果；没有两个公网环境则维持“未执行”，不能用同机 PlayMode 代替。

- [ ] **Step 5: 扫描敏感资料**

检查 Editor/Player logs 和 Session properties。公开 keys 只允许 `compatibility`、`status`、`region`、`hostName` 与 player `displayName`。发现 IP、Authentication token、Relay allocation/join code、重连 token、完整 cardIds 或隐藏卡身份即失败，修正后重跑全量回归。

- [ ] **Step 6: 提交**

```powershell
git add -- 'docs/testing/ua-online-relay-demo-checklist.md'
git commit -m "docs: record online relay verification"
```

## 完成定义

- 主菜单同时提供 LAN 与 Online，LAN 无需 UGS 即可运行。
- Online 不输入/显示 IP；列表显示房名、房主、人数、状态与区域。
- UGS 自动启动 NGO 后只 attach，不二次 start。
- 建立/加入/离开/失败清理由 `UAOnlineSession` 串行处理，Online 不直接 shutdown NGO。
- Host 在牌组握手后补发 reconnect grant；Online Client 恢复既有私有 Snapshot/EffectSession。
- Host 断线结束房间，不发生 Host Migration。
- 自动化全绿；真实 UGS/双公网只在实际执行后标记通过。
- UI、公开资料与日志无 IP、Authentication token、Relay 凭据、重连 token、完整牌组或隐藏卡牌。
