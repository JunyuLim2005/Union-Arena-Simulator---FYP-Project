# Task 7 — Document and Verify the Complete Migration Path

Status: implementation, offline verification, and documentation commit complete; known baseline PlayMode failures remain.
Commit: `42b49fe1` — `docs: explain incremental card content releases`.
Branch: `animation-branch`; starting HEAD: `9d8e5434`.
Authority: `.superpowers/sdd/task-7-brief.md`, read completely before task actions.
Only commit-owned files: `docs/card-content-publishing.md`, `docs/card-content-verification.md`, `Build.md`.
This report and all logs/results/caches are excluded from the documentation commit.

## Documentation changes and self-review

All three documents now explain:
- `STEIN_GATE` is the schema-v1 lineage root.
- First schema-v2 release uses a full local migration build but uploads only new/changed identities; existing players download approximately 192 MB for split UAPR. This is the brief's estimate, not an offline test traffic measurement.
- Later releases use `ContentUpdateScript.BuildContentUpdate`; `BuildAll` is still the public command entry point and selects based on predecessor schema.
- UAPR groups use `cards-uapr-<work>`; card addresses remain `images/<CardId>`.
- Old releases must never be deleted; current manifest URLs can belong to older tags.
- Both options 4 and 5 automatically acquire and receipt the latest predecessor baseline. Receipt `PreviousTag`/`BaselineHashes` pin resume to the same predecessor.
- Complete manifests versus reduced uploads, exact inherited URL identity, state assets, and `TotalBytes` semantics.
- Deterministic `<Name>.<Sha256>.part` retention, HTTP Range/206 handling, one restart on ignored Range/200, integrity verification and cache registration before successful cleanup.
- Read-only PowerShell commands list `.part` files and inspect bundle owner tags in `active-manifest.json`.
- Cancellation retains the validated receipt/baseline/payload; exact uppercase `PUBLISH` invokes publication once; successful publication removes only the local baseline/receipt.
- No instructions to clear `D:\FYP\Cards`; that directory was not read, changed, cleaned, or used by any test.
- Historical verification sections remain explicitly historical; interrupted-temp deletion expectations are marked superseded.
- Known scene assertions remain recorded without UI/scene changes.

Reviewed documentation against the actual Python orchestration, C# build dispatch/state asset names, runtime staging/cache behavior, and publisher/validator parameter contracts. Corrected the old claim that every release uploads all bundles, and the outdated build command missing `-cardContentBaselineRoot`/publisher command missing `-PreviousRoot`. Candidate-publication failure cleanup is explicitly distinguished from deletion of predecessor releases. Lower-level real-build/release examples were documented, never executed.

## Exact verification commands

Final Python/publisher commands ran with the explicitly required executable, outside the sandbox because the first sandbox attempts could not access temporary files reliably:

```powershell
$env:PYTHONIOENCODING='utf-8'
$env:PYTHONUTF8='1'
$env:FYP_PYTHON='C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
& $env:FYP_PYTHON -m unittest discover -s Tests/UAData -p 'test_*.py' -v *> Logs/task7-python-tests-unsandboxed.log
& '.\Tools\tests\publish-card-content.tests.ps1' *> Logs/task7-publisher-tests-unsandboxed.log
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Commands were actually issued separately so each exit code was captured. No real external command is used by the fake publisher tests. The Python suite's crawler requests are fakes; its Windows PowerShell 5.1 tests use fake gh. Unity backend tests use local fixtures/loopback, and public integration tests were not enabled.

| Check | Exact final result | Evidence / exit |
| --- | --- | --- |
| Complete UAData unittest discovery | 111 tests, 111 passed, 0 failures, 0 errors | `Logs/task7-python-tests-unsandboxed.log`, `Ran 111 tests in 6.110s`, `OK`; exit 0 |
| PowerShell publisher script | 1 script completed successfully; no framework per-case total emitted | `Logs/task7-publisher-tests-unsandboxed.log`, final `publish-card-content PowerShell tests passed.`; exit 0 |
| Complete CardContent EditMode assembly | 336 total / 336 passed / 0 failed / 0 skipped | `TestResults-EditMode.xml`; `Logs/UnityTests-EditMode-20261018T232850017Z.log`; runner exit 0 |
| EditMode resume fixture (included above) | 25 / 25 passed | `FYP.CardContent.Tests.EditMode.ResumableBundleDownloadTests` in fresh XML |
| Complete CardContent PlayMode assembly | 49 total / 44 passed / 2 failed / 3 skipped | `TestResults-PlayMode.xml`; `Logs/UnityTests-PlayMode-20261018T233054207Z.log`; runner invocation exit 1 (Unity log reports test exit 2) |
| PlayMode backend fixture (included above) | 14 / 14 passed | `FYP.CardContent.Tests.PlayMode.AddressablesCardContentBackendTests` in fresh XML |
| Additional fake option-4 harness | 4 scenario categories passed, 0 assertion failures | `Logs/task7-fake-option4-harness.log`; exit 0 |

### Environmental first attempts

1. Sandboxed explicit Codex Python discovery ran 111 tests but reported 67 errors/subtest errors, caused by `PermissionError [WinError 5]` on sandbox temporary directories. `Logs/task7-python-tests.log`; exit 1. This is not the final test result.
2. Initial PowerShell script used its default `python` launcher and failed to start it with `StandardOutputEncoding is only supported when standard output is redirected`. `Logs/task7-publisher-tests.log`; exit 1. Setting `FYP_PYTHON` to the mandated Codex executable resolved this on the final run.
3. Initial sandbox Unity EditMode log `Logs/UnityTests-EditMode-20261018T232718878Z.log` recorded licensing IPC refusal/timeouts and never produced a completed suite result. The exact test process was resolved by its unique log filename in `Win32_Process.CommandLine` (PID 41660) and stopped before the outside-sandbox rerun. No unrelated Unity process was terminated. Only that task-owned stalled process was removed; no files were deleted manually.
4. The final outside-sandbox runs above are authoritative. They did not require production-code changes.

## Known PlayMode failures — unchanged

Compared against Task 6's recorded baseline: `Logs/UnityTests-PlayMode-20261018T232103480Z.log`, 49 total / 44 passed / 2 failed / 3 skipped.

Both fresh failures are precisely:
- `FYP.CardContent.Tests.PlayMode.CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(Ready)`
- `FYP.CardContent.Tests.PlayMode.CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(ReadyWithOldVersion)`

Both actual messages:

```text
Expected is <System.String[1]>, actual is <System.Collections.Generic.List`1[System.String]> with 1 elements
Values differ at index [0]
Expected string length 20 but was 12. Strings differ at index 3.
Expected: "UA Network Bootstrap"
But was:  "UA Main Menu"
--------------^
```

No new failing test appears. No UI, scene, runtime, or test code was changed for Task 7.
Three skipped public-catalog cases remain opt-in because `FYP_CARD_CONTENT_PUBLIC_WINDOWS_CATALOG` is unset:
- `Active_catalog_data_location_loads_without_undefined_dependency`
- `Anonymous_downloaded_file_catalog_loads_with_a_real_sprite_location`
- `Real_backend_downloads_activates_and_reloads_the_content_addressed_catalog_without_network`

The complete PlayMode suite is explicitly not green.

## Additional fake option-4 evidence and limitations

The extra harness uses the existing Python `PublishPipelineTests` temporary fixture, actual production `run_publish_pipeline`, actual baseline acquisition/receipt hashing/resume, and the actual local Python manifest validator. It removes the fixture's fake baseline patch so acquisition itself is exercised against fake gh responses. Source sync uses the existing temporary-file fake. Every external command is intercepted; `subprocess.run` and `subprocess.Popen` are additionally patched to reject real execution.

The fake builder emits schema-v2 catalogs/manifests/state assets and only current-owned bundles. It models the C# schema-dependent dispatch; it does not execute a Unity content build. Production build selection/rewrite/reducer behavior is separately exercised by the 336-case EditMode suite. Consequently these fake events are orchestration and contract evidence, not proof of a live migration's byte volume.

