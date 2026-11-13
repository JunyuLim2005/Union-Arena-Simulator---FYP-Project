> Historical 120-instance card-rule batch. For the latest 83 report-case results, see [REPORT_83_RESULTS.md](REPORT_83_RESULTS.md).

# Card Effect Automated Test Results

Run: `20261106T142626Z`
Execution: 2026-11-06T22:27:16+08:00 (Malaysia)

Fresh Unity batch: **120 automated instances, 120 passed, 0 failed, 0 skipped**. Unity exit code: 0.

14 cards each have a Markdown result file and a derived XML evidence file. The XML files are filtered views of one actual batch, not separate Unity launches. Shared checks can appear in more than one card file, so per-card counts must not be added to calculate the unique batch total.

## Per-card files

| Card ID | Automated Instances | Pass | Fail | Result File |
|---|---:|---:|---:|---|
| UA44BT/EVA-1-069C | 2 | 2 | 0 | [UA44BT_EVA-1-069C.md](UA44BT_EVA-1-069C.md) |
| UA44BT/EVA-1-084C | 3 | 3 | 0 | [UA44BT_EVA-1-084C.md](UA44BT_EVA-1-084C.md) |
| UA44BT/EVA-1-074U | 5 | 5 | 0 | [UA44BT_EVA-1-074U.md](UA44BT_EVA-1-074U.md) |
| UAPR/EVA-1-070U | 9 | 9 | 0 | [UAPR_EVA-1-070U.md](UAPR_EVA-1-070U.md) |
| UA44BT/EVA-1-071R | 4 | 4 | 0 | [UA44BT_EVA-1-071R.md](UA44BT_EVA-1-071R.md) |
| UA44ST/EVA-1-102R | 6 | 6 | 0 | [UA44ST_EVA-1-102R.md](UA44ST_EVA-1-102R.md) |
| UA44BT/EVA-1-085R | 5 | 5 | 0 | [UA44BT_EVA-1-085R.md](UA44BT_EVA-1-085R.md) |
| UA44BT/EVA-1-093C | 15 | 15 | 0 | [UA44BT_EVA-1-093C.md](UA44BT_EVA-1-093C.md) |
| UA44BT/EVA-1-075R | 4 | 4 | 0 | [UA44BT_EVA-1-075R.md](UA44BT_EVA-1-075R.md) |
| UA44ST/EVA-1-105SR | 18 | 18 | 0 | [UA44ST_EVA-1-105SR.md](UA44ST_EVA-1-105SR.md) |
| UA44BT/EVA-1-080SR★ | 8 | 8 | 0 | [UA44BT_EVA-1-080SR_star.md](UA44BT_EVA-1-080SR_star.md) |
| UAPR/EVA-1-079UR | 17 | 17 | 0 | [UAPR_EVA-1-079UR.md](UAPR_EVA-1-079UR.md) |
| UA44BT/EVA-1-094C | 7 | 7 | 0 | [UA44BT_EVA-1-094C.md](UA44BT_EVA-1-094C.md) |
| UA44BT/EVA-1-100U | 4 | 4 | 0 | [UA44BT_EVA-1-100U.md](UA44BT_EVA-1-100U.md) |

## Previously missing dedicated checks

| Report Test Case | Executed Variations | Passed | Failed |
|---|---:|---:|---:|
| UA_EFFECT_070_03 | 5 | 5 | 0 |
| UA_EFFECT_070_04 | 1 | 1 | 0 |
| UA_EFFECT_079_07 | 5 | 5 | 0 |
| UA_EFFECT_093_03 | 9 | 9 | 0 |
| UA_EFFECT_102_02 | 3 | 3 | 0 |
| UA_EFFECT_105_02 | 4 | 4 | 0 |
| UA_EFFECT_105_06 | 5 | 5 | 0 |

The seven previous evidence gaps now have explicit report-case test methods. This does not automatically establish complete coverage for the other report cases, whose broader variations still require review.

EVA-070 correction: Japanese 場外 is Sideline. See `report-corrections.md` before updating Section 4.4 or the appendix. The first extended run's two failures and exact executed source are retained under `_raw/20261106T141748Z`; only the incorrect test expectation was corrected.

## Scope and report use

- These are existing domain/card-rule assertions, not standalone UI, performance, or physical-LAN tests.
- `report-case-mapping.csv` links the report's current 61 card cases to related automated checks. It does not declare the 61 report cases all passed.
- Review complete report-case variations before changing their statuses. Missing dedicated evidence is explicitly identified.
- 16 additional registry/invariant/shared checks are preserved in the raw XML and `shared-checks.json`.
- Expected results should ultimately be checked against card text and applicable official rulings; this execution does not independently audit the rulings.

## Raw evidence

- NUnit XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Editor log: `_raw\20261106T142626Z\Unity-CardEffects.log`
- Run configuration: `_raw\20261106T142626Z\run-info.json`
- Source fingerprints: `_raw\20261106T142626Z\source-sha256.csv`
- Source consistency check: `_raw\20261106T142626Z\source-consistency.json`
- Export manifest: `_raw\20261106T142626Z\export-manifest.json`

The earlier sandbox attempt could not connect to Unity Licensing Client and did not execute tests. Its logs are preserved separately under `_raw/20261106T135107Z`.

