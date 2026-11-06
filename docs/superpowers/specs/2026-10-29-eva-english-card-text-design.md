# EVA 英文卡牌文字与运行时语言切换设计

**日期：** 2026-10-29
**目标项目：** Union Arena EVA 卡牌内容管线与 Unity 客户端

**2026-11-06 用户确认的修订：** 主效果文本采用普通版本。对于同一标准卡号，优先原始
BT／ST 普通版，其次无 ALT 后缀的 UAPR／UAPB 普通版。异画或低优先级复刻的效果差异
记录来源诊断后采用普通版，不改写原文。名称、Trigger 或同一最高优先级普通版仍有冲突时，
候选继续失败并保留旧版。下述原有“任意版本冲突即拒绝”约束按本修订执行。

**2026-11-06 用户授权修复：** 对官方日文效果已核实的 16 张 EVA 卡，在普通版选择完成后，
按标准卡号和已知首段前缀精确移除 ExBurst 多出的数字。范围与回归见
`docs/superpowers/plans/2026-11-06-eva-effect-prefix-fix.md`。
这是“不改写原文”的限定例外：不全局删除数字，不改其他效果段、费用、数量或 Trigger。

## 背景

当前卡牌资料由官方日文网站爬取，并写入 `ua_cards_cloud.json` 与
`ua_cards_unity.json`。这些日文字段不只是显示内容；MatchCore 适配层会从
`EffectText*`、`TriggerEffect`、卡名和卡牌类型中解析日文关键字，例如
`[レイド]`、`[ターン1]` 和 `[ドロー]`。因此不能用第三方英文翻译覆盖现有字段，
否则可能改变 Trigger、Raid、关键词和名称条件规则。

官方站点没有英文效果。EVA 英文名称与效果将从 ExBurst 的 EVA 系列页面获取：

```text
https://exburst.dev/ua/series/EVA
```

ExBurst 当前列出 173 条 EVA 印刷记录，并在卡牌详情的结构化页面数据中提供
`cardno`、`name`、`effect`、`trigger.kind` 和 `trigger.text`。其卡号格式与官网不同，
例如 `UA44BT-EVA-1-003`，异画在末尾使用 `-ALT1`、`-ALT2`。这些记录可以归一化为
现有标准卡牌键 `EVA-1-003`。

## 目标

1. 保留官方日文卡牌资料作为唯一权威玩法资料。
2. 为 EVA 卡牌提供英文名称、效果和 Trigger 显示文字。
3. 玩家可在 Settings 中切换 Japanese／English，默认 Japanese，并持久化选择。
4. 英文资料缺失或损坏时安全回退到该张卡的完整日文文字。
5. 英文翻译随现有 Card Content 下载、缓存和发布，不需要重新发布游戏客户端。
6. 将英文爬取纳入 `download_images.py` 的完整 crawl、sync、build、publish 流程。
7. ExBurst 暂时不可用时保留上一版英文资料并继续发布官方卡牌和图片更新。

## 非目标

- 不翻译 BP、费用、卡牌类型、特征、系列和其他玩法字段。
- 不把英文文字写回 `UACardTemplate` 的日文字段。
- 不让 MatchCore、网络 DTO、牌组 JSON 或规则注册表读取英文翻译。
- 不建立通用 UI 本地化框架；本功能只切换 EVA 卡牌名称、效果和 Trigger。
- 第一版不爬取 EVA 以外的 ExBurst 系列。
- 不自动修正或重新翻译 ExBurst 的英文内容。

## 已确认的产品决定

- 第一版只处理 EVA。
- 语言切换范围为 `Name + EffectText + TriggerEffect`。
- 日文为首次安装默认值，玩家可切换英文。
- 英文翻译保存在独立资料表，不扩充或复制正式卡牌玩法记录。
- 英文文件随 Card Content 更新交付。
- 英文爬取集成到 `download_images.py` 的发布选项 4 和 5。
- ExBurst 更新失败时保留上一版英文翻译并继续发布，同时显示明确警告。
- 同键主效果按已确认的普通版优先级归并；名称、Trigger 或最高优先级普通版冲突仍失败并保留旧版。

## 英文翻译资料契约

新增正式资料文件：

```text
Assets/Resources/UA-Cards/ua_card_text_en.json
```

资料格式：

