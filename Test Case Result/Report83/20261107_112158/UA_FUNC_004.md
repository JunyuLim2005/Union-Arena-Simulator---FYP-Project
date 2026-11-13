# UA_FUNC_004 — Reject Invalid Deck Construction

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_004 | Reject Invalid Deck Construction | Decks violating size, copy, work-code, Trigger, or configured restriction limits are rejected with appropriate feedback. | 8 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Decks violating size, copy, work-code, Trigger, or configured restriction limits are rejected with appropriate feedback.

## Required checks

- Production save rejects 49- and 51-card decks, five copies, mixed work codes, five Special triggers, five Color triggers, five Final triggers, and two copies of the officially restricted CGH-1-083 card (cap one).
- Each rejected save preserves the working list, creates no saved file, and shows an active production Deck not saved dialog containing the applicable readable rule.

## Test conditions and scope

- Editor component-level feedback visibility (active UI and text); rendered performance is measured separately in UA_NFR_001.

## Actual execution evidence

- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("size-small","50 cards")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.563662 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck is invalid:
Use exactly 50 cards (currently 49).

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("size-large","50 cards")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.012003 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck is invalid:
Use exactly 50 cards (currently 51).

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("copies","cap is 4")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.016121 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck violates the official card restriction list: card number UA99BT/HUN-1-001 has 5 copies; cap is 4.

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("work-code","one series")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.022786 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck is invalid:
Use cards from one series only.

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("special","4 Special")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.016976 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck is invalid:
Use at most 4 Special triggers.

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("color","4 Color")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.012000 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck is invalid:
Use at most 4 Color triggers.

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("final","4 Final")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.019468 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck is invalid:
Use at most 4 Final triggers.

```
- `FYP.UA.EditorTests.ReportApplicationCasesTests.InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile("configured","cap is 1")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.030069 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 失败: Deck violates the official card restriction list: card number UA01BT/CGH-1-083 has 2 copies; cap is 1.

```
