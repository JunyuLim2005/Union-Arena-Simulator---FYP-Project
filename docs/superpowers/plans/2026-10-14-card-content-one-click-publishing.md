# Card Content One-Click Publishing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Extend the current identity-safe `download_images.py` framework into a local interactive workflow that crawls all official cards, updates aligned cloud/unity catalogs and RemoteContent images, packages the unity catalog as Addressable data, builds both supported platforms, and publishes only after exact `PUBLISH` confirmation.

**Architecture:** Keep `download_images.py` as the single operator entry point and preserve its current `card_identity` synchronization, pair validation, and atomic replacement path. Add transactional source-image/data synchronization and a tag-scoped phase receipt around the existing Unity publisher and PowerShell release publisher. Add one fixed Addressable `TextAsset` address and let the persistent Card Content runtime owner expose its validated JSON to `UACardDatabase` before the main scene loads.

**Tech Stack:** Python 3 standard library plus the repository's existing `requests`/BeautifulSoup dependencies, `unittest`, Unity 6000.3.9f1, C#, Addressables 2.7.6, Newtonsoft.Json, NUnit/Unity Test Framework, PowerShell, GitHub CLI.

## Global Constraints

- Build on the current `download_images.py`, `card_identity.py`, `ua-crawler.py`, and existing tests; do not replace the identity-resolution system with a second implementation.
- Update images, card metadata, and effect text only; do not generate executable battle rules from effect text.
- Keep the strict schema-1 release manifest unchanged.
- Never reuse, overwrite, rename, or delete an existing successful card-content tag.
- Require exact uppercase `PUBLISH` after local validation and before release creation.
- Never store a GitHub token; use the independently authenticated `gh` session.
- Never run `git reset`, `git clean`, commit, push, merge, or history rewrite from the publishing workflow.
- Allow unrelated dirty files, but reject unrecognized changes to controlled card-data/Addressables paths.
- Never automatically delete old cards, images, or `.meta` files merely because one crawl omitted them.
- Automated tests must use fake HTTP, fake Unity, fake PowerShell, fake `gh`, and temporary directories; they must never contact the official site or GitHub.
- Preserve existing unrelated working-tree changes, including `.plastic`, `.superpowers`, `BuildStaging`, fonts, scenes, generated test results, and Addressables `link.xml` artifacts.

## File structure

**Python authoring and orchestration**

- Modify `Assets/Resources/UA-Cards/ua-crawler.py`: crawl every returned title and preserve its existing all-or-nothing output contract.
- Modify `Assets/Resources/UA-Cards/download_images.py`: retain the current identity-safe catalog functions and add retained-record merging, incremental/full image planning, source transaction, phase receipt, preflight, Unity invocation, validation, confirmation, and publication.
- Modify `Assets/Resources/UA-Cards/card_identity.py`: deepen the existing atomic replacement helper only where the multi-file source transaction needs reusable rollback behavior; keep all current public functions compatible.
- Modify `Tests/UAData/test_ua_crawler.py`: prove first-title inclusion and failure atomicity.
- Modify `Tests/UAData/test_download_images.py`: cover catalog retention, image modes, transaction rollback, receipt/preflight, and orchestration short-circuiting.
- Modify `.gitignore`: ignore the generated RemoteContent data mirror and local phase receipts without broadening ignores beyond generated card content.

**Unity editor publishing**

- Modify `Assets/CardContent/Editor/CardContentNaming.cs`: add the fixed data source, group, address, and label constants.
- Modify `Assets/CardContent/Editor/CardContentGroupConfigurator.cs`: validate the mirror and configure the `cards-data` remote group alongside image groups.
- Modify `Assets/CardContent/Editor/CardIdentityPublishGate.cs`: require byte-identical Resources and RemoteContent unity catalogs before Addressables mutation/build.
- Modify `Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs`: test deterministic data entry creation and pre-mutation rejection.
- Modify `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`: test missing/mismatched mirror rejection before build.

**Unity runtime data selection**

- Create `Assets/CardContent/Runtime/Data/CardContentData.cs` and `.meta`: validate and expose the active JSON through one public read interface.
- Create `Assets/CardContent/Runtime/Data/AddressableCardDataLoader.cs` and `.meta`: locate and load `data/ua_cards_unity` as `TextAsset`, distinguishing legacy absence from load failure.
- Modify `Assets/CardContent/Runtime/Backend/ICardContentBackend.cs`: add the data-load result/status contract.
- Modify `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`: delegate active-catalog data loading to the Addressables loader.
- Modify `Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs`: validate data before Ready and restore the old catalog/data pair after a failed update.
- Modify `Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs`: clear the process-wide active JSON when the owner lifetime ends.
- Modify `Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs`: queue card-data results for coordinator tests.
- Modify `Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`: cover new, old, malformed, missing, and rollback cases.
- Modify `Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs`: test handle success/failure/release without network access.
- Modify `Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs`: prefer prepared remote JSON and retain Resources fallback.
- Modify `Assets/CardContent/Tests/PlayMode/LegacyCardUiMigrationTests.cs`: verify remote metadata/effect text reaches the existing database type and legacy fallback still works.

