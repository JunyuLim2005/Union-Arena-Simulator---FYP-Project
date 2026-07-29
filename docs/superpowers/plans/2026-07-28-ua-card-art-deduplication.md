# UA 卡牌异画去重实施计划

> **供代理执行：** 必须使用 `superpowers:subagent-driven-development`（推荐）
> 或 `superpowers:executing-plans` 按任务执行。所有步骤使用复选框跟踪。

**目标：** 让 `download_images.py` 在相同 `CardId` 存在普通图与 `_p1` 异画时
稳定保留普通图，并让图片下载与 Unity JSON 生成使用相同的去重结果。

**架构：** 在 downloader 中新增一个无网络、无文件写入的纯筛选函数，根据
`CardId` 与图片 URL 判断首选记录。下载流程和 JSON 生成流程都在处理前调用
同一函数，来源 cloud JSON 保持不变。

**技术栈：** Python 3、标准库 `unittest`、`unittest.mock`、JSON、URL 解析。

## 全局约束

- 只修改 `Assets/Resources/UA-Cards/download_images.py`。
- 只新增 `Tests/UAData/test_download_images.py`。
- 不修改 `ua_cards_cloud.json`、`ua_cards_unity.json` 或图片目录。
- 自动化测试不得访问网络。
- 不修改 crawler 或 Unity C# 代码。
- 普通图优先于 `_p1`，只有 `_p1` 时必须保留该记录。
- 没有有效 `CardId` 的记录不得互相合并。
- 不执行 Git stage 或 commit，除非用户另行授权。

---

### Task 1：实现首选卡图筛选函数

**文件：**
- 新增：`Tests/UAData/test_download_images.py`
- 修改：`Assets/Resources/UA-Cards/download_images.py`
- 测试：`Tests/UAData/test_download_images.py`

**接口：**
- 输入：`select_preferred_cards(cards: list[dict])`
- 输出：按每个 `CardId` 第一次出现的位置排列的首选卡牌列表，不修改输入列表
  或卡牌字典；后续普通图替换 `_p1` 时不移动该位置。
- 辅助：`is_parallel_art_url(image_url: str) -> bool`

- [ ] **Step 1：先编写失败测试**

创建 `Tests/UAData/test_download_images.py`：

```python
import copy
import importlib.util
import sys
import types
import unittest
from pathlib import Path
from unittest import mock


REPO_ROOT = Path(__file__).resolve().parents[2]
DOWNLOADER_PATH = (
    REPO_ROOT
    / "Assets"
    / "Resources"
    / "UA-Cards"
    / "download_images.py"
)


class FakeRequestException(Exception):
    pass


def load_downloader():
    fake_requests = types.ModuleType("requests")
    fake_requests.RequestException = FakeRequestException
    fake_requests.Session = None

    spec = importlib.util.spec_from_file_location(
        "download_images_under_test",
        DOWNLOADER_PATH,
    )
    module = importlib.util.module_from_spec(spec)

    with mock.patch.dict(
        sys.modules,
        {"requests": fake_requests},
    ):
        spec.loader.exec_module(module)

    return module


class PreferredCardSelectionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.downloader = load_downloader()

    def test_normal_art_wins_regardless_of_input_order(self):
        normal = {
            "CardId": "UA44BT/EVA-1-AP01",
            "ImageUrl": (
                "https://example.test/"
                "UA44BT_EVA-1-AP01.png?v8"
            ),
        }
        parallel = {
            "CardId": "UA44BT/EVA-1-AP01",
            "ImageUrl": (
                "https://example.test/"
                "UA44BT_EVA-1-AP01_p1.png?v8"
            ),
        }

        for cards in ([parallel, normal], [normal, parallel]):
            with self.subTest(cards=cards):
                selected = (
                    self.downloader.select_preferred_cards(cards)
                )
                self.assertEqual(selected, [normal])

    def test_parallel_art_is_kept_when_it_is_the_only_version(self):
        parallel = {
            "CardId": "ONLY-P1",
            "ImageUrl": "https://example.test/ONLY-P1_p1.png",
        }

        selected = self.downloader.select_preferred_cards(
            [parallel]
        )

        self.assertEqual(selected, [parallel])

    def test_unique_and_missing_ids_keep_order(self):
        cards = [
            {
                "CardId": "A",
                "ImageUrl": "https://example.test/A.png",
            },
            {
                "CardId": "",
                "ImageUrl": "https://example.test/missing-1.png",
            },
            {
                "ImageUrl": "https://example.test/missing-2.png",
            },
            {
                "CardId": "B",
                "ImageUrl": "https://example.test/B.png",
            },
        ]

        selected = self.downloader.select_preferred_cards(cards)

        self.assertEqual(selected, cards)

    def test_selection_does_not_mutate_source_data(self):
        cards = [
            {
                "CardId": "A",
                "ImageUrl": "https://example.test/A_p1.png",
            },
            {
                "CardId": "A",
                "ImageUrl": "https://example.test/A.png",
            },
        ]
        original = copy.deepcopy(cards)

        self.downloader.select_preferred_cards(cards)

        self.assertEqual(cards, original)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2：运行测试并确认 RED**

运行：

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' `
  -m unittest discover -s Tests/UAData -p test_download_images.py -v
