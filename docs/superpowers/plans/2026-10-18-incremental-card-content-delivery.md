# Incremental Card Content Delivery Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Publish only new or changed card-content bundles, split `UAPR` art by work code, and resume interrupted player downloads from durable `.part` files without clearing the existing Unity cache.

**Architecture:** A version-2 manifest carries a complete bundle view whose immutable URLs may point at the current or predecessor release. Unity performs one full migration build, then Addressables content-update builds against a pinned catalog lineage root; a catalog rewriter selects inherited versus current URLs and the publisher uploads only current-tag assets. Runtime bundle staging delegates to a small resumable downloader that owns Range validation, durable partial files, integrity checks, and progress offsets.

**Tech Stack:** Unity 6000.3.9f1, Addressables 2.7.6, C#, NUnit EditMode/PlayMode, Python 3.11+, PowerShell 7, GitHub CLI.

## Global Constraints

- Keep working on `animation-branch` and preserve every unrelated uncommitted file.
- Never delete or invalidate `D:\FYP\Cards` or Unity's existing bundle cache.
- Treat `STEIN_GATE` as the immutable version-1 lineage root.
- Never overwrite, rename, delete, or re-upload an existing GitHub Release asset.
- Keep Windows and Android manifests, catalogs, state files, and bundle identities separate.
- Keep card addresses and the `ua_cards_unity.json` data contract unchanged.
- Use no new third-party package; use Addressables, UnityWebRequest, Python stdlib, PowerShell, and `gh` already present.
- Write the failing test before each production behavior change and stage only task-owned files.
- Do not run a real crawl, Unity content publication, or GitHub Release as part of implementation verification.

---

### Task 1: Partition UAPR Images by Work Code

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentNaming.cs`
- Modify: `Assets/CardContent/Editor/CardContentGroupConfigurator.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs`

**Interfaces:**
- Produces: `CardContentNaming.GetGroupKey(string fileName) -> string` returning `UA44BT`, `UAPR-EVA`, `UAPR-IMS`, or `UAPR-2026`.
- Consumes: existing image filenames and `GetGroupName(string)`; addresses remain unchanged.

- [ ] **Step 1: Add failing work-code and group-layout tests**

Add these cases to `CardContentNamingTests`:

```csharp
[TestCase("UA44BT_EVA-1-001C.png", "UA44BT")]
[TestCase("UAPR_EVA-1-010C.png", "UAPR-EVA")]
[TestCase("UAPR_EVA-P-001.png", "UAPR-EVA")]
[TestCase("UAPR_IMS_AP04.png", "UAPR-IMS")]
[TestCase("UAPR_2026-AP01.png", "UAPR-2026")]
[TestCase("UAPR_MMM.png", "UAPR-MMM")]
public void GetGroupKey_PartitionsOnlyUaprByWork(
    string fileName, string expected)
{
    Assert.That(CardContentNaming.GetGroupKey(fileName),
        Is.EqualTo(expected));
}

[TestCase("UAPR_.png")]
[TestCase("UAPR_-1-001.png")]
[TestCase("UAPR_作品-1-001.png")]
public void GetGroupKey_RejectsInvalidUaprWorkCode(string fileName)
{
    Assert.That(() => CardContentNaming.GetGroupKey(fileName),
        Throws.TypeOf<ArgumentException>());
}
```

Extend `CardContentGroupConfiguratorTests.SetUp` with
`UAPR_EVA-P-001.png`, `UAPR_IMS_AP04.png`, and matching JSON addresses.
Assert the entries land in `cards-uapr-eva` and `cards-uapr-ims`, no
`cards-uapr` group remains after reconfiguration, and an unrelated group named
`user-cards-uapr` remains untouched.

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

Expected: the new tests fail because `GetGroupKey` does not exist and all UAPR
entries still use `cards-uapr`.

- [ ] **Step 3: Implement the exact group-key parser**

Add to `CardContentNaming.cs`:

```csharp
public static string GetGroupKey(string fileName)
{
    string prefix = GetPrefix(fileName);
    if (!string.Equals(prefix, "UAPR", StringComparison.Ordinal))
        return prefix;

    string stem = Path.GetFileNameWithoutExtension(fileName);
    const string marker = "UAPR_";
    string remainder = stem.Substring(marker.Length);
    int separator = remainder.IndexOfAny(new[] { '-', '_' });
    string work = separator < 0
        ? remainder
        : remainder.Substring(0, separator);
    if (string.IsNullOrEmpty(work) || work.Any(character =>
            !((character >= 'A' && character <= 'Z') ||
              (character >= 'a' && character <= 'z') ||
              (character >= '0' && character <= '9'))))
    {
        throw new ArgumentException(
            $"Invalid UAPR work code: {fileName}", nameof(fileName));
    }

    return "UAPR-" + work.ToUpperInvariant();
}
```

Add `using System.Linq;`. In `BuildAndValidatePlan`, replace
`CardContentNaming.GetPrefix(assetPath)` with
`CardContentNaming.GetGroupKey(assetPath)`. After all entries are moved, remove
only the now-empty managed legacy group:

```csharp
AddressableAssetGroup legacyUapr = settings.FindGroup("cards-uapr");
if (legacyUapr != null && legacyUapr.entries.Count == 0)
    settings.RemoveGroup(legacyUapr);
