目标：做一个 Union Arena / UA 卡牌游戏的牌组构筑器 + 对战模拟原型 （类Yugioh Master Duel）

1.双玩家系统
现在核心还是玩家自己一侧。虽然有 opponent field area，但没有完整的对手牌库、手牌、生命、AP、回合、区域管理。

2.攻击/阻挡/伤害结算
已经有 OnAttack、OnBlock、DealDamage、LifeTrigger 这些枚举，但还缺真正的攻击宣言、选择阻挡、BP 比较、伤害打进生命、生命触发结算、胜负判断。

3.完整回合资源流程
现在 phase 有 Draw/Move/Main/Battle/End，但 AP 重置、回合玩家切换、起始步骤、结束步骤、每回合限制等还不完整。

4.效果系统的条件与费用
UAEffectRule 里已经定义了 Conditions、Costs、OncePerTurn、Optional、Priority，但执行器主要还在处理 targets/actions，很多“能不能发动、要不要支付、是否一回合一次”的规则没有真正裁决。

5.更多 Action 类型落地
[UAEffectAction.cs](C:/Users/Inori/Unity/FYP/Assets/Script/Battle/UA/UAEffectAction.cs) 定义了很多动作，比如 LookTopDeck、SearchFromTopDeck、PlayCardRested、DealDamage、RevealCard、ShuffleDeck，但执行器目前只实现了一部分。

6.数据质量和规则覆盖
ua_effect_rules.json 目前像是只写了少数卡的规则；卡牌数据里还看到一些乱码/编码问题。对模拟器来说，数据可靠性会直接影响出牌条件、触发器识别和效果显示。

7.测试与可验证性
有 TCGTestRunner 这种测试雏形，但更像手动 Debug。之后最好有一些固定场景测试：抽牌、出牌扣 AP、Raid、OnPlay 抽弃、BP 修改、移动限制、攻击伤害等。