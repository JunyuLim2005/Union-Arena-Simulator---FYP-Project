# UA Required Energy Crawler Fix Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the UA crawler preserve the total required-energy value encoded in the official icon filename, including colored zero-cost cards, and regenerate canonical card data that Unity can consume without changing `UACardTemplate.cs`.

**Architecture:** Required energy and generated energy will use separate extraction paths because the official site encodes them differently. `extract_required_energy()` will read the total from `needEnergyData` image filenames and color requirements from image `alt` text; the existing `extract_energy()` logic will remain dedicated to `GeneratedEnergy`.

**Tech Stack:** Python 3, `unittest`, BeautifulSoup 4, `requests`, JSON, Unity C#

## Global Constraints

- Preserve all unrelated changes in the dirty worktree.
- Do not modify `Assets/Script/CardTemplate&Database/UA/UACardTemplate.cs`.
- Do not add third-party Python dependencies; use the existing `requests` and `bs4` dependencies plus the standard library.
- Do not silently convert an unknown required-energy icon to zero; raise a descriptive `ValueError`.
- Keep generated-energy behavior unchanged.
- Do not stage or commit files unless the user separately authorizes Git actions.
- Canonical required-energy output is `0`, or `<total><color><count>...`, such as `0赤1`, `2赤1`, or `4赤1青1緑1紫1黄1`.

---

### Task 1: Lock the Official HTML Contract with Unit Tests

**Files:**
- Create: `Tests/UAData/test_ua_crawler.py`
- Test: `Tests/UAData/test_ua_crawler.py`

**Interfaces:**
- Consumes: `extract_required_energy(block)` and the existing `extract_energy(block, title_keyword)` from `Assets/Resources/UA-Cards/ua-crawler.py`.
- Produces: Offline regression tests for zero-cost, ordinary, all-color, AP-card, malformed-icon, and generated-energy behavior.

- [ ] **Step 1: Create an import helper and HTML fixture helper**

```python
import importlib.util
import unittest
from pathlib import Path

from bs4 import BeautifulSoup


REPO_ROOT = Path(__file__).resolve().parents[2]
CRAWLER_PATH = (
    REPO_ROOT
    / "Assets"
    / "Resources"
    / "UA-Cards"
    / "ua-crawler.py"
)

SPEC = importlib.util.spec_from_file_location(
    "ua_crawler",
    CRAWLER_PATH,
)
UA_CRAWLER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(UA_CRAWLER)


def make_card_block(contents):
    soup = BeautifulSoup(
        f'<div class="cardDetailCol">{contents}</div>',
        "html.parser",
    )
    return soup.select_one(".cardDetailCol")
```

- [ ] **Step 2: Add required-energy and generated-energy regression cases**

