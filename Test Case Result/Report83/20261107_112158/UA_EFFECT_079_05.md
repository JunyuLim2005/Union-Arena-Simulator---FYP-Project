# UA_EFFECT_079_05 — Resolve Attack-End Card Retrieval

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_05 | Resolve Attack-End Card Retrieval | At attack end, the player can reveal and retrieve up to two underlying cards. The character becomes Active only when two cards are added to hand. | 3 mapped instances passed; 0 failed. | Pass |

## Original report expected result

At attack end, the player can reveal and retrieve up to two underlying cards. The character becomes Active only when two cards are added to hand.

## Required checks

- Attack-end production sequence
- Retrieve0,1,2 underlying cards to hand
- Public reveal includes selected definitions only
- Remaining card order and conservation
- Reactivates only when exactly2 retrieved

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.AttackEndRetrievalRevealsSelectedAndActivatesOnlyForTwo(0)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.017245 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.AttackEndRetrievalRevealsSelectedAndActivatesOnlyForTwo(1)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.015257 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.AttackEndRetrievalRevealsSelectedAndActivatesOnlyForTwo(2)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004838 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
