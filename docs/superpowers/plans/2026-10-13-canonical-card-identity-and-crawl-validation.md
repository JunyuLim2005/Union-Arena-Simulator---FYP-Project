# 标准卡牌身份与爬取冲突阻断实施计划

> **给执行者：** 必须逐项使用复选框追踪进度。推荐使用 `superpowers:subagent-driven-development`；若在当前会话直接执行，则使用 `superpowers:executing-plans`。每个功能任务必须遵循红—绿—重构，并在提交前使用 `superpowers:verification-before-completion`。

**目标：** 让不同卡包、稀有度与星级的同一卡牌共用玩法规则，同时以受版本控制的人工决议同步玩法资料；任何未知或过期冲突都必须在正式 JSON、Unity 内容构建和 GitHub Release 之前失败。

**架构：** Python 模块 `card_identity.py` 是卡牌资料冲突、严格决议 schema、同步和报告的唯一实现；爬虫只生成完整临时结果，`download_images.py` 在一次可回滚事务中提交 cloud/unity JSON。Unity 构建和 PowerShell 发布通过同一个 Python `validate-pair` 入口重新检查当前资料。MatchCore 只实现同算法的轻量 `UACardIdentity.CanonicalKey`，并把 `EvaRedRuleRegistry` 改为“完整 CardId 精确命中，否则标准键后备”；完整 `CardId` 和 `ImageUrl` 始终保留。

**技术栈：** Python 3 标准库、`unittest`、Unity 6.3、C# 9、Newtonsoft.Json（现有 Unity 包）、NUnit EditMode、Unity Test Framework PlayMode、PowerShell。

## 全局约束

- `/` 前是发行来源；标准卡牌键只取第一个 `/` 后的本体编号，再移除尾部所有 `★` 和“数字之后的尾部英文字母稀有度”。
- `UA19BT/HIQ-1-AP01` 必须保持 `HIQ-1-AP01`；没有 `/`、空前缀、空本体、多余 `/` 或仅星号本体均明确失败，不做猜测。
- `CardId`、`ImageUrl` 是唯一印刷专属字段；其他当前与未来字段默认参与比较。
- 只有 `EffectText*` 和 `TriggerEffect` 使用格式归一化后比较；归一化不得改写显示文本。
- 决议根节点使用 JSON 数组。每项必须且只能包含 `CanonicalKey`、`Members`、`AuthoritativeCardId`、`ExpectedConflicts`、`FieldOverrides`、`Reason` 六个字段；缺失的卡牌字段在 `ExpectedConflicts` 中用 JSON `null` 表示。
- 决议的成员、字段和值快照必须完全匹配当前冲突；新增印刷版本、新字段或值变化都使旧决议失效。
- 若原冲突已消失，仅当当前成员与 `Members` 完全相同，且每个 `ExpectedConflicts` 字段的所有成员都等于已批准最终值时接受；最终值取该字段的 `FieldOverrides`，没有 override 时取 `AuthoritativeCardId` 的审核快照。文本字段继续使用格式归一化比较。决议不删除，继续锁定成员与批准值。
- BT/EXBT 只是人工选择的候选来源，程序不得自动偏好。初始迁移按已确认规则人工录入：UAPR/DC/ST 与星级复刻通常跟随对应 BT/EXBT 的非星版本；`HTR-1-026` 强制 `CardType = フィールド`；`REZ-1-086` 强制 `GeneratedEnergy = 紫1`，不得复制 BT 的错误值 `0`。
- 同步时先复制权威记录的全部非印刷字段，再应用 `FieldOverrides`；每条记录自己的完整 `CardId` 与 `ImageUrl` 不得改变。
- 不引入第三方 Python 包、新数据库、自动选择“正确版本”的启发式或运行时网络请求。
- 保留所有无关未提交文件，尤其 `.plastic/`、`.superpowers/` 与 `BuildStaging/`；每次只暂存当前任务文件。

---

## 文件地图