```json
{
  "SchemaVersion": 1,
  "Source": "https://exburst.dev/ua/series/EVA",
  "Translations": [
    {
      "CanonicalKey": "EVA-1-003",
      "Name": "Rei Ayanami",
      "EffectText": [
        "[Your Turn] If a character with [Get] trigger played on your area during this turn, this character gets +1000 BP."
      ],
      "TriggerEffect": "[Draw] Draw a card."
    }
  ]
}
```

规则如下：

- `SchemaVersion` 第一版固定为 `1`；未知版本不得静默读取。
- `Source` 固定记录 EVA 来源页面，不写入非确定性的爬取时间。
- `Translations` 按 `CanonicalKey` ordinal 排序，输出必须稳定。
- `CanonicalKey` 必须唯一且存在于当前官方日文 EVA 资料。
- `Name` 必须为非空英文显示名称。
- `EffectText` 是有序字符串数组；每个成员去除首尾空白后必须非空。
- 没有主效果时允许空数组。
- `TriggerEffect` 没有 Trigger 时写入 `-`；否则由英文 Trigger 类型和正文组合，例如
  `[Draw] Draw a card.`。
- 未知字段、重复键、错误类型或无效标准卡牌键使英文候选文件校验失败。

不在每条记录中保存完整 CardId、图片 URL、数值或日文原文。运行时以现有
`UACardIdentity` 标准卡牌键连接官方卡牌与英文文字，避免异画和复刻重复资料。

## ExBurst EVA 爬虫

新增一个只负责英文文字的 Python 模块。它由 `download_images.py` 调用，不负责图片、
正式日文目录或发布操作。

### 发现与解析

1. 使用带超时和浏览器标头的 `requests.Session` 请求 EVA 系列页。
2. 收集页面中所有 `/ua/cards/...` 详情地址并去重。
3. 逐页读取页面内的结构化卡牌资料，不从视觉布局拼接效果文字。
4. 提取 `cardno`、`name`、`effect`、`trigger.kind` 和 `trigger.text`。
5. 将 ExBurst 的分段标记转换为有序 `EffectText` 数组，只规范化空白，不改写翻译内容。
6. 把 Trigger 类型与正文组合为稳定的英文 `TriggerEffect`。

请求使用有限重试、固定请求间隔和现有超时风格，避免对第三方站点产生过量流量。
实施和发布前需确认 ExBurst 的使用条款或取得翻译再发布许可；正式文件保留来源字段。

### 卡牌身份转换

ExBurst 卡号先转换为与现有标准卡牌身份函数相容的形式，再调用共享算法：

```text
UA44BT-EVA-1-003      -> UA44BT/EVA-1-003 -> EVA-1-003
UA44BT-EVA-1-003-ALT1 -> UA44BT/EVA-1-003 -> EVA-1-003
```

转换必须由测试锁定，并覆盖 BT、ST、UAPR、AP 卡与多位 ALT 后缀。不得按名称、费用或
页面顺序模糊匹配。

### 归并与校验

- 每个外部标准键必须存在于当前官方日文 EVA 目录。
- 普通版、异画与复刻共享标准键时，`Name` 和 `TriggerEffect` 在空白规范化后必须一致。
- 主效果冲突以原始 BT／ST 普通版优先，其次 UAPR／UAPB 普通版；记录发生差异的来源。
  同一最高优先级普通版仍有冲突，或无法确定普通版来源时，整个英文候选文件失效。
- 任一已发现详情请求或解析失败时，候选文件失效。
- 爬取数量不硬编码为 173；以当次发现的唯一详情链接和当前官方目录计算覆盖报告。
- 成功摘要报告外部印刷记录数、唯一标准键数、已翻译标准键数和需要日文回退的键数。

### 文件更新

英文爬虫始终写入显式临时或 cache 路径，不直接覆盖正式文件。只有完整候选文件通过
schema、身份、冲突和覆盖校验后，`download_images.py` 的 source transaction 才能替换
正式英文文件及远端镜像。

## `download_images.py` 集成

菜单选项 1、2、3 保持现有职责。完整发布选项 4 和 5 调整为：

```text
官方日文爬取
  -> ExBurst EVA 英文爬取
  -> 官方目录身份校验与英文匹配
  -> 日文 cloud/unity JSON、英文 JSON 与图片 source transaction
  -> Windows/Android Addressables BuildAll
  -> 本地发布载荷验证
  -> PUBLISH 确认
  -> immutable GitHub Release
```

### 成功路径

