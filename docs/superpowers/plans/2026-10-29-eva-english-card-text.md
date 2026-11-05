# EVA 英文卡牌文字与语言切换 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** 从 ExBurst 爬取 EVA 英文名称、效果与 Trigger，通过现有 Card Content 管线交付，并让玩家在 Settings 中以日文为默认值切换英文显示。

**Architecture:** 官方日文 `UACardTemplate` 继续作为唯一玩法资料；独立的 `ua_card_text_en.json` 按标准卡牌键保存英文显示文字。`download_images.py` 把英文候选纳入同一 source transaction 与 Addressables 发布，运行时以只读翻译目录解析显示文字，任何英文失败都完整回退日文。

**Tech Stack:** Python 3、`requests`、BeautifulSoup、`unittest`、Unity 6.0.3.9f1、C#、Newtonsoft.Json、Addressables、NUnit、PlayerPrefs、TextMeshPro。

**Spec:** `docs/superpowers/specs/2026-10-29-eva-english-card-text-design.md`

**执行修订（2026-11-06，用户确认）：** 保持 `new-ui` 风格，不创建 worktree。
主效果采用普通版：原始 BT／ST 普通版优先于 UAPR／UAPB 普通版与异画；报告差异来源，
名称、Trigger 与最高优先级普通版冲突仍失败。本文原有“任一版本差异即拒绝”测试改为
验证未能由该已确认优先级解决的冲突。其余数据、回退和玩法隔离约束不变。

**执行结果：** 功能与本地数据交付已实施。详细证据、实际执行命令的调整及验收边界见
`docs/superpowers/reports/2026-11-06-eva-english-implementation.md`。
首次安装复用了已验证日文快照，分别执行真实 source transaction、双平台 BuildAll 和
ValidateOnly，没有远端发布。独立 Windows Player 手动验收仍未执行，保留未勾选。

## Global Constraints

- 第一版只爬取 `https://exburst.dev/ua/series/EVA`。
- 只翻译 `Name`、`EffectText`、`TriggerEffect`；其余玩法字段保持官方日文资料。
- 默认语言固定为 `Japanese`；PlayerPrefs key 固定为 `ua.settings.cardLanguage`。
- MatchCore、`UACardCatalogAdapter`、网络 DTO、牌组 JSON 和规则解析不得读取英文翻译。
- 英文 Addressables 地址固定为 `data/ua_card_text_en`。
- ExBurst 更新失败、页面结构改变或同键翻译冲突时，保留上一版有效英文文件并继续官方内容发布。
- 第一次没有英文文件时允许发布，客户端英文模式全部回退日文。
- 不新增依赖；复用现有 requests、BeautifulSoup、Newtonsoft.Json 与 Addressables。
- ExBurst 请求使用 20 秒超时、有限重试与至少 0.5 秒请求间隔。
- 正式英文 JSON 按 `CanonicalKey` ordinal 排序，不写爬取时间；`SchemaVersion` 固定为 1。
- 实施和发布前确认 ExBurst 使用条款或取得翻译再发布许可；JSON 保留固定来源 URL。

## Review Focus

- 任一详情页超时、HTTP 失败或结构改变：Task 1 的部分失败测试必须证明候选整体失效且既有正式英文文件字节不变。
- 旧正式英文文件或远端镜像已经损坏：Task 2 的受控内容损坏测试必须证明流程在 Addressables 构建前停止，不能把损坏内容当成 `retained`。
- 普通版、异画与复刻归一到同一标准键：Task 1 的归并测试必须证明规范化后完全一致才合并，任一字段冲突则拒绝整批候选。
- 英文 Addressable 缺失、加载异常或加载期间取消：Task 4 的 loader 测试必须区分“日文成功并回退”和“取消整个操作”。
- 未知 schema、重复 JSON property、无效记录或非法语言 PlayerPrefs：Task 5 的目录与 Settings 测试必须证明目录/单卡完整回退日文，且不修改权威 `UACardTemplate`。

---

## 文件结构

### 新增文件

- `Assets/Resources/UA-Cards/eva_en_crawler.py`：发现、解析、归并与生成英文候选。
- `Tests/UAData/test_eva_en_crawler.py`：英文爬虫离线测试。
- `Assets/Script/CardTemplate&Database/UA/UACardTranslationCatalog.cs`：严格翻译目录。
- `Assets/Script/CardTemplate&Database/UA/UACardDisplayText.cs`：显示解析、格式化与搜索。
- `Assets/Script/Editor/Tests/UACardTranslationTests.cs`：运行时翻译测试。
- `Assets/Resources/UA-Cards/ua_card_text_en.json`：正式英文资料。
- `Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json`：逐字节一致的远端镜像。

### 主要修改文件