```

Do not implement general stale-group deletion in this task.

- [ ] **Step 4: Run the focused suite and verify GREEN**

Run the Step 2 command again.

Expected: all `FYP.CardContent.EditModeTests` pass, including idempotent
configuration and unrelated-group preservation.

- [ ] **Step 5: Commit only grouping code and tests**

```powershell
git add -- 'Assets/CardContent/Editor/CardContentNaming.cs' 'Assets/CardContent/Editor/CardContentGroupConfigurator.cs' 'Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs'
git commit -m "feat: partition uapr card art by work"
```

---

### Task 2: Add Manifest v2 and Deterministic Bundle Lineage

**Files:**
- Modify: `Assets/CardContent/Runtime/Manifest/CardContentManifest.cs`
- Modify: `Assets/CardContent/Editor/CardContentManifestBuilder.cs`
- Modify: `Assets/CardContent/Editor/CardContentCatalogRewriter.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentManifestTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentManifestBuilderTests.cs`

**Interfaces:**
- Produces: `CardContentManifest.PreviousContentVersion` and version-1/version-2 parsing.
- Produces: `CardContentManifestBundlePlan` with `Input`, `Record`, and `IsCurrentRelease`.
- Produces: `CardContentCatalogRewriteResult.Plans`, consumed by Task 3.
- Changes: `CardContentManifestBuildRequest` accepts a predecessor manifest and planned bundle records rather than assuming every bundle belongs to the new tag.

- [ ] **Step 1: Write failing version-2 runtime contract tests**

Add tests that parse this shape successfully:

```csharp
const string v2 =
    "{\"SchemaVersion\":2," +
    "\"ContentVersion\":\"cards-v2\"," +
    "\"PreviousContentVersion\":\"STEIN_GATE\"," +
    "\"Platform\":\"WindowsPlayer\"," +
    "\"CatalogUrl\":\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/cards-v2/catalog-windows.json\"," +
    "\"CatalogHash\":\"0123456789abcdef0123456789abcdef\"," +
    "\"TotalBytes\":42," +
    "\"Bundles\":[{" +
    "\"Name\":\"windows-cards.bundle\"," +
    "\"Url\":\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/STEIN_GATE/windows-cards.bundle\"," +
    "\"SizeBytes\":42," +
    "\"Hash128\":\"0123456789abcdef0123456789abcdef\"," +
    "\"Sha256\":\"abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789\"}]}";

CardContentManifest manifest = CardContentManifest.ParseAndValidate(
    v2, RuntimePlatform.WindowsPlayer);
Assert.That(manifest.PreviousContentVersion, Is.EqualTo("STEIN_GATE"));
Assert.That(manifest.Bundles[0].Url, Does.Contain("/STEIN_GATE/"));
```

Also assert: version 1 rejects `PreviousContentVersion`; version 2 requires it;
version 2 still rejects `latest`, query strings, fragments, mismatched filenames,
unsafe names, and unknown fields; version 3 is rejected.

- [ ] **Step 2: Run manifest tests and verify RED**

Run the EditMode command from Task 1.

Expected: version 2 is rejected with `SchemaVersion must be 1`.

- [ ] **Step 3: Implement schema-specific exact fields**

Add the field:

```csharp
public string PreviousContentVersion;
```

Replace the single manifest field set with two exact sets:

```csharp
private static readonly HashSet<string> ManifestV1Fields =
    new HashSet<string>(StringComparer.Ordinal)
    {
        "SchemaVersion", "ContentVersion", "Platform", "CatalogUrl",
        "CatalogHash", "TotalBytes", "Bundles"
    };

