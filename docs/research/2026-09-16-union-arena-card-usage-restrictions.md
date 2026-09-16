# UNION ARENA 日本官方卡牌使用限制核对

- 核对日期：2026-09-16（Asia/Kuala_Lumpur）
- 范围：仅核对日本版官方限制页及官方卡表；未修改产品代码或设计规格。
- 主来源：[カードの使用制限について](https://www.unionarena-tcg.com/jp/rules/limited.php)

## 结论摘要

1. 官方当前只定义两种限制类别：`制限カード(1枚)`（同一副牌最多 1 张）和 `制限カード(2枚)`（同一副牌最多 2 张）。当前页面没有列出“0 张/完全禁止”类别。
2. 普通规则仍是同一卡号最多 4 张；限制表仅把特定卡号的上限改为 1 或 2。不同插画、平行版本若卡号相同，按同一张卡合计。
3. 2026-04-01 起，EVA 新增三张 1 张限制和一张 2 张限制；`SAO-2-029 ユナ` 同日解除 2 张限制，恢复到普通的最多 4 张。
4. 页面以“卡号 + 卡名”列出条目，规则判定文字明确以**卡号**为准；卡名适合作为显示和数据校验信息，不应作为唯一匹配键。

## 官方规则原文对应关系

官方限制页先说明通常构筑允许：

> デッキに同じカードナンバーのカードを４枚まで入れることができます

并注明：

> 同じカードナンバーで異なるイラストを持つカードも、該当カードと同一のカードとみなします。

同页对两类限制的定义分别是：

- `制限カード(1枚)`：`デッキに1枚しか入れることができないカード。`
- `制限カード(2枚)`：`デッキに2枚しか入れることができないカード。`

来源：[官方卡牌使用限制页的“カードの使用制限について / 使用制限の種類について”](https://www.unionarena-tcg.com/jp/rules/limited.php#about)

因此，牌组验证应先按完整卡号聚合所有普通/平行插画版本，再应用 1、2 或默认 4 的上限。

## 2026-04-01 起生效的变更

### 限制为最多 1 张

| 官方页面显示的卡号 | 卡名 | 官方卡表完整卡号 | 生效日 | 上限 |
|---|---|---|---|---:|
| `EVA-1-051` | 式波・アスカ・ラングレー | [`UA44BT/EVA-1-051`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-051) | 2026-04-01 | 1 |
| `EVA-1-063` | ガイウスの槍 | [`UA44BT/EVA-1-063`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-063) | 2026-04-01 | 1 |
| `EVA-1-004` | 綾波 レイ（平行卡包含在内） | [`UA44BT/EVA-1-004`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-004) | 2026-04-01 | 1 |

### 限制为最多 2 张

| 官方页面显示的卡号 | 卡名 | 官方卡表完整卡号 | 生效日 | 上限 |
|---|---|---|---|---:|
| `EVA-1-041` | エヴァンゲリオン改2号機 | [`UA44BT/EVA-1-041`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA44BT%2FEVA-1-041) | 2026-04-01 | 2 |

来源：[官方“2026年4月1日(水)施行 カードの使用制限について”](https://www.unionarena-tcg.com/jp/rules/limited.php#limitedCard260401)

### 同日解除限制

| 官方页面显示的卡号 | 卡名 | 官方卡表完整卡号 | 2026-03-31 前 | 2026-04-01 起 |
|---|---|---|---:|---:|
| `SAO-2-029` | ユナ | [`EX08BT/SAO-2-029`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=EX08BT%2FSAO-2-029) | 2 | 4（普通上限） |

官方页面逐字说明该卡在 2026-03-31 前只能放 2 张，自 2026-04-01 起可放 4 张。来源：[官方“2026年4月1日(水)施行 カードの使用制限解除について”](https://www.unionarena-tcg.com/jp/rules/limited.php#restrictionlifted260401)

## 页面另列的“当前施行中”限制

下列卡牌在核对日仍被官方页面列为最多 1 张：

| 官方页面显示的卡号 | 卡名 | 官方卡表完整卡号 | 页面状态 | 上限 |
|---|---|---|---|---:|
| `CGH-1-083` | ナナリー・ランペルージ | [`UA01BT/CGH-1-083`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA01BT%2FCGH-1-083) | 当前施行中 | 1 |
| `CGD-1-070` | ファウルバウト（平行卡包含在内） | [`UA34BT/CGD-1-070`](https://www.unionarena-tcg.com/jp/cardlist/detail_iframe.php?card_no=UA34BT%2FCGD-1-070) | 当前施行中 | 1 |

来源：[官方“現在施行中のカードの使用制限について”](https://www.unionarena-tcg.com/jp/rules/limited.php#limitedCardlist)

该“当前施行中”区块没有标注这两张卡各自的最初生效日期。因此，本报告不从非官方资料补猜日期；实现数据可把它们记作“在 2026-09-16 核对时已生效”，若系统必须保存精确 `effectiveFrom`，需要再取得官方历史公告或让该字段可为空，而不是伪造日期。

## 牌组验证所需的最小规则数据

按 2026-09-16 的官方页面合并结果，当前上限应为：

| 完整卡号 | 最大张数 |
|---|---:|
| `UA44BT/EVA-1-051` | 1 |
| `UA44BT/EVA-1-063` | 1 |
| `UA44BT/EVA-1-004` | 1 |
| `UA44BT/EVA-1-041` | 2 |
| `UA01BT/CGH-1-083` | 1 |
| `UA34BT/CGD-1-070` | 1 |

`EX08BT/SAO-2-029` 不应继续保留 2 张限制；其当前上限为普通的 4 张。

建议限制记录至少保存：

- `cardNumber`：规范化后的完整官方卡号，作为规则匹配键；
- `displayNumber` 和 `cardName`：用于 UI、日志及数据交叉核对；
- `maxCopies`：1、2，未命中限制表时走普通规则 4；
- `effectiveFrom`、可空的 `effectiveUntil`：避免在未来变更生效日前提前套用，也能表达解除；
- `sourceUrl`、`verifiedAt`：便于追踪官方页面持续更新。

校验时必须对相同卡号的普通插画与平行插画合并计数。不要依靠卡名匹配：官方限制规则明确说的是“同じカードナンバー”，而页面同时展示卡名只是为了人类识别。

## 一手资料索引

- [UNION ARENA 日本官方卡牌使用限制页](https://www.unionarena-tcg.com/jp/rules/limited.php)
- [2026-04-01 新增限制区块](https://www.unionarena-tcg.com/jp/rules/limited.php#limitedCard260401)
- [2026-04-01 解除限制区块](https://www.unionarena-tcg.com/jp/rules/limited.php#restrictionlifted260401)
- [官方当前施行中限制区块](https://www.unionarena-tcg.com/jp/rules/limited.php#limitedCardlist)
- 上表各卡号链接均指向 UNION ARENA 日本官方卡表详情页。