```python
class RequiredEnergyExtractionTests(unittest.TestCase):
    def test_colored_zero_cost_uses_filename_total(self):
        block = make_card_block(
            """
            <dl class="cardDataCol needEnergyData">
              <dt>必要エナジー</dt>
              <dd class="cardDataContents">
                <img
                  src="/jp/images/cardlist/icon/need/ico_character_energy_red0.png"
                  alt="赤-">
              </dd>
            </dl>
            """
        )

        self.assertEqual(
            UA_CRAWLER.extract_required_energy(block),
            "0赤1",
        )

    def test_nonzero_cost_uses_filename_total(self):
        block = make_card_block(
            """
            <dl class="cardDataCol needEnergyData">
              <dt>必要エナジー</dt>
              <dd class="cardDataContents">
                <img
                  src="/jp/images/cardlist/icon/need/ico_character_energy_red6.png"
                  alt="赤6">
              </dd>
            </dl>
            """
        )

        self.assertEqual(
            UA_CRAWLER.extract_required_energy(block),
            "6赤1",
        )

    def test_all_color_cost_preserves_canonical_color_order(self):
        block = make_card_block(
            """
            <dl class="cardDataCol needEnergyData">
              <dt>必要エナジー</dt>
              <dd class="cardDataContents">
                <img
                  src="/jp/images/cardlist/icon/need/ico_event_energy_all4.png"
                  alt="赤／青／黄／緑／紫4">
              </dd>
            </dl>
            """
        )

        self.assertEqual(
            UA_CRAWLER.extract_required_energy(block),
            "4赤1青1緑1紫1黄1",
        )

    def test_action_point_card_without_need_energy_returns_zero(self):
        block = make_card_block(
            """
            <dl class="cardDataCol categoryData">
              <dt>カード種類</dt>
              <dd class="cardDataContents">アクションポイント</dd>
            </dl>
            """
        )

        self.assertEqual(
            UA_CRAWLER.extract_required_energy(block),
            "0",
        )

    def test_unknown_need_energy_icon_raises(self):
        block = make_card_block(
            """
            <dl class="cardDataCol needEnergyData">
              <dt>必要エナジー</dt>
              <dd class="cardDataContents">
                <img src="/icons/new-format.svg" alt="赤-">
              </dd>
            </dl>
            """
        )

        with self.assertRaisesRegex(
            ValueError,
            "Unknown required-energy icon",
        ):
            UA_CRAWLER.extract_required_energy(block)

    def test_generated_energy_keeps_existing_alt_parser(self):
        block = make_card_block(
            """
            <dl class="cardDataCol generatedEnergyData">
              <dt>発生エナジー</dt>
              <dd class="cardDataContents">
                <img
                  src="/jp/images/cardlist/icon/resource/ico_resource_energy_red2.png"
                  alt="赤+">
              </dd>
            </dl>
            """
        )

        self.assertEqual(
            UA_CRAWLER.extract_energy(
                block,
                "発生エナジー",
            ),
            "赤1",
        )


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 3: Run the tests and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_ua_crawler -v
```

Expected: the five required-energy cases fail because `extract_required_energy` does not exist; the generated-energy regression case passes.

---

### Task 2: Split Required-Energy Extraction from Generated Energy

**Files:**
- Modify: `Assets/Resources/UA-Cards/ua-crawler.py:148`
- Test: `Tests/UAData/test_ua_crawler.py`

**Interfaces:**
- Consumes: a BeautifulSoup `.cardDetailCol` node.
- Produces: `extract_required_energy(block) -> str`, returning canonical required-energy text or raising `ValueError` for an unknown icon format.

- [ ] **Step 1: Add the required-energy icon pattern**

Place this near the crawler constants:

```python
REQUIRED_ENERGY_ICON_PATTERN = re.compile(
    r"_energy_[a-z_]+?(?P<total>\d+)\.png(?:\?.*)?$"
)
```

- [ ] **Step 2: Add a focused color-requirement helper**

```python
def extract_color_requirement(text):
    parts = []

    for color in COLORS:
        count = text.count(color)

        if count > 0:
            parts.append(f"{color}{count}")

    return "".join(parts)
```

- [ ] **Step 3: Add the required-energy extractor**

```python
def extract_required_energy(block):
    contents = block.select_one(
        "dl.needEnergyData dd.cardDataContents"
    )

    if not contents:
        return "0"

    icon = contents.find("img")

    if not icon:
        raise ValueError(
            "Required-energy block has no image."
        )

    source = icon.get("src", "").strip()
    alt = icon.get("alt", "").strip()

    match = REQUIRED_ENERGY_ICON_PATTERN.search(source)

    if not match:
        raise ValueError(
            f"Unknown required-energy icon: {source}"
        )

    color_requirement = extract_color_requirement(alt)

    if not color_requirement:
        raise ValueError(
            f"Required-energy icon has no known color: {alt}"
        )

    total = match.group("total")

    return f"{total}{color_requirement}"
```

- [ ] **Step 4: Route only `EnergyReq` through the new function**

Replace:

