# UA_EFFECT_085_02 — Resolve Line Movement Option

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_085_02 | Resolve Line Movement Option | A selected friendly character moves to the other line when legal. Applicable destination capacity and movement restrictions are enforced. | 6 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A selected friendly character moves to the other line when legal. Applicable destination capacity and movement restrictions are enforced.

## Required checks

- Selected friendly character moves from either line to the other
- Rested orientation is preserved and movement grants no BP bonus
- Full destination waits for mandatory removal choice
- Empty or moving-card replacement choice rejects unchanged
- Valid destination replacement goes to Removal Area and line remains at capacity four
- Opponent, hand and non-character Field movement targets reject

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.MoveUsesOtherLineAndFullDestinationRequiresLegalRemoval(FrontLine,False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005107 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.MoveUsesOtherLineAndFullDestinationRequiresLegalRemoval(EnergyLine,False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002428 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.MoveUsesOtherLineAndFullDestinationRequiresLegalRemoval(EnergyLine,True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005644 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.MovementRejectsCharactersOutsideFriendlyFieldAndNonCharacters("opponent")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005582 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.MovementRejectsCharactersOutsideFriendlyFieldAndNonCharacters("hand")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002780 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.MovementRejectsCharactersOutsideFriendlyFieldAndNonCharacters("field-card")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003038 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