```

预期：4 个测试因 `select_preferred_cards` 尚不存在而失败，失败原因不是导入错误。

- [ ] **Step 3：实现最小筛选逻辑**

在 `download_images.py` 的 import 区加入：

```python
from urllib.parse import urlparse
```

在 `make_safe_filename()` 之前加入：

```python
def is_parallel_art_url(image_url):
    path = urlparse(str(image_url or "")).path
    filename = os.path.basename(path)
    stem, _ = os.path.splitext(filename)
    return stem.lower().endswith("_p1")


def select_preferred_cards(cards):
    selected = []
    selected_index_by_id = {}

    for card in cards:
        card_id = str(card.get("CardId", "")).strip()

        if not card_id:
            selected.append(card)
            continue

        if card_id not in selected_index_by_id:
            selected_index_by_id[card_id] = len(selected)
            selected.append(card)
            continue

        selected_index = selected_index_by_id[card_id]
        current = selected[selected_index]
        current_is_parallel = is_parallel_art_url(
            current.get("ImageUrl", "")
        )
        candidate_is_parallel = is_parallel_art_url(
            card.get("ImageUrl", "")
        )

        if current_is_parallel and not candidate_is_parallel:
            selected[selected_index] = card

    return selected
```

- [ ] **Step 4：运行测试并确认 GREEN**

运行 Task 1 的同一测试命令。

预期：4 个测试全部通过。

---

### Task 2：让下载与 Unity JSON 生成共用筛选结果

**文件：**
- 修改：`Assets/Resources/UA-Cards/download_images.py`
- 修改：`Tests/UAData/test_download_images.py`
- 测试：`Tests/UAData/test_download_images.py`

**接口：**
- 使用 Task 1 的 `select_preferred_cards(cards)`。
- `download_images()` 只处理筛选后的记录。
- `generate_unity_json()` 只输出筛选后的记录。

- [ ] **Step 1：添加流程集成失败测试**

在测试文件 import 区加入：

```python
import json
import tempfile
```

在测试文件中追加：

```python
class FakeSession:
    def __init__(self):
        self.headers = {}
        self.closed = False

    def close(self):
        self.closed = True