| Scenario | Observed assertions |
| --- | --- |
| v1 migration | Fake latest tag `STEIN_GATE`; production acquisition requests 2 manifests; `BuildAll -cardContentBaselineRoot ...` is intercepted; fake full-build branch for Windows/Android; 8-file reduced v2 root with 2 current + 2 inherited bundles; inherited URLs remain at `STEIN_GATE`; actual Python validator and catalog/root assertions pass |
| v2 update | Prior fake migration becomes latest; production acquisition requests 2 manifests + 2 state files; same public BuildAll entry dispatches fake `BuildContentUpdate` for both platforms; 8-file root with 2 current + 4 inherited bundles; all inherited records/URLs are exact predecessor records; actual validation passes |
| cancel | Both candidates stop on empty confirmation; zero fake publish calls; `Phase=validated`, PreviousTag, expected baseline hash counts (2 then 4), receipt, baseline, and payload all retained; production `_verify_receipt` passes |
| exact PUBLISH resume | Each candidate resumes from validated without recrawl/rebuild/baseline download; exactly one fake publisher call per candidate; baseline and receipt gone only after success; payload remains |

Output: `result=PASS`, `scenarios=4`, `external_operations="all intercepted; no network/Unity/gh"`.

Reproduce from the repository root by assigning the complete Python block below to a PowerShell single-quoted here-string `$taskHarness`, then:

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -c $taskHarness *> Logs/task7-fake-option4-harness.log
```

```python
import contextlib
import copy
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import subprocess
import sys
from unittest import mock

sys.path.insert(0, str(Path("Tests/UAData").resolve()))
from test_download_images import PublishPipelineTests, sample_card
spec = importlib.util.spec_from_file_location("task7_validator", "Tools/validate-card-content-manifest.py")
validator = importlib.util.module_from_spec(spec)
spec.loader.exec_module(validator)
fixture = PublishPipelineTests()
fixture.setUp()
fixture.patchers[-1].stop()
downloader = fixture.downloader
base_url = "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/"
latest_tag = "STEIN_GATE"
latest_files = {}
calls = []
events = []
summaries = []

def dump(value):
    return json.dumps(value, ensure_ascii=False).encode("utf-8")

def bundle(suffix, key, owner):
    name = f"{suffix}-{key}.bundle"
    data = f"{suffix}:{key}".encode()
    return dict(Name=name, Url=f"{base_url}{owner}/{name}",
                SizeBytes=len(data), Hash128=hashlib.md5(data).hexdigest(),
                Sha256=hashlib.sha256(data).hexdigest())

for platform, suffix in (("WindowsPlayer", "windows"), ("Android", "android")):
    bundles = [bundle(suffix, "stable", latest_tag), bundle(suffix, "uapr-monolith", latest_tag)]
    latest_files[f"content-manifest-{suffix}.json"] = dump(dict(
        SchemaVersion=1, ContentVersion=latest_tag, Platform=platform,
        CatalogUrl=f"{base_url}{latest_tag}/catalog-{suffix}.json", CatalogHash="0"*32,
        TotalBytes=sum(item["SizeBytes"] for item in bundles), Bundles=bundles))

def fake_build(tag, baseline):
    root = fixture.root / "CardContentPublish" / tag
    root.mkdir()
    current_count = inherited_count = 0
    for platform, suffix in (("WindowsPlayer", "windows"), ("Android", "android")):
        prior = json.loads((baseline / f"content-manifest-{suffix}.json").read_bytes())
        mode = "full-build" if prior["SchemaVersion"] == 1 else "BuildContentUpdate"
        if mode == "BuildContentUpdate":
            assert (baseline / f"addressables-content-state-{suffix}.bin").read_bytes()
        events.append(dict(tag=tag, platform=platform, build=mode))
        inherited = [copy.deepcopy(item) for item in prior["Bundles"]
                     if "uapr-monolith" not in item["Name"]]
        changed_key = "uapr-work-a" if prior["SchemaVersion"] == 1 else "uapr-work-b"
        current = bundle(suffix, changed_key, tag)
        (root / current["Name"]).write_bytes(f"{suffix}:{changed_key}".encode())
        bundles = inherited + [current]
        catalog = dump(dict(m_InternalIds=[item["Url"] for item in bundles]))
        (root / f"catalog-{suffix}.json").write_bytes(catalog)
        manifest = dict(SchemaVersion=2, ContentVersion=tag,
            PreviousContentVersion=prior["ContentVersion"], Platform=platform,
            CatalogUrl=f"{base_url}{tag}/catalog-{suffix}.json",
            CatalogHash=hashlib.sha256(catalog).hexdigest()[:32],
            TotalBytes=sum(item["SizeBytes"] for item in bundles), Bundles=bundles)
        (root / f"content-manifest-{suffix}.json").write_bytes(dump(manifest))
        (root / f"addressables-content-state-{suffix}.bin").write_bytes(f"state:{suffix}:{tag}".encode())
        current_count += 1
        inherited_count += len(inherited)
    events.append(dict(tag=tag, payload_files=len(list(root.iterdir())),
                       current_bundles=current_count, inherited_bundles=inherited_count))

