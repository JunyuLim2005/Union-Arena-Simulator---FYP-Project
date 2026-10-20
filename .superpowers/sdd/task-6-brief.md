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
connection failure      -> retain appended bytes only with valid 206 range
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
On cancellation or transport error, retain newly written bytes only when the
observed `206` range is valid; otherwise truncate to the original length. On a
successful response, require exact final size and SHA-256. Delete invalid parts
before returning an integrity exception.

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

