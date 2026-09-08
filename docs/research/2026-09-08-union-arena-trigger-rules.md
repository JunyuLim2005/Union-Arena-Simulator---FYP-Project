# UNION ARENA 日本官方 Trigger 规则核对

日期：2026-09-08  
范围：仅核对规则事实，未修改产品代码或 UI。

## 结论摘要（供实现）

1. 受到玩家攻击并产生伤害时，受伤玩家指定对应数量的生命卡并公开，进行 Trigger Check。若有 Trigger，由进行 Trigger Check 的玩家决定是否发动；不发动或处理完后，该生命卡放入**場外**。
2. Trigger 是可选的，不是强制发动。官方 Q99：
   > 「トリガーの効果を発動させるかは任意のため、トリガーを発動させずにそのまま場外に置くことを選択することができます。」
3. 多张生命同时公开时，一并检查；存在多个 Trigger 时，由该玩家选择处理顺序。因生命为 0 的败北检查发生在 Trigger 效果全部处理完之后。
4. 绿色 Color Trigger 的“自分の場”表示可登场到自己的**フロントL 或 エナジーL**。若所选线已有 4 张，可先把该线一张放入**リムーブエリア**，再在该位置登场；不能把旧卡放入場外来腾位。
5. 紫色 Color Trigger 的来源是**自分の場外**，不是リムーブエリア；登场目的地固定为**自分のフロントL**。
6. 黄色的“次の1回アクティブにならない”不是“直到下一回合结束”，而是一个等待消费的单次禁止：下一次在 Start/End Phase 或卡牌效果中尝试使其 Active 时，保持 Rest，并消费该状态；重复施加也不会累积为两次。

## Trigger Check 时机与可选性

官方 Rule Manual（PDF 内页 12）在“アタックした先が相手プレイヤーの場合”说明：

> 「相手に1ダメージを与えます。『ダメージ2』を持っている場合は2ダメージを与えます。」
>
> 「ダメージを受けたプレイヤーは、そのダメージ数分、相手からライフエリアのカードを指定してもらい、それらをまとめてトリガーチェックします。」
>
> 「カードを表向きにし、トリガーがあるかどうかをチェックします。トリガーがあった場合、トリガーチェックしたプレイヤーは任意でそのトリガーの効果を発動させることができます。トリガーの効果の処理後、そのカードを場外に置きます（トリガーがない場合も、場外へ置きます）。」

同页注记：多张同时 Trigger Check 时，检查后由 Trigger Check 玩家选择发动顺序；完成后仍有攻击者则回到攻击角色指定步骤。

官方 Q99 再次明确 Trigger 可不发动并直接置于場外。Q95 还明确：因普通卡牌效果把生命置于場外，不进行 Trigger 发动；Trigger Check 与“生命离开生命区”不是同一件事。

## 标准 Trigger 效果

以下原文可在官方卡表的实际卡牌详情和规则 Q&A 中交叉确认：

| 类型 | 官方标准效果原文 | 实现含义 |
|---|---|---|
| GET | `このカードを手札に加える。` | 将本次公开的生命卡加入手牌，不再放入場外。 |
| DRAW | `カードを1枚引く。` | 从山札顶抽 1；Trigger 卡本身仍于处理后放入場外。 |
| ACTIVE | `自分の場のキャラを1枚選び、アクティブにし、このターン中、BP+3000。` | 可选本来已 Active 的角色；Active 与 +3000 都处理，BP 加成到当前回合结束。 |
| SPECIAL | `相手のフロントLのキャラを1枚選び、退場させる。` | 选择对手前线一个角色退场。 |
| FINAL | `自分のライフが無い場合、自分の山札の上から1枚を自分のライフエリアに置く。` | 仅在处理该效果时己方生命为 0 才生效；从山札顶不公开地放一张到生命区。 |
| RAID | `このカードを手札に加えるか、必要エナジーを満たしている場合、レイドさせる。` | 二选一：加手；或满足能量并有合法 Raid 元时，直接 Raid（不支付 AP）。 |

