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

