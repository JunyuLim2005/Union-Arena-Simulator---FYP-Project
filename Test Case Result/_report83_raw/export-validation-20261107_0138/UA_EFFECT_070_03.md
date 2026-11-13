# UA_EFFECT_070_03 — Handle Limited Deck Size and Private Choices

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_070_03 | Handle Limited Deck Size and Private Choices | A deck containing fewer than three cards is handled using the available cards. Unrevealed inspected identities are not exposed to the opponent. | 5 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- Printed Japanese 場外 means Sideline, a different zone from Removal Area. Report wording is retained in report_expected; the test oracle uses Sideline.

## Original report expected result

A deck containing fewer than three cards is handled using the available cards. Unrevealed inspected identities are not exposed to the opponent.

## Required checks

- Deck sizes0,1,2 and optional Sideline branches
- Exact card conservation
- Owner effect view available; opponent session absent
- SnapshotPrivacyScanner clean for both viewers

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva070ReportCase03ShortDeckAndPrivateInspection(0,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.010540 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva070ReportCase03ShortDeckAndPrivateInspection(1,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.016397 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva070ReportCase03ShortDeckAndPrivateInspection(1,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.005173 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva070ReportCase03ShortDeckAndPrivateInspection(2,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004525 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva070ReportCase03ShortDeckAndPrivateInspection(2,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004223 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
