# UA_EFFECT_079_06 — Recalculate Abilities and Attachment Visibility

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_06 | Recalculate Abilities and Attachment Visibility | Ability conditions update after the underlying card count changes. Unrevealed underlying identities remain restricted to authorised views. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Ability conditions update after the underlying card count changes. Unrevealed underlying identities remain restricted to authorised views.

## Required checks

- Owner snapshot sees undercard identities; opponent sees neither physical instance IDs nor definitions
- Both-viewer privacy scanning
- 4-to3 count change removes protection
- Removal of final undercard activates BP/Impact conditions
- Production attack-end reveal contains only retrieved cards, scoped AllPlayers/CurrentRevision

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva079PublicRevealContainsOnlyTheReturnedCards`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004469 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.AttachmentCountUpdatesProtectionAndBothSnapshotsProtectUnrevealedIdentities`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.009345 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
