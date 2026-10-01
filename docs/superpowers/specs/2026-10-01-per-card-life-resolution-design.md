# 逐张生命卡结算设计

日期：2026-10-01

状态：已确认方案，待用户复核书面规格

## 目标

生命伤害动画结束后，所有受伤生命卡先显示在公开生命区。防守方从 Panel 自由选择下一张要处理的卡，并逐张完成结算。无 Trigger 卡不得自动进入 Sideline；Trigger 卡的 Cancel 也只能放弃当前卡，不能一次结束整批生命卡结算。

本设计只改变生命卡结算规则与对应 UI 流程，不改变攻击、阻挡、伤害计算、生命卡选择或动画顺序。

## 当前问题

`UATriggerEngine.BeginTriggerCheck` 只把具有 Trigger 的卡加入候选。当不存在 Trigger 时，它会立即完成 Trigger Check，并把公开生命区的全部卡送入 Sideline。

当前 `LifeTriggerOrder` 的 Cancel 会发送空选择；服务端收到空选择后同样会完成整个 Trigger Check。因此，现有 Cancel 并不满足“只跳过当前所选 Trigger 卡”的规则。

## 权威规则

1. 生命伤害产生的卡先进入公开生命区，并创建权威的生命卡结算状态。
2. 攻击与生命伤害动画完成后，防守方看到“选择下一张生命卡”Panel。候选包含公开生命区内全部尚未处理的卡，不区分是否具有 Trigger。
3. 防守方每次必须选择且只能选择一张卡；初始选择 Panel 不提供整批 Cancel。
4. 选择无 Trigger 卡时，打开只有 Confirm 的确认 Panel。Confirm 后仅该卡进入 Sideline。
5. 选择 Trigger 卡时，打开该卡的 Trigger 发动确认：
   - Confirm：进入现有 Trigger 效果与目标选择流程。
   - Cancel：不发动该卡的 Trigger，仅将该卡送入 Sideline。
6. 当前卡处理完成后，系统重新显示剩余卡的选择 Panel。防守方可以自行决定 Trigger 卡与无 Trigger 卡的处理先后。
7. 公开生命区没有剩余卡后，才执行胜负检查并结束本次攻击。

## 状态与组件职责

### `TriggerCheckState`

继续作为整批生命伤害的权威结算状态，但语义扩展为“生命卡结算”，而不是只记录 Trigger 卡。它保存：

- 本次公开的生命卡；
- 尚未处理的生命卡；
- 当前正在处理的单张生命卡；
- 伤害来源玩家与受伤玩家。

当前卡必须写入权威状态或权威 EffectSession，确保断线重连后可以恢复到同一张卡，而不是重新选择或误处理其他卡。

### `UATriggerEngine`

`BeginTriggerCheck` 不再因没有 Trigger 而自动完成。只要公开生命区仍有未处理卡，就创建下一张卡的选择 session。

为减少协议变化，初始卡牌选择继续复用现有单卡选择命令通路；候选从“只有 Trigger 卡”改为“全部未处理生命卡”。选择完成后：

- 无 Trigger 卡进入强制确认 session；
- Trigger 卡进入可 Cancel 的发动确认 session；
- Trigger 的实际效果、目标选择、Get、Final、Color、Special 与 Raid 继续使用现有解析器。

单卡进入手牌、场上或 Sideline 后即视为处理完成，不得再次成为候选。

### EffectSession 与网络

单卡选择、Confirm 与 Cancel 都必须由服务端权威 session 驱动。优先复用现有声明式 `EffectSession`、`ChooseCardsCommand`、`ChooseOptionCommand` 与 `CancelOptionalChoiceCommand`，避免新增只服务于一个按钮的网络协议。

服务端必须校验：

- 操作者是本次受伤的防守方；
- session id 与当前 session 一致；
- 所选卡仍位于公开生命区且尚未处理；
- 无 Trigger 卡只能 Confirm，不能 Cancel；
- Trigger Cancel 只影响当前卡。

过期、重复或错误玩家发送的命令必须拒绝，且不得移动任何卡。

## UI 与动画顺序

完整呈现顺序为：

```text
攻击选择
→ 防守方决定阻挡
→ 未阻挡伤害
→ Attack 动画
→ LifeDamage 动画
→ 显示全部公开生命卡
→ 选择下一张生命卡 Panel
→ 单张 Confirm／Trigger Confirm-Cancel／Trigger 效果
→ 重复至全部处理完成
→ 结束攻击
```

初始选择 Panel 必须显示所有未处理公开生命卡。选择无 Trigger 卡后，确认 Panel 只能显示 Confirm。选择 Trigger 卡后，确认 Panel 显示 Confirm 与 Cancel，并明确 Cancel 只跳过当前卡。

`UABattlePresenter` 继续延迟首个生命卡 session，直到攻击与生命伤害动画完成。后续逐张 session 不需要重复攻击动画。

## 恢复与异常

- 断线重连：快照恢复全部未处理卡、当前卡及当前 session；不得自动送入 Sideline。
- Presenter 禁用或动画取消：立即呈现最新权威生命卡 session，不重播旧动画。
- 当前卡因合法 Trigger 效果进入手牌或场上：视为已处理，返回剩余卡选择。
- 当前卡在 session 完成前已不在公开生命区：拒绝旧命令，并根据最新快照恢复 UI。
- 生命归零：必须等全部公开生命卡逐张处理结束后再确认胜负，与现有 Trigger 结算时点一致。

## 测试范围

至少覆盖以下自动化场景：

1. 单张无 Trigger 卡在 Confirm 前保持公开，Confirm 后进入 Sideline。
2. 多张无 Trigger 卡逐张确认，确认一张不会移动其他卡。
3. Trigger 与无 Trigger 混合时，可以先处理任意一类。
4. Trigger Confirm 正常进入现有效果流程。
5. Trigger Cancel 只将当前卡送入 Sideline，并继续显示剩余卡。
6. 无 Trigger 确认 session 不允许 Cancel。
7. 非防守方、过期 session、重复命令均被拒绝且状态不变。
8. DTO 往返与重连能恢复当前卡、剩余卡和 session。
9. Panel 仍在 Attack 与 LifeDamage 动画完成后才出现。
10. 全部卡处理完后才进行胜负检查并结束攻击。

## 非目标

- 不修改攻击伤害数值、Impact、生命卡挑选或阻挡规则。
- 不为每张卡重复播放攻击动画。
- 不重新设计所有 EffectSession UI。
- 不允许攻击方代替防守方确认生命卡。
