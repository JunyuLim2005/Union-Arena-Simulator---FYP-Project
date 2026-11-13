# UA_FUNC_007 — Process Phase Progression

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_007 | Process Phase Progression | Phases advance according to the implemented match flow. Unresolved mandatory decisions prevent inappropriate progression. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Phases advance according to the implemented match flow. Unresolved mandatory decisions prevent inappropriate progression.

## Required checks

- Extra-draw decision blocks phase advance until answered
- Accepting extra draw costs one AP and draws exactly one; declining spends nothing
- Flow proceeds Move, Main, Attack, End and then opponent Draw with normal draw and two AP
- Mandatory hand-limit choice prevents turn pass until exact discard completes
- Mandatory When Played effect selection prevents Main exit until resolved

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.OfficialPhaseFlowWaitsForExtraDrawDecisionAndStartsOpponentsTurn(False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.019205 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.OfficialPhaseFlowWaitsForExtraDrawDecisionAndStartsOpponentsTurn(True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.014660 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.MandatoryHandLimitChoiceBlocksTurnPassUntilExactDiscard`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.019272 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.MandatoryCardEffectChoiceBlocksPhaseUntilResolved`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.009122 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
