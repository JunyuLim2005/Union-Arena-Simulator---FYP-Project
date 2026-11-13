# UA_FUNC_005 — Edit and Delete a Saved Deck

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_005 | Edit and Delete a Saved Deck | Saved changes are retained when the deck is reloaded. A deleted deck is removed from the available saved-deck list. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Saved changes are retained when the deck is reloaded. A deleted deck is removed from the available saved-deck list.

## Required checks

- Production UI edit/remove/add and save handlers persist edited identities and quantities through a subsequent load.
- Production delete handler removes the real saved file and the name from both manager enumeration and the saved-deck dropdown.

## Test conditions and scope

- Isolated Editor component save folder; filesystem failure paths are outside this report case.

## Actual execution evidence

- `FYP.UA.EditorTests.ReportApplicationCasesTests.EditingSavedDeckPersistsAndDeletingRemovesAvailableName`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.031101 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
[存档] 卡组 Editable 保存成功
[存档] 保存成功: Editable
[存档] 卡组 Editable 保存成功
[存档] 保存成功: Editable
[读档] 卡组 Editable 读取成功，共 50 张

```
