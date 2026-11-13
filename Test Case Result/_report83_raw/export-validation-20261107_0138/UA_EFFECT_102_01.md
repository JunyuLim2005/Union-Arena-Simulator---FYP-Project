# UA_EFFECT_102_01 — Resolve Top-Two Card Distribution

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_102_01 | Resolve Top-Two Card Distribution | The player views the top two cards and can retain zero, one, or two on top in the selected order. All remaining viewed cards enter the Sideline. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The player views the top two cards and can retain zero, one, or two on top in the selected order. All remaining viewed cards enter the Sideline.

## Required checks

- Top-two inspection
- Retain0,1,2 with selected top ordering
- Every unretained inspected card enters Sideline
- Third deck card stays beneath retained cards

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva102KeepsAnyNumberOfTopTwoInChosenOrderAndOutsidesRest`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.009897 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopTwoDistributionRetainsZeroOneOrTwo(0)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.005292 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopTwoDistributionRetainsZeroOneOrTwo(1)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006760 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopTwoDistributionRetainsZeroOneOrTwo(2)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006173 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