- 新增 `Tests/UAData/card_identity_vectors.tsv`：Python 与 C# 共用的标准键有效/无效向量。
- 新增 `Tests/UAData/test_card_identity.py`：冲突、决议、报告、同步、原子替换与 CLI 测试。
- 新增 `Assets/Resources/UA-Cards/card_identity.py` 及 `.meta`：标准键、严格 JSON、冲突扫描、决议应用、图片安全名、成对校验与 CLI。
- 修改 `Assets/Resources/UA-Cards/ua-crawler.py`：完整抓取到临时路径，失败不接触正式 JSON。
- 修改 `Tests/UAData/test_eva_crawler.py`：保持 EVA 专用爬虫的全有或全无语义，不允许绕过共享校验写正式目录。
- 修改 `Assets/Resources/UA-Cards/eva_crawler.py`：把专用抓取结果交给共享验证器；仍定位为诊断入口，不直接生成不完整正式目录。
- 修改 `Assets/Resources/UA-Cards/download_images.py`：从临时抓取结果生成并原子提交同步后的 cloud/unity JSON。
- 新增 `Assets/CardContent/Editor/card-identity-resolutions.json` 及 `.meta`：当前冲突的持久化人工决议。
- 修改 `Assets/Resources/UA-Cards/ua_cards_cloud.json`：应用人工决议后的 cloud 资料。
- 修改 `Assets/Resources/UA-Cards/ua_cards_unity.json`：与 cloud 对齐，保留逻辑图片地址。
- 新增 `Assets/CardContent/Editor/CardIdentityPublishGate.cs` 及 `.meta`：Unity 构建前调用只读 `validate-pair`。
- 修改 `Assets/CardContent/Editor/CardContentPublisher.cs`：把资料校验放在任何 Addressables 构建之前。
- 修改 `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`：锁定校验失败时不执行构建。
- 修改 `Tools/publish-card-content.ps1`：在 `gh auth` 和 Release 创建之前再次执行资料校验。
- 修改 `Tools/tests/publish-card-content.tests.ps1`：锁定校验失败时零次调用 `gh`。
- 新增 `Assets/Script/Network/Domain/Model/UACardIdentity.cs` 及 `.meta`：MatchCore 标准键纯函数。
- 新增 `Assets/Tests/EditMode/UACardIdentityTests.cs` 及 `.meta`：读取共享 TSV 向量。
- 修改 `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`：双索引、精确优先、标准键后备与碰撞拒绝。
- 修改 `Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`：EVA-070 跨发行版本和碰撞回归。
- 修改 `Assets/Tests/EditMode/EvaRules069To085Tests.cs`：EVA-080/EVA-085 普通版与星级版回归。

### 任务 1：用同一组向量锁定 Python/C# 标准卡牌键

**文件：**

- 新增：`Tests/UAData/card_identity_vectors.tsv`
- 新增：`Tests/UAData/test_card_identity.py`
- 新增：`Assets/Resources/UA-Cards/card_identity.py`
- 新增：`Assets/Script/Network/Domain/Model/UACardIdentity.cs`
- 新增：`Assets/Tests/EditMode/UACardIdentityTests.cs`

**接口：**

```text
canonical_card_key(card_id: str) -> str
```

```csharp
public static class UACardIdentity
{
    public static string CanonicalKey(string fullCardId);
}
```

- [ ] **步骤 1：写共享向量和失败测试。** TSV 的 `valid` 行固定三列 `Kind<TAB>Input<TAB>Expected`，`invalid` 行固定两列 `Kind<TAB>Input`；字面量 `<EMPTY>` 表示空输入。至少加入：

```text
valid	UA08BT/BLC-1-040R	BLC-1-040
valid	UA08BT/BLC-1-040R★★★	BLC-1-040
valid	UAPR/BLC-1-041UR	BLC-1-041
valid	UA44BT/EVA-1-085R★	EVA-1-085
valid	UA19BT/HIQ-1-AP01	HIQ-1-AP01
valid	UA01BT/CGH-1-077PcR	CGH-1-077
invalid	<EMPTY>
invalid	BLC-1-040R
invalid	UA08BT/
invalid	/EVA-1-085R
invalid	UA44BT/EVA-1-085R/extra
invalid	UA44BT/★★
```