**Documentation**

- Modify `docs/card-content-publishing.md`: document menu commands 4/5, resume behavior, generated data address, and safe publication.
- Modify `Build.md`: update the runtime data flow and operational workflow.

---

### Task 1: Crawl every official title transactionally

**Files:**
- Modify: `Assets/Resources/UA-Cards/ua-crawler.py:12-17,77-87,527-597`
- Modify: `Tests/UAData/test_ua_crawler.py:49-213`

**Interfaces:**
- Consumes: existing `get_title_options(session)`, `get_card_links(session, title)`, `parse_card(detail_soup, series_name)`, and `crawl_ua_cards(output_path, session=None, sleep_func=time.sleep)`.
- Produces: `crawl_ua_cards(...) -> list[dict]` that visits every title in the exact returned order and writes once only after complete success; `main(argv) -> int` remains unchanged.

- [ ] **Step 1: Strengthen the successful-crawl test so a title before Code Geass must be included**

Replace the two-title fixture with a three-title fixture and assert all three list calls:

```python
self.titles = [
    {"value": "before", "name": "Early title"},
    {"value": "first", "name": "コードギアス 反逆のルルーシュ"},
    {"value": "second", "name": "ヱヴァンゲリヲン新劇場版"},
]

links = {
    "before": ["before-detail"],
    "first": ["first-detail"],
    "second": ["second-detail"],
}
cards = {
    "before-detail": {"CardId": "MM/TEST-0", "ImageUrl": "https://x/0"},
    "first-detail": {"CardId": "ZZ/TEST-2", "ImageUrl": "https://x/2"},
    "second-detail": {"CardId": "AA/TEST-1", "ImageUrl": "https://x/1"},
}

self.assertEqual(
    [call.args[1]["value"] for call in get_links.call_args_list],
    ["before", "first", "second"],
)
self.assertEqual(
    [card["CardId"] for card in result],
    ["AA/TEST-1", "MM/TEST-0", "ZZ/TEST-2"],
)
```

- [ ] **Step 2: Run the crawler test and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_ua_crawler.UaCrawlerTransactionTests.test_success_writes_once_after_all_titles_and_returns_sorted_cards -v
```

Expected: FAIL because `find_start_index()` skips `Early title`.

- [ ] **Step 3: Remove the fixed-title slice and iterate the complete title list**

Delete `START_TITLE` and `find_start_index()`. Change the production loop to:

```python
cards = []
for title in title_options:
    print("\n========================================")
    print(f"【开始抓取系列】{title['name']}")
    print("========================================")
    try:
        card_links = get_card_links(active_session, title)
    except Exception as error:
        raise RuntimeError(
            f"{title['value']} card list failed: {error}"
        ) from error
```

Keep the existing temporary output, round-trip validation, `os.replace`, nonzero CLI status, and `finally` cleanup unchanged.

- [ ] **Step 4: Run the complete crawler suite**

Run:

```powershell
python -m unittest Tests.UAData.test_ua_crawler -v
```

Expected: all tests PASS; no network access occurs.

- [ ] **Step 5: Commit the crawler change**

```powershell
git add -- 'Assets/Resources/UA-Cards/ua-crawler.py' 'Tests/UAData/test_ua_crawler.py'
git commit -m "fix: crawl every union arena title"
```

---

### Task 2: Extend the identity-safe catalog framework with retained records and transactional RemoteContent synchronization

**Files:**
- Modify: `Assets/Resources/UA-Cards/download_images.py:18-49,199-369`
- Modify: `Assets/Resources/UA-Cards/card_identity.py:514-588`
- Modify: `Tests/UAData/test_download_images.py:221-410`
- Modify: `.gitignore:78-81`

**Interfaces:**
- Consumes: current `select_preferred_cards(cards)`, `synchronize_cards(cards, resolutions)`, `validate_catalog_pair(cloud, unity, resolutions)`, and `replace_catalog_pair_atomically(...)`.
- Produces: `merge_retained_cards(crawled_cards, previous_cards) -> tuple[list[dict], list[str]]`; `plan_image_updates(previous_cards, current_cards, image_root, full_verify=False) -> list[ImageUpdate]`; `stage_image_updates(updates, staging_root, session) -> list[StagedImage]`; `commit_source_transaction(cloud_cards, unity_cards, staged_images, ...) -> SourceUpdateReport`.

- [ ] **Step 1: Add failing tests for retained records and identity synchronization**

Add tests that use realistic full CardIds accepted by `card_identity`:

```python
def test_merge_updates_crawled_records_and_retains_omitted_old_cards(self):
    old = [
        sample_card("UA01BT/TST-1-001C", Name="Old"),
        sample_card("UA01BT/TST-1-002C", Name="Retained"),
    ]
    crawled = [
        sample_card("UA01BT/TST-1-001C", Name="New"),
        sample_card("UA01BT/TST-1-003C", Name="Added"),
    ]

    merged, retained = self.downloader.merge_retained_cards(crawled, old)

    self.assertEqual(
        [card["CardId"] for card in merged],
        [
            "UA01BT/TST-1-001C",
            "UA01BT/TST-1-002C",
            "UA01BT/TST-1-003C",
        ],
    )
    self.assertEqual(merged[0]["Name"], "New")
    self.assertEqual(retained, ["UA01BT/TST-1-002C"])
