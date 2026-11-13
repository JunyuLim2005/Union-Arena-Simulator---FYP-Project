# UA_EFFECT_093_01 — Search and Reveal an Eligible Character

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_01 | Search and Reveal an Eligible Character | The player views the top five cards and can reveal and add up to one Character with the required name to hand. | 1 mapped instances passed; 1 failed. Public reveal assertion is expected to expose missing production behavior: Eva093Rule currently does not record a public reveal. Observed:   The report requires the searched character to be revealed to both players.<br>  Expected: True<br>  But was:  False | Fail |

## Original report expected result

The player views the top five cards and can reveal and add up to one Character with the required name to hand.

## Required checks

- Owner sees all top-five inspected identities
- Only Character with required Unit00/Unit01 name eligible
- At most one eligible card moves to hand
- Private inspection hidden from opponent
- Public CardsRevealed event required for selected character

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.013310 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.SearchMakesTheSelectedCharacterPubliclyRevealed`: **Failed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004592 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`

```text
  The report requires the searched character to be revealed to both players.
  Expected: True
  But was:  False

```
