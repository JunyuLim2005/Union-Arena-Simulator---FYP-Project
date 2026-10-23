# 线上房间查询过滤修复实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 修复公开房间查询被 Multiplayer Services SDK 2.4.1 的不支持字段中断的问题，同时继续只显示双人房间。

**Architecture:** 保留 Sessions + Relay 与现有 `IUAOnlinePlatform` 边界。云端查询只发送 SDK 2.4.1 支持的字段，双人房限制在收到 `ISessionInfo` 后本地执行。

**Tech Stack:** Unity 6000.3.9f1、C#、NUnit、Unity Multiplayer Services 2.4.1、PowerShell 测试脚本。

## Global Constraints

- 保留独立 LAN 模式。
- Online 必须继续使用 Sessions + Relay 与 `development` 环境。
- 不新增套件，不修改 Unity Package Cache，不绕过 Sessions 直接调用 Lobby API。
- 不记录或提交 Dashboard key、token、authentication cache 或玩家敏感资料。
- 只修改查询适配器和现有 Editor 回归测试文件。

---

### Task 1: 修复不支持的房间查询条件

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs:197-302`
- Modify: `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs:63-97`

**Interfaces:**
- Consumes: `IMultiplayerService.QuerySessionsAsync(QuerySessionsOptions, CancellationToken)` 与 `ISessionInfo.MaxPlayers`。
- Produces: `UgsOnlinePlatformAdapter.QueryRoomsAsync(UAOnlineCompatibility, CancellationToken)`；查询选项不包含 `FilterField.MaxPlayers`，返回值只包含 `MaxPlayers == 2` 的房间。

- [ ] **Step 1: 写两个失败回归测试**

在 `UANetworkBuildVerifierTests` 中新增：

```csharp
[Test]
public async Task QueryRoomsDoesNotSendUnsupportedMaxPlayersFilter()
{
    IMultiplayerService previous = MultiplayerService.Instance;
    var service = DispatchProxy.Create<IMultiplayerService, JoinRaceServiceProxy>();
    var proxy = (JoinRaceServiceProxy)service;
    proxy.Rooms = new List<ISessionInfo>();
    MultiplayerService.Instance = service;
    try
    {
        var adapter = new UgsOnlinePlatformAdapter();
        var compatibility = new UAOnlineCompatibility("1", 1, "rules", "cards");

        await adapter.QueryRoomsAsync(compatibility, CancellationToken.None);

        Assert.That(proxy.Options.FilterOptions.Any(filter =>
            filter.Field == FilterField.MaxPlayers), Is.False);
    }
    finally { MultiplayerService.Instance = previous; }
}

[Test]
public async Task QueryRoomsFiltersNonTwoPlayerSessionsLocally()
{
    IMultiplayerService previous = MultiplayerService.Instance;
    var service = DispatchProxy.Create<IMultiplayerService, JoinRaceServiceProxy>();
    var proxy = (JoinRaceServiceProxy)service;
    proxy.Rooms = new List<ISessionInfo>
    {
        new JoinRaceRoomInfo
        {
            Id = "two-player", MaxPlayers = 2, AvailableSlots = 1,
            Status = "WaitingForPlayer"
        },
        new JoinRaceRoomInfo
        {
            Id = "four-player", MaxPlayers = 4, AvailableSlots = 3,
            Status = "WaitingForPlayer"
        }
    };
    MultiplayerService.Instance = service;
    try
    {
        var adapter = new UgsOnlinePlatformAdapter();
        var compatibility = new UAOnlineCompatibility("1", 1, "rules", "cards");

        IReadOnlyList<UAOnlineRoomInfo> rooms = await adapter.QueryRoomsAsync(
            compatibility, CancellationToken.None);

        Assert.That(rooms.Select(room => room.Id),
            Is.EqualTo(new[] { "two-player" }));
    }
    finally { MultiplayerService.Instance = previous; }
}
```

把现有 `JoinRaceRoomInfo` 的固定属性改成带安全默认值的可设置属性，确保既有测试行为不变：

```csharp
public string Id { get; set; } = "room";
public int MaxPlayers { get; set; } = 2;
```

- [ ] **Step 2: 运行 EditMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: exit 非 0；新增的两个测试失败。第一个失败是查询选项仍包含
`FilterField.MaxPlayers`，第二个失败是结果仍包含 `four-player`。

- [ ] **Step 3: 写最小生产修复**

在 `UgsOnlinePlatformAdapter.QueryRoomsAsync` 的 `FilterOptions` 删除：

```csharp
new(FilterField.MaxPlayers, "2", FilterOperation.Equal),
```

并在结果投影前加入双人房本地过滤：

```csharp
return (results?.Sessions ?? Array.Empty<ISessionInfo>())
    .Where(session => session != null && session.MaxPlayers == 2)
    .Select(session => RoomInfo(session, compatibility))
    .ToArray();
```

- [ ] **Step 4: 运行 EditMode 测试并确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: exit 0，至少 1025 项通过，0 项失败。

- [ ] **Step 5: 运行 Networking PlayMode 回归**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0，891 项通过，0 项失败。

- [ ] **Step 6: 运行线上大厅场景重复构建验证**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

Expected: exit 0；线上大厅连续构建两次且验证成功。

- [ ] **Step 7: 检查差异并提交代码**

Run:

```powershell
git diff --check -- 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs'
git diff -- 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs'
git add -- 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs'
git commit -m "fix: query public online rooms"
```

Expected: `git diff --check` 无输出；提交只包含上述两个文件。