- `Assets/Resources/UA-Cards/download_images.py` 与 `Tests/UAData/test_download_images.py`。
- `Assets/CardContent/Editor/CardContentNaming.cs`、`CardContentGroupConfigurator.cs`、`CardContentPublisher.cs` 及对应 EditMode 测试。
- `Assets/CardContent/Runtime/Data/CardContentData.cs`、`AddressableCardDataLoader.cs`、backend/coordinator 接口及对应测试。
- `Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs`。
- `Assets/Script/Network/Presentation/UASettings.cs`、`UASettingsUI.cs`。
- `Assets/Script/Editor/UASettingsSceneBuilder.cs`、`UANetworkBuildVerifier.cs` 与 Settings 测试。
- `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`、`UADeckEntryUI.cs`。
- `Assets/Script/Battle/UA/UABattleDetailPanel.cs`。
- `docs/card-content-publishing.md`。

Unity 为新增的 Python、C#、JSON 资产产生的 `.meta` 必须随对应任务提交；不要手写 GUID。

---

### Task 1: ExBurst EVA 英文爬虫

**Files:**
- Create: `Assets/Resources/UA-Cards/eva_en_crawler.py`
- Create: `Tests/UAData/test_eva_en_crawler.py`
- Generated: `Assets/Resources/UA-Cards/eva_en_crawler.py.meta`

**Interfaces:**
- Consumes: `card_identity.canonical_card_key(card_id: str) -> str`、官方 crawl cache JSON。
- Produces: `discover_card_links`、`parse_card_page`、`external_card_key`、`build_catalog`、`crawl`。

- [x] **Step 1: 写 payload、身份与冲突失败测试**

```python
def test_external_card_key_removes_alt_and_reuses_identity(self):
    self.assertEqual(
        self.crawler.external_card_key("UA44BT-EVA-1-003-ALT2"),
        "EVA-1-003",
    )
    self.assertEqual(
        self.crawler.external_card_key("UAPB-EVA-AP01"),
        "EVA-AP01",
    )

def test_parse_card_page_reads_flattened_nuxt_fields(self):
    payload = [
        ["ShallowReactive", 1], {"data": 2},
        ["ShallowReactive", 3],
        {"card-detail:ua:en:UA44BT-EVA-1-003": 4},
        {"card": 5},
        {"cardno": 6, "name": 7, "effect": 8, "trigger": 9},
        "UA44BT-EVA-1-003", "Rei Ayanami",
        "[Your Turn] First.@[On Play] Second.",
        {"kind": 10, "text": 11}, "Draw", "Draw a card.",
    ]
    html = '<script type="application/json">' + json.dumps(payload) + "</script>"

    record = self.crawler.parse_card_page(html)

    self.assertEqual(record["CanonicalKey"], "EVA-1-003")
    self.assertEqual(record["EffectText"],
                     ["[Your Turn] First.", "[On Play] Second."])
    self.assertEqual(record["TriggerEffect"], "[Draw] Draw a card.")

def test_build_catalog_rejects_conflicting_variants(self):
    records = [
        translation("UA44BT-EVA-1-003", effect="A"),
        translation("UA44BT-EVA-1-003-ALT1", effect="B"),
    ]
    with self.assertRaisesRegex(ValueError, "EVA-1-003"):
        self.crawler.build_catalog(
            records, [official("UA44BT/EVA-1-003U")]
        )
```

同文件覆盖：系列页链接去重、无 Trigger 输出 `-`、无主效果输出空数组、BT/ST/UAPR/AP 与多位 ALT 后缀、未知官方键拒绝、普通版与异画规范化后相同则归并、任一详情失败时旧输出字节不变、未知字段拒绝、固定 `Source`、稳定排序与稳定 JSON 字节。

- [x] **Step 2: 运行测试确认红灯**

```powershell
python -m unittest Tests.UAData.test_eva_en_crawler -v
```

Expected: FAIL，`eva_en_crawler.py` 尚不存在。

- [x] **Step 3: 实现最小解析与 CLI**

```python
BASE_URL = "https://exburst.dev"
EVA_SERIES_URL = f"{BASE_URL}/ua/series/EVA"
REQUEST_TIMEOUT = 20
REQUEST_DELAY = 0.5
ALT_SUFFIX = re.compile(r"-ALT\d+$", re.IGNORECASE)
CARD_NUMBER = re.compile(
    r"^(?P<source>[A-Z0-9]+)-(?P<printed>[A-Z0-9]+(?:-[A-Z0-9]+)+)$"
)

@dataclass(frozen=True)
class EnglishCrawlReport:
    printing_count: int
    canonical_count: int
    translated_count: int
    fallback_count: int

def external_card_key(card_number):
    base = ALT_SUFFIX.sub("", card_number.strip())
    match = CARD_NUMBER.fullmatch(base)
    if match is None:
        raise ValueError(f"Invalid ExBurst card number: {card_number}")
    return canonical_card_key(
        f"{match.group('source')}/{match.group('printed')}"
    )

def _slot(payload, reference):
    if not isinstance(reference, int) or reference < 0:
        return None
    value = payload[reference]
    while (isinstance(value, list) and len(value) == 2
           and value[0] in {"ShallowReactive", "Reactive"}):
        value = payload[value[1]]
    return value
```