def validate_payload(tag, baseline):
    root = fixture.root / "CardContentPublish" / tag
    expected_names = set()
    for platform, suffix in (("WindowsPlayer", "windows"), ("Android", "android")):
        manifest_name = f"content-manifest-{suffix}.json"
        current = validator.read_manifest(root / manifest_name, platform)
        prior = validator.read_manifest(baseline / manifest_name, "previous")
        validator.validate_manifest(prior, platform, baseline, prior["ContentVersion"],
                                    downloader.REPOSITORY, False)
        validator.validate_manifest(current, platform, root, tag, downloader.REPOSITORY, True, prior)
        catalog = json.loads((root / f"catalog-{suffix}.json").read_bytes())
        assert catalog["m_InternalIds"] == [item["Url"] for item in current["Bundles"]]
        expected_names.update((manifest_name, f"catalog-{suffix}.json",
                               f"addressables-content-state-{suffix}.bin"))
        for item in current["Bundles"]:
            if f"/{tag}/" in item["Url"]:
                expected_names.add(item["Name"])
            else:
                assert item in prior["Bundles"]
                assert not (root / item["Name"]).exists()
    assert {p.name for p in root.iterdir()} == expected_names
    events.append(dict(tag=tag, validation="real Python validator + reduced-root/catalog assertions"))

def runner(arguments, **options):
    args = [str(item) for item in arguments]
    calls.append(args)
    if args[:3] == ["gh", "auth", "status"] or args[:2] == ["git", "status"]:
        return subprocess.CompletedProcess(args, 0, "", "")
    if args[:2] == ["gh", "api"]:
        if "/releases/tags/" in args[2]:
            return subprocess.CompletedProcess(args, 1, "", "HTTP 404: Not Found")
        assert args[2].endswith("/releases/latest")
        return subprocess.CompletedProcess(args, 0, latest_tag + "\n", "")
    if args[:3] == ["gh", "release", "download"]:
        assert args[3] == latest_tag
        name = args[args.index("--pattern") + 1]
        destination = Path(args[args.index("--dir") + 1])
        (destination / name).write_bytes(latest_files[name])
        return subprocess.CompletedProcess(args, 0, "", "")
    if len(args) > 1 and args[1] == str(fixture.crawler):
        Path(args[args.index("--output") + 1]).write_bytes(dump([sample_card("TST-1-001")]))
        return subprocess.CompletedProcess(args, 0, "", "")
    if args[0] == str(fixture.unity):
        assert args[args.index("-executeMethod") + 1] == "FYP.CardContent.Editor.CardContentPublisher.BuildAll"
        fake_build(args[args.index("-cardContentTag")+1],
                   Path(args[args.index("-cardContentBaselineRoot")+1]))
        return subprocess.CompletedProcess(args, 0, "", "")
    if str(fixture.publisher) in args:
        tag = args[args.index("-Tag")+1]
        baseline = Path(args[args.index("-PreviousRoot")+1])
        if "-ValidateOnly" in args:
            validate_payload(tag, baseline)
        else:
            validate_payload(tag, baseline)
            events.append(dict(tag=tag, publication="one fake publisher call"))
        return subprocess.CompletedProcess(args, 0, "", "")
    raise AssertionError(f"Unexpected external command: {args}")

