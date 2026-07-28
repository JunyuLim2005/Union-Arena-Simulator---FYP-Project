# EVA-Only Crawler Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Create an EVA-only crawler that reuses the verified UA parsing logic and replaces `ua_cards_cloud.json` only after a complete successful crawl.

**Architecture:** `eva_crawler.py` dynamically loads the neighboring `ua-crawler.py`, selects the exact official EVA title, and delegates card discovery and parsing to the shared functions. Dependencies and sleep behavior are injectable so tests stay offline; output is written to a temporary file and atomically moved into place only after every discovered card parses successfully.

**Tech Stack:** Python 3, `unittest`, `requests`, `importlib`, JSON, official UNION ARENA HTML

## Global Constraints

- Create `Assets/Resources/UA-Cards/eva_crawler.py`.
- Create `Tests/UAData/test_eva_crawler.py`.
- Do not modify `Assets/Resources/UA-Cards/ua-crawler.py`.
- Do not modify `Assets/Script/CardTemplate&Database/UA/UACardTemplate.cs`.
- The exact target title is `ヱヴァンゲリヲン新劇場版`.
- Successful output replaces `Assets/Resources/UA-Cards/ua_cards_cloud.json`.
- Failed or interrupted runs must leave the existing `ua_cards_cloud.json` unchanged.
- Automated tests must not access the network or modify existing project JSON files.
- Do not stage or commit files unless the user separately authorizes Git actions.

---

### Task 1: Define the EVA Selection and Atomic Output Contract

**Files:**
- Create: `Tests/UAData/test_eva_crawler.py`
- Test: `Tests/UAData/test_eva_crawler.py`

**Interfaces:**
- Consumes: planned `find_eva_title(title_options)` and `crawl_eva_cards(base_crawler, session, output_path, sleep_func)`.
- Produces: offline tests proving exact title selection, EVA-only output, atomic replacement, and failure preservation.

- [ ] **Step 1: Write the complete offline regression test**

```python
import importlib.util
import json
import tempfile
import unittest
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[2]
EVA_CRAWLER_PATH = (
    REPO_ROOT
    / "Assets"
    / "Resources"
    / "UA-Cards"
    / "eva_crawler.py"
)


def load_eva_crawler():
    spec = importlib.util.spec_from_file_location(
        "eva_crawler",
        EVA_CRAWLER_PATH,
    )
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class FakeBaseCrawler:
    REQUEST_DELAY = 1.0

    def __init__(self, fail_url=None, return_none_url=None):
        self.fail_url = fail_url
        self.return_none_url = return_none_url

    def get_title_options(self, session):
        return [
            {"value": "other", "name": "コードギアス"},
            {
                "value": "eva",
                "name": "ヱヴァンゲリヲン新劇場版",
            },
        ]

    def get_card_links(self, session, title):
        if title["value"] != "eva":
            raise AssertionError("Non-EVA title was selected.")

        return ["detail-1", "detail-2"]

    def request_soup(self, session, url):
        if url == self.fail_url:
            raise RuntimeError("request failed")

        return {"url": url}

    def parse_card(self, detail_soup, series_name):
        url = detail_soup["url"]

        if url == self.return_none_url:
            return None

        return {
            "CardId": url,
            "Series": series_name,
            "EnergyReq": "0赤1",
        }

    def save_cards(self, cards, output_path):
        cards.sort(key=lambda card: card["CardId"])

        with open(
            output_path,
            "w",
            encoding="utf-8",
        ) as output_file:
            json.dump(
                cards,
                output_file,
                ensure_ascii=False,
                indent=4,
            )


class EvaCrawlerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.crawler = load_eva_crawler()

    def test_exact_eva_title_is_selected(self):
        options = [
            {"value": "near", "name": "エヴァンゲリオン"},
            {
                "value": "eva",
                "name": "ヱヴァンゲリヲン新劇場版",
            },
        ]

        selected = self.crawler.find_eva_title(options)

        self.assertEqual(selected["value"], "eva")

    def test_missing_exact_eva_title_raises(self):
        with self.assertRaisesRegex(
            RuntimeError,
            "EVA title was not found",
        ):
            self.crawler.find_eva_title([
                {
                    "value": "near",
                    "name": "エヴァンゲリオン",
                },
            ])

    def test_success_replaces_output_with_eva_only_cards(self):
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_cloud.json"
            output_path.write_text(
                '[{"CardId": "OLD"}]',
                encoding="utf-8",
            )

            cards = self.crawler.crawl_eva_cards(
                base_crawler=FakeBaseCrawler(),
                session=object(),
                output_path=output_path,
                sleep_func=lambda seconds: None,
            )

            saved_cards = json.loads(
                output_path.read_text(encoding="utf-8")
            )

            self.assertEqual(len(cards), 2)
            self.assertEqual(saved_cards, cards)
            self.assertTrue(all(
                card["Series"]
                == "ヱヴァンゲリヲン新劇場版"
                for card in saved_cards
            ))
            self.assertFalse(
                Path(str(output_path) + ".tmp").exists()
            )

    def test_request_failure_preserves_existing_output(self):
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_cloud.json"
            original = '[{"CardId": "OLD"}]'
            output_path.write_text(original, encoding="utf-8")

            with self.assertRaisesRegex(
                RuntimeError,
                "request failed",
            ):
                self.crawler.crawl_eva_cards(
                    base_crawler=FakeBaseCrawler(
                        fail_url="detail-2"
                    ),
                    session=object(),
                    output_path=output_path,
                    sleep_func=lambda seconds: None,
                )

            self.assertEqual(
                output_path.read_text(encoding="utf-8"),
                original,
            )
            self.assertFalse(
                Path(str(output_path) + ".tmp").exists()
            )

    def test_parse_failure_preserves_existing_output(self):
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_cloud.json"
            original = '[{"CardId": "OLD"}]'
            output_path.write_text(original, encoding="utf-8")

            with self.assertRaisesRegex(
                RuntimeError,
                "could not be parsed",
            ):
                self.crawler.crawl_eva_cards(
                    base_crawler=FakeBaseCrawler(
                        return_none_url="detail-2"
                    ),
                    session=object(),
                    output_path=output_path,
                    sleep_func=lambda seconds: None,
                )

            self.assertEqual(
                output_path.read_text(encoding="utf-8"),
                original,
            )
            self.assertFalse(
                Path(str(output_path) + ".tmp").exists()
            )


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the test and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_eva_crawler -v
```