Python 测试用 `csv.reader(..., delimiter="\t")` 读取；C# 测试由 `Application.dataPath/../Tests/UAData/card_identity_vectors.tsv` 读取。同一有效输入必须得到同一 Expected；无效输入在 Python 抛 `ValueError`，C# 抛 `FormatException`。

- [ ] **步骤 2：运行两个红测试。**

```powershell
python -m unittest Tests.UAData.test_card_identity -v
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

预期：Python 因模块不存在失败；EditMode 因 `UACardIdentity` 不存在而编译失败。

- [ ] **步骤 3：实现两个最小纯函数。** Python 使用 `str.rsplit("-", 1)` 与 `re.fullmatch(r"(?P<number>\d+)(?P<rarity>[A-Za-z]+)", suffix)`；C# 使用同义的 `Regex`。处理顺序必须是：严格验证完整 CardId → 取 `/` 后内容 → `TrimEnd('★')` → 只在最后一个 `-` 后段以数字开头且以英文字母结尾时去掉英文字母。比较全部使用 ordinal、区分大小写。

- [ ] **步骤 4：重跑并确认绿色。** 两套测试均通过，特别确认 `AP01` 未被截断。

- [ ] **步骤 5：提交任务 1。**

```powershell
git add -- 'Tests/UAData/card_identity_vectors.tsv' 'Tests/UAData/test_card_identity.py' 'Assets/Resources/UA-Cards/card_identity.py' 'Assets/Resources/UA-Cards/card_identity.py.meta' 'Assets/Script/Network/Domain/Model/UACardIdentity.cs' 'Assets/Script/Network/Domain/Model/UACardIdentity.cs.meta' 'Assets/Tests/EditMode/UACardIdentityTests.cs' 'Assets/Tests/EditMode/UACardIdentityTests.cs.meta'
git commit -m "feat: add canonical card identity"
```

### 任务 2：实现严格冲突扫描、持久化决议和同步

**文件：**

- 修改：`Tests/UAData/test_card_identity.py`
- 修改：`Assets/Resources/UA-Cards/card_identity.py`

**接口：**

```text
PRINTING_FIELDS = frozenset({"CardId", "ImageUrl"})

