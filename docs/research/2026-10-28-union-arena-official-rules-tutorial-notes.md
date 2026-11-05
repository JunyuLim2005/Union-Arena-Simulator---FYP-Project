# UNION ARENA 官方规则与新手互动教程研究笔记

- 核对日期：2026-10-28。
- 用途：为现有 Unity 项目的新手教程提供规则事实、教学拆分依据和现有入口映射。
- 范围：规则研究及只读入口检查；未修改生产代码、未执行规则合规审查、未运行游戏验证，也未提交 Git。
- 证据：本次直接读取官方网页及官方 PDF，PDF 为图片页，已渲染查看相关正文；没有用 wiki、论坛或二手攻略作规则依据。旧项目研究文档仅用于定位问题，重要规则重新回到官方来源核对。
- 适用基线：项目使用日本／亚洲 EVA 卡牌与现有英文 UI，教程规则说明建议以日文／亚洲英文为基线，英文名称可兼列北美对照。以下教程步骤属于研究建议，不是官方教学 App 的逐屏复刻。

## 1. 主要官方来源与版本

本笔记使用 **7 份主要官方来源**：3 个区域规则索引、3 份规则手册、1 组日文规则 Q&A。下文单条 Q&A URL 属于同一组来源，不重复计为主要来源。

| 编号 | 官方页面／文档及 URL | 本次确认的版本／定位 |
|---|---|---|
| S1 | [日本官网「ルール」](https://www.unionarena-tcg.com/jp/rules/) | 「オフィシャルルールマニュアル」标注 2023.08.18 更新；页面另列 2026.10.23 更新的 Floor Rules，不能把后者日期当成玩法手册更新日期。 |
| S2 | [日本官方规则手册](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818) | 17 个 PDF 页面；正文页码 01–15，前有封面及目录。因此正文 p.5 对应 PDF 第 7 页。 |
| S3 | [亚洲英文官网「RULES」](https://www.unionarena-tcg.com/en/rules/) | 「Official Rule Manual」标注 November 22, 2023；有官方基础规则视频入口。 |
| S4 | [亚洲英文 Official Rule Manual](https://www.unionarena-tcg.com/en/pdf/rule_manual.pdf?v112223) | 2023-11-22 版本，17 个 PDF 页面；正文 p.4「Your Field」、p.5「Game Setup」等。 |
| S5 | [北美官网「RULES」](https://www.unionarena-tcg.com/na/rules/) | 「Official Rule Manual」标注 August 30, 2024；Tournament Rules Manual 是另一份文档，不能混用日期。 |
| S6 | [北美 Official Rule Manual](https://www.unionarena-tcg.com/na/pdf/rule_manual.pdf?v20240830) | 2024-08-30 版本，18 个 PDF 页面；本次用其正文 p.4、p.5 及相关页交叉核对术语、准备流程。 |
| S7 | [日本官方「ルール」Q&A 全部结果](https://www.unionarena-tcg.com/jp/faq/list.php?type=0) | 本次返回 114 项；Q4–Q80 等基础条目多为 2023.03.17，Q75 为 2023.03.23；Q81、Q91 已更新至 2025.09.17，Q1875 为 2025.12.12。引用时以具体条目日期为准。 |

本次在这三个规则索引中没有找到独立标题为「综合规则／Comprehensive Rules」的统一版本文件。因此不能声称已查阅某份未找到的综合规则；复杂裁定以官方手册和官方 Q&A 为证据，未涵盖者列为待确认。

### 1.1 版本差异必须在教程术语中说明

| 事项 | 日本／亚洲英文 | 北美英文 | 对教程的含义 |
|---|---|---|---|
| 起手重抽操作 | 原 7 张暂放旁边，从剩余牌组抽新 7 张，再把原手牌加回并洗牌。日文 S2 p.5、亚洲 S4 p.5。 | 原手牌放到牌组底，抽新 7 张，再洗牌。S6 p.5。 | 完整 50 张牌组下，两种流程都不会立即重抽原 7 张，结果等价；教学动画和文字应明确选择区域版本。当前项目顺序接近日文／亚洲版。 |
| 场地牌 | フィールド／Field | Site | 项目类型为 `Field`；首见可写「场地牌（Field；北美：Site）」。S2/S4/S6 p.4、相关卡牌说明。 |
| 退场区 | 場外／Outside Area | Sideline | 项目英文界面和 `CONTEXT.md` 使用 Sideline；不能据字面把它与 Remove 合并。S2/S4/S6 p.4。 |
| 移除区 | リムーブエリア／Remove Area | Removal Area | 中文统一「移除区」，英文以现有 UI 为准。S2/S4/S6 p.4。 |

其他已核对的基础流程没有发现本笔记所涉的实质差异；这不等于逐条证明三个版本的全部规则完全一致。

## 2. 教程必须准确表达的规则事实

### 2.1 胜利条件、牌组、起始设置与重抽

| 规则事实 | 官方依据（章节／条目） | 教程可见重点 |
|---|---|---|
| 对手生命区变为 0，或对手牌组为空而不能在 Start Phase 进行正常抽牌时，自己获胜。 | [S2 p.5「ゲームの勝利条件」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=7)；[Q11「勝利条件」](https://www.unionarena-tcg.com/jp/faq/list.php?number=11)。 | 主目标先讲「让对方生命归零」；牌组耗尽可放进规则帮助。 |
| 伤害中的生命归零，要等 Trigger Check 已发动效果全部处理后才检查败北；Final 可以挽回生命。 | [Q12「勝利条件」](https://www.unionarena-tcg.com/jp/faq/list.php?number=12)，2023.03.17。 | 最后一张生命翻开时不要立即显示胜利。 |
| Start Phase 之外抽不到牌本身不构成这一败北条件；普通卡牌效果使自己生命归零也会败北。 | [Q13](https://www.unionarena-tcg.com/jp/faq/list.php?number=13)、[Q14](https://www.unionarena-tcg.com/jp/faq/list.php?number=14)「勝利条件」。 | 不能教成「任何一次抽不到牌立即败北」。 |
| 主牌组恰好 50 张，另备 3 张 AP；同作品代码，通常同卡号最多 4 张。不同编号的同名卡分别计数。 | [S2 p.5「デッキについて」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=7)；[Q4](https://www.unionarena-tcg.com/jp/faq/list.php?number=4)、[Q5](https://www.unionarena-tcg.com/jp/faq/list.php?number=5)、[Q6](https://www.unionarena-tcg.com/jp/faq/list.php?number=6)「デッキ作成」。 | 首课直接提供合法预组；构筑详情可另页查看。 |
| SPECIAL、COLOR、FINAL 各类别在全牌组合计最多 4 张；可同时 4+4+4。可混色，但仍须满足使用时对应能源条件。 | [S2 p.5「デッキについて」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=7)；[Q7](https://www.unionarena-tcg.com/jp/faq/list.php?number=7)、[Q8](https://www.unionarena-tcg.com/jp/faq/list.php?number=8)。 | 这是基础构筑规则，不能替代具体环境的官方禁限卡表。 |
| 洗牌，确定先后攻，各抽 7 张；双方依序决定是否一次全手重抽；之后各将牌组顶 7 张不查看地放入生命区，先攻开始。 | [S2 p.5「ゲームの準備」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=7)；亚洲 [S4 p.5](https://www.unionarena-tcg.com/en/pdf/rule_manual.pdf?v112223#page=7)。 | 生命设置在重抽之后；不要让玩家查看未公开生命身份。 |
| 猜拳等决定的胜者可选择先攻或后攻，不是胜者强制先攻。 | [Q10「ゲームの準備」](https://www.unionarena-tcg.com/jp/faq/list.php?number=10)。 | 固定教程可指定玩家先攻，但要标注这是教学场景设置。 |
| 每人最多一次全手重抽；先攻先决定，后攻后决定；不能只换部分牌。具体手牌放置操作见上方区域差异。 | [S2 p.5](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=7)、[S4 p.5](https://www.unionarena-tcg.com/en/pdf/rule_manual.pdf?v112223#page=7)、[S6 p.5](https://www.unionarena-tcg.com/na/pdf/rule_manual.pdf?v20240830#page=7)「准备／Mulligan」。 | 用 `Keep`／`Redraw` 演示一次，不教成每回合可重抽。 |

### 2.2 场区、AP 与能源

| 规则事实 | 官方依据（章节／条目） | 教程可见重点 |
|---|---|---|
| 前线最多 4 名角色；能源线最多 4 张角色／场地的任意组合；前线与能源线合称「场」。场地不能放在前线。 | [S2 p.4「自分の場について」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=6)。 | 一次高亮一个场区，先让玩家识别位置再操作。 |
| Active 是竖置，Rest 是横置；通常登场的角色与场地为 Rest。攻击／阻挡须由 Active 角色进行，并将其 Rest。 | [S2 p.6「アクティブとレスト」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=8)。 | 展示旋转前后及可操作状态，不用其他游戏的「召唤失调」概念代替。 |
| 只有能源线上的发生产生能源满足所需能源；Rest 的能源牌也持续发生产生能源；使用卡牌不会消耗它。 | [S2 p.4、p.9](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=11)；[Q25](https://www.unionarena-tcg.com/jp/faq/list.php?number=25)、[Q26](https://www.unionarena-tcg.com/jp/faq/list.php?number=26)「メインフェイズ」。 | 必须单独练习「能源是门槛，AP 才支付」；不要因能源牌横置而把其能源清零。 |
| 所需能源的颜色和数量都须满足；先确认能源，再支付 AP，再使用卡牌并处理效果。登场后能源减少不使已登场卡自动离场。 | [Q27](https://www.unionarena-tcg.com/jp/faq/list.php?number=27)、[Q28](https://www.unionarena-tcg.com/jp/faq/list.php?number=28)、[Q29](https://www.unionarena-tcg.com/jp/faq/list.php?number=29)「メインフェイズ」。 | 给出一张能源满足、AP 足够的合法牌；让玩家看到支付后能源不变、可用 AP 减少。 |
| 支付 1 AP 即将一张 Active AP 卡 Rest；AP 区最多 3 张。每回合开始补足数量：先攻第 1/2/3 回合为 1/2/3；后攻为 2/2/3，之后均 3。 | [S2 p.8「スタートフェイズ」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=10)，AP 支付见 p.9。 | 使用对照表或第二回合再解释成长；不要把后攻教成每个回合都多 1 AP。 |
| 回合开始激活自己的角色、场地、AP；回合结束激活角色与场地，AP 不在 End 激活。 | [S2 p.8、p.13](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=15)；[Q39「エンドフェイズ」](https://www.unionarena-tcg.com/jp/faq/list.php?number=39)。 | 对手回合能阻挡来自 End 的角色激活；AP 恢复留到自己下回合。 |

### 2.3 官方回合顺序与先后攻差异

官方每个回合依次为 **Start → Movement → Main → Attack → End**；不是每个回合包含项目开局重抽用的那种 `Start`。来源：[S2 p.7「ゲームの流れ」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=9)。

1. **Start Phase**：终止「直到自己下回合开始」的效果；激活自己的 Rest 卡；按回合数补足 AP；正常抽 1 张（先攻第一回合跳过）；可每回合一次支付 1 AP 再抽 1 张。先攻第一回合也可 Extra Draw，牌组为空不能选择 Extra Draw。[S2 p.8](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=10)，[Q15](https://www.unionarena-tcg.com/jp/faq/list.php?number=15)、[Q16](https://www.unionarena-tcg.com/jp/faq/list.php?number=16)、[Q17](https://www.unionarena-tcg.com/jp/faq/list.php?number=17)。
2. **Movement Phase**：可选择任意数量角色从能源线移到前线；选择后同时移动。通常不能从前线回能源线，`Step／ステップ` 是例外；场地不能移动。目标线满时按规则先把相应数量旧牌置于移除区；Step 到已满能源线另有与角色换线的处理。[S2 p.8](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=10)，[Q19](https://www.unionarena-tcg.com/jp/faq/list.php?number=19)、[Q20](https://www.unionarena-tcg.com/jp/faq/list.php?number=20)、[Q63](https://www.unionarena-tcg.com/jp/faq/list.php?number=63)、[Q64](https://www.unionarena-tcg.com/jp/faq/list.php?number=64)。
3. **Main Phase**：按任意顺序、任意次数使用手牌角色、Raid、场地、事件，以及合法的 `[Activate: Main]／[起動メイン]`；每次须满足相应条件与费用。角色通常可登场到前线或能源线，场地仅能源线；事件结算后进入场外／Sideline。[S2 p.9–11](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=11)，[Q21](https://www.unionarena-tcg.com/jp/faq/list.php?number=21)、[Q30](https://www.unionarena-tcg.com/jp/faq/list.php?number=30)。
4. **Attack Phase**：逐次以 Active 前线角色攻击；一次攻击完整处理后才进行下一次。攻击不支付 AP；此阶段不能从手牌使用卡牌。[S2 p.7、p.11–12](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=13)。
5. **End Phase**：处理结束阶段开始时的效果；激活自己的角色和场地（不激活 AP）；若手牌 9 张以上则保留 8 张，其余置于移除区；终止「本回合中」效果；交给对手。其他时点超过 8 张不要求立即处理。[S2 p.13](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=15)，[Q40](https://www.unionarena-tcg.com/jp/faq/list.php?number=40)。

先后攻的基础差异是首回合正常抽牌与 AP 成长表。已查相关手册页没有写一条独立的「先攻首回合一律禁止攻击」规则；通常登场 Rest 导致无法攻击，应按实际 Active 状态和卡牌效果教学，不额外编造禁令。

### 2.4 登场、满线替换、退场与 Remove

- 满线仍可登场：该线已有 4 张时先选择该线一张置于移除区，再登场；未满线不能为了空位任意移除。满能源线替换时，判定登场能源可参照将被移除卡原先产生的能源。[S2 p.9](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=11)，[Q22](https://www.unionarena-tcg.com/jp/faq/list.php?number=22)、[Q24](https://www.unionarena-tcg.com/jp/faq/list.php?number=24)。
- 「退场」是因退场效果、BP 被效果降至 0 以下或战斗等使场上卡进入场外；直接写「放入场外」及移至手牌、移除区等不自动视为退场。因此移除不发动 `[When Sidelined]／[退場時]`。[S2 p.13「退場について」](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=15)，[Q94](https://www.unionarena-tcg.com/jp/faq/list.php?number=94)、[Q105](https://www.unionarena-tcg.com/jp/faq/list.php?number=105)。
- 场外／Sideline 与移除区都公开，但用途不同。场外承接退场卡、使用后的事件等；移除区承接明确指定放入该区的卡，基本上不能再用于对局。结束手牌超限与满线替换进入移除区。[S2 p.4、p.13](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=6)，英文对照 [S6 p.4](https://www.unionarena-tcg.com/na/pdf/rule_manual.pdf?v20240830#page=6)。

### 2.5 攻击、阻挡、BP、伤害与 Impact

1. 攻击方选 Active 前线角色，将其 Rest，通常攻击对方玩家；处理攻击时效果。具有 `Snipe／狙い撃ち` 时可按关键词攻击对方前线角色，这不是普通阻挡。[S2 p.11、p.14](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=13)。
2. 防守方可选一名自己的 Active 前线角色，Rest 后阻挡，处理相应阻挡时效果；不阻挡则攻击到玩家。[S2 p.11](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=13)。
3. 攻击角色 BP ≥ 防守角色 BP 时，攻击者胜，防守者退场；BP 相等也是攻击者胜。攻击者 BP 更低时防守者胜，**双方都不因这次战斗退场**。战斗不会把 BP 当生命值逐次扣减。[S2 p.12](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=14)，[Q33](https://www.unionarena-tcg.com/jp/faq/list.php?number=33)、[Q34](https://www.unionarena-tcg.com/jp/faq/list.php?number=34)。
4. 直接攻击玩家通常造成 1 点伤害；`Damage (2)／ダメージ2` 把直接伤害改成 2。[S2 p.12、p.14](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=14)。
5. `Impact (n)／インパクト(n)` 在角色**作为攻击者赢得角色战斗**时给对方 n 点伤害；不是直接命中时附加 n。兼有 Damage 2 与 Impact 1，角色战斗获胜仍只按 Impact 1；直接命中不发动 Impact。[S2 p.14](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=16)，[Q71](https://www.unionarena-tcg.com/jp/faq/list.php?number=71)、[Q75](https://www.unionarena-tcg.com/jp/faq/list.php?number=75)。
6. 基础顺序是败北角色退场 → 退场引发效果 → 战斗获胜类效果（如 Impact）。`Nullify Impact／インパクト無効` 使与其战斗的角色在这场战斗中失去 Impact。[Q74](https://www.unionarena-tcg.com/jp/faq/list.php?number=74)、[Q77](https://www.unionarena-tcg.com/jp/faq/list.php?number=77)、[Q78](https://www.unionarena-tcg.com/jp/faq/list.php?number=78)。复杂 EVA 退场／攻击结束连带效果不宜塞进第一课，需另行按具体卡牌核对。
7. `Double Block／2回ブロック` 在本回合第一次阻挡、Rest 后立即重新 Active；这发生在战斗前，若随后败北仍会退场。[S2 p.14](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=16)，[Q79](https://www.unionarena-tcg.com/jp/faq/list.php?number=79)、[Q80](https://www.unionarena-tcg.com/jp/faq/list.php?number=80)。

### 2.6 生命伤害与 Trigger

- 造成伤害的对手指定相应数量生命卡，受伤玩家将它们同时公开做 Trigger Check。不要把「受伤玩家处理 Trigger」误教成「受伤玩家选择挨打的生命牌」。[S2 p.12](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=14)，[Q73](https://www.unionarena-tcg.com/jp/faq/list.php?number=73)。
- 一般 Trigger 可选择发动，也可不发动直接置于场外。发动后按该卡印刷 Trigger 文本处理，再移至规定区域；不能把每种图标硬编码为唯一通用效果。[S2 p.12](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=14)，[Q3](https://www.unionarena-tcg.com/jp/faq/list.php?number=3)、[Q99](https://www.unionarena-tcg.com/jp/faq/list.php?number=99)。
- 多张伤害先同时翻开，受伤玩家选择处理顺序；无 Trigger 牌置于场外的处理顺序也可安排。不能教成每打 1 点才翻一张、处理后再翻下一张。[Q35](https://www.unionarena-tcg.com/jp/faq/list.php?number=35)、[Q73](https://www.unionarena-tcg.com/jp/faq/list.php?number=73)。
- Trigger 本身只发动 Trigger 区效果；若其效果使角色登场，则该登场产生的 `[When Played]／[登場時]` 会发生，且仍在 Trigger Check 中。[Q37](https://www.unionarena-tcg.com/jp/faq/list.php?number=37)、[Q38](https://www.unionarena-tcg.com/jp/faq/list.php?number=38)。
- Final 的救命处理及所有已发动连带效果完成后，再检查生命归零。只剩 1 生命承受 Damage 2 时只检查那一张；若 Final 补回生命，不会继续再扣新补的那张。[Q12](https://www.unionarena-tcg.com/jp/faq/list.php?number=12)、[Q36](https://www.unionarena-tcg.com/jp/faq/list.php?number=36)、[Q72](https://www.unionarena-tcg.com/jp/faq/list.php?number=72)。
- 普通效果把生命牌移入场外不等于伤害，不自动触发 Trigger。[Q95](https://www.unionarena-tcg.com/jp/faq/list.php?number=95)。

建议第一堂只用一张简单 Trigger 演示「伤害 → 公开 → 自己选择是否发动 → 正确去向」；多张顺序、Final 和 Raid Trigger 分开做后续练习。旧 `2026-09-08-union-arena-trigger-rules.md` 摘要首条对生命指定方有歧义，应以上述本次核对的 S2 p.12 原文为教学依据。

### 2.7 Raid 与 Raid Trigger

- 执行 Raid 是将有 Raid 的卡叠在其指定名称／特征、且不持有 Raid 的角色上；可在前线或能源线的合法角色上进行，不能在已经 Raid 的叠牌上再次 Raid。[S2 p.9](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=11)，[Q41](https://www.unionarena-tcg.com/jp/faq/list.php?number=41)、[Q46](https://www.unionarena-tcg.com/jp/faq/list.php?number=46)、[Q52](https://www.unionarena-tcg.com/jp/faq/list.php?number=52)、[Q53](https://www.unionarena-tcg.com/jp/faq/list.php?number=53)。
- 从手牌正常 Raid 仍确认所需能源并支付 AP。叠上后原卡效果及其所受效果失效；若 Rest 则 Active；若在能源线可选择移到前线；之后处理新卡登场时效果。激活是强制，移前线是可选。[S2 p.9–10](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=12)，[Q44](https://www.unionarena-tcg.com/jp/faq/list.php?number=44)、[Q47](https://www.unionarena-tcg.com/jp/faq/list.php?number=47)、[Q48](https://www.unionarena-tcg.com/jp/faq/list.php?number=48)、[Q49](https://www.unionarena-tcg.com/jp/faq/list.php?number=49)。
- 有 Raid 的卡可以不 Raid、正常登场，但 Raid 框包围的效果失去；普通写「登场」的效果不自动允许 Raid。[Q51](https://www.unionarena-tcg.com/jp/faq/list.php?number=51)、[Q103](https://www.unionarena-tcg.com/jp/faq/list.php?number=103)。
- 普通 Raid Trigger 可将该卡加入手牌，或在满足所需能源且有合法元卡时 Raid；不支付 AP。Trigger 本身一般可不发动。[Q56](https://www.unionarena-tcg.com/jp/faq/list.php?number=56)、[Q57](https://www.unionarena-tcg.com/jp/faq/list.php?number=57)。具体卡牌另有强制或特殊条件时须按印刷文本／个别裁定。
- 叠牌整体离场时通常顶卡去指定目的地，下面的元卡进入场外；下面的卡不视为退场。即使顶卡去移除区，元卡也通常进场外，不跟着进移除区。[S2 p.13](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=15)，[Q60](https://www.unionarena-tcg.com/jp/faq/list.php?number=60)、[Q61](https://www.unionarena-tcg.com/jp/faq/list.php?number=61)、[Q62](https://www.unionarena-tcg.com/jp/faq/list.php?number=62)。

## 3. 官方教学顺序及适合拆分的互动节点

官方日文规则页将「基础规则视频 → Teaching App → 详细规则手册 → Q&A」并列提供：[S1「ルール」](https://www.unionarena-tcg.com/jp/rules/)。其中视频链接为 [官方嵌入视频](https://www.youtube.com/watch?v=BtREEwJ6vis)，亚洲英文对应 [官方嵌入视频](https://www.youtube.com/watch?v=kegrZXbwxWU)；本次没有观看完整视频或安装 App，故不声称获得其内部教学关卡顺序。

**能直接核实的官方教学顺序来自 S2 目录与正文**：游戏概览／四种卡 → 场区 → 牌组／准备／胜利 → Active 与 Rest → 回合总览 → 各阶段 → 关键词 → 术语。[S2 目录](https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818#page=2)。

以下是对这个顺序的互动化建议，保留正式规则；使用固定牌序或预设局面时，界面应明确为「教学场景」。每步以规则层确认后的状态变化判定通过，不能仅以「点过按钮」通过。

| 建议顺序 | 玩家完成的一个动作／观察 | 可验证的学习结果 | 依据 |
|---|---|---|---|
| 1. 目标与桌面 | 点选自己的生命、手牌、前线、能源线、AP；知道减少对方生命是主目标。 | 能区分前线／能源线，理解生命牌仍隐藏。 | S2 p.4–5。 |
| 2. 开局与全手重抽 | 在 7 张起手牌中选择 Keep 或 Redraw。 | 全手一次重抽；完成后放 7 生命，进入第一回合。 | S2 p.5。 |
| 3. AP 与额外抽牌 | 观察首回合 AP 与正常抽牌，再决定是否花 1 AP Extra Draw。 | 看懂先攻首回合不正常抽牌、仍可额外抽；知道 AP 会减少。 | S2 p.8，Q15–17。 |
| 4. 第一张能源角色 | Main 将一张合法低能源角色放入能源线。 | 卡以 Rest 登场；能源增加、AP 减少；Rest 仍产生能源。 | S2 p.9，Q25–29。 |
| 5. 用已有能源再登场 | 用满足门槛的第二张角色到前线或能源线。 | 能源没有因第一张牌被消费；识别所需能源与 AP 是两个字段。 | S2 p.9，Q26、Q28。 |
| 6. 结束与对手回合 | 结束回合，观察自己的角色激活与 AP 保持原状。 | 理解此时角色可以准备阻挡，对手回合不是完全不能操作。 | S2 p.13，Q39。 |
| 7. 移动到前线 | 下个自己的 Movement 将能源线角色移前线。 | 只计能源线能源，因此移走后能源门槛会变化；普通角色不能反向移。 | S2 p.4、p.8，Q19–20。 |
| 8. 无阻挡攻击 | 用 Active 前线角色攻击；指定生命牌背；看到对方处理公开生命。 | 攻击使角色 Rest、无需 AP；生命指定者和 Trigger 处理者不同。 | S2 p.11–12。 |
| 9. 阻挡与 BP | 轮到玩家防守时选择阻挡者；另给一次同 BP／较高 BP 示例。 | 同 BP 攻击方胜；攻击者 BP 低时不会因该战斗退场。 | Q33–34。 |
| 10. 一张 Trigger | 自己受伤后，对公开生命选择发动或放弃，完成目标选择。 | 明白受伤也可能得到回应机会，不把所有效果当自动。 | S2 p.12，Q99。 |
| 11. Raid | 在合法元卡上 Raid，决定能源线是否移前线。 | 新顶卡激活、叠牌计为一张；区分正常登场与 Raid。 | S2 p.9–10，Q44–55。 |
| 12. Impact 与终局 | 以有 Impact 的角色赢得角色战斗；最后生命用 Final 示例说明延后判负。 | Impact 与直接伤害不同；所有 Trigger 处理后才出现赛果。 | Q71、Q75、Q12、Q36。 |

这些行是可拆分的教学节点，不要求全在先攻第一个回合完成。先攻首回合只有 1 AP：若 Extra Draw 选 Yes，通常就没有 AP 再正常使用消耗 1 AP 的牌；希望当回合演示登场时应引导选 No，额外抽牌另作短练习。第二次登场与移动练习应安排在后续回合或明确的预设局面，不能暗中增加首回合 AP。

手牌超限、满线替换／Remove、Step、Double Block、多张生命同时公开、Raid Trigger 和复杂卡牌效果适合做可选的进阶短练习；首个完整回合不需要同时引入这些例外。Move 在 Main 之前，首回合没有角色可移动时可说明后直接通过；移动练习必须安排在后续回合或明确的预设局面。

## 4. 现有项目的只读映射

以下路径均相对项目根目录 `C:/Users/Inori/Unity/FYP`。这里只确认可定位的现有文档、类型及输入入口，不表示已经验证所有官方规则均由实现覆盖，也不评价生产实现正确性。

| 现有入口／文件 | 已读到的职责或公开入口 | 教程研究可用映射 |
|---|---|---|
| `phase.md` | 中文对局步骤、待决定／效果会话、攻击内部步骤、结束与换手。 | 可用作「在本游戏中怎样操作」的现有参考，须配合下方命名映射；不能当成官方来源。 |
| `CONTEXT.md` | 生命区、公开生命区、生命卡结算、Trigger 发动、Sideline、防守方等领域语言。 | 教程应沿用「公开生命区」与「生命卡结算」，避免把未处理的公开生命叫 Sideline。 |
| `docs/research/2026-08-02-union-arena-official-rules.md`、`2026-09-08-union-arena-trigger-rules.md`、`2026-09-16-union-arena-card-usage-restrictions.md` | 已有官方来源索引与专题笔记。 | 可做延伸阅读；本次对版本／生命指定方等重新核实的结论优先用于新文案。 |
| `Assets/Script/UI/UAMainMenuUI.cs` | `Play` 进入 `UA Network Bootstrap`，另有 Online Battle、Deck Builder、Settings、Exit。 | 本次读取未发现教程入口；不能把现有 Play 描述成已存在的单人教学。 |
| `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs` | 7 起手／7 生命，依序 Mulligan；`RequiredAp`；重抽先发新 7 张再把原手牌洗回。 | 开局、重抽、AP 成长可定位；当前 PlayerId 0 被设为先行动方，不能由此推出完整官方猜拳选择流程已实现。 |
| `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs` | `BeginTurn`、`DecideExtraDraw`、`Advance`／`AdvanceTo`、手牌上限、结束结算。 | 每个教学阶段应在其实际待决定解除后推进；Extra Draw 是独立决定。 |
| `Assets/Script/Network/Domain/Engine/UAEnergyCalculator.cs`、`UAPaymentValidator.cs`、`UAPlayEngine.cs` | 能源计算／支付校验；`TryPlayCharacter`、`TryPlayField`、`TryPlayEvent`、`TryRaid`、`TryMove`。 | 对应登场、能源与 AP、Raid、移动、满线替换练习的规则层入口。 |
| `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`、`UATriggerEngine.cs`、`UAAttackEndEngine.cs` | 宣言、阻挡选择、战斗、生命选择、Trigger、攻击结束等处理。 | 对应攻击／防守／伤害章节；一次攻击结束与整个 Attack Phase 结束必须分开教。 |
| `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs` | `RequestInitialization`、`RequestExtraDraw`、`RequestPlayCharacter`、`RequestRaid`、`RequestMove`、`RequestSelectPhase`、`RequestAttack`、`RequestBlock`、`RequestPassBlock`、生命／Trigger／效果选择等。 | 现有操作经命令边界进入规则层；教程若复用战斗操作，应以接受后的状态为完成依据。 |
| `Assets/Script/Network/Presentation/UABattlePresenter.cs` | 己方／对手场区、AP 文本、阶段／待处理状态、Mulligan、Extra Draw、阻挡、生命选择提示和赛果展示。 | 有实际 UI 对象可定位；教学提示可围绕这些既有动作解释，不需要把调试状态名当玩家术语。 |
| `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs` | 卡牌／选项／顺序选择、提交／取消；Raid 与 Attack End 的专门呈现。 | Trigger 与卡牌效果练习可在对应拥有者会话中暂停；不能让教学推进跳过未结清会话。 |
| `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`、`UAFieldCardActionMenu.cs` | 可操作牌轮廓与场上操作菜单入口。 | 可提示「当前为什么这张能操作」；提示应与实际合法性一致。 |
| `Assets/Script/Network/Presentation/UAInMemoryMatchHost.cs` | 单进程权威适配器，仍通过 `MatchCommand`；包含既有自动 Smoke 路径。 | 提供不经真实网络的规则与呈现接缝；不代表现有教学场景、自动对手或教程存档已经存在。 |
| `Assets/Script/Network/Domain/Decks/DeckValidator.cs` | 50 张、同卡号数量、作品码、特殊 Trigger、限制卡政策。 | 预设教程牌组宜复用现有合法牌组验证；这里仍有 EVA 范围限定，不能宣传成覆盖全部作品的教学验证器。 |

### 4.1 官方名称与项目阶段名称的必要映射

| 官方概念 | 目前项目中的对应 | 教程应该如何说 |
|---|---|---|
| 开局准备、一次 Mulligan | `Start`，只发生一次 | 「开局准备／起手重抽」，注明这是本游戏当前阶段栏的 Start。 |
| 每回合 Start Phase 的刷新、AP、正常抽牌、Extra Draw | `Draw` 与 `BeginTurn` | 「回合开始（本游戏显示 Draw）」；不要说官方 Start 每局只发生一次。 |
| Movement | `Move` | 「移动阶段（Move）」；不是任意时点都可拖动换线。 |
| Main／Attack／End | 对应同名阶段 | 说明界面确认和真正结算时点；项目 End 停留与推进结算的操作属于软件流程。 |
| 一次攻击结束 | `AttackStep.AttackEnd`，仍处 Attack | 「这次攻击结束效果」；不能叫「结束攻击阶段」。 |
| 官方场外 | 项目状态／代码中可见 `Outside`，玩家术语使用 Sideline | 按现有界面统一「Sideline／退场区」，并与 `Remove` 区别。 |

项目 `phase.md` 还描述了生命牌背预选、阻挡 Yes/No、Impact 选择调整及阶段确认等具体软件交互。官方基础手册按「攻击 → 阻挡 → 结算伤害／Trigger」说明，**并未规定本项目所有预选窗口和确认按钮**；教程应将它们表述为本游戏的操作方式，避免宣称是纸牌官方规定的额外阶段。

## 5. 尚不能确认／实现前仍须核实

1. **官方 Teaching App 的逐屏顺序与完整视频口播**：只核实官方入口与手册目录，未安装 App 或完整播放视频。因此第 3 节是基于官方手册的拆分建议。
2. **独立综合规则文档与所有新规则变化的穷尽性**：三个区域规则页未提供本次可识别的独立综合规则版本；没有逐项遍历全部裁定变更新闻，不能以此宣称覆盖 2026 年所有新关键词及特殊卡牌。
3. **教学牌组的具体卡号与完整覆盖**：未选择实际教学牌表、未运行 Unity 或对照每张 EVA 效果；尤其复杂退场／攻击结束时序、特殊强制 Raid Trigger 仍需对应卡牌文本及个别 Q&A。这里没有对生产代码做规则审计。
4. **终局极端情况**：同时败北、双方特殊效果同时达成胜利等，未在本次已读基础章节找到足够完整的通用处理依据；不可自行补成官方规则。
5. **当前菜单的可玩单人教程能力**：未发现已有帮助／教程控制器；`UAInMemoryMatchHost` 是可定位接缝，尚不能据此确认自动对手、场景注入、教学重试、进度保存或全流程离线教学已经可用。
6. **赛事合法性**：本报告记录基础构筑规则；没有把 2026-10-28 的每张官方禁限卡表逐项套入预设牌组。若教程使用完整牌组，应另用对应地区和当期限制表确认。

## 6. 本次研究验证记录

- 官方三个规则索引与日文规则 Q&A 成功获取；三份官方 PDF 成功下载到系统临时目录，只作为读取材料。
- 直接查看了日文手册目录及正文 p.4–15 的相关页，并以亚洲／北美英文 p.4–5 等页交叉核对区域术语、准备与重抽差异。
- 项目检查为只读文件读取与关键词定位；没有运行游戏、没有声称通过任何运行时测试。
- 研究产物仅为本 Markdown；没有生产代码修改或 Git 提交。
