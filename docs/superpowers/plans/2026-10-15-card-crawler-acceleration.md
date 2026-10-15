# Card Crawler Acceleration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fetch card detail pages concurrently at a site-safe global rate and reuse a completed tag-scoped crawl when a later publishing phase fails.

**Architecture:** Keep title discovery and title card-list requests sequential, then submit each title's detail URLs to a four-worker `ThreadPoolExecutor` and consume `executor.map` results in official link order. Centralize transient HTTP retry and a process-wide three-starts-per-second limiter in `request_soup`. Replace the publish pipeline's random crawl directory with one validated `CardContentPublish/.runs/<tag>.crawl.json` cache that is deleted only after the `source-synced` receipt is durably written.

**Tech Stack:** Python 3.11 standard library (`concurrent.futures`, `threading`, `time`, `json`, `pathlib`), existing `requests`/BeautifulSoup runtime, `unittest` and `unittest.mock`.

## Global Constraints

- Work on the existing `animation-branch`; do not create a worktree.
- Do not change card parsing, preferred-art selection, catalog schemas, or the exact uppercase `PUBLISH` gate.
- Use exactly four detail-page workers and a process-wide maximum of three request starts per second.
- Retry only HTTP 429, 500, 502, 503, and 504 after 1, 2, and 4 seconds, for four total attempts.
- Retry connection interruptions and request timeouts on the same schedule.
- Every retry must pass through the same global rate limiter.
- Preserve official detail-link order before the existing final CardId sort and atomic output replacement.
- Use one `requests.Session` per production worker and copy the initial session headers and cookies.
- Cache completed crawl output at `CardContentPublish/.runs/<tag>.crawl.json`.
- Keep the crawl cache after crawl or source-sync failure; delete it only after source synchronization and the `source-synced` receipt write both succeed.
- Reject malformed cache content before source synchronization.
- Preserve the user-owned unstaged `## Copy $env:FYP_UNITY_EDITOR = ...` line in `download_images.py`; stage that file selectively.
- Add no dependency and make no live website, Unity build, or GitHub Release call in automated tests.

---

### Task 1: Shared request limiter and bounded HTTP retry

**Files:**
- Modify: `Tests/UAData/test_ua_crawler.py`
- Modify: `Assets/Resources/UA-Cards/ua-crawler.py`

**Interfaces:**
- Produces: `RequestRateLimiter(requests_per_second, *, clock=time.monotonic, sleep=time.sleep)` with `wait() -> None`.
- Produces: `request_soup(session, url, method="get", data=None, *, limiter=None, sleep_func=time.sleep, retry_delays=(1, 2, 4))`.
- Preserves: existing `request_soup(session, url)` callers and BeautifulSoup return value.

- [ ] **Step 1: Add failing limiter tests with a deterministic fake clock**

Add a fake clock whose `sleep()` advances time, then assert that four immediate `wait()` calls start at `0, 0, 0, 1`, and that rolling-window starts such as `0.0, 0.4, 0.8` delay the fourth start until `1.0`.

```python
class FakeClock:
    def __init__(self):
        self.now = 0.0
        self.sleeps = []

    def monotonic(self):
        return self.now

    def sleep(self, seconds):
        self.sleeps.append(seconds)
        self.now += seconds


def test_rate_limiter_allows_three_starts_then_waits_for_rolling_window(self):
    clock = FakeClock()
    limiter = crawler.RequestRateLimiter(
        3,
        clock=clock.monotonic,
        sleep=clock.sleep,
    )
    starts = []
    for _ in range(4):
        limiter.wait()
        starts.append(clock.now)
    self.assertEqual(starts, [0.0, 0.0, 0.0, 1.0])
```

- [ ] **Step 2: Run the limiter test and verify RED**

Run:

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest Tests.UAData.test_ua_crawler.UaCrawlerRequestTests.test_rate_limiter_allows_three_starts_then_waits_for_rolling_window -v
```

Expected: `ERROR` because `RequestRateLimiter` does not exist.

- [ ] **Step 3: Implement the minimal thread-safe rolling-window limiter**

Add `collections.deque` and `threading.Lock`. Under the lock, discard timestamps at least one second old, sleep until the oldest timestamp expires when three starts remain in the window, then append the current start time.

```python
class RequestRateLimiter:
    def __init__(self, requests_per_second, *, clock=time.monotonic, sleep=time.sleep):
        self._limit = requests_per_second
        self._clock = clock
        self._sleep = sleep
        self._starts = deque()
        self._lock = threading.Lock()

    def wait(self):
        with self._lock:
            while True:
                now = self._clock()
                while self._starts and now - self._starts[0] >= 1.0:
                    self._starts.popleft()
                if len(self._starts) < self._limit:
                    self._starts.append(now)
                    return
                self._sleep(max(0.0, 1.0 - (now - self._starts[0])))
