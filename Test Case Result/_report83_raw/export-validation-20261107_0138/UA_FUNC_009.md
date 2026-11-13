# UA_FUNC_009 — Reject Invalid Gameplay Commands

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_009 | Reject Invalid Gameplay Commands | Wrong-player, wrong-phase, duplicate, outdated, and invalid-target commands are rejected without modifying the authoritative match state. | 5 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Wrong-player, wrong-phase, duplicate, outdated, and invalid-target commands are rejected without modifying the authoritative match state.

## Required checks

- Wrong-player, wrong-phase, duplicate, stale-revision and invalid-target commands return the expected rejection
- Every rejected command emits no events and leaves the complete canonical authoritative state byte-equivalent

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InvalidGameplayCommandLeavesAuthoritativeStateByteEquivalent("wrong-player",WrongPlayer)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006248 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InvalidGameplayCommandLeavesAuthoritativeStateByteEquivalent("wrong-phase",WrongPhase)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004733 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InvalidGameplayCommandLeavesAuthoritativeStateByteEquivalent("duplicate",DuplicateAction)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004180 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InvalidGameplayCommandLeavesAuthoritativeStateByteEquivalent("outdated",StaleRevision)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003751 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.InvalidGameplayCommandLeavesAuthoritativeStateByteEquivalent("invalid-target",InvalidTarget)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004019 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
