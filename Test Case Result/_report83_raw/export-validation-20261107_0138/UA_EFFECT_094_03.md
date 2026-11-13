# UA_EFFECT_094_03 — Resolve Optional Rei Attachment

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_094_03 | Resolve Optional Rei Attachment | Up to one Rei Ayanami from the player's Sideline can be placed face down under an eligible friendly Shinji Ikari with no face-down cards underneath. Invalid selections are rejected. | 3 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Up to one Rei Ayanami from the player's Sideline can be placed face down under an eligible friendly Shinji Ikari with no face-down cards underneath. Invalid selections are rejected.

## Required checks

- Eligible Rei from own Sideline attached face down to empty-under-card friendly Shinji
- Optional no-Rei selection supported
- Wrong-name and foreign Rei rejected atomically
- Occupied, wrong-name and foreign hosts rejected atomically
- Empty mandatory host selection rejected without revision/state changes
- Both-viewer snapshot privacy scanning

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva094RetiresBp5000ThenOptionallyAttachesOutsideReiFaceDown`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.009815 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva094MayChooseNoReiAndEndsWithoutShinjiChoice`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.005411 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.AttachmentChoicesRejectForeignReiAndOccupiedOrWrongNamedHosts`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.067674 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
