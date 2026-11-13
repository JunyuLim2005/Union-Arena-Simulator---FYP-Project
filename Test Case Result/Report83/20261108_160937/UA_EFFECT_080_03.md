# UA_EFFECT_080_03 — Reject Invalid Activated Ability

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_03 | Reject Invalid Activated Ability | Activation from an invalid line or phase is rejected. Ineligible target selections are not accepted. | 6 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Activation from an invalid line or phase is rejected. Ineligible target selections are not accepted.

## Required checks

- Energy-Line, Move-phase and Attack-phase activation reject unchanged
- Enemy Front-Line candidate set excludes own Front-Line, enemy Energy-Line and enemy Sideline cards
- Ineligible target selection rejects atomically before legal resolution

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationAndEnemyTargetSelectionAreAtomic("energy-line")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004279 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationAndEnemyTargetSelectionAreAtomic("move")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003665 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationAndEnemyTargetSelectionAreAtomic("attack")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003113 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationAndEnemyTargetSelectionAreAtomic("friendly-target")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004123 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationAndEnemyTargetSelectionAreAtomic("energy-target")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003996 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationAndEnemyTargetSelectionAreAtomic("outside-target")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003914 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