```

Also assert that duplicate full CardIds fail before merging and that the merged list is passed through the existing resolution/synchronization path rather than bypassing it.

- [ ] **Step 2: Add failing tests for incremental and full image plans**

Use a temporary RemoteContent directory and assert exact reasons:

```python
updates = self.downloader.plan_image_updates(
    previous_cards=old_cards,
    current_cards=new_cards,
    image_root=image_root,
    full_verify=False,
)
self.assertEqual(
    [(item.card_id, item.reason) for item in updates],
    [
        ("UA01BT/TST-1-002C", "new-card"),
        ("UA01BT/TST-1-003C", "url-changed"),
        ("UA01BT/TST-1-004C", "missing-or-invalid"),
    ],
)

full = self.downloader.plan_image_updates(
    old_cards,
    new_cards,
    image_root,
    full_verify=True,
)
self.assertEqual(
    [item.card_id for item in full],
    [card["CardId"] for card in new_cards],
)
```

The test must also prove that an omitted-but-retained card remains in the merged catalog without scheduling deletion.

- [ ] **Step 3: Add a failing rollback test for the complete source transaction**

Prepare old cloud/unity/mirror/image bytes, force the final image replacement to raise `OSError`, and assert every target is byte-identical to its original state and a newly introduced target does not exist:

```python
with mock.patch.object(
    self.downloader.os,
    "replace",
    side_effect=replace_then_fail_on_last_target,
):
    with self.assertRaises(OSError):
        self.downloader.commit_source_transaction(
            cloud_cards,
            unity_cards,
            staged_images,
            cloud_path=cloud_path,
            unity_path=unity_path,
            mirror_path=mirror_path,
        )

self.assertEqual(cloud_path.read_bytes(), old_cloud)
self.assertEqual(unity_path.read_bytes(), old_unity)
self.assertEqual(mirror_path.read_bytes(), old_mirror)
self.assertEqual(existing_image.read_bytes(), old_image)
self.assertFalse(new_image.exists())
```

- [ ] **Step 4: Run the new downloader tests and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_download_images.DownloaderFlowTests -v
```

Expected: FAIL because the merge, image plan, staging records, and source transaction do not exist.

- [ ] **Step 5: Implement retained-record merge without bypassing current identity rules**

Add immutable copies and deterministic sort order:

```python
def merge_retained_cards(crawled_cards, previous_cards):
    current = {
        card["CardId"]: copy.deepcopy(card)
        for card in select_preferred_cards(crawled_cards)
    }
    previous = {
        card["CardId"]: copy.deepcopy(card)
        for card in select_preferred_cards(previous_cards)
    }
    retained = sorted(set(previous) - set(current))
    merged = {**previous, **current}
    return [merged[card_id] for card_id in sorted(merged)], retained
```

Change `build_catalog_pair` to merge first and then call the existing identity-resolution system:

```python
def build_catalog_pair(
    crawled_cards,
    resolutions_path=RESOLUTIONS_FILE,
    previous_cards=None,
):
    merged, retained = merge_retained_cards(
        crawled_cards,
        previous_cards or [],
    )
    resolutions = load_resolutions(resolutions_path)
    cloud_cards = synchronize_cards(merged, resolutions)
    unity_cards = _unity_catalog(cloud_cards)
    validate_catalog_pair(cloud_cards, unity_cards, resolutions)
    return cloud_cards, unity_cards, retained
```

Update callers/tests that currently unpack two values.

- [ ] **Step 6: Implement image update planning and temporary staging**

Add fixed project paths using `pathlib.Path` and small immutable records:

```python
from dataclasses import dataclass
from pathlib import Path

PROJECT_ROOT = Path(__file__).resolve().parents[3]
REMOTE_IMAGE_DIRECTORY = (
    PROJECT_ROOT / "Assets" / "RemoteContent" / "UA-Cards" / "images"
)
REMOTE_DATA_FILE = (
    PROJECT_ROOT / "Assets" / "RemoteContent" / "UA-Cards" /
    "data" / "ua_cards_unity.json"
)

@dataclass(frozen=True)
class ImageUpdate:
    card_id: str
    image_url: str
    target_path: Path
    reason: str

@dataclass(frozen=True)
class StagedImage:
    update: ImageUpdate
    staged_path: Path
    sha256: str
```

`plan_image_updates` must compare the previous URL by CardId, require valid HTTP(S), use `make_safe_filename`, schedule every card in full mode, and otherwise schedule only new, URL-changed, or invalid/missing targets. `stage_image_updates` must download only into its supplied staging root, validate headers, compute SHA-256, and leave canonical targets untouched. In full mode, equal staged/target hashes are reported unchanged and excluded from replacement.

- [ ] **Step 7: Deepen atomic replacement and commit the full source transaction**