`parse_card_page` 必须从含 `card-detail:ua:en:` 的 `application/json` script 读取 `cardno`、`name`、`effect`、`trigger.kind`、`trigger.text`；效果以 `@` 分段。`crawl` 使用临时文件、重新载入验证和 `os.replace`，并拒绝把 `--output` 指向两份正式英文路径。

CLI 精确参数：

```text
--official-catalog <official crawl cache>
--output <tag-scoped English crawl cache>
```

- [x] **Step 4: 运行爬虫与身份回归测试**

```powershell
python -m unittest Tests.UAData.test_eva_en_crawler Tests.UAData.test_card_identity -v
```

Expected: PASS，测试不访问网络。

- [x] **Step 5: 提交**

```powershell
git add -- 'Assets/Resources/UA-Cards/eva_en_crawler.py' 'Assets/Resources/UA-Cards/eva_en_crawler.py.meta' 'Tests/UAData/test_eva_en_crawler.py'
git commit -m "feat: crawl EVA English card text"
```

---

### Task 2: 英文候选进入 source transaction

**Files:**
- Modify: `Assets/Resources/UA-Cards/download_images.py`
- Modify: `Tests/UAData/test_download_images.py`

**Interfaces:**
- Consumes: Task 1 CLI 与 schema。
- Produces: `english_crawl_cache_path(tag)`、`EnglishCatalogSelection`，以及扩充后的 `SourceUpdateReport`。

- [x] **Step 1: 写成功更新、失败保留、首次缺失和原子回滚测试**

```python
def test_english_crawl_failure_retains_previous_and_continues(self):
    previous = valid_english_bytes()
    self.english.parent.mkdir(parents=True, exist_ok=True)
    self.english.write_bytes(previous)
    self.english_mirror.parent.mkdir(parents=True, exist_ok=True)
    self.english_mirror.write_bytes(previous)
    runner = self._preflight(
        self._result(),
        self._result(9, stderr="ExBurst unavailable"),
        self._result(),
        self._result(),
    )

    report = self.downloader.run_publish_pipeline(
        "cards-english-retained",
        command_runner=runner,
        input_func=lambda prompt: "",
    )

    self.assertEqual(report.source_update.english_status, "retained")
    self.assertEqual(self.english.read_bytes(), previous)
    self.assertIn("unity", self._command_kinds(runner))

def test_first_english_failure_continues_without_translation(self):
    report = self._run_with_failed_english_crawler(
        "cards-no-english-yet"
    )
    self.assertEqual(report.source_update.english_status, "unavailable")
    self.assertFalse(self.english.exists())
```

在现有 transaction rollback 测试中，模拟最后替换英文镜像时抛出 `OSError`，断言 cloud、unity、两个英文目标、主镜像和图片全部恢复。另测试：旧正式英文文件 schema 损坏、旧文件与镜像字节不同都会在 Unity/Addressables 命令前失败；`source-synced` receipt 记录最终采用的英文 SHA-256，随后修改英文文件时恢复运行因 hash mismatch 被拒绝。

- [x] **Step 2: 运行测试确认红灯**

```powershell
python -m unittest Tests.UAData.test_download_images.PublishPipelineTests Tests.UAData.test_download_images.DownloaderFlowTests -v
```

Expected: FAIL，缺少英文 cache、状态与事务参数。

- [x] **Step 3: 实现路径、选择结果和事务参数**

```python
ENGLISH_TEXT_FILE = SCRIPT_DIRECTORY_PATH / "ua_card_text_en.json"
REMOTE_ENGLISH_TEXT_FILE = (
    PROJECT_ROOT / "Assets" / "RemoteContent" / "UA-Cards" / "data"
    / "ua_card_text_en.json"
)
ENGLISH_CRAWLER = SCRIPT_DIRECTORY_PATH / "eva_en_crawler.py"

def english_crawl_cache_path(tag):
    return RUN_RECEIPT_ROOT / f"{tag}.english-crawl.json"

@dataclass(frozen=True)
class EnglishCatalogSelection:
    raw_bytes: object
    status: str
    detail: str
    translation_count: int
```

选择顺序固定为：候选完整有效 → `updated`；候选失败但旧正式文件完整有效 → 原字节 `retained`；候选和旧文件都不存在 → `unavailable`。如果旧正式文件存在但 schema、标准键或镜像校验失败，这属于受控内容损坏而不是 ExBurst 暂时失败，必须在 Addressables 构建前停止发布。扩充 `commit_source_transaction(..., english_bytes=None, english_path=..., english_mirror_path=...)`，非空时把两份英文目标交给同一次 `replace_files_atomically`。

`SourceUpdateReport` 增加：