补充裁定：

- Q101：ACTIVE Trigger 可以选择已经 Active 的角色。
- Q102：若目标有“次の1回アクティブにならない”，这次 Active 被阻止且保持 Rest，但 BP+3000 仍按效果文本处理；禁止状态已消费，下一次可正常 Active。
- Q12：生命为 0 不会在 Trigger 中途立即判负，全部 Trigger/连带效果处理后再检查。
- Q36：同时检查两张生命且两张都是 FINAL 时，玩家选一张先处理并补成 1 生命；另一张处理时生命已非 0，因此不发动效果。
- Q72：只剩 1 生命却受到 Damage 2 时只检查 1 张；若为 FINAL 并补回生命，Trigger Check 结束且不会败北。

## 五色 Color Trigger

官方卡表的标准文本如下：

| 颜色 | 官方文本 | 区域/限制 |
|---|---|---|
| 赤 | `BP2500以下の相手のフロントLのキャラを1枚選び、退場させる。` | 只选对手前线；按选择时的当前 BP。 |
| 青 | `BP3500以下の相手のフロントLのキャラを1枚選び、手札に戻す。` | 只选对手前线；按选择时的当前 BP。**本轮未在官网导出的卡片详情中另存该原文，需实现前用蓝色 COLOR 卡详情再做一次逐字核验。** |
| 黄 | `相手のフロントLのキャラを1枚選び、レストにする。それは次の1回アクティブにならない。` | 只选对手前线；禁止状态见下节。 |
| 緑 | `自分の手札から必要エナジーが2以下で消費APが1の緑のキャラカードを1枚自分の場にアクティブで登場させる。` | “自分の場”可选前线或能量线；Q100 说明必要エナジー使用效果修正后的数值。 |
| 紫 | `自分の場外から必要エナジーが2以下で消費APが1の紫のキャラカードを1枚自分のフロントLにアクティブで登場させる。` | 来源仅場外；目的地仅前线。 |

注意：用户描述中的“费用 2 以下”对应官网字段是**必要エナジー 2 以下**，不是消費 AP；同时还要求**消費 AP 为 1**且颜色匹配。实现时不应只检查一个通用 `Cost <= 2`。

### 绿色的登场位置与满线

Rule Manual（PDF 内页 4）把“自分の場”定义为前线与能量线；前线最多 4 个角色，能量线的角色与 Field 合计最多 4 张。

Rule Manual（PDF 内页 9）的登场说明：

> 「登場させる際、既にそのラインにカードが上限数（4枚）ある場合、登場させる前に、そのラインにあるカードをリムーブエリアに置いてから登場させます。上限数ではない場合、場のカードをリムーブエリアに置くことはできません。」

Q22 同样明确：已有 4 张的线上仍可登场；先选择该线一张置于リムーブエリア，再在其原位置登场。Q24 明确在能量线满而替换时，判断新卡能否登场所需能量，可先参照将被移除卡的发生产生能量。

因此绿色 Trigger 的建议流程是：先选择前线/能量线；若目标线满，要求再选择该线上一张作为替换移入リムーブエリア；然后以 Active 登场。若玩家不愿替换，可因 Trigger 本身可选而不发动。

### 紫色来源区域

官方紫色 COLOR 卡详情（例 UA44BT/EVA-1-039）逐字写明 `自分の場外から`，不是 `リムーブエリア`。Rule Manual（内页 4）也区分：

- 場外：退场的 Character/Field 及使用后的 Event 正面放置处。
- リムーブエリア：被指定“リムーブエリアに置く”的卡，正面放置且不能任意再使用。

实现中不要把两者合并成同一个可选池。

### 黄色的持续与结算

Q85 官方解释：

> 「スタートフェイズやエンドフェイズにアクティブにする時や、アクティブする効果を受けた時に１回だけレストのままにする効果です。」

