# UA_EFFECT_094_01 — Validate Event Activation Requirement

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_094_01 | Validate Event Activation Requirement | The Event can be used only when the player's field contains a character meeting its name condition. Otherwise, the action is rejected without state changes. | 7 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The Event can be used only when the player's field contains a character meeting its name condition. Otherwise, the action is rejected without state changes.

## Required checks

- Own field Shinji or name containing Unit01 permits Event
- Absent qualifying character rejects with full rollback and no AP/card payment
- Matching hand/Sideline/opponent/Field-type card does not satisfy prerequisite

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva094MayBeUsedWithEitherPrintedFieldCondition("碇 シンジ")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004091 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva094MayBeUsedWithEitherPrintedFieldCondition("pilot 初号機")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003519 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva094RejectsWithoutShinjiOrUnit01AndRollsBackCosts`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002436 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventNamePrerequisiteRequiresOwnFieldCharacter("hand")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002636 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventNamePrerequisiteRequiresOwnFieldCharacter("sideline")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.001883 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventNamePrerequisiteRequiresOwnFieldCharacter("opponent")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002650 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventNamePrerequisiteRequiresOwnFieldCharacter("field-card")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.005692 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