```python
english_status: str
english_detail: str
english_translations: int
```

`CONTROLLED_GIT_PATHS` 加入 Resources 英文文件和 RemoteContent 英文镜像。

- [x] **Step 4: 接入发布阶段与 cache 生命周期**

官方 crawler 成功后运行英文 crawler；只捕获英文子进程的 `RuntimeError` 并继续，`KeyboardInterrupt` 继续向上传播。调用形态固定为：

```python
source_report = _perform_source_sync(
    crawl_output,
    full_image_verification,
    english_output if english_output.exists() else None,
    english_error,
)
```

只有 source receipt 写入成功后才删除两份 crawl cache。receipt 的 controlled hashes 必须包含本次最终采用的两份英文文件；恢复 `source-synced`、`built` 或 `validated` receipt 时先验证这些 hashes，且不得重爬或替换英文文件。摘要固定输出：

```text
English translations: updated|retained|unavailable (<detail>)
```

- [x] **Step 5: 运行全部 Python 数据测试**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
```

Expected: PASS；官方 crawler 失败仍阻断，英文 crawler 失败不阻断。

- [x] **Step 6: 提交**

```powershell
git add -- 'Assets/Resources/UA-Cards/download_images.py' 'Tests/UAData/test_download_images.py'
git commit -m "feat: retain EVA translations in card publishing"
```

---

### Task 3: 配置英文 Addressables 数据资产

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentNaming.cs`
- Modify: `Assets/CardContent/Editor/CardContentGroupConfigurator.cs`
- Modify: `Assets/CardContent/Editor/CardContentPublisher.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`

**Interfaces:**
- Consumes: Task 2 的正式文件与镜像。
- Produces: `EnglishDataSourcePath`、`EnglishDataAddress`、`EnglishDataLabel` 与 Addressables entry。

- [x] **Step 1: 写命名、可选缺失与镜像验证测试**

```csharp
[Test]
public void EnglishCardTextNamingContractIsStable()
{
    Assert.That(CardContentNaming.EnglishDataSourcePath, Is.EqualTo(
        "Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json"));
    Assert.That(CardContentNaming.EnglishDataAddress,
        Is.EqualTo("data/ua_card_text_en"));
    Assert.That(CardContentNaming.EnglishDataLabel,
        Is.EqualTo("ua-card-text-en"));
}
```

另测试：两份英文都不存在时配置成功；两份存在且相同则 entry 位于 `cards-data`；只存在一份、字节不同、错误根结构或重复键时失败；Windows/Android 构建输入均包含该 entry，缺少 entry 时本地发布载荷验证失败。

- [x] **Step 2: 运行 Card Content EditMode 确认红灯**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: FAIL，缺少常量和配置 overload。

- [x] **Step 3: 实现第二数据资产**

```csharp
public const string EnglishDataSourcePath =
    "Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json";
public const string EnglishDataAddress = "data/ua_card_text_en";
public const string EnglishDataLabel = "ua-card-text-en";
```

`CardContentGroupConfigurator` 增加生产路径：

```csharp
public const string EnglishCardTextPath =
    "Assets/Resources/UA-Cards/ua_card_text_en.json";
```

现有四参数 `Configure` 保持相容；新增 `Configure(AddressableAssetSettings settings, string sourceRoot, string jsonPath, string dataPath, string englishJsonPath, string englishDataPath)` overload。英文 pair 都缺失时跳过，只缺一边或字节不同则抛 `InvalidOperationException`。存在时以独立 address/label 加入现有 `cards-data` group，继续 `PackTogether`，不新建 group。

- [x] **Step 4: 运行 Publisher 与配置测试**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: PASS；测试 bundle 同时含主卡牌与英文 TextAsset。

- [x] **Step 5: 提交**

```powershell
git add -- 'Assets/CardContent/Editor/CardContentNaming.cs' 'Assets/CardContent/Editor/CardContentGroupConfigurator.cs' 'Assets/CardContent/Editor/CardContentPublisher.cs' 'Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs'
git commit -m "feat: package English card text with card content"
```

---

### Task 4: 可选载入英文 Card Content

**Files:**
- Modify: `Assets/CardContent/Runtime/Data/CardContentData.cs`
- Modify: `Assets/CardContent/Runtime/Data/AddressableCardDataLoader.cs`
- Modify: `Assets/CardContent/Runtime/Backend/ICardContentBackend.cs`
- Modify: `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs`
- Modify: `Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`
- Modify: `Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs`

**Interfaces:**
- Consumes: Task 3 的 `data/ua_card_text_en` 可选 Addressables 资产。
- Produces: `CardContentPayload`、`TryGetEnglishTextJson`；backend 的 `LoadCardDataAsync` 返回 `CardContentBackendResult<CardContentPayload>`。

- [x] **Step 1: 写组合载入与非阻断测试**