private static readonly HashSet<string> ManifestV2Fields =
    new HashSet<string>(ManifestV1Fields, StringComparer.Ordinal)
    {
        "PreviousContentVersion"
    };
```

Read `SchemaVersion` before the exact-field check. For version 1, require bundle
URLs under `ContentVersion`. For version 2, require the catalog under
`ContentVersion`, require a nonblank safe `PreviousContentVersion` different
from `ContentVersion`, and validate each bundle URL as immutable without
requiring its tag to equal the current version. Reuse the existing URL parser;
do not weaken filename, query, fragment, percent-encoding, or HTTPS checks.

- [ ] **Step 4: Write failing lineage rewrite/builder tests**

Create three bundle files in `CardContentManifestBuilderTests`: one byte-identical
to a predecessor record, one changed, and one new. Build a predecessor v1
manifest and a catalog whose internal IDs use unprefixed source bundle names.
Assert the planned result:

```csharp
Assert.That(result.Plans.Single(p => p.Record.Name == inheritedName)
    .Record.Url, Does.Contain("/STEIN_GATE/"));
Assert.That(result.Plans.Single(p => p.Record.Name == changedName)
    .Record.Url, Does.Contain("/cards-v2/"));
Assert.That(result.Plans.Count(p => p.IsCurrentRelease), Is.EqualTo(2));
```

After `BuildAndCopy`, assert the output directory contains the two current
bundle files, omits the inherited file, writes `SchemaVersion:2`, writes
`PreviousContentVersion:STEIN_GATE`, and calculates `TotalBytes` across all
three current records.

- [ ] **Step 5: Run builder tests and verify RED**

Run the EditMode command.

Expected: the current rewriter assigns the new URL to all bundles and the
builder copies the inherited bundle.

- [ ] **Step 6: Add bundle-plan types and lineage selection**

Add these types to `CardContentManifestBuilder.cs`:

```csharp
public sealed class CardContentManifestBundlePlan
{
    public CardContentManifestBundlePlan(
        CardContentManifestBundleInput input,
        CardBundleRecord record,
        bool isCurrentRelease)
    {
        Input = input;
        Record = record ?? throw new ArgumentNullException(nameof(record));
        IsCurrentRelease = isCurrentRelease;
    }

    public CardContentManifestBundleInput Input { get; }
    public CardBundleRecord Record { get; }
    public bool IsCurrentRelease { get; }
}

public sealed class CardContentCatalogRewriteResult
{
    public CardContentCatalogRewriteResult(
        IEnumerable<CardContentManifestBundlePlan> plans)
    {
        Plans = plans.ToArray();
    }

    public IReadOnlyList<CardContentManifestBundlePlan> Plans { get; }
}
```

For every built input, calculate size and SHA-256 once. It inherits the
predecessor record only when name, size, Hash128, and SHA-256 all match exactly;
otherwise create a current-tag record. For a catalog entry absent from the
update build results, require an exact predecessor record by platform-prefixed
name. Rewrite each remote InternalId to `plan.Record.Url`, require every build
result to be referenced exactly once, and return plans in ordinal name order.

Change `CardContentManifestBuilder.BuildAndCopy` to serialize:

```csharp
var manifest = new CardContentManifest
{
    SchemaVersion = 2,
    ContentVersion = request.Tag,
    PreviousContentVersion = request.PreviousManifest.ContentVersion,
    Platform = request.Platform,
    CatalogUrl = ReleaseUrl(request.Tag, catalogAssetName),
    CatalogHash = CatalogArtifactHash.Compute(catalogBytes),
    TotalBytes = checked(request.Plans.Sum(plan => plan.Record.SizeBytes)),
    Bundles = request.Plans.Select(plan => plan.Record).ToList()
};
```

Copy only plans where `IsCurrentRelease` is true and require those plans to
have a non-null input whose bytes match the record.

- [ ] **Step 7: Run EditMode tests and verify GREEN**

Run the EditMode command.

Expected: all manifest, builder, catalog rewriter, and existing strict JSON
tests pass.

- [ ] **Step 8: Commit the v2 contract and lineage planner**

```powershell
git add -- 'Assets/CardContent/Runtime/Manifest/CardContentManifest.cs' 'Assets/CardContent/Editor/CardContentManifestBuilder.cs' 'Assets/CardContent/Editor/CardContentCatalogRewriter.cs' 'Assets/CardContent/Tests/EditMode/CardContentManifestTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentManifestBuilderTests.cs'
git commit -m "feat: add immutable bundle release lineage"
```

---

### Task 3: Build the Migration and Later Addressables Content Updates

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentNaming.cs`
- Modify: `Assets/CardContent/Editor/CardContentGroupConfigurator.cs`
- Modify: `Assets/CardContent/Editor/CardContentPublisher.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs`

