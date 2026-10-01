# 战斗动画设计

## 目标

在权威 UA 对战场景中，为未阻挡攻击、阻挡、战斗冲击与生命伤害加入简短且响应迅速的表现序列。

## 范围

- 攻击声明和防守方的阻挡决定必须保持可操作，不被动画遮挡或延迟。
- 防守方选择不阻挡后，攻击卡依次执行抬起、前冲、闪光和归位，再显示 Life Trigger UI。
- 阻挡时，阻挡卡移动到碰撞点并显示冲击闪光；若阻挡卡被击败，再播放离场表现。
- 生命受损时，Life 卡翻面并移动到 Revealed Life，同时短暂显示生命减少文字。
- 支持任意一方作为攻击方或防守方。
- 权威快照仍是唯一游戏状态来源。

范围外：出牌动画、Raid 动画、阶段切换、音效、镜头后处理，以及任何 MatchCore、命令处理、快照生成或网络 DTO 改动。

## 架构

`UACombatAnimationPlanner` 比较前一个已接受的 `PlayerSnapshot` 与下一个已接受的快照，并返回一组小型、有序的表现 cue。`Attack` cue 来自权威快照已经确认的“未阻挡 Life 伤害”，不来自攻击声明；`Block` cue 来自权威阻挡卡 id，或防守方 Front Line 卡变为 Rested／移入 Outside；`LifeDamage` cue 来自攻击尚在处理时从防守方 Life 区移除的卡。未阻挡命中时，cue 顺序固定为 `Attack`、`LifeDamage`。

`UACombatAnimationController` 是仅负责表现的 `MonoBehaviour`。Presenter 协调新快照前，Controller 为 cue 指向的卡捕获轻量视觉代理；快照协调完成后，再将 Unity coroutine 排入队列，在对战 UI 上层播放代理动画。代理不会发送命令，播放完成后即销毁。

正式场景允许 Presenter 位于 Canvas 之外。Controller 创建 Overlay 时必须寻找场景中启用的 Screen Space Canvas，将 Overlay 挂到该 Canvas，并用独立的最高排序子 Canvas 渲染；不得把 UGUI 代理挂在没有 Canvas 祖先的普通 Transform 下。

`UABattlePresenter` 继续负责接受 revision 并协调权威棋盘。它先让 planner 生成 cue、捕获代理，再立即协调快照，最后排入动画。生命伤害快照中新进入公开生命区的真实卡会保持透明且不可交互；动画结束后先显示该卡，再显示 Trigger Panel。这里不延迟权威快照，只延迟真实卡的视觉公开。Recovery、Disable 与新对局会取消全部表现任务，并直接显示最新权威状态，不重播旧 cue。

当已接受的未阻挡伤害快照同时包含 Life Trigger effect session 时，`UABattlePresenter` 仍立即协调该快照，但暂时向 `UAEffectSessionPresenter` 呈现空 session。Controller 完成整段攻击与生命伤害动画后，Presenter 才显示最新权威快照内仍然有效的 Trigger Panel。后续 revision 若在动画期间到达，同一个 Life Trigger Panel 仍保持隐藏；完成回调只读取当前已接受快照，绝不恢复过期 session。这里仅延迟 Panel 的可见呈现，不暂停或重排 MatchCore、命令、快照或网络流量。

可见顺序固定为：

1. 攻击方选择战斗。
2. 防守方决定是否阻挡。
3. 防守方选择不阻挡后，依次播放 `Attack` 与 `LifeDamage`。
4. 整段动画完成后显示 Life Trigger Panel。

阻挡路径维持现有权威流程，不播放未阻挡攻击 cue。

## 动画时长

- 未阻挡攻击前冲与归位：约 1.2 秒。
- 阻挡碰撞：约 0.55 秒。
- Life 翻转：单卡约 0.6 秒。
- Life 移动：单卡约 1.2 秒；额外卡之间间隔约 0.08 秒。
- 单张未阻挡 Life 伤害的 `Attack`、翻转和移动主序列合计约 3.0 秒。

