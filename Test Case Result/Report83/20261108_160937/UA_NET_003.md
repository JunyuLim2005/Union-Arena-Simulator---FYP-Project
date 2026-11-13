# UA_NET_003 — Synchronise Public Match State

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NET_003 | Synchronise Public Match State | After each accepted command, both participants display matching public state values for the same revision, including phase, resources, visible zones, and outcome. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

After each accepted command, both participants display matching public state values for the same revision, including phase, resources, visible zones, and outcome.

## Required checks

- After each accepted setup command both received snapshots have the authoritative revision
- Public phase, resources, visible zone identities, counts and outcome agree

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.AcceptedSetupCommandsSynchronisePublicStateWithoutPrivatePayloads`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 1.178618 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`

```text
Connected 127.0.0.1:24408; revision=0
1: seat=0, DecideMulligan, revision=1, turn=1, phase=Start, attack=None, outcome=InProgress
2: seat=1, DecideMulligan, revision=2, turn=1, phase=Draw, attack=None, outcome=InProgress
3: seat=0, DecideExtraDraw, revision=3, turn=1, phase=Move, attack=None, outcome=InProgress
4: seat=0, AdvancePhase, revision=4, turn=1, phase=Main, attack=None, outcome=InProgress

```
