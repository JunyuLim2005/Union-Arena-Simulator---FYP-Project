# UNION ARENA 官方对战规则研究（EVA Red 测试范围）

- 研究日期：2026-08-02
- 目的：为 Unity 联机版的 Host 权威规则引擎提供可实现、可验证的比赛流程基线。
- 来源原则：仅使用 BANDAI/UNION ARENA 官方网站、官方规则 PDF、官方卡表和官方 Q&A。
- 术语：本文用“休息/横置（resting）”“激活/竖置（active）”“退场区（sideline）”“移除区（removal area）”。项目 UI 可再统一译名，但规则状态不可合并。

## 1. 版本与适用范围

本报告以 [U.S./Canada Official Rule Manual（2024-08-30 更新）](https://www.unionarena-tcg.com/na/pdf/rule_manual.pdf?v20240830) 为基础比赛流程。该手册共 18 个 PDF 页面（封面、目录及正文编号 1-16），官方 [Rules 页面](https://www.unionarena-tcg.com/na/rules/) 明示更新日为 2024-08-30；规则 Q&A 的基础条目更新时间为 2024-08-09。牌组限制另由 [Tournament Rules Manual（2025-05-19/规则页标示 2025-05-22）](https://www.unionarena-tcg.com/na/pdf/tournament_rules_manual.pdf) 及当前官方限制页补充。

EVA Red 使用日本/亚洲编号 `UA44BT`、`UA44ST`、`UAPR`，其卡牌晚于上述英文基础手册。因此，具体卡牌文本与新关键词以日本官方 [UA44BT Q&A（主要更新 2025-09-26，追加 2025-10-24）](https://www.unionarena-tcg.com/jp/faq/list.php?series=UA44BT) 和官方卡表为准。若通用手册与卡牌文本冲突，应遵循“卡牌具体文本/最新官方裁定优先”的实现原则，并把裁定版本保存在测试数据中。

## 2. 牌组构成

标准构筑要求（官方规则手册正文第 5 页；[官方基础 Q&A Q4-Q8，2024-08-09](https://www.unionarena-tcg.com/na/faq/list.php?type=0)）：

- 主牌组必须**恰好 50 张**；另备 **3 张 AP 卡**，AP 卡不计入 50 张。
- 50 张牌必须拥有同一作品代码（卡号 `/` 后的三个字母，例如 `EVA`）。同一作品内可以混合颜色，但使用卡牌时仍须满足对应颜色能源。
- 同一卡号最多 4 张；同名但卡号不同的牌分别计算 4 张上限。
- 带 `Special`、`Color`、`Final` Trigger 的卡，各类型全牌组合计最多 4 张；因此标准构筑可同时有 4 Special + 4 Color + 4 Final。其他 Trigger 类型没有该通用的“四张/类型”限制。
- 当前正式环境还可能有单卡限制；实现时牌组验证应将“基础构筑限制”和“赛事限制表”分层。官方 [Restrictions on Card Usage](https://www.unionarena-tcg.com/en/rules/limited.php) 会持续更新。

对项目的直接要求：Host 和 Client 固定载入同一份 `Eva Red` 时，仍须在房间开始前分别验证 50 张、EVA 作品代码、同卡号数量、三种限制 Trigger 数量及 3 张独立牌外 AP 卡。

## 3. 开局、先后攻与重抽

按规则手册正文第 5 页：

1. 双方洗牌并把牌组置于牌组区。
2. 用猜拳等随机方法决定 Player One/Player Two；[官方 Q&A Q10](https://www.unionarena-tcg.com/na/faq/list.php?type=0) 澄清：随机方法的胜者**选择**谁是 Player One，并非自动成为先攻。
3. 各抽 7 张起手牌。
4. 每位玩家可选择一次全手重抽。Player One 先决定，Player Two 后决定。重抽时先把原 7 张放到牌组底，抽新的 7 张，然后重新洗牌；不能挑选部分牌重抽。
5. 各从牌组顶取 7 张，面朝下放入生命区。
6. Player One 开始第一回合。

联机实现必须让 Player Two 在 Player One 的重抽决定公开/锁定后再选择；洗牌、抽牌和生命牌内容由 Host 决定，只向拥有者同步允许查看的信息。

## 4. 场区、激活/休息与 AP

规则手册正文第 4、6、8 页：

- 前线最多 4 张角色；能源线最多 4 张角色/场地的任意组合。前线 + 能源线统称场（field）。场地牌只能在能源线。
- 角色和场地从手牌正常登场时均以休息状态进入；只有激活角色可以攻击或阻挡，宣言时转为休息。
- 只有能源线上的能源生成量计入支付条件；前线能源图标忽略。能源不是被“消耗”的资源，而是持续满足“颜色 + 数量”的门槛；AP 才会因支付而从激活转为休息。
- 支付 1 AP：将 1 张激活 AP 卡转为休息。AP 区最多 3 张。
- 开始阶段 AP 数量进度：Player One 第 1/2/3 回合分别为 1/2/3 张；Player Two 第 1/2/3 回合分别为 2/2/3 张。该步骤是“确保 AP 区数量达到表中数量”，新增 AP 以激活状态进入。
- 回合开始时所有休息的角色、场地和 AP 激活；回合结束只激活角色与场地，**AP 不在结束阶段激活**（[官方 Q&A Q39，2024-08-09](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression)）。

## 5. 回合阶段

规则手册正文第 7-13 页规定固定顺序：

### 5.1 开始阶段（Start Phase）

1. 终止“直到自己下回合开始”等持续效果。
2. 将自己的休息角色、场地、AP 全部激活。
3. 按当前回合数补足 AP 卡数量。
4. 抽 1 张；Player One 的首回合跳过正常抽牌。
5. 每回合一次，可支付 1 AP 额外抽 1 张。Player One 首回合也能额外抽牌（[Q15-Q17](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression)）；若牌组已空则不能选择额外抽牌。

### 5.2 移动阶段（Movement Phase）

- 可将任意数量角色从能源线移至前线，选择完成后同时移动。
- 通常不能从前线回能源线；仅 `Step` 角色可以，且与能源线到前线的移动同时结算。场地不能移动。
- 目标线已满时，每个超额移入角色先令该线一张牌进入移除区。`Step` 移入已满能源线时，也可选择与能源线角色交换位置。

### 5.3 主阶段（Main Phase）

可按任意顺序、任意次数执行：

- 从手牌使用角色、以角色执行 Raid、使用场地、使用事件；每次都必须先满足正确颜色/数量的能源，再支付 AP。
- 角色可正常登场到前线或能源线并横置；场地只能横置登场到能源线；事件结算效果后正面进入退场区。
- 发动场上卡牌的 `[Activate: Main]`，并支付它列出的全部发动费用。`Once Per Turn` 对场上每一份卡牌对象各限一次；若离场后重新登场，按新对象处理（规则手册正文第 11 页）。
- 一条线已 4 张时仍可登场，但必须先从该线选择 1 张放入移除区，再登场。

### 5.4 攻击阶段（Attack Phase）

逐次完成一整次攻击后，才可选择下一名攻击者；不行动则结束阶段。攻击阶段不能从手牌使用卡牌，攻击不支付 AP。

### 5.5 结束阶段（End Phase）

1. 结算“结束阶段开始时”效果。
2. 激活自己的休息角色与场地（AP 保持原状）。
3. 手牌超过 8 张时选择保留 8 张，其余放入**移除区**；其他时点即使超过 8 张也不处理。
4. 终止“直到本回合结束”的持续效果，随后对手回合开始。

## 6. Raid

规则手册正文第 9-10 页：

- 带 `Raid <指定名称>` 或 `Raid [指定特征]` 的角色，除正常登场外，可在主阶段从手牌叠放到符合指定条件、且自身不带 Raid 的角色上。仍须满足能源并支付 AP。
- Raid 顺序：叠放；底牌原有效果失效；若整叠休息则转为激活；若在能源线可移动到前线；最后发动上层角色的 `[When Played]`。
- 带 Raid 的卡也可正常登场，但 Raid 框内的能力全部失去。
- 普通“play/登场”效果不能擅自改成 Raid；只有明确写“perform Raid”的效果可以。
- `Raid Trigger` 的印刷文本是：“将此卡加入手牌，或若满足所需能源，以此卡执行 Raid。”官方实例：[UAPR/EVA-1-079](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UAPR%2FEVA-1-079_p1)、[UA44BT/EVA-1-080](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-080)、[UA44ST/EVA-1-105](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44ST%2FEVA-1-105)。Trigger 中成功 Raid 仍会激活 `[When Played]`，且整个 Trigger Check 尚未结束。
- Raided 角色整体离场到手牌、退场区等目的地时，通常仅顶层去指定目的地，下面牌进退场区且不视为“被退场”（规则手册正文第 13 页）。但具体卡牌若明确“仅移走顶层并留下底牌”，以卡牌文本/Q&A 为准。

## 7. 攻击、阻挡、BP、Impact 与伤害

攻击流程（规则手册正文第 11-12 页；[官方 Attack Phase Q&A](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression&sub_category=Attack+Phase)）：

1. 攻击方选择前线一名激活角色，转为休息，目标通常只能是对方玩家。具有 `Snipe` 才可直接指定对方前线角色，且对方不能另行阻挡。
2. 处理攻击者 `[When Attacking]` 等能力。
3. 被攻击玩家可选一名自己前线的激活角色阻挡并转为休息；未阻挡与 `[When Blocking]` 在该决定点处理。
4. 若攻击角色与角色战斗，比较 BP：攻击方 BP **大于或等于**防守方即获胜，防守方进入退场区；攻击方 BP 较低时防守方获胜，但攻击方不会因此退场。战斗本身不改变双方 BP。由能力使场上角色 BP 降至 0 或以下时，该角色立即退场。
5. 攻击者战斗获胜后处理 `[When Sidelined]`、胜利触发及 `Impact`；直接攻击玩家则通常造成 1 点伤害。

关键词：

- `Impact (n)`：该角色**作为攻击者赢得角色战斗**时，对对方玩家造成 n 点伤害；不是直接攻击的额外伤害。EVA Red 的 [UAPR/EVA-1-079](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UAPR%2FEVA-1-079_p1) 在特定状态获得 `Impact (3)`。
- `Nullify Impact`：与此角色战斗的角色在该场战斗期间失去 Impact。EVA Red 的 [UA44BT/EVA-1-071](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-071) 持有此能力。
- `Damage (2)`：直接命中玩家时改为 2 点伤害；不是战斗胜利伤害。多张生命同时翻开并做 Trigger Check。
- `Double Block`：本回合第一次阻挡时将自身重新激活，因此之后可再阻挡一次。EVA Red 的 [UA44ST/EVA-1-105](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44ST%2FEVA-1-105) 持有此关键词。

## 8. 生命伤害与 Trigger Check

规则手册正文第 12 页及官方 Q&A Q35-Q38：

- 每 1 点伤害，由**造成伤害的玩家**从受伤方生命区选择 1 张；受伤方将选中的牌翻开并检查 Trigger。
- 有 Trigger 时由受伤方选择是否发动；结算后该牌进入拥有者退场区。无 Trigger 的牌也进入退场区。
- 多点伤害时先同时翻开全部所选生命牌。受伤方可任意安排多个 Trigger 的发动/结算顺序，一张结算并移入退场区后再处理下一张；无 Trigger 牌进入退场区的顺序也可与 Trigger 交错。
- Trigger 能力发动时仅发动 Trigger 区文字，不会一并发动卡牌其他能力。但若 Trigger 明确“登场/Raid”角色，由登场产生的 `[When Played]` 会发动，且仍属于同一次 Trigger Check。
- 生命是否为 0 的败北检查在该次 Trigger Check 所有已发动能力结算后执行；因此 Final Trigger 可能救回 1 点生命（[官方 Q&A Q12、Q36](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression)）。
- 由卡牌能力直接把生命牌移到其他区域通常不是“受到伤害”，不自动进行 Trigger Check；生命因此归零仍会在该能力处理后败北。

### 8.1 标准 Trigger 的印刷效果

Trigger 图标表示类别，**真正执行的是该牌 Trigger 区印刷文字**；引擎不可只凭图标猜效果（[官方 Q&A Q3](https://www.unionarena-tcg.com/na/faq/list.php?type=0)）。EVA Red 当前涉及：

| Trigger | EVA Red/官方实例 | 应执行的印刷效果 |
|---|---|---|
| Get | [UA44BT/EVA-1-093](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-093) | 将此卡加入手牌。 |
| Draw | [UA44BT/EVA-1-084](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-084)、[EVA-1-085](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-085) | 抽 1 张。 |
| Active | [UA44BT/EVA-1-074](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-074)、[UA44ST/EVA-1-102](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44ST%2FEVA-1-102) | 选择自己场上 1 名角色激活，并使其本回合 BP +3000。 |
| Color | [UA44BT/EVA-1-075](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-075) | 本牌印刷效果为：选择对方前线一名 BP 2500 以下角色，使其退场。Color 的具体文字依卡牌/颜色而变，不能硬编码为全游戏唯一效果。 |
| Special | [UA44BT/EVA-1-094](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-094) | 选择对方前线 1 名角色，使其退场。 |
| Final | [UA44BT/EVA-1-100](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-100) | 若自己生命区已无牌，将自己牌组顶 1 张放入生命区。多张 Final 同时翻开时，第一张补回生命后，后续因“不再无生命”而不发动。 |
| Raid | [UA44BT/EVA-1-080](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-080)、[UAPR/EVA-1-079](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UAPR%2FEVA-1-079_p1)、[UA44ST/EVA-1-105](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44ST%2FEVA-1-105) | 加入手牌；或若已满足所需能源，立即执行 Raid。 |

`Special`、`Color`、`Final` 每类构筑最多 4 张；`Active`、`Draw`、`Get`、`Raid` 不受这一“Trigger 类型四张”限制，但仍受同一卡号最多 4 张限制。

## 9. 胜负条件

官方规则手册正文第 5、12 页与 [Q&A Q11-Q14](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression)：

- 对手在一次 Trigger Check 的所有相关能力结算完毕后，生命区仍为 0：获胜。
- 对手在其开始阶段需要正常抽牌时，牌组为 0 且无法抽牌：获胜。其他时点抽不到牌不会仅因此败北。
- 卡牌能力使生命在非伤害流程中降为 0，则在该能力结算后败北。
- 若双方状态可能同时满足，应由权威规则层以最新综合裁定处理；基础手册未在上述页面给出平局/同时败北算法，不应由客户端各自推断。

## 10. EVA Red 必须覆盖的卡牌关键词与交互

根据项目牌组中的 14 个唯一 CardId，对实现最关键的官方文本如下：

- `Activate: Main`、发动费用（休息自身、支付 AP、从手牌/退场区移动卡）、`Once Per Turn`：[EVA-1-069](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-069)、[EVA-1-071](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-071)、[EVA-1-075](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-075)、[EVA-1-093](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-093)。
- `[When Played]`、看牌库顶、按指定顺序放回牌库顶/底、公开加入手牌、送入退场区：[EVA-1-074](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-074)、[EVA-1-084](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-084)、[EVA-1-085](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-085)、[EVA-1-093](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-093)、[UA44ST/EVA-1-102](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44ST%2FEVA-1-102)。
- Raid、触发中 Raid、`[When Played]`、`[When Sidelined]`、主动退场自身、临时降低所需能源/AP：[EVA-1-080](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-080)。官方 Q1746（2025-09-26）澄清：若先使用不符合条件的牌，“下一张符合条件的牌 AP -1”不会消失。
- 交换/跨线移动及满线处理：[EVA-1-075](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-075)、[EVA-1-085](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-085)。官方 Q1748 规定目标线无空位时先选 1 张放入移除区再移动。
- 场上卡下的面朝下附属牌、拥有者可查看、对手不可查看；攻击结束时选择公开并加入手牌；若加入 2 张则重新激活：[UAPR/EVA-1-079](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UAPR%2FEVA-1-079_p1)。官方 Q1743 规定“攻击结束时”：发生战斗则在战斗结束后；直接伤害则在 Trigger Check 结束后。Q1744 规定己方可查看己方场上卡下的面朝下牌，对手不可查看。Q1745 说明“每种所需能源最多一张”按不同数值分组。
- `Impact (3)`、对手 Trigger 效果不能“选择”该角色：[UAPR/EVA-1-079](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UAPR%2FEVA-1-079_p1)。Q1742 澄清“不被效果选择”只阻止文本含“选择”的效果，并不等于对所有 Trigger 免疫。
- `Nullify Impact`：[EVA-1-071](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-071)。
- `Double Block`、顶层 Raid 卡离开后的底牌状态、`[When Sidelined]` 后抽牌/弃牌/从退场区登场：[UA44ST/EVA-1-105](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44ST%2FEVA-1-105)。
- 七类生命 Trigger：Get、Draw、Active、Color、Special、Final、Raid（见上表）。

## 11. 对联机规则引擎的最小权威状态建议

这是从上述官方流程直接推导的实现约束：

- Host 必须持有牌组顺序、手牌、生命牌、卡下牌、选择队列、阶段/步骤、当前 AP、每回合次数、持续效果到期点和 Trigger Check 栈；Client 只提交意图。
- 攻击不可简化成“点击后立即扣血”：必须至少有攻击者宣言、攻击时效果、阻挡窗口、阻挡时效果、战斗/玩家伤害、Trigger Check、攻击结束效果七个可暂停步骤。
- Trigger 以“图标类别 + 数据化印刷效果”表示；Color 尤其不能写死。多张生命同时翻开时建立可排序的待结算集合。
- 卡牌对象需要稳定实例 ID。`Once Per Turn`、Raid 堆叠、离场再登场成为新对象、卡下明/暗牌以及顶层/底层去向，都不能只用 CardId 表示。
- 胜负检查必须区分：Trigger Check 结束后生命归零、普通能力结算后生命归零、开始阶段正常抽牌失败三种时点。

## 12. 官方来源索引

- [U.S./Canada Rules 页面](https://www.unionarena-tcg.com/na/rules/) - Official Rule Manual 标示更新 2024-08-30；Tournament Rules Manual 标示更新 2025-05-22。
- [Official Rule Manual PDF](https://www.unionarena-tcg.com/na/pdf/rule_manual.pdf?v20240830) - 基础比赛流程与关键词，2024-08-30 版。
- [官方规则 Q&A：Rule 全部](https://www.unionarena-tcg.com/na/faq/list.php?type=0) - 基础条目主要更新 2024-08-09。
- [官方规则 Q&A：Game Progression](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression) - 胜负、阶段、触发检查，基础条目更新 2024-08-09。
- [官方规则 Q&A：Attack Phase](https://www.unionarena-tcg.com/na/faq/list.php?category=Game+Progression&sub_category=Attack+Phase) - BP 相等、Damage (2)、Final、Trigger 中登场。
- [日本官方 UA44BT Q&A](https://www.unionarena-tcg.com/jp/faq/list.php?series=UA44BT) - EVA 新卡裁定，主要更新 2025-09-26，追加 2025-10-24。
- [官方赛事构筑规则](https://www.unionarena-tcg.com/na/pdf/tournament_rules_manual.pdf) - 2025-05-19 文档版本；与规则页 2025-05-22 标示配套。
- [官方当前限制卡页](https://www.unionarena-tcg.com/en/rules/limited.php) - 页面标示 2026-03-24 更新；赛事环境需在开赛前重新读取。
