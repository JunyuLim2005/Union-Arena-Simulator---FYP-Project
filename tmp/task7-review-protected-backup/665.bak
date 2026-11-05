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