```

- [ ] **Step 4: Run the limiter tests and verify GREEN**

Run the Task 1 test class. Expected: limiter tests pass.

- [ ] **Step 5: Add failing retry tests**

Extend the fake response/session test helpers so status codes can call `raise_for_status()`. Parameterize 429/500/502/503/504 and assert four request attempts, delays `[1, 2, 4]`, and four limiter calls. Add a 404 case asserting one attempt and no retry sleep. Add an exhausted-transient case through `crawl_ua_cards` asserting the original output bytes remain unchanged.

```python
for status in (429, 500, 502, 503, 504):
    with self.subTest(status=status):
        session = ResponseSession([status, status, status, 200])
        limiter = mock.Mock()
        sleeps = []
        crawler.request_soup(
            session,
            "https://example.test/detail",
            limiter=limiter,
            sleep_func=sleeps.append,
        )
        self.assertEqual(session.request_count, 4)
        self.assertEqual(sleeps, [1, 2, 4])
        self.assertEqual(limiter.wait.call_count, 4)
```

- [ ] **Step 6: Run retry tests and verify RED**

Expected: transient responses are not retried and injected keyword arguments are unsupported.

- [ ] **Step 7: Implement minimal transient retry in `request_soup`**

Before every `get`/`post`, call `limiter.wait()` when supplied. Catch only `requests.HTTPError`; inspect `error.response.status_code`; re-raise immediately unless it is transient and a delay remains. Sleep for the next configured delay and retry. Apply encoding and parse only after a successful response.

```python
TRANSIENT_STATUS_CODES = frozenset({429, 500, 502, 503, 504})

def request_soup(..., limiter=None, sleep_func=time.sleep, retry_delays=(1, 2, 4)):
    for attempt in range(len(retry_delays) + 1):
        if limiter is not None:
            limiter.wait()
        try:
            response = session.post(...) if method == "post" else session.get(...)
            response.raise_for_status()
            response.encoding = "utf-8"
            return BeautifulSoup(response.text, "html.parser")
        except requests.HTTPError as error:
            status = getattr(error.response, "status_code", None)
            if status not in TRANSIENT_STATUS_CODES or attempt == len(retry_delays):
                raise
            sleep_func(retry_delays[attempt])
```

- [ ] **Step 8: Run focused and complete crawler tests**

Run:

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest Tests.UAData.test_ua_crawler -v
```

Expected: all crawler tests pass without network access.

- [ ] **Step 9: Commit Task 1**

```powershell
git add -- 'Assets/Resources/UA-Cards/ua-crawler.py' 'Tests/UAData/test_ua_crawler.py'
git commit -m "feat: retry rate-limited card requests"
```

---

### Task 2: Four-worker ordered detail crawl

**Files:**
- Modify: `Tests/UAData/test_ua_crawler.py`
- Modify: `Assets/Resources/UA-Cards/ua-crawler.py`

**Interfaces:**
- Consumes: Task 1 `RequestRateLimiter` and retrying `request_soup`.
- Produces: exactly four detail workers; one worker-local session per production thread.
- Preserves: `crawl_ua_cards(output_path, session=None, sleep_func=time.sleep)` public test seam, atomic output replacement, URL-context errors, and deterministic sorted return value.

- [ ] **Step 1: Add failing executor/order tests**

Inject or patch `ThreadPoolExecutor` with a recording executor. Assert construction with `max_workers=4`. Its `map` implementation should evaluate detail work out of completion order while returning items in input order; assert parsing receives official URLs in official order before the final CardId sort.

```python
class RecordingExecutor:
    max_workers = None

    def __init__(self, max_workers):
        type(self).max_workers = max_workers

    def __enter__(self):
        return self

    def __exit__(self, *args):
        return False

    def map(self, function, values):
        values = list(values)
        completed = {value: function(value) for value in reversed(values)}
        return (completed[value] for value in values)
```

- [ ] **Step 2: Run ordered-worker tests and verify RED**

Expected: no executor is created and the old loop remains sequential.

- [ ] **Step 3: Add failing session-isolation test**

Patch `requests.Session` to record created sessions and verify worker sessions copy the initial session's headers and cookies, are not shared, and are closed after each worker thread finishes. Keep injected-session tests network-free.

- [ ] **Step 4: Run session test and verify RED**

Expected: only the initial session exists and no worker-local session is created.

- [ ] **Step 5: Implement four-worker ordered fetching**

