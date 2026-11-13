# UA_EFFECT_105_03 — Resolve Double Block

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_03 | Resolve Double Block | The character becomes Active after its first block of the turn. A subsequent block does not repeat the refresh, and the restriction resets for a new turn. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The character becomes Active after its first block of the turn. A subsequent block does not repeat the refresh, and the restriction resets for a new turn.

## Required checks

- First block refreshes Active
- Second block remains Rested
- Production turn end clears usage; first block in later turn refreshes again

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva105HasRaidTriggerAndDoubleBlocksExactlyTwicePerTurn`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003006 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
