# UA_EFFECT_084_03 — Resolve Draw Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_084_03 | Resolve Draw Trigger | The Draw Trigger draws one card without executing the character's When Played effect. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The Draw Trigger draws one card without executing the character's When Played effect.

## Required checks

- Draw Trigger draws exactly one card and preserves remaining deck order
- Trigger card enters Sideline
- No When Played discard session or field deployment occurs

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DrawTriggerDoesNotInvokeDiscard`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004899 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