**Interfaces:**
- Consumes: Task 2 lineage rewrite result and baseline manifests.
- Produces: `BuildAll -cardContentTag <tag> -cardContentBaselineRoot <dir>`.
- Produces release assets: two v2 manifests, two catalogs, only current-tag bundles, and `addressables-content-state-{windows|android}.bin`.

- [ ] **Step 1: Write failing publisher mode and restoration tests**

Refactor the existing injected `BuildAll` test seam to accept delegates for
full build and content-update build. Add tests proving:

```text
predecessor SchemaVersion 1 -> full build on Windows and Android
predecessor SchemaVersion 2 -> BuildContentUpdate on Windows and Android
version 2 without its platform state file -> fail before build
Windows state cannot be supplied to Android -> fail before build
success and thrown build failure -> restore target, profile, remote paths,
                                    catalog path, content-state path
```

Assert that the build-only catalog load path is always:

```text
https://github.com/JunyuLim2005/FYP-CardContent/releases/download/STEIN_GATE/
```

while card group load paths resolve to the candidate tag before rewrite.

- [ ] **Step 2: Run publisher tests and verify RED**

Run the EditMode command.

Expected: `BuildAll` has no baseline-root argument and always calls
`AddressableAssetSettings.BuildPlayerContent`.

- [ ] **Step 3: Add the pinned lineage catalog profile value**

Add constants:

```csharp
public const string CatalogLineageLoadPathVariable =
    "CardContent.CatalogLineageLoadPath";
public const string CatalogLineageLoadPath =
    "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/STEIN_GATE/";
```

In `ConfigureGroups`, create the profile variable if absent and set its active
profile value to the constant. Bind `settings.RemoteCatalogLoadPath` to that
variable. Continue binding every card group's `BundledAssetGroupSchema.LoadPath`
to `Remote.LoadPath`; do not point bundles at the lineage-root variable.

- [ ] **Step 4: Implement baseline loading and build-mode selection**

Require `-cardContentBaselineRoot`. Strictly parse
`content-manifest-windows.json` and `content-manifest-android.json` from that
directory and require the same predecessor tag.

Use this selection:

```csharp
AddressablesPlayerBuildResult result;
if (previous.SchemaVersion == 1)
{
    AddressableAssetSettings.BuildPlayerContent(out result);
}
else
{
    string statePath = Path.Combine(
        baselineRoot,
        platform == "WindowsPlayer"
            ? "addressables-content-state-windows.bin"
            : "addressables-content-state-android.bin");
    result = ContentUpdateScript.BuildContentUpdate(settings, statePath);
}
```

Before either call, set `Remote.LoadPath` to the candidate tag, bind the remote
catalog load path to `CardContent.CatalogLineageLoadPath`, and set
`settings.ContentStateBuildPath` to a staging-only path. Treat a null result or
nonempty `result.Error` as failure.

- [ ] **Step 5: Package catalogs, reduced bundles, and state files**

Pass every remote build result plus the predecessor manifest into Task 2's
rewriter. Build the v2 manifest from its plans. For a version-1 migration,
copy the newly generated platform content-state file. For a version-2 update,
copy the validated predecessor platform state file unchanged. Use the fixed
release names:

```csharp
private static string StateAssetName(string platform) =>
    platform == "WindowsPlayer"
        ? "addressables-content-state-windows.bin"
        : "addressables-content-state-android.bin";
```

Flatten the two platform stages atomically as today and reject any
case-insensitive filename collision.

- [ ] **Step 6: Restore every modified editor setting in `finally`**

