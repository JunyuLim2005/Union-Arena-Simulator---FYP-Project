# UA_EFFECT_102_03 — Resolve Active Trigger and Target Validation

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_102_03 | Resolve Active Trigger and Target Validation | A legal friendly character becomes Active and gains 3000 BP until turn end. Illegal targets cannot be selected, and the bonus expires correctly. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A legal friendly character becomes Active and gains 3000 BP until turn end. Illegal targets cannot be selected, and the bonus expires correctly.

## Required checks

- Friendly Front and Energy Line character activated
- Field card, opponent character and hand card excluded and forged selections rejected atomically
- Exact3000 BP gain
- Production turn end removes BP modifier

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.ActiveTriggerValidatesFriendlyCharacterAndExpiresAtTurnEnd(FrontLine)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.010224 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.ActiveTriggerValidatesFriendlyCharacterAndExpiresAtTurnEnd(EnergyLine)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004344 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
