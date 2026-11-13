# UA_EFFECT_071_03 — Reject Unmet Activation Conditions

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_071_03 | Reject Unmet Activation Conditions | Activation is rejected when the Sideline cards do not meet the required number, colour, name, or different-Energy conditions. | 6 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Activation is rejected when the Sideline cards do not meet the required number, colour, name, or different-Energy conditions.

## Required checks

- Zero or one qualifying Sideline card rejects
- Same Required Energy, wrong colour, wrong name and wrong-zone second cards reject
- All failures preserve canonical state and generated Energy

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("none")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003307 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("one")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003529 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("same-energy")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003217 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("wrong-colour")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002395 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("wrong-name")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003591 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("wrong-zone")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004316 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
