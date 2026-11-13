# UA_EFFECT_074_03 — Resolve Active Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_074_03 | Resolve Active Trigger | The selected friendly field character becomes Active and gains 3000 BP until the end of the turn. The bonus expires at the correct time. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The selected friendly field character becomes Active and gains 3000 BP until the end of the turn. The bonus expires at the correct time.

## Required checks

- Friendly Front-Line and Energy-Line targets become Active
- Actual BP increases by 3000
- Real phase progression removes BP modifier at end of triggering turn

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerReadiesFriendlyCharacterAndActualBpExpiresAtTurnEnd(FrontLine)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.017930 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerReadiesFriendlyCharacterAndActualBpExpiresAtTurnEnd(EnergyLine)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.009201 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
