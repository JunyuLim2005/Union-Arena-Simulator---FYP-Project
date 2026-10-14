# Card Content Pipeline Progress Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make card-content publishing visibly report every long-running phase and force crawler child I/O to UTF-8 so Japanese progress text cannot fail on a GBK Windows locale.

**Architecture:** Keep the existing orchestration and safety gates, but add a standard-library streaming subprocess adapter that forwards output, retains a bounded error tail, emits heartbeats, and can tee Unity output to its existing log. The Python pipeline owns phase presentation and image-download counters; the Unity publisher emits two stable platform progress markers that the Python adapter can display without flooding the terminal.

**Tech Stack:** Python 3.11 standard library (`subprocess`, `threading`, `queue`, `unittest`), Unity 6000.3.9f1 C#, NUnit, PowerShell test wrappers.

## Global Constraints

- Do not add Python packages or Unity packages.
- Preserve the existing crawl/download transaction, run receipts, controlled-file hashes, immutable tags, and exact uppercase `PUBLISH` gate.
- A failed crawl must not replace either formal JSON file or any canonical image.
- No test may contact the official site, build real Addressables content, or create a GitHub Release.
- Preserve unrelated dirty files already present in the worktree.
- Keep full Unity output in `Logs/card-content-<tag>.log`; show only card-content markers and periodic heartbeat lines in the terminal.
- Decode child output with UTF-8 and `errors="replace"`; launch Python children with `PYTHONIOENCODING=utf-8`, `PYTHONUTF8=1`, and `PYTHONUNBUFFERED=1`.

## File Structure

- Modify `Assets/Resources/UA-Cards/download_images.py`: streaming command execution, UTF-8 child environment, numbered phase output, image progress, and Unity log tee.
- Modify `Tests/UAData/test_download_images.py`: Python red/green coverage for encoding, streaming, heartbeats, failure tails, phase order, and image progress.
- Modify `Assets/CardContent/Editor/CardContentPublisher.cs`: stable Windows and Android progress markers around the existing platform builds.
- Modify `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`: marker order and failure short-circuit tests without a real content build.
- Modify `docs/card-content-publishing.md`: operator-facing explanation of live progress and UTF-8 behavior.

---

### Task 1: UTF-8 Streaming Command Adapter

**Files:**
- Modify: `Tests/UAData/test_download_images.py`
- Modify: `Assets/Resources/UA-Cards/download_images.py`

**Interfaces:**
- Produces: `_python_child_environment() -> dict[str, str]`.
- Produces: `_stream_command(arguments, *, cwd, env=None, heartbeat_label=None, heartbeat_seconds=30, tee_path=None, display_line=None) -> subprocess.CompletedProcess`.
- Produces: `_run_visible_command(runner, arguments, phase, **runner_options) -> subprocess.CompletedProcess`.
- Preserves: `_run_command(...)` for short commands whose stdout must be parsed by preflight.

- [ ] **Step 1: Write failing UTF-8 and streaming tests**

Add imports for `contextlib` and `io`, then add these tests to `PublishPipelineTests`:

