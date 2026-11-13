# Retest: UA_NET_002

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NET_002 | Handle an Unsuccessful Connection | Invalid or unavailable connection settings do not start a match. The application provides failure feedback and permits another connection attempt. | 2 mapped instances passed; 0 failed. | Pass |

## Execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.InvalidConnectionReportsFailureAndCanRetry`: **Passed**, PlayMode, run `20261107T201608031Z-PlayMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201608031Z-PlayMode\results.xml`
- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.UnavailableEndpointShowsFailureAndReenablesConnectionControls`: **Passed**, PlayMode, run `20261107T201608031Z-PlayMode`.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T201608031Z-PlayMode\results.xml`

Scope: this retest does not re-execute the other 77 report cases.
