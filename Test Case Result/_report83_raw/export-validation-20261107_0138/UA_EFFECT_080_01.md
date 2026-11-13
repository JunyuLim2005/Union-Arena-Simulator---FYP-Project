# UA_EFFECT_080_01 — Perform Raid on Rei Ayanami

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_01 | Perform Raid on Rei Ayanami | Raid uses a legal Rei Ayanami base, pays the applicable costs, activates the resulting character, and permits a legal optional Front Line move. | 6 mapped instances passed; 1 failed.  Observed:   A Raid dropped onto the Energy-Line base must support staying there; moving to Front is optional. The current command discards the requested destination and forces a Front-Line move.<br>  Expected: True<br>  But was:  False | Fail |

## Original report expected result

Raid uses a legal Rei Ayanami base, pays the applicable costs, activates the resulting character, and permits a legal optional Front Line move.

## Required checks

- Legal named Rei base on Energy Line raids and moves Active to Front Line
- Already-Front Rei base raids and remains Active in Front Line
- Raid stack contains base plus top and enables Raid abilities
- One AP is paid and source leaves hand
- Wrong base, insufficient AP, insufficient Energy and invalid replacement target reject unchanged
- Production input drop onto an Energy-Line base must support remaining in Energy Line instead of forcing optional Front-Line movement; dedicated PlayMode assertion records actual behavior.

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("move")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.007557 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("front-base")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003291 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("wrong-base")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003266 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("no-ap")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002763 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("no-energy")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003862 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("invalid-move")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004790 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Rei080RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Failed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.008387 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

```text
  A Raid dropped onto the Energy-Line base must support staying there; moving to Front is optional. The current command discards the requested destination and forces a Front-Line move.
  Expected: True
  But was:  False

```
