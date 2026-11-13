# UA_EFFECT_075_04 — Reject Invalid Swap Targets

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_075_04 | Reject Invalid Swap Targets | Opponent characters, same-line characters, and other ineligible cards cannot be selected for the swap. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Opponent characters, same-line characters, and other ineligible cards cannot be selected for the swap.

## Required checks

- Opponent on the otherwise eligible opposite Energy Line is excluded independently of line eligibility
- Separate own same-line, Sideline and non-character Field targets are excluded
- Forged target attempts reject atomically
- Legal other-line character can then resolve the same pending swap

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SwapCandidatesExcludeAllIneligibleCards("opponent")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006530 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SwapCandidatesExcludeAllIneligibleCards("same-line")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003905 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SwapCandidatesExcludeAllIneligibleCards("outside")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004461 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.SwapCandidatesExcludeAllIneligibleCards("field-card")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004065 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
