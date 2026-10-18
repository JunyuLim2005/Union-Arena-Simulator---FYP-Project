# Card content verification record

## Incremental migration verification (2026-10-19)

The current migration starts at `STEIN_GATE`, the schema-v1 lineage root. The first schema-v2 release is a full local migration build but uploads only new/changed identities. Existing players are expected to download about **192 MB** for UAPR split into `cards-uapr-<work>` groups. Later releases use `ContentUpdateScript.BuildContentUpdate`. This estimate is not a live release or traffic measurement. Old releases must never be deleted because current manifests inherit their bundle URLs.

Options 4 and 5 automatically acquire and receipt the latest predecessor baseline, including both state files for schema v2. Receipt hashes pin that baseline across resume. Cancellation at confirmation retains the validated payload, baseline, and receipt; exact `PUBLISH` invokes publication once and successful publication removes the local baseline and receipt. Runtime `.part` files survive interruption and resume with HTTP Range; validation and successful Unity cache registration precede removal.

Run the offline checks from the project root using the project's Codex Python:

```powershell
$env:FYP_PYTHON = 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'
& $env:FYP_PYTHON -m unittest discover -s Tests/UAData -p 'test_*.py' -v
& '.\Tools\tests\publish-card-content.tests.ps1'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Python crawler/pipeline tests use fake external commands and temporary sources; publisher tests use fake `gh` and public downloads. Unity backend tests use local loopback/cache fixtures. Public catalog cases remain opt-in. No real option 4/5, official-site crawl, release content build, or GitHub release is part of this verification.

Fresh results below are from this migration verification. Older sections retain historical evidence and their original totals. The historical fault-matrix expectation that interrupted temporary downloads are removed is superseded by deterministic resumable `.part` retention.

| Check | Fresh result | Evidence |
| --- | --- | --- |
| Complete Python UAData suite | 111 passed, 0 failures/errors | `Logs/task7-python-tests-unsandboxed.log`; includes the Windows PowerShell 5.1 reduced-v2 payload case |
| Fake PowerShell publisher suite | Script passed, exit 0; no per-case counter emitted | `Logs/task7-publisher-tests-unsandboxed.log`; fake `gh` and public downloader only |
| CardContent EditMode | 336 total, 336 passed, 0 failed/skipped | `TestResults-EditMode.xml`, `Logs/UnityTests-EditMode-20261018T232850017Z.log`; runner exit 0 |
| CardContent PlayMode | 49 total, 44 passed, 2 failed, 3 skipped | `TestResults-PlayMode.xml`, `Logs/UnityTests-PlayMode-20261018T233054207Z.log`; runner exit 1 |
| Extra fake option-4 harness | 4 scenarios passed, exit 0 | `Logs/task7-fake-option4-harness.log`; [self-contained reproduction command below](#reproduce-the-fake-option-4-scenarios) |

The PlayMode failures are unchanged from the Task 6 baseline (`Logs/UnityTests-PlayMode-20261018T232103480Z.log`): `CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(Ready)` and `(ReadyWithOldVersion)` expect `UA Network Bootstrap` but observe `UA Main Menu`. No UI/scene correction was made. The backend fixture passes 14/14, and EditMode resume cases pass 25/25. The three public-catalog integration cases are skipped because `FYP_CARD_CONTENT_PUBLIC_WINDOWS_CATALOG` is unset. The complete PlayMode suite is therefore not green, with no new failure relative to that baseline.

The additional harness runs the actual Python orchestration, baseline acquisition, receipt/resume logic, and local Python manifest validator against temporary files. It intercepts every external command, uses a fake builder/publisher, and forbids real subprocess creation. Its build-mode events model the C# dispatch; the EditMode suite separately verifies the production full-build/content-update selection.

| Fake option-4 scenario | Asserted result |
| --- | --- |
| Schema-v1 `STEIN_GATE` predecessor | Acquired 2 manifests; fake full build for both platforms; reduced v2 payload has 2 current and 2 inherited bundles; real local validation passes |
| Schema-v2 predecessor | Acquired 2 manifests plus 2 state files; fake `BuildContentUpdate` for both platforms; reduced payload has 2 current and 4 inherited bundles, preserving exact inherited URLs; real local validation passes |
| Cancel at confirmation, both lineages | Zero publisher calls; validated receipt, baseline hashes, and payload remain resumable |
| Exact `PUBLISH` on resume, both lineages | One fake publisher call per candidate; no recrawl/rebuild/baseline download; local receipt and baseline removed, payload retained |

Initial sandbox attempts were environmental failures, not the final results: Python temporary-directory access was denied and Unity licensing IPC timed out. The PowerShell suite also required the explicit `FYP_PYTHON` above instead of the default launcher. Successful reruns used that Codex Python and normal temporary-directory/Unity license access outside the sandbox.

For read-only diagnosis, list interrupted downloads and inspect the bundle owners in the installed manifest:

```powershell
Get-ChildItem -LiteralPath 'D:\FYP\Cards\staging' -Filter '*.part' -File -ErrorAction SilentlyContinue | Select-Object Name, Length, LastWriteTime
$manifest = Get-Content -LiteralPath 'D:\FYP\Cards\active-manifest.json' -Raw | ConvertFrom-Json
$manifest | Select-Object SchemaVersion, ContentVersion, PreviousContentVersion, TotalBytes
$manifest.Bundles | Select-Object Name, SizeBytes, @{Name='OwnerTag'; Expression={ ($_.Url -split '/releases/download/')[1].Split('/')[0] }}, Url
```

Keep `D:\FYP\Cards` intact. An inherited bundle owner tag can be older than the installed `ContentVersion`.

The next manual entry point, after a new explicit release request and tag, is:

```powershell
python Assets/Resources/UA-Cards/download_images.py
```

### Reproduce the fake option-4 scenarios

This complete command is stored in this tracked document. From a fresh checkout at this commit or later, run it from the repository root using the Codex Python path shown below (or set that assignment to its installed location). It requires only Python's standard library and the tracked test fixture/validator. All sources and payloads live in a temporary directory; every external command is intercepted, and real subprocess execution is forbidden. Expected output is JSON with `result: PASS`, `scenarios: 4`, the two build-mode traces, and cancellation/resume assertions. The fake build models the C# dispatch; it does not run Unity or measure live migration traffic.

```powershell
$env:FYP_PYTHON = 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'
$taskHarness = @'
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
'@
& $env:FYP_PYTHON -c $taskHarness
if ($LASTEXITCODE -ne 0) { throw 'Fake option-4 verification failed.' }
```

## Source recovery and public catalog

The legacy source count is 9,438 PNG plus 9,438 `.png.meta` files, not the
planned 9,439. The public `cards-v2026.08.24.1` recovery package has 110 ZIPs
and a schema-v2 index for all 9,438 PNG/.meta pairs (1.699 GiB). Restricted
restore compared 18,876 files with zero missing/extra files, SHA-256
mismatches, or GUID mismatches; `Logs/task10-migration-restore-green.xml` is
25 passed, 0 failed. This verifies the published source-recovery archive
separately from the player-facing catalog assets.

`Logs/task10-public-catalog-playmode.xml` is 2 passed, 0 failed. An anonymous
public Windows catalog supplied a real Sprite address, its HTTP catalog bytes
were hash-verified and stored as `da12c67dff61f8d5973eb6ad3afff8ef.json`, and
a new backend reloaded them with `file:` and `networkCalls=0`. The actual
catalog address is `images/EX01BT_HTR-1-030C★` (and `images/...` generally),
not the requested `cards/...` contract. Consumers must use `images/...` unless
a separately verified release changes the contract.

## Player audits

| Target | Result | Evidence |
| --- | --- | --- |
| Windows development player | Passed | `Build/CardContentVerification/Windows/CardContentVerification.exe` exists. `Reports/windows-build-audit.json` has `BuildResult: Succeeded`, `ForbiddenEntries: []`. |
| Android development player | Passed | `Build/CardContentVerification/Android/CardContentVerification.apk` exists (74,486,093 bytes; SHA-256 `258B2C76665C76E0B754F148B016EEB0956EBED7923FFEB4F3F56EC33D4B574D`). `Reports/android-build-audit.json` has `BuildResult: Succeeded`, `TotalErrors: 0`, and `ForbiddenEntries: []`. |

Both player audits contain no legacy `UA-Cards/images`, ignored
`RemoteContent/UA-Cards/images`, or local `cards-*.bundle` path.

Android initially stopped at generated Gradle `build.gradle` line 6 because it
could not resolve plugin marker
`com.android.application:com.android.application.gradle.plugin:8.10.0` from
Plugin Portal, Google, or Maven Central. Generated settings correctly include
`google()`; there were no offline/proxy environment flags or user Gradle
override. The authorized direct bundled-Gradle retries
(`Logs/task10-android-gradle-diagnosis.log` and
`Logs/task10-android-gradle-debug.log`) made HTTPS GET attempts to all three
repositories, then each connection ended during TLS handshake before an HTTP
response or cache write. The bundled JDK received a `*.google.com` certificate
issued by `Norton Web/Mail Shield Root`, which was absent from its `cacerts`; a
read-only bundled-JDK HTTPS request failed with `SSLHandshakeException: PKIX
path building failed`.

The only authorized remediation was a child-process-scoped temporary
truststore at
`C:\\Users\\Inori\\AppData\\Local\\Temp\\FYP-UnityAndroidTrust-9a5064e46d8040a99e6e92721ac8e04e\\cacerts`.
It was a copy of Unity's original truststore with the public, no-private-key
certificate `CN=Norton Web/Mail Shield Root, O=Norton Web/Mail Shield,
OU=generated by Norton Antivirus for SSL/TLS scanning` imported under alias
`fyp-norton-web-mail-shield-root` (thumbprint
`9D5BD3200592E159E9E3E12ADF64034CB3FF0AB6`, valid 2010-01-01 through
2040-01-01). The root was found identically in `CurrentUser\\Root` and
`LocalMachine\\Root`; neither Windows certificate store nor Unity's original
`cacerts` was changed. With `JAVA_TOOL_OPTIONS` limited to the Unity child,
Gradle successfully resolved AGP 8.10.0 and its dependencies
(`Logs/task10-android-gradle-truststore-resolution.log`).

The first Unity rerun then exposed a separately corrupted Android SDK platform:
`android-35/android.jar` reported `zip END header not found`. After replacing
that platform with a verified copy, the final Unity command still stripped
`JAVA_TOOL_OPTIONS`, while `GRADLE_OPTS` did not reach the Gradle daemon. Using
`JDK_JAVA_OPTIONS` did reach the daemon but makes the Java launcher emit a
standard-error notice, which Android's CMake task treated as a failure.

The final verification therefore used a temporary copy of Unity's JDK with the
temporary truststore as its `lib/security/cacerts`, selected only for the
batch-process build via `AndroidExternalToolsSettings.jdkRootPath`; the prior
editor setting was restored in `finally`. The original Unity JDK, Windows
certificate stores, project configuration, and committed source remained
unchanged. The Gradle cache used its normal short path, avoiding the Windows
260-character path limit. `Logs/task10-android-player-custom-jdk-short-cache.log`
records the temporary JDK path, `Card content player verification passed for
Android`, and a successful batch-mode exit. The final audit is the authoritative
Android player result above.

## Automated fault matrix

These are automated tests, not manual player/device observations.

| Scenario | Actual automated result | Expected state/recovery | Evidence |
| --- | --- | --- | --- |
| First install offline | Manifest failure is a first-install failure and clears invalid snapshot | Never claim ready without valid installed content | `first install manifest fails`, `task10-fault-coordinator-editmode.xml` |
| Download cancellation / simulated kill | Slow request returns `Cancelled`; temp files removed | Retryable cleanup; no stale transaction | `StageBundleAsync_AbortsSlowRequestOnCancellationAndCleansTemp`, `task10-fault-backend-playmode.xml` |
| Bundle 404 | `NetworkFailure`; temp files removed | Retryable network failure | `StageBundleAsync_ReportsNetworkFailureFor404AndCleansTemp`, backend log/XML |
| Wrong size/SHA/hash | `IntegrityFailure` for malformed records; no temp file | Reject and do not cache untrusted bundle | `StageBundleAsync_ReportsIntegrityFailureForWrongSizeShaOrHash`, backend log/XML |
| Update failure with old cache | Old version used only after complete old catalog loaded | Existing complete content stays ready | old-install/fallback cases, coordinator log/XML |
| Mobile-data consent | Carrier data enters consent state | Wait for consent before download | `carrier data awaits consent`, coordinator log/XML |
| Insufficient space | `InsufficientSpace`; old complete version retained | No eviction of ready old version | space/headroom cases, coordinator log/XML |
| Cleared/invalid cache | Orphaned, mismatched, and incomplete snapshots cleared | Do not offer invalid fallback | snapshot-clearing cases, coordinator log/XML |

Fresh focused results: `task10-fault-coordinator-editmode.xml` 32/32;
`task10-fault-backend-playmode.xml` 9/9;
`task10-player-verifier-final.xml` 1/1; all have zero failures.

## Final regression status

The full PlayMode run completed with 275 passed, 0 failed, and 2 ignored
tests (277 total). `Logs/final-playmode.xml` is the copied result artifact;
the original run wrote `TestResults-PlayMode.xml` because the UA build
verifier requires that fixed path. It includes 21 passed
`EverySupportedCommandRoundTrips` cases, which is the verifier's required
fresh network-command evidence.

The full EditMode run executed 529 tests and has 528 passed and 1 failed in
`Logs/final-editmode.xml`. The remaining failure is
`FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates`,
outside the card-content assemblies. At 1920x1080 the test's no-overlap
calculation raises the player rows by 190 pixels, but later in the same test
it requires the restored rows position to be exactly zero. This pre-existing
UA layout-contract conflict must be resolved before Task 10 can claim the
planned zero-failure full regression.

## Manual scenarios not performed

No physical Android-device/player run was performed: no live offline first
launch, process kill during a real download, mobile-data confirmation, disk
exhaustion, or user cache clear. The APK is now available for those manual
scenarios, which must be recorded separately.
