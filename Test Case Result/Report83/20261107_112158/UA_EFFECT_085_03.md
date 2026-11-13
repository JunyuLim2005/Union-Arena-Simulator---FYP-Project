# UA_EFFECT_085_03 — Validate Branch and Optional Selection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_085_03 | Validate Branch and Optional Selection | Only the selected branch resolves. Zero-target selections are supported where permitted, and the BP-increase branch cannot select the source character. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Only the selected branch resolves. Zero-target selections are supported where permitted, and the BP-increase branch cannot select the source character.

## Required checks

- Invalid branch rejects unchanged
- Only chosen buff or move branch opens and resolves
- Both branches permit zero-target selection
- Buff branch excludes and rejects source
- Enemy targets reject
- Actual BP and final zones prove unchosen branch did not run

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OnlySelectedBranchResolvesAndOptionalZeroTargetsAreSupported("buff",False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.007947 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OnlySelectedBranchResolvesAndOptionalZeroTargetsAreSupported("buff",True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.006303 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OnlySelectedBranchResolvesAndOptionalZeroTargetsAreSupported("move",False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005552 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OnlySelectedBranchResolvesAndOptionalZeroTargetsAreSupported("move",True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005622 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