Extract the current backup/replace/rollback loop in `card_identity.py` into a compatible helper:

```python
def replace_files_atomically(replacements):
    """Replace {target_path: prepared_path}; restore every target on failure."""
    backups = {}
    replaced = []
    try:
        for target, prepared in replacements.items():
            target = Path(target)
            prepared = Path(prepared)
            if target.exists():
                backup = _temporary_path(target, ".backup")
                shutil.copyfile(target, backup)
                backups[target] = backup
            os.replace(prepared, target)
            replaced.append(target)
    except Exception:
        for target in reversed(replaced):
            backup = backups.get(target)
            if backup is None:
                target.unlink(missing_ok=True)
            else:
                os.replace(backup, target)
        raise
    finally:
        for backup in backups.values():
            backup.unlink(missing_ok=True)
```

Keep `replace_catalog_pair_atomically(...)` as the public compatibility wrapper used by existing callers/tests. `commit_source_transaction` must prepare strict JSON files, verify the RemoteContent mirror bytes exactly equal the unity JSON bytes, combine changed image targets into the same ordered replacement map, invoke `replace_files_atomically`, and return counts for new/changed/unchanged/retained records. It must never include `.meta` in the replacement map.

- [ ] **Step 8: Ignore only generated RemoteContent data and run receipts**

Append:

```gitignore
/Assets/RemoteContent/UA-Cards/data/
/CardContentPublish/.runs/
```

Do not change the existing image/ServerData/publish-output ignore rules.

- [ ] **Step 9: Run all Python data tests**

Run:

```powershell
python -m unittest Tests.UAData.test_card_identity Tests.UAData.test_ua_crawler Tests.UAData.test_download_images -v
```

Expected: all tests PASS with no network calls and no production JSON/image changes.

- [ ] **Step 10: Commit the source transaction**

```powershell
git add -- '.gitignore' 'Assets/Resources/UA-Cards/card_identity.py' 'Assets/Resources/UA-Cards/download_images.py' 'Tests/UAData/test_download_images.py'
git commit -m "feat: stage card catalogs and images transactionally"
```

---

### Task 3: Add resumable local build and confirmed publication orchestration

**Files:**
- Modify: `Assets/Resources/UA-Cards/download_images.py:372-end`
- Modify: `Tests/UAData/test_download_images.py`

**Interfaces:**
- Consumes: Task 1 crawler CLI; Task 2 source transaction; `FYP.CardContent.Editor.CardContentPublisher.BuildAll`; `Tools/publish-card-content.ps1`.
- Produces: `run_publish_pipeline(tag, full_image_verification=False, *, command_runner=subprocess.run, input_func=input) -> PublishReport`; menu commands `4` and `5`; tag-scoped `CardContentPublish/.runs/<tag>.json` receipts.

- [ ] **Step 1: Add failing orchestration tests with a recording command runner**

Add a fake that records argument arrays and returns controlled exit codes:

```python
class RecordingRunner:
    def __init__(self, outcomes=None):
        self.calls = []
        self.outcomes = list(outcomes or [])

    def __call__(self, arguments, **kwargs):
        self.calls.append((list(arguments), kwargs))
        return self.outcomes.pop(0) if self.outcomes else subprocess.CompletedProcess(
            arguments, 0, "", ""
        )
```

Cover these exact sequences:

- crawler nonzero: no source commit, Unity, validation, confirmation, or publish;
- Unity nonzero: no validation, confirmation, or publish;
- ValidateOnly nonzero: no confirmation or publish;
- confirmation `publish`, empty input, or whitespace: no real publish;
- confirmation exact `PUBLISH`: exactly one publish command after one ValidateOnly command;
- existing remote tag: stop before crawl;
- unrelated dirty path: allowed;
- controlled dirty path without a matching receipt: rejected;
- matching `source-synced` receipt: skip crawl/source update and continue at Unity;
- matching `built` receipt: skip crawl/source/Unity and rerun ValidateOnly;
- receipt hash mismatch: reject rather than resume.

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_download_images.PublishPipelineTests -v
```

Expected: FAIL because pipeline, receipt, preflight, and menu commands do not exist.

- [ ] **Step 3: Implement strict tag, tool, remote-release, and dirty-state preflight**

Add:

```python
SAFE_TAG = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
REPOSITORY = "JunyuLim2005/FYP-CardContent"
RUN_RECEIPT_ROOT = PROJECT_ROOT / "CardContentPublish" / ".runs"

def validate_tag(tag):
    if not SAFE_TAG.fullmatch(tag or ""):
        raise ValueError("Tag must match the immutable release tag contract.")

def receipt_path(tag):
    return RUN_RECEIPT_ROOT / f"{tag}.json"