```python
def test_python_child_environment_forces_utf8_and_unbuffered_output(self):
    environment = self.downloader._python_child_environment()

    self.assertEqual(environment["PYTHONIOENCODING"], "utf-8")
    self.assertEqual(environment["PYTHONUTF8"], "1")
    self.assertEqual(environment["PYTHONUNBUFFERED"], "1")

def test_stream_command_forwards_unicode_and_retains_it_for_failures(self):
    output = io.StringIO()
    with contextlib.redirect_stdout(output):
        result = self.downloader._stream_command(
            [
                sys.executable,
                "-c",
                "import sys; print('作品・進度'); sys.exit(7)",
            ],
            cwd=self.root,
            env=self.downloader._python_child_environment(),
            heartbeat_seconds=1,
        )

    self.assertEqual(result.returncode, 7)
    self.assertIn("作品・進度", output.getvalue())
    self.assertIn("作品・進度", result.stdout)

def test_stream_command_emits_a_heartbeat_during_silence(self):
    output = io.StringIO()
    with contextlib.redirect_stdout(output):
        result = self.downloader._stream_command(
            [sys.executable, "-c", "import time; time.sleep(0.05)"],
            cwd=self.root,
            heartbeat_label="test phase",
            heartbeat_seconds=0.01,
        )

    self.assertEqual(result.returncode, 0)
    self.assertIn("test phase still running", output.getvalue())

def test_stream_command_keeps_only_the_last_40_lines(self):
    result = self.downloader._stream_command(
        [
            sys.executable,
            "-c",
            "[print(f'line-{i}') for i in range(60)]",
        ],
        cwd=self.root,
        heartbeat_seconds=1,
        display_line=lambda line: False,
    )

    self.assertNotIn("line-0\n", result.stdout)
    self.assertIn("line-20\n", result.stdout)
    self.assertIn("line-59\n", result.stdout)

def test_stream_command_terminates_child_on_keyboard_interrupt(self):
    process = mock.Mock()
    process.stdout = []
    process.wait.return_value = 0
    messages = mock.Mock()
    messages.get.side_effect = KeyboardInterrupt
    with (
        mock.patch.object(
            self.downloader.subprocess,
            "Popen",
            return_value=process,
        ),
        mock.patch.object(
            self.downloader.queue,
            "Queue",
            return_value=messages,
        ),
    ):
        with self.assertRaises(KeyboardInterrupt):
            self.downloader._stream_command(
                ["fake-child"],
                cwd=self.root,
                heartbeat_seconds=1,
            )

    process.terminate.assert_called_once_with()
    process.wait.assert_called_once_with(timeout=5)
```

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
python -m unittest `
  Tests.UAData.test_download_images.PublishPipelineTests.test_python_child_environment_forces_utf8_and_unbuffered_output `
  Tests.UAData.test_download_images.PublishPipelineTests.test_stream_command_forwards_unicode_and_retains_it_for_failures `
  Tests.UAData.test_download_images.PublishPipelineTests.test_stream_command_emits_a_heartbeat_during_silence `
  Tests.UAData.test_download_images.PublishPipelineTests.test_stream_command_keeps_only_the_last_40_lines `
  Tests.UAData.test_download_images.PublishPipelineTests.test_stream_command_terminates_child_on_keyboard_interrupt -v
```

Expected: five errors because `_python_child_environment` and `_stream_command` do not exist.

- [ ] **Step 3: Implement the standard-library streaming adapter**

Add `queue`, `threading`, and `collections.deque` imports. Implement the environment helper and streaming runner with this behavior:

```python
def _python_child_environment():
    environment = os.environ.copy()
    environment.update({
        "PYTHONIOENCODING": "utf-8",
        "PYTHONUTF8": "1",
        "PYTHONUNBUFFERED": "1",
    })
    return environment


def _stream_command(
    arguments,
    *,
    cwd,
    env=None,
    heartbeat_label=None,
    heartbeat_seconds=30,
    tee_path=None,
    display_line=None,
    **_,
):
    process = subprocess.Popen(
        arguments,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        encoding="utf-8",
        errors="replace",
        bufsize=1,
        cwd=str(cwd),
        shell=False,
        env=env,
    )
    messages = queue.Queue()
    tail = deque(maxlen=40)

    def read_lines():
        try:
            for line in process.stdout:
                messages.put(line)
        finally:
            messages.put(None)

    reader = threading.Thread(target=read_lines, daemon=True)
    reader.start()
    log = None
    try:
        if tee_path is not None:
            log_path = Path(tee_path)
            log_path.parent.mkdir(parents=True, exist_ok=True)
            log = log_path.open("w", encoding="utf-8", newline="")
        while True:
            try:
                line = messages.get(timeout=heartbeat_seconds)
            except queue.Empty:
                if heartbeat_label:
                    print(f"  {heartbeat_label} still running...", flush=True)
                continue
            if line is None:
                break
            tail.append(line)
            if log is not None:
                log.write(line)
                log.flush()
            if display_line is None or display_line(line):
                print(line, end="", flush=True)
    except KeyboardInterrupt:
        process.terminate()
        try:
            process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            process.kill()
        raise
    finally:
        if log is not None:
            log.close()
    return subprocess.CompletedProcess(
        arguments,
        process.wait(),
        "".join(tail),
        "",
    )
```

