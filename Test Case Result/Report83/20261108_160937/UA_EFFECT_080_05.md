# UA_EFFECT_080_05 — Resolve Sideline Effect and Raid Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_05 | Resolve Sideline Effect and Raid Trigger | Being sidelined, including as its activation cost, draws two cards. In the separate Raid Trigger scenario, the hand and legal Raid choices resolve correctly. | 7 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Being sidelined, including as its activation cost, draws two cards. In the separate Raid Trigger scenario, the hand and legal Raid choices resolve correctly.

## Required checks

- External sidelining and activation-cost sidelining each draw exactly two top cards and preserve third card
- Separate Raid Trigger can add to hand or Raid Active staying in Energy Line or moving to Front Line
- Raid Trigger spends no normal AP
- Insufficient Energy and wrong base do not offer Raid and forged Raid rejects unchanged
- Each trigger branch clears revealed Life and pending session

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("external-sideline")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.022434 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("activation-cost")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.026344 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("trigger-hand")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.053746 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("trigger-stay")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.025487 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("trigger-move")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.015940 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("trigger-no-energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.026588 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch("trigger-wrong-base")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006642 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