```

Preflight must require `FYP_UNITY_EDITOR`, the Unity executable, publish script, `gh auth status`, and a confirmed remote HTTP 404 for `gh api repos/JunyuLim2005/FYP-CardContent/releases/tags/<tag>`. A 200 means the tag exists; authentication/network/other HTTP failures stop. Use argument arrays with `shell=False`; never build a command string.

Use `git status --porcelain -- <controlled paths>` for the two production JSON files and `Assets/AddressableAssetsData`. If output is nonempty, permit it only when a same-tag receipt records the current SHA-256 or `<missing>` value of every controlled path. Do not inspect or modify unrelated paths.

- [ ] **Step 4: Implement phase receipts and exact resume**

Receipt JSON must contain exact keys:

```json
{
  "SchemaVersion": 1,
  "Tag": "cards-v2026.10.14.1",
  "Phase": "source-synced",
  "ControlledHashes": {},
  "PublishRootHashes": {}
}
```

Allowed phases are `source-synced`, `built`, and `validated`. Write via a sibling temporary file plus `os.replace`. After source sync, hash both production JSON files, the RemoteContent mirror, every synchronized image target, and current Addressables controlled files. After BuildAll, hash every file under the exact tag publish root and update phase to `built`. After ValidateOnly, update to `validated`. Remove only this receipt after the existing publish script completes public verification successfully.

Resume never replays an earlier phase. A receipt with unknown fields, wrong schema/tag/phase, unsafe paths, missing expected files, extra publish files, or hash mismatch fails closed.

- [ ] **Step 5: Implement subprocess commands and short-circuiting**

Build exact argument arrays:

```python
crawler_command = [
    sys.executable,
    str(SCRIPT_DIRECTORY_PATH / "ua-crawler.py"),
    "--output",
    str(crawl_output),
]

unity_command = [
    unity_executable,
    "-batchmode",
    "-quit",
    "-projectPath",
    str(PROJECT_ROOT),
    "-executeMethod",
    "FYP.CardContent.Editor.CardContentPublisher.BuildAll",
    "-cardContentTag",
    tag,
    "-logFile",
    str(PROJECT_ROOT / "Logs" / f"card-content-{tag}.log"),
]

validation_command = [
    powershell_executable,
    "-NoProfile",
    "-ExecutionPolicy",
    "Bypass",
    "-File",
    str(PROJECT_ROOT / "Tools" / "publish-card-content.ps1"),
    "-Tag",
    tag,
    "-Repository",
    REPOSITORY,
    "-PublishRoot",
    str(PROJECT_ROOT / "CardContentPublish" / tag),
    "-ValidateOnly",
]
publish_command = validation_command[:-1]
```

Every command runs with `check=False`, captured output, explicit project working directory, and no shell. Raise a phase-specific exception immediately on nonzero exit. Never call `input_func` before ValidateOnly succeeds.

- [ ] **Step 6: Add exact confirmation, summary, and menu commands**

Print counts from Task 2 plus Windows/Android payload validation and tag. Confirm only with:

```python
confirmation = input_func(
    "Type uppercase PUBLISH to create the immutable GitHub Release: "
)
if confirmation != "PUBLISH":
    print("Publication cancelled; validated local payload retained.")
    return report.with_publication(False)
```

Update the menu and prompt:

```text
[4] Complete crawl, sync, build, and publish
[5] Full image verification, then build and publish
Select an option (1 / 2 / 3 / 4 / 5):
```

Option 4 calls `run_publish_pipeline(tag, False)`; option 5 calls `run_publish_pipeline(tag, True)`. Existing options 1–3 retain their behavior except `run_all()` must stop if `download_images()` returns `False`.

- [ ] **Step 7: Run all Python and fake PowerShell publisher tests**

Run:

```powershell
python -m unittest Tests.UAData.test_card_identity Tests.UAData.test_ua_crawler Tests.UAData.test_download_images -v
& '.\Tools\tests\publish-card-content.tests.ps1'
```

Expected: all Python tests PASS; PowerShell output ends with its success message; no real GitHub Release exists or is created.

- [ ] **Step 8: Commit the interactive orchestrator**

```powershell
git add -- 'Assets/Resources/UA-Cards/download_images.py' 'Tests/UAData/test_download_images.py'
git commit -m "feat: orchestrate confirmed card content releases"
```

---

### Task 4: Package the unity catalog as one remote Addressable data asset

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentNaming.cs`
- Modify: `Assets/CardContent/Editor/CardContentGroupConfigurator.cs`
- Modify: `Assets/CardContent/Editor/CardIdentityPublishGate.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`

**Interfaces:**
- Consumes: byte-identical `Assets/Resources/UA-Cards/ua_cards_unity.json` and `Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json` produced by Task 2.
- Produces: remote group `cards-data`, address `data/ua_cards_unity`, label `ua-card-data`; `CardContentGroupConfigurator.Configure(settings, imageRoot, jsonPath, dataPath)`.

- [ ] **Step 1: Add failing constants and group-configuration tests**

Assert:

```csharp
Assert.That(CardContentNaming.DataSourcePath,
    Is.EqualTo("Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json"));
Assert.That(CardContentNaming.DataAddress, Is.EqualTo("data/ua_cards_unity"));
Assert.That(CardContentNaming.DataGroup, Is.EqualTo("cards-data"));
Assert.That(CardContentNaming.DataLabel, Is.EqualTo("ua-card-data"));
```