- 为英文爬取建立与现有官方 crawl cache 相同层级的 run cache。
- source transaction 同时准备并校验：
  - `ua_cards_cloud.json`
  - `ua_cards_unity.json`
  - `ua_card_text_en.json`
  - 对应 `Assets/RemoteContent/UA-Cards/data` 镜像
  - 本次需要同步的卡图
- 所有准备项成功后，通过现有多文件原子替换入口一起提交。
- 英文正式文件及其远端镜像加入 controlled hashes、run receipt 和恢复校验。
- 完成 source sync 后删除相应 crawl cache。

### ExBurst 失败路径

- ExBurst 网络、解析、身份或冲突失败不会替换任何英文正式文件。
- 若已有有效英文文件，source transaction 使用其现有字节作为本次 Card Content 输入。
- 若从未生成英文文件，允许没有英文资料的发布；客户端英文模式全部回退日文。
- 官方日文目录、图片、Addressables 构建和发布继续执行。
- 控制台与最终发布摘要必须显示：

```text
English translations: retained (<reason>)
```

- 失败原因进入诊断输出，但不伪装成英文资料更新成功。

### 恢复与一致性

- run receipt 记录本次最终采用的英文文件哈希，即使该文件来自上一版。
- 恢复运行必须验证正式英文文件与 receipt 哈希一致。
- 不允许在 source-synced、built 或 validated 阶段替换英文文件后继续恢复。
- 本地发布载荷验证检查 Windows、Android 的英文资料文件存在性与哈希。

## Card Content 交付

英文 JSON 使用独立 Addressables 数据地址，例如：

```text
data/ua_card_text_en
```

它和 `data/ua_cards_unity` 进入同一平台 Card Content 发布载荷、manifest、下载和缓存。
Card Content 更新不要求客户端重新安装。

下载与运行时失败边界分开处理：

- manifest 或 payload 哈希不符仍按现有 Card Content 完整性规则失败。
- 已下载英文 JSON 的 schema 或内容无效时，客户端忽略整个英文目录并回退日文；不让
  非权威翻译阻止游戏使用已验证的官方日文卡牌资料。

## 运行时资料模型

### `UACardTranslationCatalog`

一个轻量运行时目录，负责：

- 从 Card Content 数据载荷读取英文 JSON；
- 严格验证 schema 和重复标准键；
- 建立 `CanonicalKey -> Translation` 只读索引；
- 加载失败时记录单一明确错误并提供空目录。

不为单一实现建立 interface 或持久化 GameObject。目录生命周期跟随现有 Card Content
运行时 owner，避免另建下载或初始化流程。

### `UACardDisplayText`

一个无状态显示辅助入口，接收 `UACardTemplate`、当前语言和翻译目录，返回：

- `Name`
- 有序效果文字
- `TriggerEffect`

它不得修改传入的 `UACardTemplate`。英文记录只有在名称、效果数组和 Trigger 均满足
资料契约时才可使用；否则该张卡完整回退日文，避免名称英文、效果日文的混合显示。

### 日文资料保持权威

以下路径继续直接读取 `UACardTemplate` 日文字段，不经过显示翻译：

- `UACardCatalogAdapter`
- `UACardDataParser`
- `UACardAbilityParser`
- MatchCore `CardDefinition`
- EVA 规则注册表与名称条件
- Trigger 分类、Raid requirement、关键词和伤害解析
- 网络 DTO、牌组档案、CardId 和运行时日志

## Settings

新增卡牌语言枚举：

```csharp
public enum UACardLanguage
{
    Japanese = 0,
    English = 1
}
```

`UASettings` 新增：

```text
PlayerPrefs key: ua.settings.cardLanguage
Default: Japanese
```

读取时只接受已知枚举值；非法值回退 Japanese。setter 立即写入 PlayerPrefs 并保存。

Settings Scene 新增 `Card language` 下拉框，选项固定为 `Japanese`、`English`。语言选择
立即保存，不进入分辨率的 Apply／Keep／Revert 流程。Settings 与卡牌显示画面不同时存在，
返回主菜单后进入牌组或战斗自然使用新选择，因此第一版不增加全局语言变化事件。

`UASettingsSceneBuilder` 继续作为场景权威来源，负责建立、绑定和验证新下拉框。重复构建
必须保持 byte-identical。

## 玩家可见显示范围

所有显示卡名或卡牌效果的 UA 画面必须通过 `UACardDisplayText`，包括：

