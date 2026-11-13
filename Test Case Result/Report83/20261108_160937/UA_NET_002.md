# UA_NET_002 — Handle an Unsuccessful Connection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NET_002 | Handle an Unsuccessful Connection | Invalid or unavailable connection settings do not start a match. The application provides failure feedback and permits another connection attempt. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Invalid or unavailable connection settings do not start a match. The application provides failure feedback and permits another connection attempt.

## Required checks

- Invalid connection settings are rejected before a match begins
- The same client subsequently connects using valid settings
- Production Bootstrap UI displays invalid-IP/port feedback
- An actual unavailable loopback endpoint produces disconnect feedback and must reenable settings and retry controls

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.InvalidConnectionReportsFailureAndCanRetry`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 0.071279 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`

```text
Connected 127.0.0.1:26589; revision=0

```
- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.UnavailableEndpointShowsFailureAndReenablesConnectionControls`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 0.458617 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`

```text
Failed to connect to server.


```
