# 线上房间列表查询修复设计

日期：2026-10-23

## 问题

线上大厅查询公开房间时显示“无法取得房间列表”。当前代码把
`FilterField.MaxPlayers` 传给 Multiplayer Services SDK 2.4.1；该版本的
Lobby 查询转换器没有实现这个字段，会在发出网络请求前抛出
`Invalid FilterField`，之后被 SDK 包装为 `SessionException`／`Unknown`。

## 目标

- 公开房间列表能够正常查询。
- 列表仍然只显示双人房间。
- 保留现有兼容性、等待状态与可加入人数筛选。
- 不改变 LAN、Authentication、Relay、环境名称或 Dashboard 配置。

## 方案比较

### 方案 A：客户端过滤双人房间（采用）

从云端查询条件移除 SDK 不支持的 `MaxPlayers`，查询返回后以
`session.MaxPlayers == 2` 过滤。改动小，继续使用 Sessions 抽象，也不会修改套件缓存。

### 方案 B：修改 SDK 套件转换器

在 Package Cache 的 `LobbyConverter` 添加 `MaxPlayers` 映射。Package Cache 会被 Unity
重新生成，而且这是第三方代码，不采用。

### 方案 C：绕过 Sessions，直接调用 Lobby API

可以自行建立查询请求，但会破坏目前的 Sessions + Relay 架构并增加维护成本，不采用。

## 代码设计

只修改 `UgsOnlinePlatformAdapter.QueryRoomsAsync`：

1. 从 `QuerySessionsOptions.FilterOptions` 删除 `FilterField.MaxPlayers`。
2. 在把 `ISessionInfo` 转换成 `UAOnlineRoomInfo` 前加入
   `session.MaxPlayers == 2` 条件。
3. 保持现有错误翻译、排序和其他过滤条件不变。

## 测试设计

先新增回归测试并确认失败：

- 查询选项不包含 `FilterField.MaxPlayers`。
- SDK 返回双人及非双人房间时，只输出双人房间。

随后应用最小修复，确认回归测试转绿，并运行线上网络相关 EditMode／PlayMode
测试和线上场景构建验证。

## 验收标准

- 不再触发 SDK 的 `Invalid FilterField` 路径。
- 空列表显示“没有可加入的房间”，而不是“无法取得房间列表”。
- 非双人房间不会显示。
- LAN 功能及现有线上建立、加入与 Relay 行为不受影响。
