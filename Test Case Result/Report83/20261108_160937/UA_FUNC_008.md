# UA_FUNC_008 — Validate AP and Energy Requirements

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_008 | Validate AP and Energy Requirements | Legal actions apply the correct AP cost and Energy conditions. Insufficient resources cause rejection without partial payment or card movement. | 6 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Legal actions apply the correct AP cost and Energy conditions. Insufficient resources cause rejection without partial payment or card movement.

## Required checks

- Legal Front-Line and Energy-Line character plays pay printed two AP
- Required Energy is checked as a total and colour condition and is not consumed or rested
- Insufficient AP, insufficient total Energy and wrong Energy colour reject atomically
- Rejected action leaves authoritative state, source hand and field unchanged

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.LegalPlayPaysPrintedApAndChecksEnergyWithoutConsumingIt(FrontLine)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002360 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.LegalPlayPaysPrintedApAndChecksEnergyWithoutConsumingIt(EnergyLine)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.001695 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InsufficientResourcesRejectBeforeAnyPaymentOrCardMovement("no-ap")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.008673 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InsufficientResourcesRejectBeforeAnyPaymentOrCardMovement("short-ap")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.005618 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InsufficientResourcesRejectBeforeAnyPaymentOrCardMovement("short-total-energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006073 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InsufficientResourcesRejectBeforeAnyPaymentOrCardMovement("wrong-colour")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003728 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
