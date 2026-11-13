# UA_EFFECT_084_01 — Resolve Draw-and-Discard Effect

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_084_01 | Resolve Draw-and-Discard Effect | Playing the character draws one card, then places one selected hand card into the Sideline in the correct order. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Playing the character draws one card, then places one selected hand card into the Sideline in the correct order.

## Required checks

- Play draws exactly one top card before discard selection
- Player may discard the drawn card or a preexisting hand card
- Exactly selected card enters Sideline; remaining hand and deck order are correct
- Resolution finishes after discard

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DrawPrecedesDiscardAndEitherNewOrOldHandCardCanBeChosen(False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006818 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DrawPrecedesDiscardAndEitherNewOrOldHandCardCanBeChosen(True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004002 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
