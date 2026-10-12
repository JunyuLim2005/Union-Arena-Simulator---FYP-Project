# Task 5 审查修复报告

## 修复范围

- `UANetworkBattleBinding` 不再在收到快照后无条件重开输入与 Effect 交互，而是统一查询 Presenter 的交互许可。
- Presenter 禁用或处于 Recovery 时，返回卡组事件只对账最终快照，不准备或入队动画；重新启用后恢复最新的普通 Panel 与输入状态。
- 返回卡组事件缓存改为显式批次，保留真实 `MatchEvent.Revision`，Planner 使用该事件 revision，不再以快照 revision 代填。
- 主机断线恢复补充 Binding recovery 状态：主机自身不会收到 `RecoverySnapshotReceived`，因此在连接确认恢复后使用已缓存权威快照结束 Presenter Recovery，同时不放宽返回动画期间的交互锁。
- 精确恢复本轮测试产生的 `UA Network Bootstrap.unity` 与根 `TestResults-PlayMode.xml` 漂移，并删除剩余 `InitTestScene55f72530-be22-487f-8347-12c33ee5bad2.unity(.meta)` 临时文件；未处理其他既有脏文件。

## 回归测试

- 新增／强化 4 条 Presenter 回归：
  - 真实 Binding 不得在返回动画期间瞬时重开输入或 Effect 交互。
  - Presenter 禁用期间收到返回快照不得播放动画，OnEnable 后恢复最新 Panel 与交互。
  - 返回事件批次保留权威事件 revision。
  - 批次 revision 与快照不一致时不得启动动画。
- 完整 Networking PlayMode 首轮：`681/682`，唯一失败为既有 `ProductionBattleBindingUsesCoordinatorAndDisablesInMemoryHost`。该失败证明 host reconnect 的 Presenter Recovery 未结束，作为本轮补充 RED 证据。
- 修复后最终 focused PlayMode：`5/5` 通过，覆盖上述 4 条回归及 host reconnect 失败项。
- `dotnet build FYP.UA.Networking.Tests.csproj --no-restore`：成功，`0` 错误，`13` 个既有警告。
- `git diff --check`：本次源码、测试与报告无新增 whitespace 错误；仓库既有 `.superpowers/sdd/task-2-brief.md` 仍有尾部空行警告，未修改。

## 未完成的独立问题

- `Win + Shift + S` 可能导致 Windows Player D3D12 下的 `FYP.exe` 退出，仍按用户要求保留到后续处理。
- 后续复测方案：D3D11、1600×900 窗口化、允许窗口缩放。