```csharp
[Test]
public async Task LoadAsyncReturnsMainAndOptionalEnglishText()
{
    var loader = LoaderWithAssets(
        (CardContentData.Address, "[{\"CardId\":\"A\"}]"),
        (CardContentData.EnglishTextAddress,
            "{\"SchemaVersion\":1,\"Translations\":[]}"));

    CardContentBackendResult<CardContentPayload> result =
        await loader.LoadAsync(CancellationToken.None);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.Value.CardJson, Does.Contain("CardId"));
    Assert.That(result.Value.EnglishTextJson, Does.Contain("SchemaVersion"));
    Assert.That(result.Value.EnglishTextError, Is.Null);
}
```

再测试英文 address 缺失和英文 asset exception 都返回成功主载荷；主 address 缺失仍失败；英文载入期间取消返回 `Cancelled`；`Clear()` 同时清空两份。

- [x] **Step 2: 运行测试确认红灯**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: 编译或测试 FAIL。

- [x] **Step 3: 实现组合载荷**

```csharp
public sealed class CardContentPayload
{
    public CardContentPayload(string cardJson, string englishTextJson = null,
        string englishTextError = null)
    {
        CardJson = cardJson;
        EnglishTextJson = englishTextJson;
        EnglishTextError = englishTextError;
    }

    public string CardJson { get; }
    public string EnglishTextJson { get; }
    public string EnglishTextError { get; }
}
```

`CardContentData` 增加 `EnglishTextAddress = "data/ua_card_text_en"`、`TryGetEnglishTextJson` 与 `SetValidated(CardContentPayload)`。只对 `CardJson` 执行现有权威资料 validator；保存英文原文供上层严格解析。保留 `SetValidated(string)` 测试 overload；`Clear()` 同时清除英文。

- [x] **Step 4: 修改 loader、backend 与 coordinator 签名**

统一改为：

```csharp
Task<CardContentBackendResult<CardContentPayload>> LoadCardDataAsync(
    CancellationToken cancellationToken);
```

loader 先加载必需主 address，再尝试英文 address。英文缺失或非取消失败写入 `EnglishTextError` 并整体成功；取消传播。Coordinator 激活主 JSON 后保存英文原文，英文 warning 不触发恢复旧版本或首次安装 fatal。更新 `FakeCardContentBackend` 和两个 inline fake backend 的泛型与 queue。

- [x] **Step 5: 运行 Card Content 回归**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: 两个命令 PASS；主资料失败语义不变。

- [x] **Step 6: 提交**

```powershell
git add -- 'Assets/CardContent/Runtime/Data/CardContentData.cs' 'Assets/CardContent/Runtime/Data/AddressableCardDataLoader.cs' 'Assets/CardContent/Runtime/Backend/ICardContentBackend.cs' 'Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs' 'Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs' 'Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs' 'Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs' 'Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs' 'Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs'
git commit -m "feat: load optional English card text data"
```

---

### Task 5: 严格翻译目录与显示模型

**Files:**
- Create: `Assets/Script/CardTemplate&Database/UA/UACardTranslationCatalog.cs`
- Create: `Assets/Script/CardTemplate&Database/UA/UACardDisplayText.cs`
- Create: `Assets/Script/Editor/Tests/UACardTranslationTests.cs`
- Modify: `Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs`
- Modify: `Assets/Script/Network/Presentation/UASettings.cs`
- Modify: `Assets/Tests/PlayMode/UASettingsTests.cs`
- Generated: 三个新增资产的 `.meta`

**Interfaces:**
- Consumes: `CardContentData.TryGetEnglishTextJson`、`UACardIdentity.CanonicalKey`。
- Produces: `UACardLanguage`、`UASettings.CardLanguage`、`Parse`、`Activate`、`Reload`、`TryGet`、`Resolve`、`FormatDetails`、`MatchesName`。

- [x] **Step 1: 写 schema、整卡回退和日文权威测试**

```csharp
[Test]
public void CardLanguageDefaultsToJapaneseAndRejectsUnknownStoredValues()
{
    Assert.That(UASettings.CardLanguage,
        Is.EqualTo(UACardLanguage.Japanese));
    PlayerPrefs.SetInt(UASettings.CardLanguageKey, 99);
    Assert.That(UASettings.CardLanguage,
        Is.EqualTo(UACardLanguage.Japanese));
}

[Test]
public void EnglishViewUsesAllTranslatedFieldsWithoutMutatingTheCard()
{
    UACardTemplate card = JapaneseCard("UA44BT/EVA-1-003U");
    UACardTranslationCatalog catalog = UACardTranslationCatalog.Parse(
        EnglishJson("EVA-1-003", "Rei Ayanami",
            new[] { "[Your Turn] Gain 1000 BP." },
            "[Draw] Draw a card."),
        new[] { card });

    UACardTextView view = UACardDisplayText.Resolve(
        card, UACardLanguage.English, catalog);

    Assert.That(view.Name, Is.EqualTo("Rei Ayanami"));
    Assert.That(view.TriggerEffect, Is.EqualTo("[Draw] Draw a card."));
    Assert.That(card.Name, Is.EqualTo("綾波 レイ"));
    Assert.That(card.TriggerEffect, Does.StartWith("[ドロー]"));
}
```

