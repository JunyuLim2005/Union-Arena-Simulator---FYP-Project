# UA_EFFECT_084_02 — Validate Discard Selection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_084_02 | Validate Discard Selection | Only a card from the resolving player's hand can be selected. The required selection must be completed before resolution finishes. | 6 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Only a card from the resolving player's hand can be selected. The required selection must be completed before resolution finishes.

## Required checks

- Candidates are exactly resolving player's post-draw hand
- Enemy hand, own field and own deck identities reject
- Zero, two and cancelled selections reject without state changes
- Pending selection blocks phase advance and persists until a valid mandatory discard

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscardMustChooseExactlyOneResolvingPlayersHandCard("enemy-hand")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.008206 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscardMustChooseExactlyOneResolvingPlayersHandCard("own-field")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.005103 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscardMustChooseExactlyOneResolvingPlayersHandCard("own-deck")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.005511 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscardMustChooseExactlyOneResolvingPlayersHandCard("zero")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.005972 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscardMustChooseExactlyOneResolvingPlayersHandCard("cancel")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.007336 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscardMustChooseExactlyOneResolvingPlayersHandCard("two")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006589 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
