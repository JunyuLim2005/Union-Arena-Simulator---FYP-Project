# Retest: UA_EFFECT_093_01

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_01 | Search and Reveal an Eligible Character | The player views the top five cards and can reveal and add up to one Character with the required name to hand. | 2 mapped instances passed; 0 failed. | Pass |

## Execution evidence

Historical metadata predicted a missing reveal. This is retained as history, not a coverage blocker; all original public-reveal assertions were re-executed unchanged.

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.SearchMakesTheSelectedCharacterPubliclyRevealed`: **Passed**, EditMode, run `20261107T201418438Z-EditMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201418438Z-EditMode\results.xml`

Scope: this retest does not re-execute the other 77 report cases.