Create a temporary mirror containing the exact JSON bytes, call the four-argument configurator, and assert its entry address, group, label, `PackTogether`, `Remote.BuildPath`, and `Remote.LoadPath`. Run configuration twice and assert serialized settings are unchanged the second time.

- [ ] **Step 2: Add failing pre-mutation mirror tests**

For missing and byte-different mirrors, snapshot all serialized Addressables assets, call configure/publish validation, and assert:

```csharp
Assert.That(action, Throws.InvalidOperationException.With.Message.Contains(
    "Remote card data mirror"));
AssertSerializedAssetsEqual(before, SnapshotSerializedAssets());
```

- [ ] **Step 3: Run focused EditMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: new constants/configuration/mirror tests FAIL.

- [ ] **Step 4: Add fixed data naming constants**

Add:

```csharp
public const string DataSourcePath =
    "Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json";
public const string DataAddress = "data/ua_cards_unity";
public const string DataGroup = "cards-data";
public const string DataLabel = "ua-card-data";
```

- [ ] **Step 5: Validate the mirror before any Addressables mutation**

Add a four-argument configuration interface and keep the three-argument overload for existing callers:

```csharp
public static void Configure(
    AddressableAssetSettings settings,
    string sourceRoot,
    string jsonPath)
{
    Configure(settings, sourceRoot, jsonPath,
        CardContentNaming.DataSourcePath);
}

internal static void Configure(
    AddressableAssetSettings settings,
    string sourceRoot,
    string jsonPath,
    string dataPath)
{
    ValidateDataMirror(jsonPath, dataPath);
    PlannedAsset[] plan = BuildAndValidatePlan(
        settings, sourceRoot, jsonPath);
    // Existing image mutation follows only after both validations.
    ConfigureDataEntry(settings, dataPath);
    AssetDatabase.SaveAssets();
}
```

`ValidateDataMirror` must require both files, compare exact bytes with `SequenceEqual`, and reject an empty JSON array. Extend `CardIdentityPublishGate.ValidateProductionCatalogs` with the same exact-byte precondition before it starts Python.

- [ ] **Step 6: Configure the fixed data entry idempotently**

Use `AssetDatabase.AssetPathToGUID(dataPath)`, create/find `cards-data`, apply the existing `ConfigureRemoteSchema`, set `entry.address = DataAddress`, and apply `DataLabel`. Do not derive the data group from a filename prefix and do not include it in `ua-card-images`.

- [ ] **Step 7: Run the complete Card Content EditMode suite**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: all tests PASS with zero failures.

- [ ] **Step 8: Commit the Addressable data group**

```powershell
git add -- 'Assets/CardContent/Editor/CardContentNaming.cs' 'Assets/CardContent/Editor/CardContentGroupConfigurator.cs' 'Assets/CardContent/Editor/CardIdentityPublishGate.cs' 'Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs'
git commit -m "feat: package card data with remote content"
```

---

### Task 5: Load and validate the selected catalog's card data before Ready

**Files:**
- Create: `Assets/CardContent/Runtime/Data/CardContentData.cs`
- Create: `Assets/CardContent/Runtime/Data/CardContentData.cs.meta`
- Create: `Assets/CardContent/Runtime/Data/AddressableCardDataLoader.cs`
- Create: `Assets/CardContent/Runtime/Data/AddressableCardDataLoader.cs.meta`
- Create: `Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs`
- Create: `Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs.meta`
- Modify: `Assets/CardContent/Runtime/Backend/ICardContentBackend.cs`
- Modify: `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs`
- Modify: `Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`

**Interfaces:**
- Consumes: active Addressables locator and fixed address `data/ua_cards_unity`.
- Produces: `ICardContentBackend.LoadCardDataAsync(CancellationToken) -> Task<CardContentBackendResult<string>>`; public `CardContentData.TryGetJson(out string json) -> bool`; internal `CardContentData.SetValidated(string json)` and `Clear()`.

- [ ] **Step 1: Add failing validator/store tests**

Test valid JSON, malformed JSON, non-array root, empty array, missing/blank/duplicate CardId, invalid `ImageUrl`, and successful retrieval:

```csharp
const string valid =
    "[{\"CardId\":\"UA01BT/TST-1-001C\",\"ImageUrl\":\"images/UA01BT_TST-1-001C\",\"EffectText1\":\"Draw 1\"}]";

CardContentData.SetValidated(valid);

Assert.That(CardContentData.TryGetJson(out string active), Is.True);
Assert.That(active, Is.EqualTo(valid));
```

Every invalid input must throw `CardContentDataException` without replacing the previously active value.

- [ ] **Step 2: Add failing Addressables-loader lifecycle tests**

Inject fake resource-location and TextAsset operations. Assert:

- zero locations returns `CardContentBackendStatus.ContentNotFound`;
- failed location lookup returns `CatalogFailure`;
- successful TextAsset returns exact `.text`;
- null/failed TextAsset returns `CatalogFailure`;
- every completed or rejected handle is released exactly once;
- cancellation never publishes a late result and still releases handles when they complete.

- [ ] **Step 3: Add failing coordinator state tests**

