# UA_EFFECT_085_04 — Resolve Draw Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_085_04 | Resolve Draw Trigger | The Draw Trigger draws one card without opening the When Played effect options. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The Draw Trigger draws one card without opening the When Played effect options.

## Required checks

- Draw Trigger draws exactly one card without opening When Played options
- Remaining deck order and trigger Sideline placement are correct
- No field deployment or pending effect session remains

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DrawTriggerDoesNotOpenEitherOnPlayOption`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.010307 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