```python
"EnergyReq": extract_energy(
    block,
    "必要エナジー"
),
```

with:

```python
"EnergyReq": extract_required_energy(block),
```

Leave this call unchanged:

```python
"GeneratedEnergy": extract_energy(
    block,
    "発生エナジー"
),
```

- [ ] **Step 5: Run the unit tests and verify GREEN**

Run:

```powershell
python -m unittest Tests.UAData.test_ua_crawler -v
```

Expected: all six tests pass.

- [ ] **Step 6: Run a live four-card smoke check**

Use the existing crawler request helper to fetch and parse:

```text
UA44BT/EVA-1-069 -> 0赤1
UA44BT/EVA-1-071 -> 2赤1
UA44BT/EVA-1-080 -> 6赤1
UAPR/EVA-P-001   -> 4赤1青1緑1紫1黄1
```

Expected: all four parsed values match exactly, and generated energy remains unchanged.

---

### Task 3: Regenerate and Validate Both Card Databases

**Files:**
- Create: `Tests/UAData/test_ua_card_data.py`
- Modify by crawler output: `Assets/Resources/UA-Cards/ua_cards_cloud.json`
- Modify by converter output: `Assets/Resources/UA-Cards/ua_cards_unity.json`
- Test: `Tests/UAData/test_ua_card_data.py`

**Interfaces:**
- Consumes: crawler-generated cloud JSON and converter-generated Unity JSON.
- Produces: repeatable assertions that both databases use canonical required energy and retain matching card records.

- [ ] **Step 1: Add database invariants**

```python
import json
import re
import unittest
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[2]
DATA_ROOT = (
    REPO_ROOT
    / "Assets"
    / "Resources"
    / "UA-Cards"
)
CANONICAL_REQUIRED_ENERGY = re.compile(
    r"^(?:0|\d+(?:[赤青緑紫黄無白黒]\d+)+)$"
)
IMPLICIT_COLORED_ZERO = re.compile(
    r"^[赤青緑紫黄無白黒]"
)


def load_cards(filename):
    with (DATA_ROOT / filename).open(
        encoding="utf-8-sig"
    ) as input_file:
        return json.load(input_file)


class UACardDataTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cloud_cards = load_cards(
            "ua_cards_cloud.json"
        )
        cls.unity_cards = load_cards(
            "ua_cards_unity.json"
        )

    def test_required_energy_is_canonical(self):
        invalid = [
            (card.get("CardId"), card.get("EnergyReq"))
            for card in self.cloud_cards
            if not CANONICAL_REQUIRED_ENERGY.fullmatch(
                str(card.get("EnergyReq", ""))
            )
        ]

        self.assertEqual(invalid, [])

    def test_no_colored_zero_uses_implicit_total(self):
        implicit = [
            (card.get("CardId"), card.get("EnergyReq"))
            for card in self.cloud_cards
            if IMPLICIT_COLORED_ZERO.match(
                str(card.get("EnergyReq", ""))
            )
        ]

        self.assertEqual(implicit, [])

    def test_cloud_and_unity_records_match(self):
        self.assertEqual(
            len(self.cloud_cards),
            len(self.unity_cards),
        )

        for cloud_card, unity_card in zip(
            self.cloud_cards,
            self.unity_cards,
        ):
            self.assertEqual(
                cloud_card.get("CardId"),
                unity_card.get("CardId"),
            )
            self.assertEqual(
                cloud_card.get("EnergyReq"),
                unity_card.get("EnergyReq"),
            )
            self.assertEqual(
                cloud_card.get("GeneratedEnergy"),
                unity_card.get("GeneratedEnergy"),
            )

    def test_colored_zero_cost_cards_are_explicit(self):
        explicit_zero_cards = [
            card
            for card in self.cloud_cards
            if re.fullmatch(
                r"0(?:[赤青緑紫黄無白黒]\d+)+",
                str(card.get("EnergyReq", "")),
            )
        ]

        self.assertGreater(
            len(explicit_zero_cards),
            0,
        )


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the database tests and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_ua_card_data -v
```