Capture and restore `activeProfileId`, `Remote.BuildPath`, `Remote.LoadPath`,
`RemoteCatalogBuildPath`, `RemoteCatalogLoadPath`, `ContentStateBuildPath`,
`BuildRemoteCatalog`, and the active build target. Keep the permanent lineage
profile variable and its fixed value; restore all operator-selected values.

- [ ] **Step 7: Run publisher and full EditMode tests**

Run the EditMode command.

Expected: all tests pass and no test creates a real player build or network
request.

- [ ] **Step 8: Commit Unity incremental build support**

```powershell
git add -- 'Assets/CardContent/Editor/CardContentNaming.cs' 'Assets/CardContent/Editor/CardContentGroupConfigurator.cs' 'Assets/CardContent/Editor/CardContentPublisher.cs' 'Assets/CardContent/Tests/EditMode/CardContentPublisherTests.cs'
git commit -m "feat: build incremental addressables releases"
```

---

### Task 4: Acquire and Receipt the Previous Release in the One-Click Workflow

**Files:**
- Modify: `Assets/Resources/UA-Cards/download_images.py`
- Modify: `Tests/UAData/test_download_images.py`

**Interfaces:**
- Produces: `_prepare_release_baseline(tag, command_runner) -> ReleaseBaseline`.
- Changes receipt schema to version 2 with `PreviousTag` and `BaselineHashes`.
- Passes `-cardContentBaselineRoot` to Unity and `-PreviousRoot` to PowerShell.

- [ ] **Step 1: Add failing baseline acquisition tests**

Use the existing fake command runner to assert this order before crawling:

```text
gh auth status
gh api repos/JunyuLim2005/FYP-CardContent/releases/tags/<candidate>
gh api repos/JunyuLim2005/FYP-CardContent/releases/latest --jq .tag_name
gh release download <previous> --pattern content-manifest-windows.json
gh release download <previous> --pattern content-manifest-android.json
```

For a version-2 predecessor, also require downloads of both fixed state assets.
For version 1, require no state download. Add failure cases for missing latest
release, mismatched platform predecessor tags, malformed manifest JSON, missing
v2 state, and candidate tag equal to predecessor.

- [ ] **Step 2: Add failing receipt-resume tests**

Assert receipt schema 2 contains exactly:

```python
{
    "SchemaVersion": 2,
    "Tag": tag,
    "PreviousTag": previous_tag,
    "Phase": phase,
    "ControlledHashes": controlled,
    "BaselineHashes": baseline_hashes,
    "PublishRootHashes": publish_hashes,
}
```

Mutating or deleting a baseline manifest/state must make resume fail before
Unity runs. Existing phase ordering and exact `PUBLISH` behavior must remain.

- [ ] **Step 3: Run Python tests and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_download_images -v
```

Expected: baseline commands and receipt fields are absent.

- [ ] **Step 4: Implement baseline acquisition with existing subprocess flow**

Add:

```python
@dataclass(frozen=True)
class ReleaseBaseline:
    tag: str
    root: Path
    schema_version: int
    hashes: dict
```

Store candidates under
`CardContentPublish/.runs/<candidate>.baseline/`. Download into a sibling
temporary directory, strictly parse both manifests, validate matching
`ContentVersion`/schema/platform, download v2 state assets, then atomically
replace the baseline directory. Use `gh release download`; add no HTTP library.

- [ ] **Step 5: Extend receipts and command arguments**

Write schema 2 receipts and hash every baseline file. Pass:

```python
[
    unity_executable,
    "-batchmode", "-quit",
    "-projectPath", str(PROJECT_ROOT),
    "-executeMethod",
    "FYP.CardContent.Editor.CardContentPublisher.BuildAll",
    "-cardContentTag", tag,
    "-cardContentBaselineRoot", str(baseline.root),
    "-logFile", str(log_path),
]
```

Append `-PreviousRoot <baseline.root>` to both PowerShell validation and publish
commands. Delete the baseline directory only after public publication succeeds;
retain it on cancellation or failure so the receipt remains resumable.

- [ ] **Step 6: Run all Python data tests**

Run:

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
```

Expected: all tests pass without contacting GitHub, the official card site, or
Unity.

- [ ] **Step 7: Commit orchestration changes**

