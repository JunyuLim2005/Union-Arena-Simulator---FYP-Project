# UA_EFFECT_080_01 — Perform Raid on Rei Ayanami

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_01 | Perform Raid on Rei Ayanami | Raid uses a legal Rei Ayanami base, pays the applicable costs, activates the resulting character, and permits a legal optional Front Line move. | 7 mapped instances passed; 0 failed. | Pass |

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

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("move")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.013420 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("front-base")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.011812 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("wrong-base")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.017138 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("no-ap")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.011685 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("no-energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.013557 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("invalid-move")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.013413 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Rei080RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 0.007465 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`
