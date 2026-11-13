# UA_EFFECT_093_01 — Search and Reveal an Eligible Character

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_01 | Search and Reveal an Eligible Character | The player views the top five cards and can reveal and add up to one Character with the required name to hand. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The player views the top five cards and can reveal and add up to one Character with the required name to hand.

## Required checks

- Owner sees all top-five inspected identities
- Only Character with required Unit00/Unit01 name eligible
- At most one eligible card moves to hand
- Private inspection hidden from opponent
- Public CardsRevealed event required for selected character

## Test conditions and scope

- Historical execution on 7 November 2026 failed the public-reveal check; the focused retest on 8 November passed. Current status is determined by fresh execution of the unchanged reveal assertions.

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.015848 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.SearchMakesTheSelectedCharacterPubliclyRevealed`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.009756 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
