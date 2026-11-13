# UA_FUNC_006 — Initialise a Match

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_006 | Initialise a Match | Both players receive the required initial zones and resources. Opening-hand and Mulligan processing preserve card counts and follow the defined setup rules. | 12 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Both players receive the required initial zones and resources. Opening-hand and Mulligan processing preserve card counts and follow the defined setup rules.

## Required checks

- Both players receive seven opening cards from fifty-card decks with initial field zones empty
- Mulligans resolve in player order before seven Life cards are dealt
- Keep/redraw combinations preserve every unique physical card ID and deck counts
- Replacement hands exclude rejected hand cards and do not mutate the other player's hand
- First player skips first normal draw, begins with one AP, and official per-player AP curve grows and caps at three

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(False,False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.018134 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(False,True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.021207 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(True,False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.013449 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(True,True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.013175 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,1,1)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.001320 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,2,2)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000324 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,3,3)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000165 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,4,3)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000084 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,1,2)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000113 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,2,2)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000130 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,3,3)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000098 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,4,3)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.000083 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