Add `ThreadPoolExecutor`, `threading.local`, a single limiter for the crawl, and a small worker helper. When `session` is injected, retain that injected session as the worker seam used by existing tests; in production, lazily create one session per executor thread and copy `headers` plus `cookies` from the initialized session. Use `executor.map` so consumption remains in link order. Remove `REQUEST_DELAY` and the fixed post-card sleep.

```python
limiter = RequestRateLimiter(3)

def fetch_card(detail_url):
    worker_session = get_worker_session()
    try:
        soup = request_soup(worker_session, detail_url, limiter=limiter)
        card = parse_card(soup, title["name"])
        if card is None:
            raise RuntimeError("card could not be parsed")
        return card
    except Exception as error:
        raise RuntimeError(f"{title['value']} {detail_url}: {error}") from error

with ThreadPoolExecutor(max_workers=4) as executor:
    for index, card in enumerate(executor.map(fetch_card, card_links), start=1):
        cards.append(card)
        if index == 1 or index % 10 == 0 or index == len(card_links):
            print(f"  -> 进度：{index}/{len(card_links)}")
```

Track created production worker sessions in a locked collection and close them in the crawler's outer `finally` block. Do not close the caller-injected session.

- [ ] **Step 6: Add/retain atomic-failure coverage**

Make one detail worker raise and assert pending work is cancelled by executor shutdown, `save_cards` is never called, `<output>.tmp` is absent, and existing target bytes are unchanged. Assert the raised message includes both the title value and detail URL.

- [ ] **Step 7: Run focused crawler tests and verify GREEN**

Run the complete `Tests.UAData.test_ua_crawler` module. Expected: all tests pass.

- [ ] **Step 8: Compile the crawler**

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m py_compile 'Assets/Resources/UA-Cards/ua-crawler.py'
```

Expected: exit code 0 with no output.

- [ ] **Step 9: Commit Task 2**

```powershell
git add -- 'Assets/Resources/UA-Cards/ua-crawler.py' 'Tests/UAData/test_ua_crawler.py'
git commit -m "feat: crawl card details concurrently"
```

---

### Task 3: Resumable tag-scoped crawl cache

**Files:**
- Modify: `Tests/UAData/test_download_images.py`
- Modify: `Assets/Resources/UA-Cards/download_images.py`

**Interfaces:**
- Produces: `crawl_cache_path(tag) -> Path`, returning `RUN_RECEIPT_ROOT / f"{tag}.crawl.json"` after `validate_tag(tag)`.
- Produces: strict cache validation that accepts only a non-empty JSON list of dictionaries with non-empty string `CardId` and `ImageUrl` fields.
- Preserves: existing receipt phases, hashes, publish resume gates, and `_perform_source_sync(crawl_output, full_image_verification)`.

- [ ] **Step 1: Add failing fresh-cache and cache-reuse tests**

Assert a fresh run passes the exact stable cache path to `ua-crawler.py`. Pre-create a valid cache, run the pipeline without a receipt, and assert no crawler command occurs while `_perform_source_sync` receives that cache path.

```python
cache = self.downloader.crawl_cache_path("cards-cache")
cache.parent.mkdir(parents=True, exist_ok=True)
cache.write_text(
    json.dumps([sample_card("TST-1-001")]),
    encoding="utf-8",
)
runner = self._preflight(self._result(), self._result())
self.downloader.run_publish_pipeline(
    "cards-cache",
    command_runner=runner,
    input_func=lambda prompt: "",
)
self.assertNotIn("crawler", self._command_kinds(runner))
self.downloader._perform_source_sync.assert_called_once_with(cache, False)
```

- [ ] **Step 2: Run cache-path/reuse tests and verify RED**

Expected: `crawl_cache_path` is missing and the crawler always executes into a random temporary directory.

- [ ] **Step 3: Add failing retention, corruption, and cleanup tests**

Cover these independent behaviors:

- `_perform_source_sync` failure leaves the valid cache in place.
- Invalid JSON, a non-list root, an empty list, or card objects missing valid `CardId`/`ImageUrl` fail with `ValueError` before `_perform_source_sync`.
- If `_write_receipt` fails, the cache remains.
- After source synchronization and successful `source-synced` receipt creation, the cache no longer exists.

- [ ] **Step 4: Run cache lifecycle tests and verify RED**

Expected: cache validation/cleanup behavior is absent.

- [ ] **Step 5: Implement the smallest cache helpers**

Add:

```python
def crawl_cache_path(tag):
    validate_tag(tag)
    return RUN_RECEIPT_ROOT / f"{tag}.crawl.json"


