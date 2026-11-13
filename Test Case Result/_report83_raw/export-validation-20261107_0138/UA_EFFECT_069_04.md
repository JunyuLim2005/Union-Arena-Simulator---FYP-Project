# UA_EFFECT_069_04 — Resolve Main-Phase-End Sideline Effect

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_069_04 | Resolve Main-Phase-End Sideline Effect | After activation, the character is sidelined at the end of the Main Phase. A character that did not activate the ability is unaffected. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

After activation, the character is sidelined at the end of the Main Phase. A character that did not activate the ability is unaffected.

## Required checks

- Activated character remains on field before Main ends
- Main-to-Attack progression sidelines the activated source
- An unactivated copy remains on field without modifiers

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OnlyActivatedCharacterIsSidelinedExactlyWhenMainEnds`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003519 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
