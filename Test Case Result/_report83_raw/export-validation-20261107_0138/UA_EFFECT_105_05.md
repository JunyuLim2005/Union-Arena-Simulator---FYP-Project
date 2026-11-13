# UA_EFFECT_105_05 — Validate Optional Discard and Recovery

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_05 | Validate Optional Discard and Recovery | Declining the optional hand-card discard prevents conditional deployment. Declining deployment is permitted, and ineligible recovery targets cannot be selected. | 3 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- Printed Japanese 場外 means Sideline, a different zone from Removal Area. Report wording is retained in report_expected; the test oracle uses Sideline.
- All references to removal/recovery in this report case use the printed Sideline zones.

## Original report expected result

Declining hand-card removal prevents the conditional deployment. Declining deployment is permitted, and ineligible recovery targets cannot be selected.

## Required checks

- Declining discard leaves eligible recovery target in Sideline and opens no deployment
- Declining deployment permitted
- Wrong name, Required Energy above1, missing red requirement and Removed-zone candidates excluded
- Forged ineligible selections reject atomically
- Successful optional recovery to Energy Line Rested

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva105DecliningDiscardDoesNotOfferOutsideDeployment`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004448 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.RecoveryMayBeDeclinedAndIneligibleSidelineCardsCannotBeSelected(False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.009818 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.RecoveryMayBeDeclinedAndIneligibleSidelineCardsCannotBeSelected(True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.009395 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