Add `_run_visible_command` beside `_run_command`; it passes `cwd=PROJECT_ROOT`, raises `RuntimeError` with the retained stdout tail on nonzero exit, and otherwise returns the completed result.

- [ ] **Step 4: Run the focused tests and verify GREEN**

Run the Step 2 command again.

Expected: five tests pass; Unicode output contains `作品・進度`, the tail contains exactly the last 40 lines, cancellation terminates the child, and the heartbeat test completes in under one second.

- [ ] **Step 5: Commit the streaming foundation**

```powershell
git add -- Tests/UAData/test_download_images.py Assets/Resources/UA-Cards/download_images.py
git commit -m "fix: stream card publishing commands as utf8"
```

---

### Task 2: Numbered Pipeline and Image Progress

**Files:**
- Modify: `Tests/UAData/test_download_images.py`
- Modify: `Assets/Resources/UA-Cards/download_images.py`

**Interfaces:**
- Consumes: `_python_child_environment`, `_run_visible_command`, and `_stream_command` from Task 1.
- Produces: `stage_image_updates(..., progress=None)` where `progress(index, total, update)` is called only after a staged image validates.
- Produces: `_print_phase(number, message)` with the stable `[number/7] message` format.
- Extends: `run_publish_pipeline(..., visible_command_runner=None)`; injected unit-test runners remain deterministic.

- [ ] **Step 1: Write failing tests for image and phase progress**

Extend `test_stage_image_updates_downloads_only_to_staging` to pass `progress=progress.append` through a small adapter and assert the validated callback:

```python
progress = []
staged = self.downloader.stage_image_updates(
    [update],
    root / "staging",
    session,
    progress=lambda index, total, item: progress.append(
        (index, total, item.card_id, item.reason)
    ),
)
self.assertEqual(
    progress,
    [(1, 1, "UA01BT/TST-1-001C", "new-card")],
)
```

Add a pipeline test that redirects stdout, runs the fake successful pipeline with a non-`PUBLISH` confirmation, and asserts the Python-owned phases occur in order. Task 3 separately proves that the one Unity invocation emits phase 4 followed by phase 5 at the real platform boundary:

```python
expected = [
    "[1/7] Publishing preflight",
    "[2/7] Crawling all official titles",
    "[3/7] Aligning catalogs and synchronizing images",
    "[4/7] Starting Windows and Android Addressables build",
    "[6/7] Validating the local release payload",
    "[7/7] Awaiting publication confirmation",
]
positions = [text.index(message) for message in expected]
self.assertEqual(positions, sorted(positions))
```

Also assert the crawler runner call receives `env` with the three UTF-8 keys and that its `capture_output` option is absent or false.

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
python -m unittest `
  Tests.UAData.test_download_images.DownloaderFlowTests.test_stage_image_updates_downloads_only_to_staging `
  Tests.UAData.test_download_images.PublishPipelineTests.test_pipeline_prints_all_phases_in_order -v
```

Expected: failures because `progress`, `_print_phase`, and `visible_command_runner` are not implemented.

- [ ] **Step 3: Add progress callbacks and numbered phases**

Change the staging loop to enumerate updates and notify only after validation:

```python
def stage_image_updates(updates, staging_root, session, progress=None):
    updates = list(updates)
    root = Path(staging_root)
    root.mkdir(parents=True, exist_ok=True)
    staged = []
    for index, update in enumerate(updates, start=1):
        staged_path = root / f"{make_safe_filename(update.card_id)}.png"
        download_single_image(session, update.image_url, str(staged_path))
        staged.append(StagedImage(update, staged_path, _sha256_file(staged_path)))
        if progress is not None:
            progress(index, len(updates), update)
    return staged
```

Add:

```python
def _print_phase(number, message):
    print()
    print(f"[{number}/7] {message}", flush=True)
