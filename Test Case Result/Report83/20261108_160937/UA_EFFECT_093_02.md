# UA_EFFECT_093_02 — Validate Search Selection and Bottom Order

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_02 | Validate Search Selection and Bottom Order | Ineligible cards cannot be selected. Selecting no card is permitted, and all remaining cards are placed at the bottom in the chosen order. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Ineligible cards cannot be selected. Selecting no card is permitted, and all remaining cards are placed at the bottom in the chosen order.

## Required checks

- Named Event/Field, wrong-name Character and sixth deck card excluded
- Forged and excess selections reject atomically
- Zero selection allowed
- Incomplete order rejects atomically
- Exact chosen bottom order beneath uninspected sixth card

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva093AllowsChoosingNoneAndRequiresCompleteOrdering`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.024495 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.SearchRejectsWrongTypeNameAndExcessSelectionsAndBottomsBelowUntouchedDeck`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.075502 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
