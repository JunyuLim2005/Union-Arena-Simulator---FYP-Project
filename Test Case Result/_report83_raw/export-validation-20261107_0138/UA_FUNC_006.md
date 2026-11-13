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

- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(False,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.023696 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(False,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.012166 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(True,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.014444 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(True,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.012298 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,1,1)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.001928 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,2,2)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000961 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,3,3)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000239 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(0,4,3)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000127 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,1,2)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000114 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,2,2)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000101 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,3,3)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000105 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.SetupResourceCurveCapsAtThreeAp(1,4,3)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.000233 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