try:
    with mock.patch("subprocess.run", side_effect=AssertionError("real subprocess forbidden")), mock.patch(
        "subprocess.Popen", side_effect=AssertionError("real child process forbidden")
    ):
        for tag, expected_mode, expected_baseline_files in (
            ("cards-fake-migration", "full-build", 2),
            ("cards-fake-update", "BuildContentUpdate", 4),
        ):
            start = len(calls)
            with contextlib.redirect_stdout(io.StringIO()):
                cancelled = downloader.run_publish_pipeline(tag, command_runner=runner, input_func=lambda _: "")
            assert cancelled.built and cancelled.validated and not cancelled.published
            receipt = downloader._load_receipt(tag)
            baseline = downloader.baseline_path(tag)
            assert receipt["Phase"] == "validated" and receipt["PreviousTag"] == latest_tag
            assert len(receipt["BaselineHashes"]) == expected_baseline_files
            assert baseline.is_dir()
            downloader._verify_receipt(receipt)
            publish_calls = lambda: [a for a in calls[start:] if str(fixture.publisher) in a and "-ValidateOnly" not in a]
            assert len(publish_calls()) == 0
            root = fixture.root / "CardContentPublish" / tag
            next_files = {p.name:p.read_bytes() for p in root.iterdir()
                          if p.name.startswith(("content-manifest-", "addressables-content-state-"))}
            before_resume = len(calls)
            with contextlib.redirect_stdout(io.StringIO()):
                published = downloader.run_publish_pipeline(tag, command_runner=runner, input_func=lambda _: "PUBLISH")
            assert published.published and published.resumed_from == "validated"
            assert len(publish_calls()) == 1
            assert not baseline.exists() and not downloader.receipt_path(tag).exists()
            assert root.is_dir()
            assert not any(str(fixture.unity) == a[0] for a in calls[before_resume:])
            assert not any(a[:3] == ["gh", "release", "download"] for a in calls[before_resume:])
            assert [e["build"] for e in events if e.get("tag") == tag and "build" in e] == [expected_mode]*2
            summaries.append(dict(tag=tag, mode=expected_mode,
                acquired_baseline_files=expected_baseline_files, cancel="no mutation; validated receipt retained",
                resume="exact PUBLISH; one fake publisher call; receipt/baseline removed; payload retained"))
            latest_tag, latest_files = tag, next_files
    print(json.dumps(dict(result="PASS", scenarios=4, external_operations="all intercepted; no network/Unity/gh",
                          summaries=summaries, events=events), ensure_ascii=False, indent=2))
finally:
    fixture.tearDown()