覆盖：未知 schema、错误 `Source` 与重复 property 使目录整体拒绝；重复标准键拒绝；未知官方键跳过；单条无效整卡回退；日文模式忽略翻译；格式化不产生 `[Trigger] [Draw]`；双语名称搜索。

- [x] **Step 2: 运行 EditMode 确认红灯**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
```

Expected: 编译 FAIL，缺少语言模型和翻译目录。

- [x] **Step 3: 实现语言枚举与 PlayerPrefs 属性**

在 `UASettings.cs` 增加：

```csharp
public enum UACardLanguage { Japanese = 0, English = 1 }

internal const string CardLanguageKey = "ua.settings.cardLanguage";

public static UACardLanguage CardLanguage
{
    get => PlayerPrefs.GetInt(CardLanguageKey, 0) == 1
        ? UACardLanguage.English : UACardLanguage.Japanese;
    set
    {
        if (value != UACardLanguage.Japanese &&
            value != UACardLanguage.English)
            throw new ArgumentOutOfRangeException(nameof(value));
        PlayerPrefs.SetInt(CardLanguageKey, (int)value);
        PlayerPrefs.Save();
    }
}
```

`ResetForTests` 删除该 key；第一版不增加语言变化事件。

- [x] **Step 4: 实现目录 API**

```csharp
public sealed class UACardTranslationCatalog
{
    public static UACardTranslationCatalog Empty { get; }
    public static UACardTranslationCatalog Current { get; private set; }

    public static UACardTranslationCatalog Parse(
        string json, IEnumerable<UACardTemplate> officialCards);
    public static void Activate(UACardTranslationCatalog catalog);
    public static void Reload(IEnumerable<UACardTemplate> officialCards);
    public bool TryGet(string canonicalKey,
        out UACardTranslation translation);
}
```

`Parse` 使用 `JsonTextReader`、`DateParseHandling.None`，并以 `JsonLoadSettings.DuplicatePropertyNameHandling.Error` 载入。根只接受 `SchemaVersion`、`Source`、`Translations`，要求 schema 为 `1`、Source 精确为 `https://exburst.dev/ua/series/EVA`。根错误返回 `Empty` 并记录一次 error；单条错误跳过该键并 warning。`Reload` 优先 Card Content 英文原文，否则读取 `Resources/UA-Cards/ua_card_text_en`。

- [x] **Step 5: 实现显示值、格式化与搜索**

```csharp
public readonly struct UACardTextView
{
    public UACardTextView(string name, IReadOnlyList<string> effects,
        string triggerEffect)
    {
        Name = name;
        Effects = effects;
        TriggerEffect = triggerEffect;
    }
    public string Name { get; }
    public IReadOnlyList<string> Effects { get; }
    public string TriggerEffect { get; }
}

public static class UACardDisplayText
{
    public static UACardTextView Resolve(UACardTemplate card) => Resolve(
        card, UASettings.CardLanguage, UACardTranslationCatalog.Current);
    public static UACardTextView Resolve(UACardTemplate card,
        UACardLanguage language, UACardTranslationCatalog catalog);
    public static string FormatDetails(UACardTemplate card);
    public static bool MatchesName(UACardTemplate card, string keyword);
}
```

日文 effects 只收集 `EffectText1..10` 非空且非 `-` 的值。`FormatDetails` 使用现有 BP/Energy/Cost 排版，把 Trigger 本身作为最后一行，不再添加通用 `[Trigger]`。`MatchesName` 以 `OrdinalIgnoreCase` 同时匹配日文和有效英文。

- [x] **Step 6: 数据库解析成功后重载目录**

`UACardDatabase.ParseData` 完成 `Templates` 后调用：

```csharp
UACardTranslationCatalog.Reload(Templates.Values);
```

主 JSON 解析失败时不得替换当前翻译目录。

- [x] **Step 7: 运行翻译、Settings 属性与 MatchCore 回归**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: PASS。

- [x] **Step 8: 提交**

```powershell
git add -- 'Assets/Script/CardTemplate&Database/UA/UACardTranslationCatalog.cs' 'Assets/Script/CardTemplate&Database/UA/UACardTranslationCatalog.cs.meta' 'Assets/Script/CardTemplate&Database/UA/UACardDisplayText.cs' 'Assets/Script/CardTemplate&Database/UA/UACardDisplayText.cs.meta' 'Assets/Script/Editor/Tests/UACardTranslationTests.cs' 'Assets/Script/Editor/Tests/UACardTranslationTests.cs.meta' 'Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs' 'Assets/Script/Network/Presentation/UASettings.cs' 'Assets/Tests/PlayMode/UASettingsTests.cs'
git commit -m "feat: resolve localized EVA card display text"
```

