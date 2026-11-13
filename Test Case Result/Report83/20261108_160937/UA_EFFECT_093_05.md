# UA_EFFECT_093_05 — Resolve Get Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_05 | Resolve Get Trigger | The Get Trigger adds this card to hand without executing its When Played search effect. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The Get Trigger adds this card to hand without executing its When Played search effect.

## Required checks

- Exact Get Trigger card added to hand
- Revealed Life cleared
- No When Played search session

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva093GetTriggerMovesTheExactCardToHand`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002717 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