```

Wire `_perform_source_sync` to print `Image <index>/<total>: <card_id> (<reason>)`. In `run_publish_pipeline`, print phases 1, 2, 3, 4, 6, and 7 and use `_run_visible_command` for crawl, Unity, validation, and publication. Phase 5 is emitted by Unity exactly when the Android build begins. If `visible_command_runner` is omitted, choose `_stream_command` when `command_runner is subprocess.run`; otherwise reuse the injected fake runner so existing tests keep the same command ordering.

Launch the crawler with `_python_child_environment()`. Launch Unity with `-logFile -`, `tee_path=Logs/card-content-<tag>.log`, a 30-second heartbeat, and `display_line=lambda line: "[CardContentProgress]" in line`. Stream PowerShell validation and publication without a filter.

- [ ] **Step 4: Run downloader tests and verify GREEN**

Run:

```powershell
python -m unittest Tests.UAData.test_download_images -v
```

Expected: all downloader tests pass; no official-site or GitHub request occurs.

- [ ] **Step 5: Commit pipeline presentation**

```powershell
git add -- Tests/UAData/test_download_images.py Assets/Resources/UA-Cards/download_images.py
git commit -m "feat: show card publishing pipeline progress"
```

---

### Task 3: Unity Platform Progress Markers

**Files:**
- Modify: `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`
- Modify: `Assets/CardContent/Editor/CardContentPublisher.cs`

**Interfaces:**
- Produces: private `RunPlatformBuild(string phase, string platform, Action build)`.
- Produces: private `RunPlatformBuilds(Action windowsBuild, Action androidBuild)` that owns the fixed platform order.
- Emits: `[CardContentProgress] [4/7] Building Windows Addressables...` and completion.
- Emits: `[CardContentProgress] [5/7] Building Android Addressables...` and completion.
- Preserves: the exact Windows-then-Android build order and all existing restoration behavior.

- [ ] **Step 1: Write the failing Unity marker test**

Add `using UnityEngine;` and `using UnityEngine.TestTools;`, then add:

```csharp
[Test]
public void RunPlatformBuilds_LogsAndRunsWindowsBeforeAndroid()
{
    MethodInfo run = typeof(CardContentPublisher).GetMethod(
        "RunPlatformBuilds",
        BindingFlags.NonPublic | BindingFlags.Static);
    var calls = new List<string>();

    Assert.That(run, Is.Not.Null);
    LogAssert.Expect(
        LogType.Log,
        "[CardContentProgress] [4/7] Building Windows Addressables...");
    LogAssert.Expect(
        LogType.Log,
        "[CardContentProgress] [4/7] Windows Addressables build complete.");
    LogAssert.Expect(
        LogType.Log,
        "[CardContentProgress] [5/7] Building Android Addressables...");
    LogAssert.Expect(
        LogType.Log,
        "[CardContentProgress] [5/7] Android Addressables build complete.");
    run.Invoke(null, new object[]
    {
        new Action(() => calls.Add("Windows")),
        new Action(() => calls.Add("Android"))
    });

    Assert.That(calls, Is.EqualTo(new[] { "Windows", "Android" }));
}
```

- [ ] **Step 2: Run the focused Unity test and verify RED**

Run:

```powershell
& .\Tools\RunUnityTests.ps1 `
  -Platform EditMode `
  -AssemblyNames 'FYP.CardContent.EditModeTests' `
  -TestFilter 'FYP.CardContent.Tests.EditMode.CardContentPublisherTests.RunPlatformBuilds_LogsAndRunsWindowsBeforeAndroid'
```

Expected: failure because `RunPlatformBuilds` does not exist.

- [ ] **Step 3: Implement and wire the marker wrapper**

Add this private method:

```csharp
private static void RunPlatformBuild(string phase, string platform, Action build)
{
    Debug.Log(
        "[CardContentProgress] [" + phase + "] Building " +
        platform + " Addressables...");
    build();
    Debug.Log(
        "[CardContentProgress] [" + phase + "] " +
        platform + " Addressables build complete.");
}

private static void RunPlatformBuilds(Action windowsBuild, Action androidBuild)
{
    RunPlatformBuild("4/7", "Windows", windowsBuild);
    RunPlatformBuild("5/7", "Android", androidBuild);
}
```