Expected: canonical and implicit-zero tests fail against the current 1,515 values such as `赤1`, `青1`, `緑1`, `紫1`, and `黄1`.

- [ ] **Step 3: Regenerate `ua_cards_cloud.json` from the official site**

Run:

```powershell
python "Assets/Resources/UA-Cards/ua-crawler.py"
```

Expected: the crawler completes without request or parse failures. At the current one-second request delay, a complete crawl can take roughly three hours; do not interrupt the process after it has begun writing checkpoints.

- [ ] **Step 4: Regenerate only the Unity JSON**

Run:

```powershell
python -c "import runpy; module = runpy.run_path(r'Assets/Resources/UA-Cards/download_images.py'); module['generate_unity_json']()"
```

Expected: `ua_cards_unity.json` is regenerated from the corrected cloud data without downloading images.

- [ ] **Step 5: Run all Python tests and verify GREEN**

Run:

```powershell
python -m unittest discover -s Tests/UAData -p "test_*.py" -v
```

Expected: every test passes, no required-energy value starts with a color, colored zero-cost cards use an explicit leading zero, and cloud/Unity records match.

- [ ] **Step 6: Review the scoped data diff**

Run:

```powershell
git diff --stat -- "Assets/Resources/UA-Cards/ua-crawler.py" "Assets/Resources/UA-Cards/ua_cards_cloud.json" "Assets/Resources/UA-Cards/ua_cards_unity.json" "Tests/UAData"
git diff --check -- "Assets/Resources/UA-Cards/ua-crawler.py" "Assets/Resources/UA-Cards/ua_cards_cloud.json" "Assets/Resources/UA-Cards/ua_cards_unity.json" "Tests/UAData"
```

Expected: crawler code and tests change; required-energy fields change from implicit colored zero values to explicit values; no whitespace errors appear.

---

### Task 4: Verify Unity Gameplay Integration

**Files:**
- Verify only: `Assets/Script/CardTemplate&Database/UA/UACardTemplate.cs`
- Verify only: `Assets/Script/Battle/UA/UARuleManager.cs`
- Verify only: `Assets/Resources/UA-Cards/ua_cards_unity.json`

**Interfaces:**
- Consumes: canonical values such as `0赤1` through the existing `UACardTemplate.BaseEnergyReq` property.
- Produces: evidence that zero-cost cards can enter play while nonzero cards remain blocked without sufficient energy.

- [ ] **Step 1: Confirm the C# parser accepts explicit zero**

Verify that `ParseRequiredEnergy("0赤1")` follows the leading-number branch and yields:

```text
BaseEnergyReq = 0
EnergyColor = 赤1
```

No C# source change is expected.

- [ ] **Step 2: Run the Unity gameplay regression**

In `UA Battle Zone`:

```text
1. Enter Play Mode.
2. Initialize the Eva Red deck.
3. Advance to MAIN PHASE.
4. With currentEnergy = 0, play UA44BT/EVA-1-069C.
5. Confirm the card enters the selected empty slot and costs 1 AP.
6. With currentEnergy = 0, attempt UA44BT/EVA-1-071R.
7. Confirm it is rejected because BaseEnergyReq is 2.
```

- [ ] **Step 3: Check the Unity log**

Expected for the zero-cost card:

```text
No "发生力不足！需要 1，当前只有 0" warning.
The card is placed and AP decreases by APConsumption.
```

Expected for the two-cost card:

```text
The rule manager reports required energy 2 and current energy 0.
The card remains in hand.
```

- [ ] **Step 4: Record final verification evidence**

Report:

```text
Python parser tests: PASS
JSON invariant tests: PASS
Unity zero-cost play test: PASS
Unity nonzero-cost rejection test: PASS
Crawler/JSON diff check: PASS
```