```powershell
git add -- 'Assets/Resources/UA-Cards/download_images.py' 'Tests/UAData/test_download_images.py'
git commit -m "feat: acquire incremental release baselines"
```

---

### Task 5: Validate and Publish Reduced Lineage Payloads

**Files:**
- Modify: `Tools/publish-card-content.ps1`
- Modify: `Tools/tests/publish-card-content.tests.ps1`
- Modify: `Tests/UAData/test_publish_card_content_windows_powershell.py`

**Interfaces:**
- Adds required parameter: `-PreviousRoot <directory>`.
- Consumes: complete v2 manifests, previous complete manifests, catalogs, state files, and only current-tag bundles.
- Produces: the unchanged draft-create/upload/publish/public-verify transaction.

- [ ] **Step 1: Add failing strict-lineage validation tests**

Update the PowerShell fixture to create a v1 predecessor and a v2 candidate
with one inherited and one new bundle per platform. Assert `-ValidateOnly`
accepts a publish root containing:

```text
content-manifest-windows.json
content-manifest-android.json
catalog-windows.json
catalog-android.json
addressables-content-state-windows.bin
addressables-content-state-android.bin
<current-tag bundles only>
```

Add rejection cases for: missing predecessor record, altered inherited size,
Hash128 or SHA-256, inherited URL changed from the predecessor, wrong
`PreviousContentVersion`, `latest` URL, inherited bundle copied locally,
missing current bundle, extra file, missing state, same state used for both
platform names, and catalog InternalId/manifest URL mismatch.

- [ ] **Step 2: Add failing upload and public-verification tests**

Assert upload batches omit inherited bundle files and include both state files.
The fake public downloader must observe both latest manifests, both current
catalogs, every current-tag bundle, both state files, and one inherited bundle
per platform. Preserve retry and automatic release-deletion assertions.

- [ ] **Step 3: Run script tests and verify RED**

Run:

```powershell
& '.\Tools\tests\publish-card-content.tests.ps1'
python -m unittest Tests.UAData.test_publish_card_content_windows_powershell -v
```

Expected: the current script requires every manifest bundle locally and knows
nothing about version 2 or predecessor roots.

- [ ] **Step 4: Implement schema-2 and immediate-predecessor validation**

Add `PreviousRoot` to the parameter block and strict field sets. Parse both
previous manifests from that root. For each candidate bundle:

```powershell
$ownerTag = ([Uri]$bundle.Url).Segments[-2].TrimEnd('/')
if ($ownerTag -ceq $Tag) {
    Test-LocalBundle $bundle $PublishRoot
    [void]$expectedAssets.Add($bundle.Name)
}
else {
    $prior = $previousByName[$bundle.Name]
    if ($null -eq $prior -or
        $prior.Url -cne $bundle.Url -or
        [Int64]$prior.SizeBytes -ne [Int64]$bundle.SizeBytes -or
        $prior.Hash128 -cne $bundle.Hash128 -or
        $prior.Sha256 -cne $bundle.Sha256) {
        Fail "Inherited bundle metadata changed: $($bundle.Name)"
    }
}
```

Require candidate `PreviousContentVersion` to equal both predecessor manifests'
`ContentVersion`. Because every predecessor manifest is complete, matching its
record proves the inherited URL was already in the verified lineage and avoids
recursively downloading all historical manifests.

- [ ] **Step 5: Validate catalog URLs and exact reduced asset set**

Strictly parse each catalog `m_InternalIds`. For every manifest bundle, require
exactly one identical URL in its platform catalog. Build the expected local
asset set from four discovery assets, two state assets, and current-tag bundles
only; reject every missing or extra file case-insensitively.

- [ ] **Step 6: Extend public verification without weakening cleanup**

After publication, download and hash both state assets against their local
bytes. Download and validate every current-tag bundle, then the first inherited
bundle on each platform. Keep four-attempt bounded retry and delete the new
release on any failure; never delete an ancestor release.

- [ ] **Step 7: Run PowerShell and Python publisher tests**

Run the Step 3 commands.

Expected: both suites pass with only fake `gh` and fake public downloads.

- [ ] **Step 8: Commit reduced-payload publication**

```powershell
git add -- 'Tools/publish-card-content.ps1' 'Tools/tests/publish-card-content.tests.ps1' 'Tests/UAData/test_publish_card_content_windows_powershell.py'
git commit -m "feat: publish immutable bundle lineages"
```