CardIdentityValidationError(ValueError)
normalize_comparison_text(value: str) -> str
load_json_strict(path: os.PathLike) -> object
load_resolutions(path: os.PathLike) -> list[dict]
find_conflicts(cards: list[dict]) -> list[dict]
synchronize_cards(cards: list[dict], resolutions: list[dict]) -> list[dict]
validate_catalog_pair(
    cloud_cards: list[dict],
    unity_cards: list[dict],
    resolutions: list[dict],
) -> None
format_conflict_report(issues: list[dict]) -> str
```

- [ ] **步骤 1：先写标准键分组与默认比较的红测试。** 覆盖完整 CardId 重复、同标准键多版本、动态新增字段、缺字段与空字段。字段集合取同组所有记录键的并集，排除 `CardId`、`ImageUrl`；不能维护易漏项的白名单。

- [ ] **步骤 2：写文本归一化红测试。** 仅对 `EffectText*`、`TriggerEffect` 做 NFC、CRLF/CR→LF、连续 Unicode 空白→单一空格，并只应用这张固定映射表：`。`/`．`→`.`、`、`/`，`→`,`、`：`→`:`、`；`→`;`、`！`→`!`、`？`→`?`、`（`→`(`、`）`→`)`、`［`→`[`、`］`→`]`、`＜`→`<`、`＞`→`>`、`＋`→`+`、`／`→`/`。测试同时证明：纯空白/换行/上述标点差异不冲突；词序、数值、卡名、条件或效果变化仍冲突；原字符串没有被改写。

- [ ] **步骤 3：写严格决议 schema 红测试。** 覆盖：根节点非数组、重复 JSON key、未知字段、同一 `CanonicalKey` 重复、Members 未排序/重复/缺成员、新成员、AuthoritativeCardId 不在组内、ExpectedConflicts 少字段/多字段/少成员、非文本原值过期、文本归一化值过期、空 Reason、非法 FieldOverrides。`load_json_strict` 必须通过 `json.load(..., object_pairs_hook=...)` 拒绝重复 key。

- [ ] **步骤 4：写同步红测试。** 使用一个两版本样本证明：权威记录的所有非印刷字段先复制，显式 override 后应用；目标版本的 `CardId` 与 `ImageUrl` 逐字节保持；同步后再次扫描为零冲突。再加入 `REZ-1-086` 反例，证明 override `紫1` 胜过权威记录中的错误 `0`。

- [ ] **步骤 5：写报告红测试。** 报告必须包含标准键、全部完整 CardId、发行前缀、冲突字段、各版本原值与文本归一化值、BT 候选、决议缺失/过期原因，以及不填写 `AuthoritativeCardId`/`Reason` 的 JSON 骨架。报告不得自动写决议文件。

- [ ] **步骤 6：运行红测试。**

```powershell
python -m unittest Tests.UAData.test_card_identity -v
```

预期：新增扫描、决议和同步测试失败。

- [ ] **步骤 7：实现最小验证器。** `synchronize_cards` 先验证卡牌数组和唯一完整 CardId，再计算当前冲突；只接受与当前冲突快照完全一致的决议。复制前先深拷贝输入，返回按完整 CardId ordinal 排序的新数组；任何错误只抛 `CardIdentityValidationError`，不写文件。把现有安全文件名规则移为 `card_identity.make_safe_filename(card_id)`，后续 `download_images.py` 只导入该函数，避免循环导入和两份地址算法。

- [ ] **步骤 8：增加 CLI 并保持只读。** 使用标准库 `argparse` 提供：

```powershell
python 'Assets/Resources/UA-Cards/card_identity.py' scan --input <json> --resolutions <json> --report <txt>
python 'Assets/Resources/UA-Cards/card_identity.py' validate-pair --cloud <json> --unity <json> --resolutions <json>
```

`scan` 可写人工报告但不得改输入或决议；`validate-pair` 不写任何文件，失败退出 `1`，成功退出 `0`。成对校验要求 ordered CardId 集相同、所有非图片字段相同、cloud 图片为官方 URL、unity 图片为 `images/<safe-name>`。

- [ ] **步骤 9：运行绿色测试并提交。**

```powershell
python -m unittest Tests.UAData.test_card_identity -v
git add -- 'Tests/UAData/test_card_identity.py' 'Assets/Resources/UA-Cards/card_identity.py' 'Assets/Resources/UA-Cards/card_identity.py.meta'
git commit -m "feat: validate card identity conflicts"
```

### 任务 3：迁移当前冲突到受版本控制的人工决议

**文件：**

- 新增：`Assets/CardContent/Editor/card-identity-resolutions.json`
- 新增：`Assets/CardContent/Editor/card-identity-resolutions.json.meta`
- 修改：`Assets/Resources/UA-Cards/ua_cards_cloud.json`
- 修改：`Assets/Resources/UA-Cards/ua_cards_unity.json`
- 修改：`Tests/UAData/test_card_identity.py`

- [ ] **步骤 1：用新扫描器生成当前报告。**

先用 `apply_patch` 创建内容为 `[]` 的决议文件及 Unity `.meta`，让第一次扫描把所有冲突视为“缺少决议”，而不是把缺文件误报成解析错误。然后运行：

```powershell
python 'Assets/Resources/UA-Cards/card_identity.py' scan --input 'Assets/Resources/UA-Cards/ua_cards_cloud.json' --resolutions 'Assets/CardContent/Editor/card-identity-resolutions.json' --report 'Logs/card-identity-conflicts.txt'
```

首次运行因空决议数组返回非零，但必须生成完整报告。当前预期约 2,588 个多印刷组、33 个非印刷冲突组；这两个数只用于人工比对，不写进运行时代码或长期测试。若实际数量不同，先检查标准键算法、文本归一化和当前 JSON，再继续迁移；不得为了匹配数字跳过字段。

- [ ] **步骤 2：逐组建立决议数组。** `ExpectedConflicts` 从报告逐值抄录；不得只写最终值。采用已确认的人工政策：

  - 同一发行内普通版与 `★`/`★★`/`★★★` 冲突时，以非星版本为权威；
  - UAPR、DC、ST 复刻与 BT/EXBT 冲突时，以对应 BT/EXBT 非星版本为权威；
  - `HTR-1-026` 以 `UA03BT/HTR-1-026U` 为权威，并显式写 `"CardType": "フィールド"`；
  - `REZ-1-086` 不采用 BT 的 `0`，显式写 `"GeneratedEnergy": "紫1"`，Reason 必须记录“BT GeneratedEnergy 为爬取失误”；
  - BT/EXBT 候选之间或上述政策不能唯一决定的组停止迁移并重新人工核对，不得由程序猜测。

- [ ] **步骤 3：加迁移回归测试。** 测试读取真实 cloud/unity/resolutions，断言：决议 schema 有效、当前无未决冲突、成对目录对齐、所有版本 CardId/ImageUrl 保留；并明确断言所有 `HTR-1-026` 为 `フィールド`、所有 `REZ-1-086` 为 `紫1`。不要断言决议总数固定为 33。

- [ ] **步骤 4：运行红测试。**

```powershell
python -m unittest Tests.UAData.test_card_identity -v
```

预期：现有 JSON 尚未同步，所以真实目录回归失败。

- [ ] **步骤 5：通过验证器生成临时同步结果并审查 diff。** 增加仅供受控迁移/流水线使用的 `synchronize` CLI：输入一个 cloud JSON，输出指定的临时 cloud/unity JSON；unity 图片地址使用同模块的 `make_safe_filename`。该命令必须先写、重读和验证两个临时文件，再用原文件备份执行成对替换；第二次替换失败必须恢复第一份。先对临时目录运行一次并执行 `validate-pair`，确认 diff 中每条记录只有已决议的非印刷字段变化；`CardId` 和两侧 `ImageUrl` 均无意外变化。

- [ ] **步骤 6：用同一同步 CLI 原子替换两份正式 JSON。** 这是机械生成步骤；命令在替换前后记录 SHA-256，任一替换失败时恢复原文件。随后立即重跑真实目录测试。

- [ ] **步骤 7：提交决议与资料迁移。** 不提交 `Logs/card-identity-conflicts.txt`。

```powershell
git add -- 'Assets/CardContent/Editor/card-identity-resolutions.json' 'Assets/CardContent/Editor/card-identity-resolutions.json.meta' 'Assets/Resources/UA-Cards/ua_cards_cloud.json' 'Assets/Resources/UA-Cards/ua_cards_unity.json' 'Tests/UAData/test_card_identity.py' 'Assets/Resources/UA-Cards/card_identity.py'
git commit -m "data: resolve current card identity conflicts"
```

### 任务 4：在正式 JSON 替换前接入爬虫和目录生成事务

**文件：**

- 修改：`Assets/Resources/UA-Cards/ua-crawler.py`
- 修改：`Assets/Resources/UA-Cards/eva_crawler.py`
- 修改：`Assets/Resources/UA-Cards/download_images.py`
- 新增：`Tests/UAData/test_ua_crawler.py`
- 修改：`Tests/UAData/test_eva_crawler.py`
- 修改：`Tests/UAData/test_download_images.py`
- 修改：`Tests/UAData/test_card_identity.py`

**接口：**

```text
crawl_ua_cards(
    output_path,
    session=None,
    sleep_func=time.sleep,
) -> list[dict]