- Deck Builder 详情名称与效果；
- Deck Builder 卡牌项目与已选牌组条目名称；
- Battle Detail Panel；
- 卡牌选择 Modal、区域 Viewer 和只读卡牌检查器中出现的名称或效果；
- 其他经审计发现的玩家可见卡名与效果绑定。

英文模式的名称搜索同时匹配英文与日文名称。卡牌类型、颜色、费用和 Trigger 类型筛选
继续使用官方资料，不依赖翻译文本。开发日志、规则判定和网络模型不切换语言。

显示格式沿用现有面板结构。英文 Trigger 已包含 `[Draw]` 等标签，UI 不得再无条件追加
第二个 `[Trigger]` 标签；日文与英文均通过同一格式化入口避免 Deck Builder 和 Battle
Detail 各自拼接十个字段。

## 错误处理

- 英文目录不存在：英文模式全部使用日文。
- 英文目录 schema 不支持或 JSON 无效：忽略整个目录并使用日文。
- 单条记录缺失或无效：该标准键完整使用日文。
- CardId 无法计算标准键：使用日文并记录诊断；不得猜测。
- ExBurst 当次失败：发布保留旧英文文件并继续。
- ExBurst 同键冲突：视为英文更新失败，保留旧文件并报告所有冲突来源。
- Card Content manifest 或文件哈希错误：沿用现有完整性失败行为，不把损坏文件当作可用翻译。

## 测试策略

### Python 离线测试

- 从固定页面 fixture 解析英文名称、单段效果、多段效果和 Trigger。
- 无 Trigger 与无主效果卡牌输出稳定占位形式。
- BT、ST、UAPR、AP、ALT1 和 ALT2 卡号产生正确标准键。
- 普通版、异画和复刻内容相同则归并为一条翻译。
- 同标准键英文内容不同则候选更新失败。
- 未知日文卡号、重复键、缺失名称和异常结构失败。
- 任一详情失败时正式英文 JSON 字节不变。
- 成功输出固定排序与稳定 JSON 字节。
- ExBurst 失败时发布流程继续，采用旧英文文件并输出 retained 摘要。
- source transaction 失败时日文、英文、镜像和图片均不产生部分替换。

### Unity EditMode／PlayMode 测试

- 没有 PlayerPrefs 时默认 Japanese。
- Japanese／English 选择保存和非法值回退。
- Settings UI 初始化、立即保存和 Builder 序列化引用。
- Settings Builder 连续执行 byte-identical。
- 有效英文记录正确显示名称、全部效果段和 Trigger。
- 缺失记录、无效记录和损坏目录完整回退日文。
- 英文名称搜索与日文名称搜索均可找到同一卡牌。
- Deck Builder、Battle Detail 和选择／Viewer 画面使用同一格式化结果。
- `UACardCatalogAdapter` 在英文模式下仍收到原始日文字段。
- Raid、Trigger、关键字、名称规则和伤害解析的现有测试保持通过。

### Card Content 与发布测试

- Windows／Android Addressables 包含独立英文数据地址。
- manifest、controlled hashes 和 run receipt 包含英文文件哈希。
- 恢复运行拒绝已被修改的英文正式文件。
- 本地 payload 校验发现英文文件遗漏或哈希不一致。
- ExBurst 失败且旧英文文件有效时允许构建和发布。
- 首次没有英文文件时允许发布且客户端回退日文。
- 成功英文更新可通过 Card Content 下载取得，无需新客户端版本。

## 验收标准

1. 新玩家和清除 PlayerPrefs 后默认显示官方日文名称与效果。
2. Settings 选择 English 后，EVA 卡名、效果和 Trigger 显示 ExBurst 英文资料。
3. 切回 Japanese 后恢复官方日文；重新启动游戏仍保留最后选择。
4. 英文缺失或损坏时不会出现混合语言的单张卡，且游戏仍可正常进行。
5. 英文模式不改变任何 MatchCore、网络同步、牌组资料或规则判定结果。
6. `download_images.py` 选项 4/5 在同一发布流程中爬取、校验并交付英文资料。
7. ExBurst 暂时不可用或发生翻译冲突时保留上一版英文资料，官方内容发布仍可继续。
8. run receipt、恢复流程与本地 payload 验证能够证明日文、英文、图片和发布载荷一致。
9. 英文修正可通过 Card Content 更新交付，不需要发布新游戏客户端。