这次时长调整是一次最小可见性实验，用于验证原本约 0.74 秒的序列是否因过短而难以观察。只修改 Controller 已有的时长常量，不改变 cue、动画步骤、战斗逻辑、权威状态或 Trigger Panel 时序。

动画只使用 Unity coroutine、`RectTransform`、`CanvasGroup`、UGUI 与 TMP，不引入第三方 Tween 依赖或 Animator Controller。

## 失败与恢复

- 找不到卡牌视觉对象时，`Attack` 与 `LifeDamage` cue 不得被丢弃：改为在战斗 Canvas 上播放可见的 `ATTACK!` 闪光或 Life 伤害提示，并保持原定动画时长；权威快照协调必须继续。
- 若 Life Trigger 权威快照已经没有 `PendingAttack`，但仍保留 `PendingTriggerCheck`，planner 使用其伤害来源与受伤玩家恢复 `Attack → LifeDamage` fallback cue，不猜测具体攻击卡。
- 新 cue 可以排在当前 cue 后方；Recovery 与新对局会取消整个表现队列。
- 第一份快照没有可信前序状态，因此绝不播放动画。
- Recovery 快照绝不播放动画，并立即呈现其当前权威 effect session。
- Recovery、Disable 或新对局会取消延迟 Panel 回调。
- 动画期间到达的新 revision 不得提前显示同一个 Life Trigger Panel；动画结束时只呈现当时最新权威快照内仍有效的 session。

## 已知限制：首次 DoubleBlock 存活阻挡

首次 DoubleBlock 阻挡后若阻挡卡存活，规则会立即把它恢复为 Active，并在攻击结束时清除 PendingAttack。当前公开快照没有 `MatchState.DoubleBlockUsedInstanceIds`，也没有已完成战斗的阻挡卡 id；因此这一情况的 Block 动画暂时被权威信息不足阻断。

定向 PlayMode 测试 `SurvivingFirstDoubleBlockHasIndistinguishablePublicSnapshots` 构造两张 4000 BP 的 DoubleBlock 卡阻挡 1000 BP 攻击者，通过真实 `UAAttackEngine.DeclareBlock` 和 `PlayerSnapshotBuilder` 验证双方视角：选择任意一张后，整份公开快照完全相同，而内部已使用 DoubleBlock 的实例 id 不同。所有 Players 字段（包括 FrontLine 卡的朝向、槽位、BP、层、附件、修正和 Life／Outside）前后不变；PendingAttack、PendingAttackEnd、PendingEffectSession、PendingTriggerCheck 均为空，AttackStep 变为 None，Events 为空。revision 只能表示发生了更新，无法识别阻挡卡。额外的 MatchEvent.BlockDeclared 也只有固定 `block` 文本，没有实例 id。

表现层对此保持无 Block cue，不依据本地点击、卡槽或候选顺序猜测阻挡者。恢复这类动画需要未来另行授权提供能够识别已完成阻挡者的权威数据；本次不修改 MatchCore、快照结构／Builder、DTO、命令或网络流程。

## 验证

- PlayMode 测试覆盖 Attack、Block 与 LifeDamage 的快照到 cue 规划。
- Planner 测试证明：仅攻击声明不会播放动画；不阻挡后的伤害产生有序的 `Attack`、`LifeDamage`；阻挡后的 Impact 不附加未阻挡攻击 cue。
- PlayMode coroutine 测试覆盖视觉代理的创建与清理，以及完成／取消回调。
- Presenter 测试证明：动画期间 Life Trigger Panel 保持隐藏，动画完成后才显示，且权威快照状态没有改变。
- Presenter 测试证明：动画期间若收到更新 revision，不会提前显示或恢复过期 Panel。
- 现有 Networking PlayMode assembly 必须保持全绿。
- 在实际权威攻击流程中打开并操作正式网络对战场景，完成视觉验证。