build_catalog_pair(
    crawled_cards: list[dict],
    resolutions_path=RESOLUTIONS_FILE,
) -> tuple[list[dict], list[dict]]

replace_catalog_pair_atomically(
    cloud_cards: list[dict],
    unity_cards: list[dict],
    cloud_path=INPUT_FILE,
    unity_path=OUTPUT_FILE,
) -> None
```

- [ ] **步骤 1：写完整爬取红测试。** 用 fake session 覆盖 title-list、card-list、detail、parse 和 KeyboardInterrupt 失败。任何一个失败都必须：返回非零/抛异常；不调用 `save_cards` 写正式路径；目标文件原始 bytes 不变。成功时只在全部 title/card 完成后写一次调用者指定路径，且结果按 CardId 排序。

- [ ] **步骤 2：写目录集成红测试。** `build_catalog_pair` 必须先调用共享同步器，再转换 unity 图片地址并执行 `validate_catalog_pair`。未知冲突、过期决议、重复 CardId 或地址碰撞时，两份正式 JSON bytes 不变。另用集成测试调用任务 3 已实现的 `replace_catalog_pair_atomically`，确认 `download_images.py` 不会绕过它自行写正式文件。

- [ ] **步骤 3：写 EVA 专用入口回归。** `eva_crawler.py` 只允许写显式的临时/诊断输出路径；它使用同一标准键与冲突检查，但不能用只包含 EVA 的结果替换完整正式 cloud/unity 目录。保留现有会话关闭和临时文件清理断言。

- [ ] **步骤 4：运行红测试。**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
```