Expected: import fails because `Assets/Resources/UA-Cards/eva_crawler.py` does not exist.

---

### Task 2: Implement the EVA-Only Wrapper

**Files:**
- Create: `Assets/Resources/UA-Cards/eva_crawler.py`
- Test: `Tests/UAData/test_eva_crawler.py`

**Interfaces:**
- Consumes: shared UA crawler functions loaded from `ua-crawler.py`.
- Produces: `find_eva_title(title_options) -> dict`, `load_base_crawler(script_directory=None) -> module`, and `crawl_eva_cards(base_crawler=None, session=None, output_path=None, sleep_func=time.sleep) -> list[dict]`.

- [ ] **Step 1: Create the complete EVA crawler**

```python
import importlib.util
import os
import time
from pathlib import Path

import requests


TARGET_TITLE = "ヱヴァンゲリヲン新劇場版"
BASE_CRAWLER_FILENAME = "ua-crawler.py"
OUTPUT_FILENAME = "ua_cards_cloud.json"


def load_base_crawler(script_directory=None):
    directory = Path(
        script_directory
        if script_directory is not None
        else Path(__file__).resolve().parent
    )
    crawler_path = directory / BASE_CRAWLER_FILENAME
    spec = importlib.util.spec_from_file_location(
        "ua_crawler_shared",
        crawler_path,
    )

    if spec is None or spec.loader is None:
        raise RuntimeError(
            f"Cannot load base crawler: {crawler_path}"
        )

    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)

    return module


def find_eva_title(title_options):
    for title in title_options:
        if title.get("name") == TARGET_TITLE:
            return title

    raise RuntimeError(
        f"EVA title was not found: {TARGET_TITLE}"
    )


def create_session():
    session = requests.Session()
    session.headers.update({
        "User-Agent": (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/120.0.0.0 Safari/537.36"
        ),
        "Referer": (
            "https://www.unionarena-tcg.com/"
            "jp/cardlist/"
        ),
    })

    return session


def crawl_eva_cards(
    base_crawler=None,
    session=None,
    output_path=None,
    sleep_func=time.sleep,
):
    base = (
        base_crawler
        if base_crawler is not None
        else load_base_crawler()
    )
    owns_session = session is None
    active_session = (
        session
        if session is not None
        else create_session()
    )
    final_output = Path(
        output_path
        if output_path is not None
        else Path(__file__).resolve().parent
        / OUTPUT_FILENAME
    )
    temporary_output = Path(
        str(final_output) + ".tmp"
    )

    try:
        title_options = base.get_title_options(
            active_session
        )
        eva_title = find_eva_title(title_options)
        card_links = base.get_card_links(
            active_session,
            eva_title,
        )

        if not card_links:
            raise RuntimeError(
                "No EVA card links were found."
            )

        cards = []

        for index, detail_url in enumerate(
            card_links,
            start=1,
        ):
            print(
                f"[{index}/{len(card_links)}] "
                f"Fetching: {detail_url}"
            )

            detail_soup = base.request_soup(
                active_session,
                detail_url,
            )
            card = base.parse_card(
                detail_soup,
                eva_title["name"],
            )

            if card is None:
                raise RuntimeError(
                    "EVA card could not be parsed: "
                    f"{detail_url}"
                )

            cards.append(card)
            sleep_func(base.REQUEST_DELAY)

        if len(cards) != len(card_links):
            raise RuntimeError(
                "EVA card count mismatch: "
                f"links={len(card_links)}, "
                f"cards={len(cards)}"
            )

        base.save_cards(
            cards,
            str(temporary_output),
        )
        os.replace(
            temporary_output,
            final_output,
        )

        print(
            f"EVA crawl completed: {len(cards)} cards."
        )
        print(f"Output: {final_output}")

        return cards

    finally:
        if temporary_output.exists():
            temporary_output.unlink()

        if owns_session:
            active_session.close()


def main():
    try:
        crawl_eva_cards()

    except KeyboardInterrupt:
        print("EVA crawl was cancelled.")
        raise SystemExit(130)

    except Exception as error:
        print(f"EVA crawl failed: {error}")
        raise SystemExit(1)


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: Run the focused test and verify GREEN**

Run:

```powershell
python -m unittest Tests.UAData.test_eva_crawler -v
```

Expected: all five tests pass without network access and without changing project JSON files.

- [ ] **Step 3: Verify Python syntax without creating bytecode**

Run:

```powershell
python -c "import ast, pathlib; ast.parse(pathlib.Path(r'Assets/Resources/UA-Cards/eva_crawler.py').read_text(encoding='utf-8')); print('syntax: PASS')"
```

Expected: `syntax: PASS`.

---

### Task 3: Run a Controlled Live Smoke Test

**Files:**
- Verify: `Assets/Resources/UA-Cards/eva_crawler.py`
- Potential runtime output: `Assets/Resources/UA-Cards/ua_cards_cloud.json`

**Interfaces:**
- Consumes: the official EVA title and all current EVA detail pages.
- Produces: an EVA-only `ua_cards_cloud.json` only after complete success.

- [ ] **Step 1: Record the current output checksum and card count**

Run:

```powershell
$path = "Assets/Resources/UA-Cards/ua_cards_cloud.json"
Get-FileHash -Algorithm SHA256 -LiteralPath $path
$cards = Get-Content -Raw -Encoding UTF8 -LiteralPath $path | ConvertFrom-Json
Write-Output "before_cards=$($cards.Count)"
```

Expected: the checksum and existing count are printed before the destructive replacement.

- [ ] **Step 2: Run the EVA crawler**

Run:

```powershell
python "Assets/Resources/UA-Cards/eva_crawler.py"
```

Expected: every discovered EVA detail link is parsed, the parsed count matches the link count, and `ua_cards_cloud.json` is replaced once at the end.

- [ ] **Step 3: Validate the EVA-only output**

Run:

```powershell
$path = "Assets/Resources/UA-Cards/ua_cards_cloud.json"
$cards = Get-Content -Raw -Encoding UTF8 -LiteralPath $path | ConvertFrom-Json
$wrongSeries = @($cards | Where-Object {
    $_.Series -ne "ヱヴァンゲリヲン新劇場版"
})
$implicitZero = @($cards | Where-Object {
    [string]$_.EnergyReq -match "^(赤|青|緑|紫|黄|無|白|黒)"
})
Write-Output "cards=$($cards.Count)"
Write-Output "wrong_series=$($wrongSeries.Count)"
Write-Output "implicit_colored_zero=$($implicitZero.Count)"
```

Expected:

```text
cards is greater than 0
wrong_series=0
implicit_colored_zero=0
```

- [ ] **Step 4: Run all focused tests and diff checks**

Run:

```powershell
python -m unittest Tests.UAData.test_eva_crawler -v
git diff --check -- "Assets/Resources/UA-Cards/eva_crawler.py" "Tests/UAData/test_eva_crawler.py"
git status --short -- "Assets/Resources/UA-Cards/eva_crawler.py" "Tests/UAData/test_eva_crawler.py" "Assets/Resources/UA-Cards/ua_cards_cloud.json"
```

Expected: all tests pass, diff check reports no whitespace errors, and status lists only the intended EVA crawler, test, and runtime output changes within this scope.
