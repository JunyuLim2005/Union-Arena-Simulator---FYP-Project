目标：做一个 Union Arena / UA 卡牌游戏的牌组构筑器 + 对战模拟原型 （类Yugioh Master Duel）

## 待实施：卡图完整自动发布

工作位置：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`

工作分支：`codex/remote-card-art`

计划更新 `Assets/Resources/UA-Cards/ua-crawler.py` 与 `download_images.py`。后者新增一个完整自动发布菜单选项，执行：

```text
抓取全部 UA 卡牌
→ 安全生成 ua_cards_cloud.json
→ 下载/更新卡图并生成 ua_cards_unity.json
→ 同步远程 Addressables 源内容并保护 .meta/GUID
→ Unity 构建 Windows + Android 内容
→ 本地严格验证
→ 要求输入 PUBLISH 二次确认
→ 发布到 JunyuLim2005/FYP-CardContent GitHub Release
→ 匿名下载复验
```

Release tag 每次由操作者手动输入，例如 `cards-v2026.09.01.1`。旧 tag 永远不能覆盖或复用。流程中不保存 GitHub Token，使用已经独立认证的 `gh`。任何一步失败都必须停止，不能发布不完整内容。

**当前状态：目标已确定但尚未实施。** 详细约束和下一步见 `handoff.md` 的“2026-08-26 待实施目标”章节。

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
