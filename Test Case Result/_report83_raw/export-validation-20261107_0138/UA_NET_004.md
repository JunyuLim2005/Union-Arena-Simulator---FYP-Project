# UA_NET_004 — Enforce Host Authority

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NET_004 | Enforce Host Authority | Client requests are validated by the Host. Requests attempting unauthorised player actions or invalid state changes are rejected. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Client requests are validated by the Host. Requests attempting unauthorised player actions or invalid state changes are rejected.

## Required checks

- Host authenticates actual client messages
- Wrong-seat and stale client actions are rejected with unchanged authoritative state

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.HostRejectsWrongSeatAndStaleClientRequestsAtomically`: **Passed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.253717 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

```text
Connected 127.0.0.1:27913; revision=0
1: seat=0, DecideMulligan, revision=1, turn=1, phase=Start, attack=None, outcome=InProgress

```
