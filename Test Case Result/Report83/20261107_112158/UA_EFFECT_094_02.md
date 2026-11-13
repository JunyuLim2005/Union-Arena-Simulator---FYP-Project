# UA_EFFECT_094_02 — Resolve Event Sideline Target

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_094_02 | Resolve Event Sideline Target | A selected opponent Front Line character with 5000 BP or less is sidelined. Characters above the limit or outside the permitted zone cannot be selected. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A selected opponent Front Line character with 5000 BP or less is sidelined. Characters above the limit or outside the permitted zone cannot be selected.

## Required checks

- Opponent Front Line5000 BP accepted and sidelined
- 5001 BP, opponent Energy Line, friendly Front Line and opponent hand excluded
- Invalid selections reject atomically

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventRetiresAtMost5000BpOnlyFromOpponentFrontLine`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.006489 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
