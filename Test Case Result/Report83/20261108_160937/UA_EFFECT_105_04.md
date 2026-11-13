# UA_EFFECT_105_04 — Resolve When-Sidelined Recovery

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_04 | Resolve When-Sidelined Recovery | Being sidelined draws two cards. After optionally placing one hand card into the Sideline, the player can deploy up to one eligible red Rei Ayanami from the Sideline in Rested state. | 1 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- Printed Japanese 場外 means Sideline, a different zone from Removal Area. Report wording is retained in report_expected; the test oracle uses Sideline.
- Report hand removal and recovery from Removal Area corrected to discard to Sideline and recovery from Sideline, per printed card.

## Original report expected result

Being sidelined draws two cards. After optionally removing one hand card, the player can deploy up to one eligible red Rei Ayanami from the Removal Area in Rested state.

## Required checks

- Battle sidelines raid character and draws exact two cards
- One hand card discarded to Sideline
- Eligible low-cost red Rei recovered from Sideline and deployed Rested

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva105WhenSidelinedDrawsTwoThenMayDiscardAndPlayLowCostRedReiRested`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.007019 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
