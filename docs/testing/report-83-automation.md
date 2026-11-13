# Original 83 report cases: automated execution

The report and Google Doc are not edited by these tools. The fixed inventory is 61 card cases, 10 functional cases, 6 network/privacy cases, 4 interface/non-functional cases and 2 complete-match cases.

Run `Tools/RunReport83.ps1` from PowerShell with Unity 6000.3.9f1 installed at the path in `RunReportTests.ps1`. A Python standard-library runtime is used for evidence export; supply `-Python <python.exe>` on other installations. Close another Unity Editor using this project first. The script runs the three platforms serially and retains failures instead of promoting statuses to Pass.

Each timestamped folder under `Test Case Result/Report83` contains 83 independent Markdown case files with the five report columns, a CSV, machine-readable case/evidence mapping, a summary, and fourteen separate card summary files. Actual NUnit instance counts are reported separately from the 83 report-case counts. Do not add per-card shared instances to obtain a unique total.

## Execution levels

- Edit Mode exercises production rules, setup, command validation and real deck management components.
- Graphics Play Mode measures 20 interaction-to-rendered-frame samples for the production confirmation panel, checks actual search result objects and battle HUD/selection feedback, and uses production NGO named messages over loopback. The timing sample covers confirmation minimisation/restoration, not every application screen.
- The complete-match scenarios load the authored battle scene, bind its production presentation and input to participant A, map participant B to its own input adapter, perform the network opening duel, setup and gameplay, wait for actual animation completion, and verify the visible final result. Participant A uses the Host role in the first scenario and the Client role in the second. Both recipients' snapshots and input routing are checked throughout.
- Windows standalone uses a Unity Test Framework instrumented Windows64 player loading the real battle scene. It checks Windows 11/64-bit execution and the same playable network scenario. This is not a separate certification of an uninstrumented release binary.
- Loopback runs do not establish physical LAN, Wi-Fi, internet Relay, two-machine compatibility or subjective usability.

## Evidence rules

Every required method and parameterized instance must execute and pass on its required platform. Missing/skipped/inconclusive checks do not pass. A failing required assertion makes its report case Fail. Abnormal exits, incomplete XML and suite-level failures cannot certify passing children.

The manifest is pinned before each run. Authored source fingerprints must stay stable during a run and agree across the selected platform runs. The fingerprint includes code, card data, scenes, prefabs, assets, source fonts, ProjectSettings and package locks. Two dynamic TMP font assets persist generated glyph/kerning/atlas caches while rendering; only those generated cache blocks are excluded from the authored fingerprint. Full before/after font hashes and asset snapshots are retained separately; authored font settings and source TTF remain checked.

Original report wording is retained alongside explicit oracle corrections: EVA070 and EVA105 use Sideline (場外), not Removal Area; EVA100 uses the current numeric AP model. The supported fourteen-card X赤1 oracle does not independently resolve synthetic red2/multicolour reduction rulings.

All failed build/execution attempts stay under `Test Case Result/_report83_raw`. Report results should describe the actual failures rather than retain the report's former blanket 83/83 Pass claim.
