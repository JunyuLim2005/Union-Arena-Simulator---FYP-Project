# UA_EFFECT_079_07 — Resolve Raid Trigger Choices

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_07 | Resolve Raid Trigger Choices | Adding the card to hand and performing legal Raid resolve correctly. Raid cannot bypass its applicable requirements. | 5 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Adding the card to hand and performing legal Raid resolve correctly. Raid cannot bypass its applicable requirements.

## Required checks

- Add-to-hand, Raid-stay and Raid-move trigger branches
- Exact stack, destination and Active result
- Wrong base/Energy cannot be bypassed by forged trigger token
- No normal AP spent

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("hand")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005597 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("raid-stay")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005559 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("raid-move")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002508 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("insufficient-energy")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.006594 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("wrong-base")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005370 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
