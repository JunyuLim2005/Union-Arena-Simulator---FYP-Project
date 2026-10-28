# Online Lobby 加入房间反馈设计

日期：2026-10-28

## 目标

玩家在公开房间列表选择 `Join` 后，立即显示与 `Creating room` 相同视觉风格的阻塞 Popup，明确告知正在连接的目标房间，避免玩家在 UGS Session／Relay 加入期间继续操作大厅 UI。

## 范围

本功能只覆盖 Online Lobby 的加入房间流程：

- 复用现有 `Creating room overlay` hierarchy、遮罩、Panel 与进度点动画。
- `Creating` 状态继续显示现有创建房间文案与行为。
- `Joining` 状态使用同一个 Overlay，显示加入房间文案和目标房名。
- 不新增 Scene、Prefab、图片、字体、第三方依赖或通用 Modal framework。
- 不改变 UGS Session、Relay、房间筛选、Deck 验证或进入房间后的 Ready 流程。

## 玩家可见文案

加入房间时显示：

- 标题：`Joining room`
- 描述：`Connecting to “{Room Name}”…`
- 现有进度点文字继续循环显示 `.`、`..`、`...`

房名取自玩家点击的 `UAOnlineRoomInfo.Name`，在发起异步加入前保存，避免房间列表刷新后改变当前反馈。所有新增玩家可见文案保持英文。

## 状态与交互

`UAOnlineLobbyUI` 在 `UAOnlineSessionState.Joining` 时启用现有阻塞 Overlay，并将其内容切换为加入房间反馈。

Overlay 显示期间：

- 房间列表与所有 Join 按钮不可操作。
- Create、Refresh、Deck、Player name 与 Room name 不可操作。
- Back、Ready、Leave 不可操作。
- 自动刷新暂停。
- 不提供 Cancel，避免本地 UI 提前离开但 UGS／Relay 加入仍在进行。

`Creating` 与 `Joining` 都属于完全阻塞状态，但各自显示对应文案。

## 状态流

1. 玩家点击某个可加入房间的 `Join`。
2. UI 保存目标房名并调用现有 `session.JoinRoomAsync(...)`。
3. Session 切换到 `Joining`；Overlay 立即显示 `Joining room` 与目标房名。
4. 成功进入 `InRoom` 后，Overlay 自动隐藏并显示既有房间详情／Ready UI。
5. 加入失败时，现有错误映射继续显示稳定英文错误；Session 回到 `Browsing`，Overlay 隐藏，大厅操作恢复。

连续点击由现有 `CanEnter()`、`pendingOperations` 与 Session operation gate 拦截，不新增第二套 single-flight 状态。

## 组件与接线

优先扩展现有字段，不复制 Overlay：

- `creatingRoomOverlay` 继续指向同一个阻塞根节点。
- 复用现有标题与进度 Text；若标题目前未序列化，则由 Scene Builder 为同一 hierarchy 补充明确引用。
- 增加或复用描述 Text，显示目标房名。
- Scene Builder 每次执行都规范化英文文案、引用和初始 inactive 状态。
- Build Verifier 要求唯一 Overlay、完整引用、Canvas 拉伸遮罩、初始 inactive 与精确英文默认文案。

字段名称可以在实现计划中按现有代码最小化调整，但不得建立第二个 `Joining room overlay`。

## 错误处理

- 房间满、房间关闭、版本不兼容、Relay／Session 失败继续使用现有 `RenderError` 英文映射。
- 失败时不得留下 Overlay、不可交互控制或旧房名。
- 返回 `Browsing` 后清除保存的目标房名，下一次加入必须使用新选择的房间。
- UI disable／destroy 时不额外取消底层操作；沿用 Session 与 owner 的既有生命周期清理。

## 测试策略

采用 TDD：

1. PlayMode 测试先建立可暂停的 `JoinRoomAsync` fake，点击房间 Join 后断言 Overlay 显示、标题和房名正确、所有控制与 Back 被锁定。
2. 在 gate 未释放前再次尝试操作，断言没有第二次 Join／Create／Refresh／Back。
3. 释放成功 gate，断言 Overlay 隐藏且进入既有房间 UI。
4. 释放失败 gate，断言 Overlay 隐藏、Browsing 控制恢复、稳定英文错误保留。
5. Editor Builder／Verifier 测试锁定同一 Overlay 的 hierarchy、引用、初始 inactive、精确英文文案与重复构建幂等性。
6. 完整 Networking PlayMode 与 EditMode 回归不得新增失败。

## 验收标准

- 点击 Join 后在同一帧状态流内出现阻塞反馈。
- Popup 明确显示 `Joining room` 和玩家所选房名。
- 连接期间无法触发任何其他大厅操作或第二次加入。
- 成功与失败都不会留下遮罩或永久锁定控制。
- Create Room 的现有 Overlay 行为不回归。
- Builder 重复执行不产生重复对象或序列化漂移。
- 玩家可见新增文案全部为英文。
