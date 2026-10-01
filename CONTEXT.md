# Union Arena 对局

本上下文描述 Union Arena 对局中卡牌区域与生命伤害结算使用的统一语言。

## Language

**生命区（Life）**：
玩家尚未承受的生命卡所在的隐藏区域。
_Avoid_: 血库

**公开生命区（Revealed Life）**：
生命伤害公开后的临时区域；卡牌会留在这里，直到防守方逐张完成生命卡结算。
_Avoid_: 已结算生命、Sideline

**生命卡结算（Life Card Resolution）**：
防守方从公开生命区选择一张卡，并完成该卡的 Trigger 发动或送入 Sideline 的过程。
_Avoid_: Trigger 排序

**Trigger 发动（Trigger Activation）**：
防守方确认使用所选生命卡的 Trigger 效果；Cancel 表示只放弃当前所选卡的 Trigger。
_Avoid_: 自动 Trigger

**Sideline**：
已离开当前对局区域、且未进入手牌或场上的公开卡牌区域。
_Avoid_: 公开生命区

**防守方（Defending Player）**：
本次攻击中承受生命伤害，并拥有生命卡结算决定权的玩家。
_Avoid_: 当前回合玩家
