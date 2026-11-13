# Retest: UA_EFFECT_079_01

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_01 | Perform Raid on Shinji Ikari | Raid accepts a legal Shinji Ikari base, enforces costs, activates the resulting character, and handles the optional move. Invalid bases are rejected. | 9 mapped instances passed; 0 failed. | Pass |

## Execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UA44ST/EVA-1-105SR","UA44BT/EVA-1-069C",4,False)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UA44ST/EVA-1-105SR","UA44BT/EVA-1-069C",4,True)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UAPR/EVA-1-079UR","UA44BT/EVA-1-074U",7,False)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UAPR/EVA-1-079UR","UA44BT/EVA-1-074U",7,True)`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("wrong-base")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("ap")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("energy")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("illegal-move")`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Shinji079RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Passed**, PlayMode, run `20261107T201608031Z-PlayMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201608031Z-PlayMode\results.xml`

Scope: this retest does not re-execute the other 77 report cases.
