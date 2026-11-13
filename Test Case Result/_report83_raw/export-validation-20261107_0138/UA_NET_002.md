# UA_NET_002 — Handle an Unsuccessful Connection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NET_002 | Handle an Unsuccessful Connection | Invalid or unavailable connection settings do not start a match. The application provides failure feedback and permits another connection attempt. | 1 mapped instances passed; 1 failed.  Observed:   After connection failure the user must be able to change settings and retry.<br>  Expected: True<br>  But was:  False | Fail |

## Original report expected result

Invalid or unavailable connection settings do not start a match. The application provides failure feedback and permits another connection attempt.

## Required checks

- Invalid connection settings are rejected before a match begins
- The same client subsequently connects using valid settings
- Production Bootstrap UI displays invalid-IP/port feedback
- An actual unavailable loopback endpoint produces disconnect feedback and must reenable settings and retry controls

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.InvalidConnectionReportsFailureAndCanRetry`: **Passed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.070071 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

```text
Connected 127.0.0.1:27950; revision=0

```
- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.UnavailableEndpointShowsFailureAndReenablesConnectionControls`: **Failed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.680913 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

```text
  After connection failure the user must be able to change settings and retry.
  Expected: True
  But was:  False

```

```text
Failed to connect to server.
Failed to connect to server.


```
