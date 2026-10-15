# AP Card Placeholder Duplicate Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep a deterministic action-point card record when duplicate official entries differ by a `comingsoon.png` placeholder.

**Architecture:** Extend the existing `select_preferred_cards` decision at the one point where equal-rank duplicate art currently fails. Use two small predicates for exact action-point type and placeholder image filename, prefer usable art, and leave every non-AP ambiguity on the existing fail-closed path.

**Tech Stack:** Python 3.11, `urllib.parse`, existing `unittest` suite.

## Global Constraints

- Only exact `CardType == "アクションポイント"` duplicates receive the exception.
- Prefer non-`comingsoon.png` art; otherwise preserve the first official record.
- A unique AP card with only `comingsoon.png` remains unchanged.
- Non-AP and mixed-type duplicate records still raise `CardIdentityValidationError`.
- Do not change catalog schemas, image synchronization, receipt behavior, or publish gates.
- Preserve the user's unstaged Unity environment-variable comment in `download_images.py`.

---

### Task 1: Deterministic AP duplicate selection

**Files:**
- Modify: `Tests/UAData/test_download_images.py`
- Modify: `Assets/Resources/UA-Cards/download_images.py`

**Interfaces:**
- Produces: `is_placeholder_art_url(image_url) -> bool` using the parsed basename.
- Preserves: `select_preferred_cards(cards) -> list` and its input-order contract.

- [ ] **Step 1: Add failing selection tests**

```python
def test_ap_duplicate_prefers_real_art_over_comingsoon(self):
    real = sample_card(
        "UA57BT/STG-1-AP01",
        CardType="アクションポイント",
        ImageUrl="https://example.test/UA57BT_STG-1-AP01.png?v9",
    )
    placeholder = sample_card(
        real["CardId"],
        CardType="アクションポイント",
        ImageUrl="https://example.test/comingsoon.png?v",
    )
    self.assertEqual(self.downloader.select_preferred_cards([placeholder, real]), [real])
    self.assertEqual(self.downloader.select_preferred_cards([real, placeholder]), [real])
```

Add separate tests asserting placeholder-only AP retention, first-record
retention for equal-rank AP duplicates, and unchanged failure for mixed or
non-AP duplicates.

- [ ] **Step 2: Run focused tests and verify RED**

```powershell
$env:TEMP = 'C:\Users\Inori\Unity\FYP\Temp\CodexTests'
$env:TMP = $env:TEMP
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest Tests.UAData.test_download_images.PreferredCardSelectionTests -v
```

Expected: AP duplicate tests fail with `Ambiguous duplicate CardId`.

- [ ] **Step 3: Implement the minimal AP-only exception**

```python
def is_placeholder_art_url(image_url):
    path = urlparse(str(image_url or "")).path
    return os.path.basename(path).casefold() == "comingsoon.png"


def is_action_point_card(card):
    return card.get("CardType") == "アクションポイント"
```

Inside the existing equal-rank duplicate branch, require both records to be
action-point cards. Replace the selected record only when the current image is
a placeholder and the candidate image is not; otherwise keep the first. Raise
the existing ambiguity error for all other cards.

- [ ] **Step 4: Run focused and complete regression tests**

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest Tests.UAData.test_download_images.PreferredCardSelectionTests -v
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest discover -s 'Tests/UAData' -p 'test_*.py' -q
& '.\Tools\tests\publish-card-content.tests.ps1'
```

Expected: all tests pass without network, Unity, or GitHub access.

- [ ] **Step 5: Commit only intended hunks**

```powershell
git add -- 'Tests/UAData/test_download_images.py'
git add -p -- 'Assets/Resources/UA-Cards/download_images.py'
git diff --cached --check
git commit -m "fix: tolerate placeholder AP duplicates"
```