class DownloaderFlowTests(unittest.TestCase):
    def setUp(self):
        self.downloader = load_downloader()
        self.cards = [
            {
                "CardId": "CARD-1",
                "ImageUrl": (
                    "https://example.test/CARD-1_p1.png"
                ),
            },
            {
                "CardId": "CARD-1",
                "ImageUrl": (
                    "https://example.test/CARD-1.png"
                ),
            },
            {
                "CardId": "CARD-2",
                "ImageUrl": (
                    "https://example.test/CARD-2.png"
                ),
            },
        ]

    def test_download_processes_only_preferred_records(self):
        session = FakeSession()
        downloaded = []
        self.downloader.requests.Session = lambda: session
        self.downloader.load_cloud_cards = (
            lambda: copy.deepcopy(self.cards)
        )
        self.downloader.is_valid_image_file = (
            lambda path: False
        )
        self.downloader.download_single_image = (
            lambda active_session, url, path: downloaded.append(
                (url, path)
            )
        )
        self.downloader.time.sleep = lambda seconds: None

        with tempfile.TemporaryDirectory() as directory:
            self.downloader.IMAGE_DIRECTORY = directory
            succeeded = self.downloader.download_images()

        self.assertTrue(succeeded)
        self.assertEqual(
            [item[0] for item in downloaded],
            [
                "https://example.test/CARD-1.png",
                "https://example.test/CARD-2.png",
            ],
        )
        self.assertTrue(session.closed)

    def test_unity_json_contains_only_preferred_records(self):
        source_cards = copy.deepcopy(self.cards)
        self.downloader.load_cloud_cards = (
            lambda: copy.deepcopy(source_cards)
        )

        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_unity.json"
            self.downloader.OUTPUT_FILE = str(output_path)
            self.downloader.generate_unity_json()
            generated = json.loads(
                output_path.read_text(encoding="utf-8")
            )

        self.assertEqual(
            [card["CardId"] for card in generated],
            ["CARD-1", "CARD-2"],
        )
        self.assertEqual(
            generated[0]["ImageUrl"],
            "images/CARD-1",
        )
        self.assertEqual(self.cards, source_cards)

    def test_current_eva_data_selects_169_records(self):
        cards = json.loads(
            (
                REPO_ROOT
                / "Assets"
                / "Resources"
                / "UA-Cards"
                / "ua_cards_cloud.json"
            ).read_text(encoding="utf-8")
        )
        original = copy.deepcopy(cards)

        selected = self.downloader.select_preferred_cards(cards)

        self.assertEqual(len(cards), 173)
        self.assertEqual(len(selected), 169)
        self.assertEqual(cards, original)
        self.assertFalse(any(
            self.downloader.is_parallel_art_url(
                card.get("ImageUrl", "")
            )
            for card in selected
            if card.get("CardId") in {
                "UA44BT/EVA-1-AP01",
                "UA44BT/EVA-1-AP02",
                "UAPR/EVA-1-079UR",
                "UAPR/EVA-1-080OBC",
            }
        ))
```

- [ ] **Step 2：运行测试并确认 RED**

运行完整 downloader 测试。

预期：筛选函数测试通过，但下载流程会处理 3 条、Unity JSON 会输出 3 条，因此
两个流程测试失败；当前 EVA 169 条测试通过。

- [ ] **Step 3：接入筛选函数**

把 `download_images()` 开头：

```python
cards = load_cloud_cards()
```

修改为：

```python
cards = select_preferred_cards(load_cloud_cards())
```

把 `generate_unity_json()` 开头同样修改为：

```python
cards = select_preferred_cards(load_cloud_cards())
```

- [ ] **Step 4：运行全部测试并确认 GREEN**

运行：

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' `
  -m unittest discover -s Tests/UAData -p 'test_*.py' -v
```

预期：downloader 的 7 个测试和 EVA crawler 的 5 个测试全部通过，不访问网络。

- [ ] **Step 5：语法与无副作用验证**

运行：

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' `
  -c "import ast,pathlib; [ast.parse(pathlib.Path(p).read_text(encoding='utf-8')) for p in [r'Assets/Resources/UA-Cards/download_images.py',r'Tests/UAData/test_download_images.py']]; print('syntax: PASS')"
```

预期：`syntax: PASS`。

再次计算 `ua_cards_cloud.json` 和 `ua_cards_unity.json` 的 SHA256，并与修改前
比较。预期两个文件完全未变化，项目目录中不存在 `.download` 临时文件。
