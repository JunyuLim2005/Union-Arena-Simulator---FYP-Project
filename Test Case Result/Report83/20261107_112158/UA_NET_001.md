# UA_NET_001 — Establish Host and Client Connection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NET_001 | Establish Host and Client Connection | The Host starts a session, and one Client connects using valid connection settings. Each participant receives the correct player assignment. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The Host starts a session, and one Client connects using valid connection settings. Each participant receives the correct player assignment.

## Required checks

- Actual production NGO Host and Client connect over loopback
- Host has two connected peers and each recipient receives its own hand identities
- Opponent hands remain redacted

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.ProductionNgoConnectsAndAssignsBothPlayerViews`: **Passed**, PlayMode, run `20261107T031335561Z-PlayMode`, 0.083717 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T031335561Z-PlayMode\results.xml`

```text
Connected 127.0.0.1:26022; revision=0

```