Replace the two direct `BuildPlatform` calls inside the existing `BuildAll` build action with:

```csharp
RunPlatformBuilds(
    () => BuildPlatform(
        settings,
        tag,
        BuildTarget.StandaloneWindows64,
        BuildTargetGroup.Standalone,
        "WindowsPlayer",
        stagingRoot),
    () => BuildPlatform(
        settings,
        tag,
        BuildTarget.Android,
        BuildTargetGroup.Android,
        "Android",
        stagingRoot));
```

- [ ] **Step 4: Run the focused and assembly tests and verify GREEN**

Run the Step 2 focused command, then:

```powershell
& .\Tools\RunUnityTests.ps1 `
  -Platform EditMode `
  -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: focused test passes and the full CardContent EditMode assembly reports zero failures.

- [ ] **Step 5: Commit Unity progress markers**

```powershell
git add -- Assets/CardContent/Editor/CardContentPublisher.cs Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs
git commit -m "feat: report card content platform build progress"
```

---

### Task 4: Operator Documentation and Full Regression

**Files:**
- Modify: `docs/card-content-publishing.md`
- Test: `Tests/UAData/test_download_images.py`
- Test: `Tests/UAData/test_ua_crawler.py`
- Test: `Tools/tests/publish-card-content.tests.ps1`

**Interfaces:**
- Documents: seven terminal phases, UTF-8 behavior, Unity heartbeat/log location, cancellation safety, and tag reuse before source synchronization.

- [ ] **Step 1: Update operator documentation**

Add a `Live progress and cancellation` subsection under `One-click operator workflow` stating:

```markdown
Options 4 and 5 print seven numbered phases. The crawler streams its current
series and every-ten-card count using forced UTF-8 output. Image downloads show
their completed count. Unity prints Windows and Android progress markers plus
a periodic heartbeat; its full output remains in
`Logs/card-content-<tag>.log`. Validation and publication output is streamed
directly.

`Ctrl+C` stops the active child. Before source synchronization succeeds, the
formal catalogs and canonical images remain unchanged and the unpublished tag
can be reused. After a receipt exists, rerun the same tag only when the receipt
hash checks pass.
```

- [ ] **Step 2: Run Python syntax and complete UAData tests**

Run:

```powershell
python -m py_compile `
  Assets/Resources/UA-Cards/download_images.py `
  Assets/Resources/UA-Cards/ua-crawler.py
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
```

Expected: compilation succeeds and the full UAData suite reports zero failures and zero errors.

- [ ] **Step 3: Run the fake publisher regression**

Run:

```powershell
& .\Tools\tests\publish-card-content.tests.ps1
```

Expected: both validation-only and simulated publish paths pass without a real GitHub release.

- [ ] **Step 4: Re-run CardContent EditMode tests**

Run:

```powershell
& .\Tools\RunUnityTests.ps1 `
  -Platform EditMode `
  -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: zero failed tests.

- [ ] **Step 5: Audit the final diff and controlled source state**

Run:

```powershell
git diff --check
git status --short -- `
  Assets/Resources/UA-Cards/ua_cards_cloud.json `
  Assets/Resources/UA-Cards/ua_cards_unity.json `
  Assets/AddressableAssetsData `
  Assets/RemoteContent/UA-Cards
```

Expected: `git diff --check` exits zero and the controlled-source status command prints nothing. Do not remove or stage unrelated user changes.

- [ ] **Step 6: Commit documentation**

```powershell
git add -- docs/card-content-publishing.md
git commit -m "docs: explain live card publishing progress"
```

- [ ] **Step 7: Perform completion review**

Review the final commits against `docs/superpowers/specs/2026-10-15-card-content-pipeline-progress-design.md`. Confirm every spec requirement has a passing automated check, then report any manual real-crawl or real-release validation as explicitly not performed.