---

### Task 6: Settings Card language 下拉框

**Files:**
- Modify: `Assets/Script/Network/Presentation/UASettingsUI.cs`
- Modify: `Assets/Script/Editor/UASettingsSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UASettingsSceneBuilderTests.cs`
- Modify: `Assets/Tests/PlayMode/UASettingsTests.cs`
- Generated: `Assets/Scenes/UA/UA Settings.unity`

**Interfaces:**
- Consumes: Task 5 的 `UACardLanguage` 与 `UASettings.CardLanguage`。
- Produces: serialized `cardLanguageDropdown` 与权威 Settings Scene 结构。

- [x] **Step 1: 写下拉框立即保存测试**

```csharp
[Test]
public void LanguageDropdownSavesWithoutDisplayApply()
{
    SettingsFixture ui = CreateFixture();
    ui.Language.value = 1;
    Assert.That(UASettings.CardLanguage,
        Is.EqualTo(UACardLanguage.English));
    Assert.That(ui.Apply.interactable, Is.False);
}
```

Builder 测试要求第三个 dropdown 名称 `Card language dropdown`，选项精确为 `Japanese`、`English`，引用非空，重复构建 byte-identical。

- [x] **Step 2: 运行 Settings 测试确认红灯**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
```

Expected: FAIL，缺少下拉框、引用与场景结构。

- [x] **Step 3: 实现 UI、Builder 与 verifier**

`UASettingsUI` 增加 `cardLanguageDropdown`，`Awake` 固定两个选项，`OnEnable` 以 `SetValueWithoutNotify` 初始化，listener 立即保存。该 dropdown 参与 `canEdit`，但不改变 Display Apply 状态。

Builder 使用稳定布局：Settings card `1180×980`；Title y=405；Audio title 315；BGM 235；SFX 155；Test 85；Cards title 25；Card language -45；Display title -120；Display mode -190；Resolution -260；Error -325；Back/Apply -405。更新 reconcile、hidden templates、serialized references；verifier 要求 2 Slider、3 TMP_Dropdown、2 AudioSource。

- [x] **Step 4: 重建场景并运行测试**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UASettingsSceneBuilder.BuildTwiceAndValidate'
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: Builder 输出 `Settings repeat-build validation passed.`，测试 PASS。

- [x] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UASettingsUI.cs' 'Assets/Script/Editor/UASettingsSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UASettingsSceneBuilderTests.cs' 'Assets/Tests/PlayMode/UASettingsTests.cs' 'Assets/Scenes/UA/UA Settings.unity'
git commit -m "feat: add card language setting"
```

---

### Task 7: 接入 Deck Builder 与 Battle Detail

**Files:**
- Modify: `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`
- Modify: `Assets/Script/CardTemplate&Database/UA/UADeckEntryUI.cs`
- Modify: `Assets/Script/Battle/UA/UABattleDetailPanel.cs`
- Modify: `Assets/Script/Editor/Tests/UACardTranslationTests.cs`

**Interfaces:**
- Consumes: Task 5 的 `Resolve`、`FormatDetails`、`MatchesName`。
- Produces: Deck 详情、Deck 条目与所有 Battle Detail 路由使用同一显示结果；玩法筛选仍使用日文字段。

- [x] **Step 1: 写 UI 一致性与搜索测试**

```csharp
[Test]
public void DeckAndBattleDetailsUseTheSameLocalizedFormatting()
{
    UACardTemplate card = JapaneseCard("UA44BT/EVA-1-003U");
    ActivateEnglish(card);
    UASettings.CardLanguage = UACardLanguage.English;

    UADeckBuilderUI deck = NewDeckBuilderWithTextFields();
    deck.ShowCardDetail(card);
    UABattleDetailPanel battle = NewBattleDetailPanelWithTextField();
    battle.ShowDetail(card);

    Assert.That(deck.cardNameText.text, Is.EqualTo("Rei Ayanami"));
    Assert.That(deck.cardEffectText.text, Is.EqualTo(battle.effectText.text));
    Assert.That(deck.cardEffectText.text,
        Does.Contain("[Draw] Draw a card."));
    Assert.That(deck.cardEffectText.text,
        Does.Not.Contain("[Trigger] [Draw]"));
}
```

再验证 `UADeckEntryUI` 英文名称，以及 `Rei`、`綾波` 都能找到同一卡。加入路由回归，证明 `UABattleCardUI`、`UACardSelectionOptionUI`、`UAZoneViewerCardUI`、`UACardDefinitionArtResolverAdapter` 和 `UAReadOnlyCardInspector` 最终都调用同一个 `UABattleDetailPanel`，因此选择 Modal、区域 Viewer 与只读检查器不会绕过翻译入口。

