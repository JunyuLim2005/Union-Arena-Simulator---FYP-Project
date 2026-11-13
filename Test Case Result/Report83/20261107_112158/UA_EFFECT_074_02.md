# UA_EFFECT_074_02 — Resolve Top-Deck Inspection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_074_02 | Resolve Top-Deck Inspection | The player views the top card and can either leave it on top or place it into the Sideline. The selected operation preserves the remaining deck order. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The player views the top card and can either leave it on top or place it into the Sideline. The selected operation preserves the remaining deck order.

## Required checks

- Inspection offers exactly top card privately to controller
- Keeping the card leaves full deck order unchanged
- Sidelining the top card preserves remaining deck order
- No card is placed into Removal Area and choice finishes

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InspectTopCardCanKeepOrSidelineWithoutReorderingTheRest(False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.009306 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InspectTopCardCanKeepOrSidelineWithoutReorderingTheRest(True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004866 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