def _validate_crawl_cache(path):
    cards = load_json_strict(path)
    if not isinstance(cards, list) or not cards:
        raise ValueError("Crawl cache must be a non-empty JSON array.")
    for index, card in enumerate(cards):
        if not isinstance(card, dict):
            raise ValueError(f"Crawl cache card {index} must be an object.")
        for field in ("CardId", "ImageUrl"):
            if not isinstance(card.get(field), str) or not card[field].strip():
                raise ValueError(f"Crawl cache card {index} has invalid {field}.")
    return path
```

- [ ] **Step 6: Wire the stable cache into `run_publish_pipeline`**

When `receipt is None`, create `.runs`, compute the stable cache, run the crawler only when it does not exist, validate it, and call `_perform_source_sync`. Write the `source-synced` receipt outside any temporary context, then unlink the crawl cache only after `_write_receipt` returns successfully.

```python
crawl_output = crawl_cache_path(tag)
if not crawl_output.exists():
    _print_phase(2, "Crawling all official titles")
    _run_visible_command(..., [sys.executable, crawler, "--output", str(crawl_output)], ...)
else:
    _print_phase(2, "Reusing completed crawl cache")
_validate_crawl_cache(crawl_output)
_print_phase(3, "Aligning catalogs and synchronizing images")
source_report = _perform_source_sync(crawl_output, full_image_verification)
receipt = _write_receipt(...)
crawl_output.unlink()
```

- [ ] **Step 7: Run downloader tests and verify GREEN**

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest Tests.UAData.test_download_images -v
```

Expected: all downloader tests pass; no real subprocess reaches the network, Unity, or GitHub.

- [ ] **Step 8: Stage only intended hunks and commit Task 3**

Use `git diff -- Assets/Resources/UA-Cards/download_images.py` and interactive/patch staging so the user's `## Copy $env:FYP_UNITY_EDITOR = ...` line remains unstaged and untouched.

```powershell
git add -- 'Tests/UAData/test_download_images.py'
git add -p -- 'Assets/Resources/UA-Cards/download_images.py'
git diff --cached --check
git commit -m "feat: resume publishing from crawl cache"
```

---

### Task 4: Operator documentation and complete regression verification

**Files:**
- Modify: `docs/card-content-publishing.md`

**Interfaces:**
- Documents: four detail workers, global three-starts-per-second limit, transient retry schedule, cache location, reuse rules, and deletion point.
- Preserves: current operator workflow and options 4/5 semantics.

- [ ] **Step 1: Update the publishing guide**

In the option 4/5 execution section, state that detail pages use four workers but all request starts share a three-per-second limiter. Document retries for 429/500/502/503/504 at 1/2/4 seconds. Document `CardContentPublish/.runs/<tag>.crawl.json`, automatic reuse for the same unpublished tag, retention after phase-3 failure, fail-closed corruption behavior, and deletion after the `source-synced` receipt is written.

- [ ] **Step 2: Compile both Python entry points**

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m py_compile `
  'Assets/Resources/UA-Cards/ua-crawler.py' `
  'Assets/Resources/UA-Cards/download_images.py'
```

Expected: exit code 0 with no output.

- [ ] **Step 3: Run the complete UAData suite**

```powershell
$env:TEMP = 'C:\Users\Inori\Unity\FYP\Temp\CodexTests'
$env:TMP = $env:TEMP
New-Item -ItemType Directory -Force -Path $env:TEMP | Out-Null
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest discover -s 'Tests/UAData' -p 'test_*.py' -v
```

Expected: all tests pass.

- [ ] **Step 4: Run publisher PowerShell regression tests**

```powershell
& '.\Tools\tests\publish-card-content.tests.ps1'
```

Expected: all fake-publisher tests pass without publishing a release.

- [ ] **Step 5: Run repository safety checks**

```powershell
git diff --check
git status --short -- `
  'Assets/Resources/UA-Cards/ua_cards_cloud.json' `
  'Assets/Resources/UA-Cards/ua_cards_unity.json' `
  'Assets/AddressableAssetsData' `
  'Assets/RemoteContent/UA-Cards'
```

Expected: no whitespace errors; no test-created changes to formal catalogs, Addressables settings, or remote content.

- [ ] **Step 6: Commit Task 4**

```powershell
git add -- 'docs/card-content-publishing.md'
git commit -m "docs: explain resumable parallel card crawl"
```

- [ ] **Step 7: Inspect final scope**

```powershell
git log --oneline -4
git status --short -- `
  'Assets/Resources/UA-Cards/ua-crawler.py' `
  'Assets/Resources/UA-Cards/download_images.py' `
  'Tests/UAData/test_ua_crawler.py' `
  'Tests/UAData/test_download_images.py' `
  'docs/card-content-publishing.md'
```

Expected: implementation commits are present; only the user's pre-existing `download_images.py` comment remains unstaged in the listed implementation files.