- [x] **Step 2: 运行 EditMode 确认红灯**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
```

Expected: FAIL，现有 UI 仍各自拼日文。

- [x] **Step 3: 替换重复拼接**

```csharp
protected override string GetFormattedEffect(UACardTemplate data) =>
    UACardDisplayText.FormatDetails(data);

public override void ShowCardDetail(UACardTemplate data)
{
    base.ShowCardDetail(data);
    if (cardNameText != null)
        cardNameText.text = UACardDisplayText.Resolve(data).Name;
}
```

`UADeckBuilderUI` 的 `matchSearch` 改用 `MatchesName`；Trigger、类型、颜色、费用、系列和特征筛选保持现有逻辑。`UADeckEntryUI.OnSetupCustomUI` 覆盖 cardNameText。`UABattleDetailPanel` 使用 `FormatDetails`，保留 ForceMeshUpdate、LayoutRebuilder 与滚动重置。上述 Modal、Viewer、Inspector 已统一路由到该面板，不为它们新增第二套格式化逻辑。

- [x] **Step 4: 运行 UI、MatchCore 与 PlayMode 回归**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 全部 PASS，网络 `CardDefinition` 仍来自日文主资料。

- [x] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs' 'Assets/Script/CardTemplate&Database/UA/UADeckEntryUI.cs' 'Assets/Script/Battle/UA/UABattleDetailPanel.cs' 'Assets/Script/Editor/Tests/UACardTranslationTests.cs'
git commit -m "feat: switch EVA card display language"
```

---

### Task 8: 初始资料、文档与总验证

**Files:**
- Create: `Assets/Resources/UA-Cards/ua_card_text_en.json`
- Create: `Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json`
- Generated: 两个 JSON 的 `.meta`
- Modify: `Assets/AddressableAssetsData/AddressableAssetSettings.asset`
- Modify: `docs/card-content-publishing.md`

**Interfaces:**
- Consumes: Tasks 1–7。
- Produces: 首版可下载 EVA 英文资料与操作说明。

- [x] **Step 1: live smoke 写到非正式 cache**

确认翻译再发布许可后运行：

```powershell
python 'Assets/Resources/UA-Cards/eva_en_crawler.py' --official-catalog 'Assets/Resources/UA-Cards/ua_cards_cloud.json' --output '.superpowers/eva-english-live-smoke.json'
```

Expected: 非零印刷记录与标准键；正式英文 JSON 尚未改变。失败时停止本任务，不手工拼接数据。

- [x] **Step 2: 通过完整流程安装资料但不发布远端 Release**

```powershell
python 'Assets/Resources/UA-Cards/download_images.py'
```

依次输入：

```text
4
eva-en-initial-2026.10.29.1
<在 PUBLISH 提示直接按 Enter>
```

Expected: crawl、source sync、Windows/Android BuildAll 与本地 payload validation 成功；最终显示 `Publication cancelled; validated local payload retained.`。不得输入 `PUBLISH`。

- [x] **Step 3: 审核生成资料与 Addressables**

```powershell
git diff --check
git status --short
```

确认两份英文 JSON 字节一致、schema/source 正确、Translations 排序、Addressables 地址为 `data/ua_card_text_en`。官方日文 crawl 若产生与本功能无关的新差异，不在本任务提交。

- [x] **Step 4: 更新发布文档**

`docs/card-content-publishing.md` 明确记录：选项 4/5 同时尝试英文 crawl；`updated`、`retained`、`unavailable` 含义；旧英文与全日文回退；两份路径与 Addressables 地址；默认 Japanese；发布第三方翻译前确认许可。

- [x] **Step 5: 运行全部自动验证**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform EditMode
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
powershell -NoProfile -ExecutionPolicy Bypass -File 'Tools/RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 全部 PASS；本地 Windows/Android payload validation 已通过。

- [ ] **Step 6: 人工 Windows Player 验收**

1. 清除测试 PlayerPrefs 后默认日文。
2. Settings 选择 English，Deck Builder 卡名、效果与 Trigger 为英文。
3. `Rei` 与 `綾波` 都能找到同一卡。
4. Battle Detail 与 Deck Builder 显示一致。
5. 切回 Japanese 并重启后仍为日文。
6. 测试构建缺少英文 TextAsset 时，English 模式整张卡回退日文且对局正常。

- [x] **Step 7: 提交资料与文档**

```powershell
git add -- 'Assets/Resources/UA-Cards/ua_card_text_en.json' 'Assets/Resources/UA-Cards/ua_card_text_en.json.meta' 'Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json' 'Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json.meta' 'Assets/AddressableAssetsData/AddressableAssetSettings.asset' 'docs/card-content-publishing.md'
git commit -m "data: add EVA English card text catalog"
```

- [x] **Step 8: 最终审计**

```powershell
git status --short
git log -8 --oneline
```

Expected: 本任务文件干净；原有用户工作区改动保持原状。最终报告自动测试、人工验收、live crawl 数量，以及本地 payload tag 未发布到远端。
