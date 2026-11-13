# UA_EFFECT_074_04 — Validate Active Trigger Targets

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_074_04 | Validate Active Trigger Targets | Opponent characters and characters outside the player's field cannot be selected. A situation with no legal target resolves according to the applicable rules. | 5 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Opponent characters and characters outside the player's field cannot be selected. A situation with no legal target resolves according to the applicable rules.

## Required checks

- Opponent, hand, Sideline and non-character Field targets are excluded
- Illegal target attempts reject atomically
- No legal friendly field character completes without a dead target session

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerRejectsNonFriendlyFieldCharactersAndHandlesNoTargets("opponent")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006799 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerRejectsNonFriendlyFieldCharactersAndHandlesNoTargets("hand")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004704 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerRejectsNonFriendlyFieldCharactersAndHandlesNoTargets("outside")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004796 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerRejectsNonFriendlyFieldCharactersAndHandlesNoTargets("field-card")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004659 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActiveTriggerRejectsNonFriendlyFieldCharactersAndHandlesNoTargets("no-target")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004241 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
