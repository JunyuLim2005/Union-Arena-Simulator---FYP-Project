# Task 1 Report

## Status

RED confirmed after review fix. The offline tests now record the path passed to `save_cards` and require the successful crawl to write to the exact `.tmp` path before replacement. The test run still fails because `eva_crawler.py` does not exist yet.

## Changed Files

- Created: `Tests/UAData/test_eva_crawler.py`
- Updated: `Tests/UAData/test_eva_crawler.py` to record `save_cards` output paths and assert the successful path is `Path(str(output_path) + ".tmp")`.
- No `eva_crawler.py` was created.
- No existing source file or JSON file was modified by this task.

The exact UTF-8 target title used by the tests is `ヱヴァンゲリヲン新劇場版`.

## Test Command and RED Result

Command:

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest Tests.UAData.test_eva_crawler -v
```

Result:

```text
setUpClass (Tests.UAData.test_eva_crawler.EvaCrawlerTests) ... ERROR

FileNotFoundError: [Errno 2] No such file or directory: 'C:\\Users\\Inori\\Unity\\FYP\\Assets\\Resources\\UA-Cards\\eva_crawler.py'

Ran 0 tests in 0.001s
FAILED (errors=1)
```

This is the expected RED failure for Task 1: the test module imports the planned implementation dynamically, and the implementation file has not been created.

The review fix does not change the RED result: the test suite still stops during class setup with the same missing-file `FileNotFoundError`.

## Risks and Notes

- The test suite intentionally does not access the network.
- Temporary output files are created only inside `TemporaryDirectory` instances.
- The repository already showed an unrelated pre-existing modification to `Assets/Resources/UA-Cards/ua_cards_cloud.json`; this task did not alter it.
- The success and failure-preservation cases will become executable after Task 2 creates `eva_crawler.py`.
- The request-failure and parse-failure cases continue to assert that the original output remains unchanged and the `.tmp` file is cleaned up.