```

## Diff and worktree audit

Executed:
```powershell
git diff --check
git status --short
git diff --name-only 31e0bdce..HEAD
git diff --check -- docs/card-content-publishing.md docs/card-content-verification.md Build.md
git diff --check 31e0bdce..HEAD
git diff --cached --name-only
```

- Global `git diff --check`: exit 2, solely `.superpowers/sdd/task-2-brief.md:241: new blank line at EOF.` This was already dirty at task start and is outside Task 7; it was preserved. Numerous LF/CRLF warnings are advisory and recorded in `Logs/task7-diff-check.stderr.log`.
- Task-owned three-document `git diff --check`: exit 0.
- Committed plan range `git diff --check 31e0bdce..HEAD` before Task 7 commit: exit 0.
- Precommit status snapshot: `Logs/task7-final-status-before-commit.log` (325 entries before writing this report). This dirty repository includes user/Unity Addressables, catalogs, scenes, cached bytecode, test-result and .superpowers files. None were staged for this task.
- Initial staged index was empty; exact staged allowlist will be checked immediately before commit.
- `31e0bdce..9d8e5434` contains 23 paths: 22 implementation/test/metadata/validator files and the incremental-delivery plan. They match the seven planned task areas; no deployment directory, source image payload, scene, generated result, or user catalog change is part of that committed range.
- The Tasks 1–6 implementation range includes the strict shared validator `Tools/validate-card-content-manifest.py`. `Tools/tests/publish-card-content.tests.ps1` has no net diff in that range, but its existing suite was run; reduced-v2 coverage also runs in `Tests/UAData/test_publish_card_content_windows_powershell.py`.
- Commits before documentation: `aec20ba6` plan; `02fb7054` UAPR partition; `f034fe78` manifest lineage; `ca2050c9` incremental Addressables; `47e9408c` baseline receipt; `5a2f070b` immutable publishing; `9d8e5434` resumable downloads.
- Final commit audit: `42b49fe1` contains exactly `Build.md`, `docs/card-content-publishing.md`, and `docs/card-content-verification.md`: 129 insertions, 19 deletions. A `Compare-Object` allowlist check passed both before and after commit; `git diff --cached --check` passed before committing. After commit all three documents are clean and the staged index is empty. `git diff --check 31e0bdce..HEAD` passes; the final range has exactly 26 paths (the previous 23 plus these 3 documents). Snapshots: `Logs/task7-plan-scope-after-commit.log` and `Logs/task7-final-status-after-commit.log`. All unrelated dirty/untracked paths remain unstaged.
- Git staging initially failed because `C:\Users\Inori\Unity\FYP\.git\index.lock` already existed, zero bytes, created `2026-10-18T23:29:05.866161Z`, last modified `23:29:52.894284Z`. At `23:34:30Z`, outside-sandbox CIM showed no active git/git-remote-https/git-lfs/ssh processes. Recovery re-resolved that exact absolute path, rechecked zero size and age over two minutes and absence of Git processes, then removed only this stale lock. The existing index and repository data were preserved. This is recoverable transient lock metadata, not user content. Precise staging and the requested commit then succeeded.

Exact final mutation commands (after the verified stale-lock recovery):
```powershell
git add -- 'docs/card-content-publishing.md' 'docs/card-content-verification.md' 'Build.md'
git diff --cached --check
git commit -m "docs: explain incremental card content releases"
git diff-tree --no-commit-id --name-only -r HEAD
git status --short
git diff --name-only 31e0bdce..HEAD
```

## Stop boundary and remaining concerns

No real option 4/5, interactive downloader entry point, official-site crawl, real Unity release-content build, or real GitHub operation was run. The Unity test fixtures can build their small local test bundles; those are test artifacts, not release payloads. `D:\FYP\Cards` was not touched.

Outstanding: the two known CardDownloadView scene assertions, the three intentionally skipped public catalog tests, and the pre-existing unrelated task-2 brief whitespace error. Real publication/physical-device testing remains unperformed as required.

Exact next manual command, only after a new explicit release request and new tag:
```powershell
python Assets/Resources/UA-Cards/download_images.py
```

## Review fix — make all four fake scenarios reproducible from committed docs

Finding verified: `42b49fe1` referred readers to this uncommitted scratch report, while the tracked version of this report at that commit belongs to an older task. A fresh checkout could not reproduce the additional four scenarios from that reference.

Fix: only `docs/card-content-verification.md` changes in the follow-up commit. Replaced the scratch-report reference with an in-document link and added the full self-contained PowerShell/Python command under `Reproduce the fake option-4 scenarios`. It imports only the already-tracked test fixture and validator, uses temporary sources/payloads, intercepts all external commands, and rejects real subprocess execution. No new script or `.superpowers` file is part of the commit. Existing `42b49fe1` is retained as-is.

Focused verification executed the exact PowerShell block extracted from the amended tracked document, rather than a separate scratch copy:

```powershell
$taskDocument = Get-Content -LiteralPath 'docs/card-content-verification.md' -Raw
$taskSection = $taskDocument.Substring($taskDocument.IndexOf('### Reproduce the fake option-4 scenarios'))
$taskCommand = [regex]::Match($taskSection, '(?s)```powershell\r?\n(.*?)\r?\n```').Groups[1].Value
if ([string]::IsNullOrWhiteSpace($taskCommand)) { throw 'Documented command not found' }
& ([scriptblock]::Create($taskCommand)) *> Logs/task7-review-fix-focused.log
```

Result: exit 0; JSON `result=PASS`, `scenarios=4`. Fake v1 acquisition: 2 baseline files, both full-build modes, reduced payload 2 current + 2 inherited bundles. Fake v2 acquisition: 4 baseline files, both BuildContentUpdate modes, 2 current + 4 inherited bundles. Both cancellations retain validated receipts without publication; exact PUBLISH resumes each candidate with one fake publisher call and baseline/receipt cleanup. No real crawl, Unity process, network call, or GitHub command ran. Evidence: `Logs/task7-review-fix-focused.log`.

`git diff --check -- docs/card-content-verification.md` and `git diff --cached --check` passed. Full Python/Unity suites were not repeated because the review fix changes only the committed location of the already-run harness.

Follow-up commit: `f2f53e4c` — `docs: make fake migration verification reproducible`. Exactly one file committed: `docs/card-content-verification.md`, 188 insertions and 1 deletion. Before commit an explicit staged-file count/name assertion passed; after commit the same check against `git diff-tree` passed. `git diff --check HEAD^..HEAD` passed, all three task documents are clean, and the staged index is empty. `git show HEAD:docs/card-content-verification.md` contains the full command and no scratch-report reference; imported fixture, validator, and pipeline files have no working-tree differences from HEAD. This report remains unstaged and was only appended for the fix evidence. No new script or report was committed; `42b49fe1` was not amended.
