# UA_EFFECT_105_06 — Resolve Raid Trigger Choices

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_06 | Resolve Raid Trigger Choices | The player can add this card to hand or perform Raid when legal. The Raid option cannot bypass resource or base requirements. | 5 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The player can add this card to hand or perform Raid when legal. The Raid option cannot bypass resource or base requirements.

## Required checks

- Add-to-hand, Raid-stay and Raid-move trigger branches
- Rested base becomes Active; two-layer Raid stack
- Normal AP not required or spent
- Wrong base/insufficient Energy removes Raid candidates; forged Raid rejected atomically

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("hand")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004431 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("raid-stay")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002975 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("raid-move")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002703 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("insufficient-energy")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002973 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("wrong-base")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003014 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