---

### Task 6: Resume Individual Bundle Downloads from `.part`

**Files:**
- Create: `Assets/CardContent/Runtime/Backend/ResumableBundleDownload.cs`
- Create: `Assets/CardContent/Runtime/Backend/ResumableBundleDownload.cs.meta`
- Modify: `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
- Create: `Assets/CardContent/Tests/EditMode/ResumableBundleDownloadTests.cs`
- Create: `Assets/CardContent/Tests/EditMode/ResumableBundleDownloadTests.cs.meta`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBackendReviewTests.cs`
- Modify: `Assets/CardContent/Tests/PlayMode/AddressablesCardContentBackendTests.cs`

**Interfaces:**
- Produces: `ResumableBundleDownload.DownloadAsync(CardBundleRecord, string stagingRoot, IProgress<CardDownloadProgress>, CancellationToken) -> Task<string>` returning a validated part path.
- Consumes: injected `BundleRangeRequest` delegate for deterministic tests; production uses UnityWebRequest.
- Changes: backend imports the validated part into Unity Cache and deletes it only after cache registration.

- [ ] **Step 1: Write failing pure EditMode resume tests**

Create a temporary staging directory and a fake `BundleRangeRequest`. Cover:

```text
no part                 -> offset 0, HTTP 200, validated file
valid prefix            -> Range offset, HTTP 206, matching Content-Range
Range request gets 200  -> discard appended full response, retry once at 0
complete valid part     -> no request
cancelled valid 206     -> retain bytes received after the original offset
interrupted initial 200 -> retain prefix from offset 0; next call resumes via 206
connection failure      -> retain valid 206 append or observed offset-0 HTTP 200 prefix
unknown/non-200 status  -> truncate to original length without a valid 206 range
invalid Content-Range   -> delete contaminated part and fail
oversized part          -> delete and fail integrity
wrong final size/hash   -> delete and fail integrity
progress                -> first report equals existing part length
```

Use exact expected bytes and SHA-256 rather than mocked hash functions.

- [ ] **Step 2: Run the new fixture and verify RED**

Run the EditMode command.

Expected: `ResumableBundleDownload` and `BundleRangeRequest` do not exist.

- [ ] **Step 3: Implement the resumable state machine**

Create:

```csharp
internal delegate Task<BundleRangeResponse> BundleRangeRequest(
    string url,
    string destination,
    long offset,
    IProgress<long> progress,
    CancellationToken cancellationToken);

internal sealed class BundleRangeResponse
{
    internal long StatusCode;
    internal string ContentRange;
    internal string Error;
    internal bool Cancelled;
}
```

Create the two Unity metadata files exactly as:

```yaml
# ResumableBundleDownload.cs.meta
fileFormatVersion: 2
guid: 32fae12610f34dd2be6d334216d874bd

# ResumableBundleDownloadTests.cs.meta
fileFormatVersion: 2
guid: 9a6156be46c54530bbf63e84ef079cd1
```

The deterministic part path is:

```csharp
Path.Combine(stagingRoot,
    record.Name + "." + record.Sha256 + ".part")
```

Before appending, record the original length. For offset requests, accept only
`206` with `Content-Range: bytes <offset>-<end>/<SizeBytes>`. A `200` response
at nonzero offset deletes the contaminated part and retries once at offset zero.
On cancellation or transport error, retain newly written bytes when the
observed `206` range is valid, or when the request began at offset zero and
HTTP `200` was observed: that body is a prefix starting at byte zero. Otherwise
truncate to the original length, including unknown statuses and a nonzero
Range request answered with `200`. On a successful response, require exact
final size and SHA-256. Delete invalid parts before returning an integrity
exception.

- [ ] **Step 4: Implement the UnityWebRequest transport**

Use:

```csharp
var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET);
if (offset > 0)
    request.SetRequestHeader("Range", "bytes=" + offset + "-");
request.downloadHandler = new DownloadHandlerFile(destination, offset > 0)
{
    removeFileOnAbort = false
};
```

Report `offset + request.downloadedBytes`. Capture `responseCode` and
`Content-Range` before disposal, including cancellation/error paths. Do not add
HEAD requests or parallel downloading.

- [ ] **Step 5: Integrate staging and cache import**

