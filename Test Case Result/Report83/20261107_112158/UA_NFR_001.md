# UA_NFR_001 — Measure Local UI Responsiveness

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NFR_001 | Measure Local UI Responsiveness | At least 95% of the recorded normal local UI interactions provide visible feedback within one second under the specified test conditions. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

At least 95% of the recorded normal local UI interactions provide visible feedback within one second under the specified test conditions.

## Required checks

- Twenty individual normal local UI interactions alternate production confirmation Minimize and Restore buttons.
- Each Stopwatch begins immediately before Button.onClick and ends after readback observes a changed automatically rendered UI frame (960 by 540 isolated camera RenderTexture).
- Requires at least 19 of 20 interactions to render feedback within 1000 ms; stores each action, duration and rendered-change flag plus environment information in tmp/report-ui-response-times.json and NUnit output.

## Test conditions and scope

- Explicitly ignored with a Null graphics device; a -nographics result is not performance evidence.
- Measures button-event dispatch to rendered feedback for confirmation controls, including next-frame and readback cost; excludes physical mouse input, display scanout, remote content and network delays.
- Editor graphics fixture measurements apply only to the recorded environment and this interaction sample, not a Windows standalone compatibility claim.

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.LocalButtonFeedbackIsRenderedWithinOneSecondForAtLeast95Percent`: **Passed**, PlayMode, run `20261107T031335561Z-PlayMode`, 6.162802 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T031335561Z-PlayMode\results.xml`

```text
{
    "unityVersion": "6000.3.9f1",
    "operatingSystem": "Windows 11  (10.0.26300)",
    "graphicsDevice": "NVIDIA GeForce RTX 4070",
    "method": "Stopwatch from production Button.onClick to first changed rendered UI frame; automatic camera RenderTexture readback after frame yield",
    "width": 960,
    "height": 540,
    "withinOneSecond": 20,
    "fraction": 1.0,
    "interactions": [
        {
            "index": 1,
            "action": "Minimize confirmation",
            "milliseconds": 12.7676,
            "renderedChange": true
        },
        {
            "index": 2,
            "action": "Restore confirmation",
            "milliseconds": 10.4708,
            "renderedChange": true
        },
        {
            "index": 3,
            "action": "Minimize confirmation",
            "milliseconds": 8.824,
            "renderedChange": true
        },
        {
            "index": 4,
            "action": "Restore confirmation",
            "milliseconds": 10.447600000000002,
            "renderedChange": true
        },
        {
            "index": 5,
            "action": "Minimize confirmation",
            "milliseconds": 11.398100000000002,
            "renderedChange": true
        },
        {
            "index": 6,
            "action": "Restore confirmation",
            "milliseconds": 8.0619,
            "renderedChange": true
        },
        {
            "index": 7,
            "action": "Minimize confirmation",
            "milliseconds": 8.818,
            "renderedChange": true
        },
        {
            "index": 8,
            "action": "Restore confirmation",
            "milliseconds": 10.601700000000001,
            "renderedChange": true
        },
        {
            "index": 9,
            "action": "Minimize confirmation",
            "milliseconds": 9.383000000000001,
            "renderedChange": true
        },
        {
            "index": 10,
            "action": "Restore confirmation",
            "milliseconds": 9.949200000000002,
            "renderedChange": true
        },
        {
            "index": 11,
            "action": "Minimize confirmation",
            "milliseconds": 11.438600000000001,
            "renderedChange": true
        },
        {
            "index": 12,
            "action": "Restore confirmation",
            "milliseconds": 11.2565,
            "renderedChange": true
        },
        {
            "index": 13,
            "action": "Minimize confirmation",
            "milliseconds": 10.279,
            "renderedChange": true
        },
        {
            "index": 14,
            "action": "Restore confirmation",
            "milliseconds": 10.2085,
            "renderedChange": true
        },
        {
            "index": 15,
            "action": "Minimize confirmation",
            "milliseconds": 10.5996,
            "renderedChange": true
        },
        {
            "index": 16,
            "action": "Restore confirmation",
            "milliseconds": 10.6929,
            "renderedChange": true
        },
        {
            "index": 17,
            "action": "Minimize confirmation",
            "milliseconds": 13.688500000000002,
            "renderedChange": true
        },
        {
            "index": 18,
            "action": "Restore confirmation",
            "milliseconds": 10.110000000000002,
            "renderedChange": true
        },
        {
            "index": 19,
            "action": "Minimize confirmation",
            "milliseconds": 11.9632,
            "renderedChange": true
        },
        {
            "index": 20,
            "action": "Restore confirmation",
            "milliseconds": 9.632200000000001,
            "renderedChange": true
        }
    ]
}
Per-interaction evidence: C:\Users\Inori\Unity\FYP\tmp\report-ui-response-times.json

```