Extend `FakeCardContentBackend` with:

```csharp
private readonly Queue<CardContentBackendResult<string>> dataResults =
    new Queue<CardContentBackendResult<string>>();

public void EnqueueCardData(CardContentBackendResult<string> result)
{
    dataResults.Enqueue(result);
}

public Task<CardContentBackendResult<string>> LoadCardDataAsync(
    CancellationToken cancellationToken)
{
    return Task.FromResult(dataResults.Dequeue());
}
```

Test these transitions:

- active catalog + valid remote JSON + same latest version -> `Ready` and active JSON set;
- active legacy catalog + `ContentNotFound` -> `Ready` and `CardContentData` cleared for Resources fallback;
- first install + new catalog + malformed JSON -> `FatalFirstInstallFailure`, no active version saved;
- old valid catalog/data + new catalog malformed -> old catalog is reloaded, old data restored, `ReadyWithOldVersion`;
- old catalog reload/data restore failure -> retryable/fatal result, never Ready;
- cancellation during data load -> retryable cancellation, no new active JSON.

- [ ] **Step 4: Run focused EditMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: compilation or tests FAIL because the data contract/store/loader do not exist.

- [ ] **Step 5: Implement the validated process-wide card-data store**

Create a public read interface and internal mutation:

```csharp
namespace FYP.CardContent
{
    public static class CardContentData
    {
        private static string activeJson;

        public static bool TryGetJson(out string json)
        {
            json = activeJson;
            return !string.IsNullOrEmpty(json);
        }

        internal static void SetValidated(string json)
        {
            CardContentDataValidator.Validate(json);
            activeJson = json;
        }

        internal static void Clear()
        {
            activeJson = null;
        }
    }
}
```

`CardContentDataValidator` must use `Rfc8259JsonGate`, require a nonempty array of objects, require unique nonblank string `CardId`, and require each non-`-` ImageUrl to start with `images/`. It deliberately does not interpret effect text as executable logic.

- [ ] **Step 6: Add backend status/method and Addressables loader**

Add `ContentNotFound` to `CardContentBackendStatus` and:

```csharp
Task<CardContentBackendResult<string>> LoadCardDataAsync(
    CancellationToken cancellationToken);
```

`AddressableCardDataLoader` must first call `Addressables.LoadResourceLocationsAsync(CardContentNaming-equivalent constant, typeof(TextAsset))`, return `ContentNotFound` for zero locations, then load the TextAsset by fixed address. Keep the runtime address constant in the runtime data class (`"data/ua_cards_unity"`) because the Runtime assembly cannot reference the Editor assembly. Release both handles in `finally`/late-completion cleanup.

Inject the loader into `AddressablesCardContentBackend` through an internal constructor parameter used by tests; production constructs the Addressables implementation.

- [ ] **Step 7: Gate Ready on data validation and restore the old pair on update failure**

After each successful `LoadActiveCatalogAsync` or `ActivateCatalogAsync`, call `LoadCardDataAsync`. Handle results through one private coordinator method:

```csharp
private static bool TryActivateCardData(
    CardContentBackendResult<string> result,
    bool allowLegacyFallback,
    out string error)
{
    if (result != null && result.IsSuccess)
    {
        CardContentData.SetValidated(result.Value);
        error = null;
        return true;
    }
    if (allowLegacyFallback && result != null &&
        result.Status == CardContentBackendStatus.ContentNotFound)
    {
        CardContentData.Clear();
        error = null;
        return true;
    }
    error = result == null ? "Card data load returned no result." :
        result.ErrorMessage;
    return false;
}
```

Do not save the new manifest/version until the new JSON validates. When a usable old version existed and new data fails, reload `active` through `LoadActiveCatalogAsync`, reload/validate its data, restore `CardContentData`, then return `ReadyWithOldVersion`. Clear active data on any terminal failure that leaves no usable catalog/data pair.

- [ ] **Step 8: Clear the store with runtime-owner lifetime**

Call `CardContentData.Clear()` before disposing the backend in `CardContentRuntimeOwner.OnDestroy()`. Tests must also clear it in setup/teardown so static state cannot leak between cases.

- [ ] **Step 9: Run Card Content EditMode and focused PlayMode backend tests**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: both assemblies PASS with zero failures.

- [ ] **Step 10: Commit runtime data activation**

```powershell
git add -- 'Assets/CardContent/Runtime/Data' 'Assets/CardContent/Runtime/Backend/ICardContentBackend.cs' 'Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs' 'Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs' 'Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs' 'Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs' 'Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs' 'Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs' 'Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs.meta'
git commit -m "feat: activate versioned remote card data"
```

---

### Task 6: Make `UACardDatabase` consume prepared remote metadata and effect text

**Files:**
- Modify: `Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs:1-55`
- Modify: `Assets/CardContent/Tests/PlayMode/LegacyCardUiMigrationTests.cs`

**Interfaces:**
- Consumes: public `FYP.CardContent.CardContentData.TryGetJson(out string)` from Task 5.
- Produces: unchanged `UACardDatabase.Instance`, `Templates`, and `GetCardData` caller interface, populated from remote JSON when available and Resources otherwise.

