# UA_EFFECT_070_01 — Inspect Cards and Select Sideline Placement

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_070_01 | Inspect Cards and Select Sideline Placement | The player views the top three cards and can place zero or one into the Sideline. Selecting more than one is prevented. | 3 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- Printed Japanese 場外 means Sideline, a different zone from Removal Area. Report wording is retained in report_expected; the test oracle uses Sideline.
- Report Removal Area is corrected to printed Sideline (Outside); Removed remains empty.

## Original report expected result

The player views the top three cards and can place zero or one into the Removal Area. Selecting more than one is prevented.

## Required checks

- Top-three candidate identities and boundary below inspected pool
- Zero or one card to Sideline; two selections reject with canonical rollback

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva070PromoOutsidesAtMostOneThenOrdersAllRemainingTopCards`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004089 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopThreeOptionalSidelineAndInvalidSelectionsAreAtomic(False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.009024 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopThreeOptionalSidelineAndInvalidSelectionsAreAtomic(True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.006236 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
