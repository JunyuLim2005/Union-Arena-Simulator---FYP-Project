# UA_EFFECT_093_04 — Activate an Energy-Line Card

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_04 | Activate an Energy-Line Card | A legal card on the player's Energy Line becomes Active. Target, phase, and once-per-turn restrictions are enforced. | 5 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A legal card on the player's Energy Line becomes Active. Target, phase, and once-per-turn restrictions are enforced.

## Required checks

- Only own Energy Line target candidates
- Own Front Line, opponent Energy Line and hand cards rejected atomically
- Move/Attack/End phase activation rejected atomically
- Second activation rejected in same turn
- Actual turn ends expire once-per-turn marker and allow new activation

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva093ActivateMainActivesOneEnergyCardOnlyOncePerTurn`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005609 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.FieldActivationRejectsWrongPhaseWithoutMutation(Move)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002700 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.FieldActivationRejectsWrongPhaseWithoutMutation(Attack)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002257 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.FieldActivationRejectsWrongPhaseWithoutMutation(End)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.001745 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.FieldActivationExcludesOtherZonesAndResetsAfterTurnEnd`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.008537 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
