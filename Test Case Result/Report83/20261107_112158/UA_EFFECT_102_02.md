# UA_EFFECT_102_02 — Handle Limited Deck Size

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_102_02 | Handle Limited Deck Size | A deck containing fewer than two cards is handled without invalid selections, duplication, or card loss. | 3 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A deck containing fewer than two cards is handled without invalid selections, duplication, or card loss.

## Required checks

- Deck sizes0 and1 with retain/discard branches
- Exact hand/deck/Sideline partition and card conservation
- Choice maximum bounded by available deck

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva102ReportCase02ShortDeckPreservesEveryCard(0,False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003988 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva102ReportCase02ShortDeckPreservesEveryCard(1,False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003453 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva102ReportCase02ShortDeckPreservesEveryCard(1,True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003324 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