Replace random `.tmp` creation and `DownloadToFileAsync` with the new downloader.
Keep the existing manifest metadata validation and `CachedAssetBundle` identity.
After `ImportIntoCacheAsync`, require `Caching.IsVersionCached`; only then delete
the part. Preserve old `*.tmp` sweeping but never sweep `*.part`.

If the bundle is already cached, report full progress and leave an unrelated
stale part untouched; a later maintenance feature may prune it safely.

- [ ] **Step 6: Run EditMode and focused PlayMode tests**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: resume tests pass; existing cache import, cancellation, concurrent
staging, cleanup, and backend catalog tests have no new failures. Record the two
known pre-existing `CardDownloadView` scene-transition assertion failures
separately if they remain unchanged.

- [ ] **Step 7: Commit runtime resume support**

```powershell
git add -- 'Assets/CardContent/Runtime/Backend/ResumableBundleDownload.cs' 'Assets/CardContent/Runtime/Backend/ResumableBundleDownload.cs.meta' 'Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs' 'Assets/CardContent/Tests/EditMode/ResumableBundleDownloadTests.cs' 'Assets/CardContent/Tests/EditMode/ResumableBundleDownloadTests.cs.meta' 'Assets/CardContent/Tests/EditMode/CardContentBackendReviewTests.cs' 'Assets/CardContent/Tests/PlayMode/AddressablesCardContentBackendTests.cs'
git commit -m "feat: resume interrupted card bundle downloads"
```

---

### Task 7: Document and Verify the Complete Migration Path

**Files:**
- Modify: `docs/card-content-publishing.md`
- Modify: `docs/card-content-verification.md`
- Modify: `Build.md`
- Verify only: all files changed in Tasks 1-6

**Interfaces:**
- Consumes: option 4/5 orchestration, manifest v2, incremental build, reduced publisher, and runtime resume behavior.
- Produces: operator instructions and reproducible automated evidence; no real release.

- [ ] **Step 1: Update operator documentation**

Document these exact facts:

```text
STEIN_GATE is schema-v1 lineage root.
The first schema-v2 release is a full local migration build but uploads only
new/changed identities; existing players download about 192 MB for split UAPR.
Later releases use BuildContentUpdate.
Old releases must never be deleted.
UAPR groups are cards-uapr-<work>.
.part files survive interruption and resume with HTTP Range.
Options 4 and 5 automatically acquire and receipt the latest baseline.
```

Include diagnosis commands for listing `.part` files and reading manifest
bundle owner tags. Do not instruct operators to clear `D:\FYP\Cards`.

- [ ] **Step 2: Run all Python and publisher tests**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
& '.\Tools\tests\publish-card-content.tests.ps1'
```

Expected: all tests pass with fake external commands only.

- [ ] **Step 3: Run complete Card Content Unity suites**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: EditMode passes. PlayMode has no new failure; compare any existing two
scene-transition failures with the recorded baseline instead of modifying
unrelated scene behavior.

- [ ] **Step 4: Run a fake option-4 migration and option-4 update**

Use the Python test harness with temporary source files, a v1 fake predecessor,
then a v2 fake predecessor. Assert:

```text
v1 -> full-build command -> reduced v2 payload -> validation
v2 -> content-update command -> inherited URLs -> reduced payload -> validation
cancel at confirmation -> no release mutation and resumable receipt retained
exact PUBLISH -> one publish call and receipt/baseline cleanup
```

Expected: no official-site request, Unity process, or real GitHub operation.

- [ ] **Step 5: Audit the final worktree and commit documentation**

```powershell
git diff --check
git status --short
git diff --name-only 31e0bdce..HEAD
git add -- 'docs/card-content-publishing.md' 'docs/card-content-verification.md' 'Build.md'
git commit -m "docs: explain incremental card content releases"
```

Expected: only task-owned files are committed; all pre-existing Addressables,
scene, JSON, image, cache, and test-result changes remain preserved and
unstaged unless a task explicitly owns them.

- [ ] **Step 6: Stop before real publication**

Report test totals, unchanged known failures, commits, and the exact next manual
command:

```powershell
python Assets/Resources/UA-Cards/download_images.py
```

Do not select option 4/5, run a live crawl, build real release payloads, or
publish a GitHub Release without a new explicit user request and tag.
