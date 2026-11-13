# UA_EFFECT_074_01 — Apply Conditional Energy Reduction

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_074_01 | Apply Conditional Energy Reduction | While this card is in hand, its Required Energy is reduced by two red Energy when the player's field is empty. The reduction does not apply when the field contains a card. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

While this card is in hand, its Required Energy is reduced by two red Energy when the player's field is empty. The reduction does not apply when the field contains a card.

## Required checks

- Empty field permits the printed two-red-Energy hand character to be played without energy
- Any own Front-Line character, Energy-Line character or Energy-Line Field prevents reduction
- Printed requirement remains unchanged
- Rejected plays preserve canonical state

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalReductionRequiresAnEmptyField("empty",True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003041 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalReductionRequiresAnEmptyField("front-character",False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003022 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalReductionRequiresAnEmptyField("energy-character",False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003569 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalReductionRequiresAnEmptyField("energy-field",False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002536 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
