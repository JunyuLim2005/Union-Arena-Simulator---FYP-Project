# UA_EFFECT_069_01 — Activate Additional Energy Generation

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_069_01 | Activate Additional Energy Generation | Valid activation rests the character and grants additional red Energy generation. Energy calculation reflects the bonus where applicable. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Valid activation rests the character and grants additional red Energy generation. Energy calculation reflects the bonus where applicable.

## Required checks

- Valid Front-Line and Energy-Line activation rests the source and grants one red generated Energy
- Calculated total and red supply include the bonus only while the source is in Energy Line

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.AdditionalRedEnergyRestsSourceAndCountsOnlyInEnergyLine(FrontLine)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005150 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.AdditionalRedEnergyRestsSourceAndCountsOnlyInEnergyLine(EnergyLine)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003246 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
