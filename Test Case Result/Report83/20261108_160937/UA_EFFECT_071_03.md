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

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("none")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003047 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("one")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002517 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("same-energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003573 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("wrong-colour")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004156 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("wrong-name")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002748 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRejectsEveryUnmetSidelineCondition("wrong-zone")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003653 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
