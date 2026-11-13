# Retest: UA_EFFECT_105_01

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_01 | Perform Raid on Rei Ayanami | Raid uses a legal Rei Ayanami base and pays the applicable costs. The resulting character becomes Active and can move to the Front Line when legal. | 5 mapped instances passed; 0 failed. | Pass |

## Execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UA44ST/EVA-1-105SR","UA44BT/EVA-1-069C",4,False)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UA44ST/EVA-1-105SR","UA44BT/EVA-1-069C",4,True)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UAPR/EVA-1-079UR","UA44BT/EVA-1-074U",7,False)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UAPR/EVA-1-079UR","UA44BT/EVA-1-074U",7,True)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Rei105RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Passed**, PlayMode, run `20261107T201608031Z-PlayMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201608031Z-PlayMode\results.xml`

Scope: this retest does not re-execute the other 77 report cases.