- [ ] **步骤 5：把 `ua-crawler.py` 改为全有或全无。** 删除每个 title 后的 `save_cards(cards, output_path)` 自动存档；卡表、详情或解析失败不再 `continue`，而是附带 URL/系列上下文抛出。CLI 要求显式 `--output`，先写 `output.tmp`、重新解析验证，再 `os.replace` 到指定输出；调用者不得把正式 cloud 路径当作抓取临时路径。

- [ ] **步骤 6：接入已实现的成对目录事务。** `download_images.py` 复用现有 `select_preferred_cards`，并从 `card_identity` 导入 `make_safe_filename` 与 `replace_catalog_pair_atomically`，不另写重复选择器、地址算法或替换逻辑。成功后 cloud 保留官方 URL，unity 保留逻辑地址。

- [ ] **步骤 7：重跑全部 Python 测试并提交。**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
git add -- 'Assets/Resources/UA-Cards/ua-crawler.py' 'Assets/Resources/UA-Cards/eva_crawler.py' 'Assets/Resources/UA-Cards/download_images.py' 'Tests/UAData/test_ua_crawler.py' 'Tests/UAData/test_eva_crawler.py' 'Tests/UAData/test_download_images.py' 'Tests/UAData/test_card_identity.py'
git commit -m "fix: gate card catalog replacement on identity validation"
```

### 任务 5：在 Unity 构建和 GitHub Release 前再次失败关闭

**文件：**

- 新增：`Assets/CardContent/Editor/CardIdentityPublishGate.cs`
- 修改：`Assets/CardContent/Editor/CardContentPublisher.cs`
- 修改：`Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`
- 修改：`Tools/publish-card-content.ps1`
- 修改：`Tools/tests/publish-card-content.tests.ps1`

**接口：**

```csharp
internal static class CardIdentityPublishGate
{
    internal static void ValidateProductionCatalogs(string projectRoot);
}
```

```csharp
private static void BuildAll(
    AddressableAssetSettings settings,
    bool jsonCatalogCompiled,
    Func<NamedBuildTarget, string[]> getSymbols,
    Action validateCardData,
    Action build);
```

- [ ] **步骤 1：写 Unity 构建阻断红测试。** 扩展现有反射测试：注入一个抛 `InvalidOperationException("card conflict")` 的 `validateCardData`，断言 `buildInvoked == false`；再记录调用顺序，断言成功路径严格为 `validate` 后 `build`。

- [ ] **步骤 2：写 PowerShell 发布阻断红测试。** 为脚本增加可注入的 `CardDataValidationCommand` 测试缝；失败 stub 返回非零时，断言日志中没有 `gh auth status`、`release create`、`release upload` 或 `release edit`。成功 stub 保持全部现有发布测试行为。

- [ ] **步骤 3：运行红测试。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\tests\publish-card-content.tests.ps1'
```

