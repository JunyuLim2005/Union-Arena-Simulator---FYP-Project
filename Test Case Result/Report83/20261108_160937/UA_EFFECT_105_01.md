# UA_EFFECT_105_01 — Perform Raid on Rei Ayanami

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_01 | Perform Raid on Rei Ayanami | Raid uses a legal Rei Ayanami base and pays the applicable costs. The resulting character becomes Active and can move to the Front Line when legal. | 5 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Raid uses a legal Rei Ayanami base and pays the applicable costs. The resulting character becomes Active and can move to the Front Line when legal.

## Required checks

- Legal Rei base from Front or Energy Line
- AP consumption exact; Raid stack has base plus raid card
- Result Active and Raid abilities enabled
- Energy base moves to Front Line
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
- `FYP.UA.Networking.Tests.ReportNormalRaidDropTests.Rei105RaidHonoursEnergyLineDropWithoutForcedFrontMove`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 0.000993 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`
