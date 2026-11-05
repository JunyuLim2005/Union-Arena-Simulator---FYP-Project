# ExBurst EVA 英文来源差异

2026-11-06 在线读取 `https://exburst.dev/ua/series/EVA` 的 173 个详情页面，归一为 121 个标准卡号。
全部标准卡号都存在于当前官方日文目录，覆盖完整。按空白规范化后逐字段比较，有 7 组主效果差异。
这些组的英文名称和 Trigger 均一致，其余主效果正文也一致。

| 标准卡号 | 普通版 | 异画／复刻版 |
| --- | --- | --- |
| EVA-1-002 | `[Impact Negate]` | UA44BT-EVA-1-002-ALT1：`-1[Impact Negate]` |
| EVA-1-003 | `[Your Turn] If a character…` | UA44BT-EVA-1-003-ALT1：`-2[Your Turn] If a character…` |
| EVA-1-004 | `[Impact Negate]` | UA44BT-EVA-1-004-ALT1：`-2[Impact Negate]` |
| EVA-1-009 | `[On Play] Draw 1 card…` | UA44BT-EVA-1-009-ALT1：`-3[On Play] Draw 1 card…` |
| EVA-1-014 | 无主效果，`EffectText: []` | UA44BT-EVA-1-014-ALT1：主效果为 `-4` |
| EVA-1-010 | UA44BT-EVA-1-010：`[On Play] Choose up to 1 character on your area, it gains [Impact 1] during this turn.` | UAPR-EVA-1-010：`[On Play] Choose up to 1 character on your area, it gains [Impact (1) ] during this turn.` |
| EVA-1-079 | UA44BT 普通版及 ALT1/ALT2/ALT3：`0 card : [Your Turn] This character gains +5000 BP and [Impact (3)].` | UAPR 普通版及 ALT1：`0 card : [Your turn] This character gains +5000 BP and [Impact (3)].` |

来源详情可按上述完整外部卡号访问，例如 `https://exburst.dev/ua/cards/UA44BT-EVA-1-002-ALT1`。

用户随后确认采用普通版本的效果文本。本次 7 组全部采用上表的 UA44BT 普通版，
已成功生成 121 条翻译并通过 source transaction 安装，两份正式英文文件逐字节一致。
以后原始 BT／ST 普通版优先于 UAPR／UAPB 普通版；异画与低优先级版本的差异保留诊断。
名称、Trigger 或最高优先级普通版仍冲突时继续拒绝候选，保留旧英文资料。

`-1`、`-2`、`-3`、`-4` 是 ExBurst `effect` 字符串本身的内容，不是本爬虫把 Nuxt 引用错误拼入文字。
本次只选择用户确认的普通版文本，没有自动删前缀或改写任一来源的翻译正文。
