# UA_NFR_001 — Measure Local UI Responsiveness

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NFR_001 | Measure Local UI Responsiveness | At least 95% of the recorded normal local UI interactions provide visible feedback within one second under the specified test conditions. | 1 mapped instances passed; 0 failed. Explicitly ignored with a Null graphics device; a -nographics result is not performance evidence. Measures button-event dispatch to rendered feedback for confirmation controls, including next-frame and readback cost; excludes physical mouse input, display scanout, remote content and network delays. Editor graphics fixture measurements apply only to the recorded environment and this interaction sample, not a Windows standalone compatibility claim. | Blocked |

## Original report expected result

At least 95% of the recorded normal local UI interactions provide visible feedback within one second under the specified test conditions.

## Required checks

- Twenty individual normal local UI interactions alternate production confirmation Minimize and Restore buttons.
- Each Stopwatch begins immediately before Button.onClick and ends after readback observes a changed automatically rendered UI frame (960 by 540 isolated camera RenderTexture).
- Requires at least 19 of 20 interactions to render feedback within 1000 ms; stores each action, duration and rendered-change flag plus environment information in tmp/report-ui-response-times.json and NUnit output.

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.LocalButtonFeedbackIsRenderedWithinOneSecondForAtLeast95Percent`: **Passed**, PlayMode, run `20261106T172712458Z-PlayMode`, 6.071899 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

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
            "milliseconds": 14.071000000000002,
            "renderedChange": true
        },
        {
            "index": 2,
            "action": "Restore confirmation",
            "milliseconds": 12.058300000000001,
            "renderedChange": true
        },
        {
            "index": 3,
            "action": "Minimize confirmation",
            "milliseconds": 10.1316,
            "renderedChange": true
        },
        {
            "index": 4,
            "action": "Restore confirmation",
            "milliseconds": 14.2094,
            "renderedChange": true
        },
        {
            "index": 5,
            "action": "Minimize confirmation",
            "milliseconds": 9.8838,
            "renderedChange": true
        },
        {
            "index": 6,
            "action": "Restore confirmation",
            "milliseconds": 11.1965,
            "renderedChange": true
        },
        {
            "index": 7,
            "action": "Minimize confirmation",
            "milliseconds": 9.657,
            "renderedChange": true
        },
        {
            "index": 8,
            "action": "Restore confirmation",
            "milliseconds": 11.029300000000001,
            "renderedChange": true
        },
        {
            "index": 9,
            "action": "Minimize confirmation",
            "milliseconds": 10.520000000000002,
            "renderedChange": true
        },
        {
            "index": 10,
            "action": "Restore confirmation",
            "milliseconds": 11.306000000000001,
            "renderedChange": true
        },
        {
            "index": 11,
            "action": "Minimize confirmation",
            "milliseconds": 10.8832,
            "renderedChange": true
        },
        {
            "index": 12,
            "action": "Restore confirmation",
            "milliseconds": 9.8018,
            "renderedChange": true
        },
        {
            "index": 13,
            "action": "Minimize confirmation",
            "milliseconds": 10.7347,
            "renderedChange": true
        },
        {
            "index": 14,
            "action": "Restore confirmation",
            "milliseconds": 10.9549,
            "renderedChange": true
        },
        {
            "index": 15,
            "action": "Minimize confirmation",
            "milliseconds": 11.019300000000002,
            "renderedChange": true
        },
        {
            "index": 16,
            "action": "Restore confirmation",
            "milliseconds": 12.2612,
            "renderedChange": true
        },
        {
            "index": 17,
            "action": "Minimize confirmation",
            "milliseconds": 10.2833,
            "renderedChange": true
        },
        {
            "index": 18,
            "action": "Restore confirmation",
            "milliseconds": 10.6403,
            "renderedChange": true
        },
        {
            "index": 19,
            "action": "Minimize confirmation",
            "milliseconds": 12.2486,
            "renderedChange": true
        },
        {
            "index": 20,
            "action": "Restore confirmation",
            "milliseconds": 11.698400000000002,
            "renderedChange": true
        }
    ]
}
Per-interaction evidence: C:\Users\Inori\Unity\FYP\tmp\report-ui-response-times.json

```
