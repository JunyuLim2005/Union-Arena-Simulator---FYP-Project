# Retest: UA_EFFECT_080_01

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_01 | Perform Raid on Rei Ayanami | Raid uses a legal Rei Ayanami base, pays the applicable costs, activates the resulting character, and permits a legal optional Front Line move. | 7 mapped instances passed; 0 failed. | Pass |

## Execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("move")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("front-base")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("wrong-base")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("no-ap")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("no-energy")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove("invalid-move")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Rei080RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Passed**, PlayMode, run `20261107T201608031Z-PlayMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201608031Z-PlayMode\results.xml`

Scope: this retest does not re-execute the other 77 report cases.
