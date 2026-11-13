# UA_EFFECT_075_01 — Deploy from Sideline with Required Costs

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_075_01 | Deploy from Sideline with Required Costs | With sufficient Required Energy, two hand cards are placed into the Sideline and one AP is paid. This character enters the field from the Sideline in Rested state. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

With sufficient Required Energy, two hand cards are placed into the Sideline and one AP is paid. This character enters the field from the Sideline in Rested state.

## Required checks

- Activation with sufficient Required Energy deploys from Sideline to either legal line
- Exactly two selected hand cards enter Sideline
- Exactly one AP is paid even though printed normal-play AP is two
- Character enters Rested and is removed from Sideline
- Required Energy supply is not spent

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDeploymentPaysTwoHandCardsAndOneApAndEntersRested(FrontLine)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.008873 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDeploymentPaysTwoHandCardsAndOneApAndEntersRested(EnergyLine)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003254 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