- [ ] **Step 1: Add a failing reflection-based remote-data test**

Because the PlayMode test assembly cannot compile against `Assembly-CSharp`, keep using reflection. Set valid active JSON through the internal Card Content test seam, add `UACardDatabase` by reflected type, invoke `Awake`, and assert the reflected Templates dictionary contains the remote-only card and exact effect text:

```csharp
const string remoteJson =
    "[{\"CardId\":\"UA99BT/NEW-1-001C\",\"Name\":\"Remote Card\"," +
    "\"ImageUrl\":\"images/UA99BT_NEW-1-001C\"," +
    "\"EffectText1\":\"Remote effect text\",\"TriggerEffect\":\"Draw\"}]";
CardContentData.SetValidated(remoteJson);

// Add reflected UACardDatabase, invoke Awake, call GetCardData.
Assert.That(card, Is.Not.Null);
Assert.That(cardType.GetField("EffectText1").GetValue(card),
    Is.EqualTo("Remote effect text"));
```

Add a second test with `CardContentData.Clear()` and assert the production Resources catalog loads at least one known card.

- [ ] **Step 2: Run the focused PlayMode test and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: remote-data test FAIL because `UACardDatabase` always reads Resources.

- [ ] **Step 3: Prefer prepared remote JSON without changing database callers**

Add `using FYP.CardContent;` and replace `LoadDataFromResources()` with:

```csharp
private void LoadData()
{
    if (CardContentData.TryGetJson(out string remoteJson))
    {
        ParseData(remoteJson);
        return;
    }

    TextAsset jsonAsset = Resources.Load<TextAsset>(
        "UA-Cards/ua_cards_unity");
    if (jsonAsset != null)
        ParseData(jsonAsset.text);
    else
        Debug.LogError("[Union Arena] 找不到 JSON 文件！");
}
```

Call `LoadData()` from `Awake`. Do not add direct HTTP or Addressables calls to `UACardDatabase`; the bootstrap/runtime-owner seam already guarantees readiness.

- [ ] **Step 4: Run Card Content PlayMode plus database integration tests**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.EditorTests'
```

Expected: both suites PASS with zero new failures; remote effect text and Resources fallback assertions PASS.

- [ ] **Step 5: Commit database consumption**

```powershell
git add -- 'Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs' 'Assets/CardContent/Tests/PlayMode/LegacyCardUiMigrationTests.cs'
git commit -m "feat: load active remote card metadata"
```

---

### Task 7: Document, regress, and dry-run the complete workflow

**Files:**
- Modify: `docs/card-content-publishing.md`
- Modify: `Build.md`
- Verify only: all files changed by Tasks 1-6

**Interfaces:**
- Consumes: menu commands 4/5 and runtime data path implemented by Tasks 1-6.
- Produces: operator instructions and fresh automated evidence; no real Release is created in this task.

- [ ] **Step 1: Update publication documentation with exact commands and behavior**

Document:

```text
python Assets/Resources/UA-Cards/download_images.py
[4] Complete crawl, sync, build, and publish
[5] Full image verification, then build and publish
```

Explain incremental/full image policy, `cards-data`/`data/ua_cards_unity`, exact `PUBLISH`, tag immutability, receipt phases, resume hash checks, legacy Resources fallback, and the fact that effect text is data rather than executable battle logic.

- [ ] **Step 2: Run all Python data tests and PowerShell fake-publisher tests**

Run:

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
& '.\Tools\tests\publish-card-content.tests.ps1'
```

Expected: all tests PASS; fake publisher confirms no real release operations.

- [ ] **Step 3: Run complete Card Content Unity regression suites**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: both suites report zero failures. Record any generated `link.xml`, `.meta`, XML, logs, or scene changes without staging or deleting pre-existing user artifacts.

- [ ] **Step 4: Run a completely fake pipeline dry run through confirmation**

Invoke the orchestration test fixture/CLI adapter with temporary catalogs/images and fake crawler, Unity, PowerShell, and `gh`. Exercise both cancellation and exact `PUBLISH`. Assert the fake command log has this order only:

```text
gh auth status
gh release lookup -> 404
crawler
Unity BuildAll
publish-card-content.ps1 -ValidateOnly
publish-card-content.ps1
```

Expected: cancellation log omits the last line; confirmed log contains it exactly once.

- [ ] **Step 5: Audit the final diff and generated side effects**

Run:

```powershell
git diff --check
git status --short
git diff --name-only 97a821a9..HEAD
```

Expected: no whitespace errors; only planned implementation/docs/tests are committed. Do not restore or delete unrelated dirty files merely to make status clean.

- [ ] **Step 6: Commit documentation**

```powershell
git add -- 'docs/card-content-publishing.md' 'Build.md'
git commit -m "docs: explain one-click card content publishing"
```

- [ ] **Step 7: Stop before real crawling or publication**

Report the automated results and provide the exact command/menu choice for the operator. A real official-site crawl, two-platform Addressables build, or GitHub Release requires a separate explicit execution request and a new immutable tag; implementation verification must not silently perform those external operations.