Q86：同一角色受到两次该效果也不会变成“下两次不 Active”，即此状态不叠层。Q102：遇到 ACTIVE Trigger 时本次仍为 Rest，随后下一次 Active 可成功，证明状态在第一次尝试时被消费。

## Raid Trigger

官方卡表（例 UA44BT/EVA-1-033）给出的 Trigger 文本为：

> `このカードを手札に加えるか、必要エナジーを満たしている場合、レイドさせる。`

该卡的 Raid 条件行示例为：

> `[レイド]〈碇 シンジ〉 アクティブにし、フロントLに移動できる`

因此 Raid Trigger 的实现条件是：

1. 场上存在符合该卡 `[レイド]〈...〉` 指定名称（项目字段可称 Body/Raid source）的角色；
2. 当前场上产生能量满足该 Raid 卡的必要エナジー；
3. 玩家选择“加手”或选择一个合法 Raid 元进行 Raid；正常标准 Raid Trigger 不支付 AP；
4. 将 Trigger 卡叠放到选择的 Raid 元上，并处理该卡 `[レイド]`：整组 Active；若 Raid 元位于能量线，可选择移到前线，若已在前线则留在前线。

Q1144 是特殊卡“有条件必须 Raid”的例外裁定：若其文本写明 `レイドできる場合、発動しレイドしなければならない`，则有合法 Raid 元且满足必要エナジー时不能选择加手。普通 Raid Trigger 没有该额外句时仍是二选一。

## 一手资料 URL

- 官方规则页（Rule Manual 入口）：https://www.unionarena-tcg.com/jp/rules/
- Official Rule Manual PDF（页面标注 2023-08-18 更新）：https://www.unionarena-tcg.com/jp/pdf/rule_manual.pdf?20230818
- Q22（满线可替换后登场）：https://www.unionarena-tcg.com/jp/faq/list.php?number=22
- Q24（能量线满时能量参照）：https://www.unionarena-tcg.com/jp/faq/list.php?number=24
- Q85/Q86（下一次不 Active、不可叠层）：https://www.unionarena-tcg.com/jp/faq/list.php?number=85 / https://www.unionarena-tcg.com/jp/faq/list.php?number=86
- Q95（非 Trigger Check 的生命离场不触发）：https://www.unionarena-tcg.com/jp/faq/list.php?number=95
- Q99（Trigger 可不发动）：https://www.unionarena-tcg.com/jp/faq/list.php?number=99
- Q100（绿色 COLOR 的能量修正与完整文本）：https://www.unionarena-tcg.com/jp/faq/list.php?number=100
- Q101/Q102（ACTIVE 与黄色禁止状态）：https://www.unionarena-tcg.com/jp/faq/list.php?number=101 / https://www.unionarena-tcg.com/jp/faq/list.php?number=102
- Q12/Q36/Q72（FINAL 与败北检查、多张同时 Trigger）：https://www.unionarena-tcg.com/jp/faq/list.php?number=12 / https://www.unionarena-tcg.com/jp/faq/list.php?number=36 / https://www.unionarena-tcg.com/jp/faq/list.php?number=72
- Q1144（特殊强制 Raid 例外）：https://www.unionarena-tcg.com/jp/faq/list.php?number=1144
- 官方红色 COLOR 例卡 EX02BT/CGH-2-073：https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=EX02BT%2FCGH-2-073
- 官方黄色 COLOR 例卡 UA44BT/EVA-1-017：https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-017
- 官方紫色 COLOR 例卡 UA44BT/EVA-1-039：https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-039
- 官方 Raid 例卡 UA44BT/EVA-1-033：https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-033
- 官方 FINAL/GET/DRAW/ACTIVE/SPECIAL 示例（同一产品卡表）：UA44BT/EVA-1-023、EVA-1-005、EVA-1-003、EVA-1-009、EVA-1-020，入口格式：`https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-XXX`