- [ ] **步骤 4：实现唯一的只读验证调用。** `CardIdentityPublishGate` 启动 `FYP_PYTHON` 环境变量指定的解释器；未设置时使用 `python`。固定调用 `card_identity.py validate-pair` 和三条项目内绝对路径；`UseShellExecute=false`，捕获 stdout/stderr，非零退出抛出含报告的 `InvalidOperationException`。不得从 Unity 端重写目录或决议。

- [ ] **步骤 5：把校验放到任何构建动作之前。** 公共 `CardContentPublisher.BuildAll()` 将 gate 注入私有 `BuildAll`；私有方法先检查 Addressables 配置，再执行 `validateCardData()`，最后才 `ConfigureRemoteCatalog`/`build()`。校验失败不得调用 `BuildPlayerContent`、不得发布 staging 目录。

- [ ] **步骤 6：把同一命令放到发布脚本最前端。** 默认 `CardDataValidationCommand` 只运行上述 `validate-pair`；其成功之后才允许继续现有 PublishRoot、manifest、`gh auth` 和 Release 流程。`-ValidateOnly` 也必须执行资料校验。

- [ ] **步骤 7：运行绿色测试并提交。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\tests\publish-card-content.tests.ps1'
git add -- 'Assets/CardContent/Editor/CardIdentityPublishGate.cs' 'Assets/CardContent/Editor/CardIdentityPublishGate.cs.meta' 'Assets/CardContent/Editor/CardContentPublisher.cs' 'Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs' 'Tools/publish-card-content.ps1' 'Tools/tests/publish-card-content.tests.ps1'
git commit -m "build: block unvalidated card content publication"
```

### 任务 6：运行时规则按完整 CardId 优先、标准键后备

**文件：**

- 修改：`Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- 修改：`Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`
- 修改：`Assets/Tests/EditMode/EvaRules069To085Tests.cs`

**接口：**

```csharp
private readonly IReadOnlyDictionary<string, EvaRedCardRule> exactRules;
private readonly IReadOnlyDictionary<string, EvaRedCardRule> canonicalRules;

public bool TryGetRule(string exactCardId, out EvaRedCardRule rule);
```

- [ ] **步骤 1：写规则解析红测试。** 覆盖：

  - `UAPR/EVA-1-070U` 精确命中现有 `Eva070PromoRule`；
  - `UA44BT/EVA-1-070U` 通过 `EVA-1-070` 后备命中同一个 rule 对象；
  - BT 070 登场时与 UAPR 070 都打开 `eva.070promo.on-play.top-three` session，并保留各自 `CardDefinition.CardId`；
  - `UA44BT/EVA-1-080SR`/`★` 和 `UA44BT/EVA-1-085R`/`★` 行为一致；
  - AP 编号不会误归一化；
  - 两个不同完整 CardId 的不同规则若标准键相同，构造器立即抛异常并在消息中列出标准键与两个 CardId；
  - 传入 null、空白或畸形 CardId 时 `TryGetRule` 返回 false，不把格式异常泄漏到对局命令路径。

- [ ] **步骤 2：运行 MatchCore 红测试。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

预期：BT 070 无规则，碰撞也未被拒绝。

- [ ] **步骤 3：构造双只读索引。** 保留现有完整 CardId 重复检查；随后计算每条规则的标准键并拒绝碰撞。`CardIds` 继续返回注册时的完整 CardId；遍历规则生命周期逻辑继续使用唯一 rule 集合，不遍历两个字典造成重复执行。

- [ ] **步骤 4：实现精确优先查询。** 先查 `exactRules`；未命中时尝试 `UACardIdentity.CanonicalKey` 并查 `canonicalRules`。删除旧的仅 `TrimEnd('★')` 后备，因为标准键已覆盖星级、发行来源与稀有度。

