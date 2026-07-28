# Task 2 Report

## Status

GREEN. The EVA-only crawler implementation is complete and the focused test suite passes.

## Changed Files

- Created `Assets/Resources/UA-Cards/eva_crawler.py`.
- No test files were modified during Task 2.
- No changes were made to `ua-crawler.py`, `UACardTemplate.cs`, or any JSON file.

## Implementation

- Dynamically loads the neighboring `ua-crawler.py` with `importlib.util`.
- Selects the exact title `ヱヴァンゲリヲン新劇場版`.
- Reuses `get_title_options`, `get_card_links`, `request_soup`, `parse_card`, `save_cards`, and `REQUEST_DELAY` from the shared crawler.
- Delays the `requests` import until `create_session()` so offline injected sessions can import and test the module without `requests` installed.
- Writes successful results to `<output>.tmp`, verifies the parsed count matches discovered links, removes temporary output on every failure, and calls `os.replace` only after complete success.
- Keeps the default output as the neighboring `ua_cards_cloud.json`.

## Verification

Command:

```text
C:/Users/Inori/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe -m unittest discover -s Tests/UAData -p test_eva_crawler.py -v
```

Result: `Ran 5 tests ... OK`.

Command:

```text
C:/Users/Inori/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe -c "import ast, pathlib; ast.parse(pathlib.Path(r'Assets/Resources/UA-Cards/eva_crawler.py').read_text(encoding='utf-8')); print('syntax: PASS')"
```

Result: `syntax: PASS`.

The tests used temporary output paths and did not invoke `main()`, so the project `ua_cards_cloud.json` was not written by this task. Its working-tree modification was pre-existing.

## Deviation From Plan

Only the requested dependency adjustment: `requests` is imported inside `create_session()` instead of at module scope because the local test Python does not have `requests` installed.

## Risks

- A real crawl still depends on the runtime environment having `requests` and the base crawler's `bs4` dependency available.
- The live official-site smoke test was intentionally not run because this task explicitly forbids running `main()` or overwriting the project JSON.
