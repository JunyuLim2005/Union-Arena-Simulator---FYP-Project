# UA_EFFECT_079_01 — Perform Raid on Shinji Ikari

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_01 | Perform Raid on Shinji Ikari | Raid accepts a legal Shinji Ikari base, enforces costs, activates the resulting character, and handles the optional move. Invalid bases are rejected. | 9 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Raid accepts a legal Shinji Ikari base, enforces costs, activates the resulting character, and handles the optional move. Invalid bases are rejected.

## Required checks

- Legal Shinji base from Front or Energy Line
- Exact AP cost, Active state and Raid stack
- Wrong base, insufficient AP/Energy and illegal movement replacement rejected with rollback
- Production input drop onto an Energy-Line base must support remaining in Energy Line instead of forcing optional Front-Line movement; dedicated PlayMode assertion records actual behavior.

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UA44ST/EVA-1-105SR","UA44BT/EVA-1-069C",4,False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006754 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UA44ST/EVA-1-105SR","UA44BT/EVA-1-069C",4,True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002420 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UAPR/EVA-1-079UR","UA44BT/EVA-1-074U",7,False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002352 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.PrintedRaidPaysApActivatesAndUsesLegalBase("UAPR/EVA-1-079UR","UA44BT/EVA-1-074U",7,True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.001727 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("wrong-base")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002846 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("ap")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002017 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002005 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ShinjiRaidRejectsInvalidInputsAtomically("illegal-move")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002392 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Shinji079RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 0.000754 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`

```text
Saving results to: C:/Users/Inori/AppData/LocalLow/DefaultCompany/FYP\TestResults.xml

```
