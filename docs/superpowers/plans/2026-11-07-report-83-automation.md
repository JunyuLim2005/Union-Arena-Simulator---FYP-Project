# Report 83 Case Automation Implementation Plan

> Execute in this existing dirty workspace. The report and Google Doc are read-only. Preserve unrelated edits and all previous execution evidence.

**Goal:** Execute and report evidence against the original 83 report IDs, without conflating NUnit instance counts with report-case coverage.

**Architecture:** Reuse the production rule engine, application components, and Unity Test Framework. Add focused report-tagged fixtures for the 61 card cases and application UI cases; use real NGO loopback integration for network cases and complete-match scenarios. Export fail-closed per-case results from fresh NUnit XML and an explicit required-check manifest.

**Tech stack:** Unity 6000.3.9f1, Unity Test Framework 1.6.0, NUnit, Python standard library, PowerShell.

## Constraints and decisions

- Keep original 83 IDs: 61 EFFECT, 10 FUNC, 6 NET, 4 NFR, 2 MATCH.
- Preserve original expected text and document card-oracle corrections for 070/105 Sideline and 100 numeric AP recovery separately. Do not edit the report.
- A report case passes only if all required mapped checks execute and pass; skipped, missing, inconclusive or partial checks cannot silently pass.
- Actual networking evidence must distinguish injected message channels from production NGO messages; loopback is not physical LAN evidence.
- UI timing uses interaction-to-rendered-frame measurements, never the total NUnit duration. Windows standalone must run in a standalone player, not merely pass an Editor test.
- Do not change production behavior merely to make a test pass. Retain defects with failing evidence.
- Existing dirty source is the user's intended test target. No worktree would contain these changes without risky copying; retain the existing branch and record source hashes.
- Independent fixture work is delegated under dispatching-parallel-agents; Unity launches are serialized by the primary agent.

## Tasks

- [x] 1. Add 29 report-card cases for 069/084/074/071/085/075/080 with all boundary, timing, rollback and target checks.
- [x] 2. Add 32 report-card cases for 070/102/093/105/079/094/100, including existing dedicated cases, and record expected-result corrections.
- [x] 3. Add application search/filter/deck and rendered UI checks for FUNC001–005 and NFR001–003.
- [x] 4. Map or extend rule-flow checks for FUNC006–010 and add actual NGO integration checks for NET001–006, two complete-match role scenarios, and target Windows standalone execution.
- [x] 5. Test the exporter against missing, failed, skipped and duplicate evidence; export all 83 separate five-column result files, coverage/summary CSV and immutable raw evidence with source hashes.
- [x] 6. Execute fresh focused Edit Mode, graphics Play Mode and Windows player checks. Review failures against report/card oracle, preserve failed attempts, then run final verification and a fresh-context review.

## Verification

Python exporter checks: `python -m unittest discover -s Tools/tests -p test_report_results.py`.

Unity execution uses a new dedicated report runner with unique timestamped output paths. Read XML result counts and failures after each launch; compilation/licensing failures are execution failures, not case passes.

Review focus: no Assert.Pass stubs, no test calls masquerading as integration, no arbitrary status promotion, no missing required branch accepted as full coverage, no graphics timings from headless runs, no Editor-only evidence for NFR004, and no unrelated source resets.

