# Raid 顶层卡战斗动画修复设计

## 目标

当处于 Raid 状态的角色攻击或参与格挡演出时，移动的动画代理必须显示最上方 Raid 卡，而不是其下方的 Body 卡。

## 根因

`UACombatAnimationController.CreateProxy` 会从整个卡牌视觉树中选择第一个带 Sprite 的启用 Graphic。`UABattlePresenter` 把 `RaidLayers` 放在根卡其他子物件之前，因此深度遍历会先找到底层 Body 图像。攻击 cue 使用的 InstanceId 和领域状态本身正确，错误只发生在动画代理选择图像时。

## 设计

`CreateProxy` 优先从来源卡物件自身的直接正反面视觉中选择当前启用的 `Front` 或 `Back` Image。只有根卡没有可用图像时，才使用现有的后代 Graphic fallback，以继续支持牌库卡背、测试夹具和缺失视觉降级。

该选择规则用于共享的战斗代理，因此同时覆盖：

- 未阻挡攻击动画中的攻击方；
- 完整格挡动画中的攻击方；
- 普通非 Raid 卡的既有动画。

不修改 `PendingAttack`、Raid Stack、伤害、阻挡、Trigger、网络命令或快照结构。

## 测试

先增加真实层级回归测试：根卡正面使用 Raid Sprite，`RaidLayers` 子卡使用不同 Body Sprite。

- Raid 卡未阻挡攻击时，代理 Sprite 必须是 Raid Sprite。
- Raid 卡被阻挡时，攻击方代理 Sprite 必须是 Raid Sprite。
- 普通卡和无直接正面图像的 fallback 行为保持通过。

测试必须先在旧实现上因选中 Body Sprite 而失败，再进行最小生产修复，最后运行完整 Networking PlayMode 回归。

## 验收标准

- Raid 状态攻击动画肉眼显示最上方 Raid 卡。
- 底层 Body 不会作为攻击方动画代理。
- 攻击与格挡结算顺序完全不变。
- 所有 Networking PlayMode 测试通过。