- [ ] **步骤 5：运行绿色测试并提交。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
git add -- 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs' 'Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs' 'Assets/Tests/EditMode/EvaRules069To085Tests.cs'
git commit -m "fix: share rules across canonical card identities"
```

### 任务 7：端到端验证与范围审计

**文件：** 只验证；除修复验证发现的问题外，不新增功能。

- [ ] **步骤 1：运行全部 Python 资料测试。**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
```

预期：全部通过；真实目录回归确认 HTR 与 REZ 特例，并确认没有未知/过期决议。

- [ ] **步骤 2：直接运行生产资料只读校验。**

```powershell
python 'Assets/Resources/UA-Cards/card_identity.py' validate-pair --cloud 'Assets/Resources/UA-Cards/ua_cards_cloud.json' --unity 'Assets/Resources/UA-Cards/ua_cards_unity.json' --resolutions 'Assets/CardContent/Editor/card-identity-resolutions.json'
```

预期：退出 `0`，不改任何文件。

- [ ] **步骤 3：运行相关 Unity 与发布脚本测试。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\tests\publish-card-content.tests.ps1'
```

预期：四条命令均退出 `0`，零失败。

- [ ] **步骤 4：运行全量 Unity 回归。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode
```

预期：所有相关测试通过。若仍出现已知的两个 scene-copy audit 失败，必须确认名称和失败内容与本分支基线完全相同并在交付中单独披露；不得将其写成“全绿”。

- [ ] **步骤 5：审计 diff、数据与工作区。**

```powershell
git diff --check 36574142..HEAD
git diff --name-only 36574142..HEAD
git status --short
```

逐项确认：没有修改牌组/快照/网络 DTO 的 CardId；没有把 ImageUrl 标准化；没有提交 `Logs/`、`.plastic/`、`.superpowers/` 或 `BuildStaging/`；决议文件是唯一持久化人工结论；BT 没有被程序硬编码为自动权威来源。

- [ ] **步骤 6：记录最终验收证据。** 交付说明必须包含：

```text
UA44BT/EVA-1-070U 与 UAPR/EVA-1-070U 命中相同登场时规则，但保留各自完整 CardId。
HTR-1-026 的所有印刷版本输出 CardType=フィールド。
REZ-1-086 的所有印刷版本输出 GeneratedEnergy=紫1；BT 的 0 仍在 ExpectedConflicts/Reason 中作为爬取失误证据。
新增印刷版本、字段或值变化会令旧决议过期，并在正式 JSON、Unity 构建及 GitHub Release 前失败。
```

### 任务 8：允许已审核冲突安全收敛

**文件：**

- 修改：`Tests/UAData/test_card_identity.py`
- 修改：`Assets/Resources/UA-Cards/card_identity.py`

- [ ] **步骤 1：写安全收敛红测试。** 覆盖：权威快照为 A、原始 A/B 后续变为 A/A 时成功；override 为 C、后续变为 C/C 时成功；后续变为 B/B 时失败；成员增加或减少时失败。

- [ ] **步骤 2：运行聚焦红测试。** 确认成功案例因 `Resolution is stale because the raw group no longer has the reviewed conflicts.` 失败，而安全案例仍保持失败。

- [ ] **步骤 3：实现最小判定。** 对没有出现在当前冲突表中的持久化决议，读取当前标准键分组；要求成员完全相同，并逐个 `ExpectedConflicts` 字段验证所有成员都匹配批准最终值。复用 `_expected_matches`，不新增另一套文本比较规则。任何条件不满足时保留明确的 stale-resolution 错误。

- [ ] **步骤 4：运行聚焦测试、全部 UAData 测试和发布脚本测试。** 不执行真实爬取、图片下载、Unity 内容构建或 GitHub Release。

- [ ] **步骤 5：使用 `CardContentPublish/.runs/stein_gate.crawl.json` 只读调用 `build_catalog_pair`。** 确认 11,043 条缓存可经过 AP 去重和持久化决议同步，不修改正式 JSON 与缓存文件。
