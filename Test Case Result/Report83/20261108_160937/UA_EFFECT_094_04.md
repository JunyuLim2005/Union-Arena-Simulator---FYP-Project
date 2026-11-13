# UA_EFFECT_094_04 — Resolve Special Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_094_04 | Resolve Special Trigger | A legal opponent Front Line character is sidelined. The normal Event's 5000 BP limit and activation prerequisite are not incorrectly applied to the Trigger. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A legal opponent Front Line character is sidelined. The normal Event's 5000 BP limit and activation prerequisite are not incorrectly applied to the Trigger.

## Required checks

- Special Trigger sidelines12000 BP opponent Front Line character
- No matching Event prerequisite on controller field
- Opposing Energy Line and friendly Front Line excluded and rejected atomically
- Full four-character enemy Front Line works

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva094SpecialCanRetireAnyBpFromAFullEnemyFrontLine`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003912 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.SpecialTriggerIgnoresNormalPrerequisiteAndBpLimitButRejectsWrongZones`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006871 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
