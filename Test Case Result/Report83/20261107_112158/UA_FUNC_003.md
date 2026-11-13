# UA_FUNC_003 — Create and Save a Valid Deck

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_003 | Create and Save a Valid Deck | Cards can be added and removed. A valid deck can be saved and subsequently loaded with the same card identities and quantities. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Cards can be added and removed. A valid deck can be saved and subsequently loaded with the same card identities and quantities.

## Required checks

- Production UADeckBuilderUI add/remove operations construct a valid 50-card deck with duplicate quantities and a parallel printing.
- Production save and load UI handlers persist through UADeckManager and a real JSON file; exact printing identities, quantities and ordering survive reload.

## Test conditions and scope

- Editor component test with isolated temporary save folder; does not open an operating-system file dialog.

## Actual execution evidence

- `FYP.UA.EditorTests.ReportApplicationCasesTests.AddRemoveSaveAndLoadPreservePrintingIdentitiesAndQuantities`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.459916 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 卡组 Report valid 保存成功
[存档] 保存成功: Report valid
[读档] 卡组 Report valid 读取成功，共 50 张

```
