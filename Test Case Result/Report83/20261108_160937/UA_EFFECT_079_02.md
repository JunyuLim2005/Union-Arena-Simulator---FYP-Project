# UA_EFFECT_079_02 — Attach Rei Cards When Played

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_02 | Attach Rei Cards When Played | Eligible red Rei Ayanami cards from the Sideline are placed face down underneath. At most one of each Required Energy value is selected, and selecting fewer cards is permitted. | 3 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Eligible red Rei Ayanami cards from the Sideline are placed face down underneath. At most one of each Required Energy value is selected, and selecting fewer cards is permitted.

## Required checks

- Red Rei from Sideline attached face down
- Same Required Energy duplicate pair rejected atomically
- Distinct Energy values accepted
- Zero and one selections allowed
- Wrong name, colour, type and source zone rejected
- Both snapshots satisfy privacy scanner

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva079RaidAttachesAtMostOneRedReiPerRequiredEnergy`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004496 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.AttachReiAllowsFewerAndExcludesWrongNameColourTypeAndZone(0)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.014333 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.AttachReiAllowsFewerAndExcludesWrongNameColourTypeAndZone(1)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006773 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
