# UA_EFFECT_070_02 — Resolve Remaining Card Order

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_070_02 | Resolve Remaining Card Order | Inspected cards not placed into the Sideline return to the top of the deck in the selected order, without duplication or loss. | 2 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- Printed Japanese 場外 means Sideline, a different zone from Removal Area. Report wording is retained in report_expected; the test oracle uses Sideline.
- Report removed cards means sidelined cards for this printed card.

## Original report expected result

Cards not removed return to the top of the deck in the selected order, without duplication or loss.

## Required checks

- Chosen reverse order of all remaining inspected cards on deck top
- Uninspected lower deck unchanged
- Incomplete and duplicate ordering reject atomically
- Exact resulting deck/Sideline partition proves no duplication or loss

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopThreeOptionalSidelineAndInvalidSelectionsAreAtomic(False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.011088 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.TopThreeOptionalSidelineAndInvalidSelectionsAreAtomic(True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.012994 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
