# Card content release publishing

Card content is published from the private game repository to the separate public repository `JunyuLim2005/FYP-CardContent`. Keep the game repository private; clients discover and download only the public repository's immutable Release assets.

Card art content is published as immutable GitHub Release assets, separately from the player build. Each schema-v2 release contains both platform catalogs, both Addressables content-state files, and only new/changed bundle identities. Its manifests describe the complete current bundle set, including immutable URLs owned by older releases.

## Incremental release lineage

`STEIN_GATE` is the schema-v1 lineage root. The first schema-v2 release performs a full local migration build for Windows and Android, but uploads only new/changed identities. Unchanged bundles retain their original URLs. Existing players download about **192 MB** for the newly split UAPR bundles; this is a migration estimate, not a measured result from the offline tests below. UAPR groups are `cards-uapr-<work>` rather than one `cards-uapr` group, while card addresses remain `images/<CardId>`.

Later releases use `ContentUpdateScript.BuildContentUpdate` with the predecessor's platform-specific `addressables_content_state.bin` (published as `addressables-content-state-windows.bin` and `addressables-content-state-android.bin`). `BuildAll` remains the command-line entry point and selects full build for a schema-v1 predecessor or content update for schema v2. Option 5 verifies all source images; it does not force later releases back to full Addressables builds.

**Old releases must never be deleted.** A current catalog can reference bundles owned by `STEIN_GATE` or any earlier release in its lineage. Identical `(Name, Hash128, Sha256, SizeBytes)` records inherit the predecessor's exact URL; only identities that change are uploaded under the new tag. `TotalBytes` still sums the complete manifest, not just the upload or an existing player's download.

## One-click operator workflow

### EVA English display text

The updated client defaults to Japanese. Settings → **Card language** saves
Japanese/English immediately; it does not require Display Apply. English mode
uses ExBurst names, ordered effects and Trigger text for EVA. Missing or invalid
records fall back to the entire card's Japanese text. Rules, saved decks and
network messages always use the authoritative Japanese card data.

Options 4/5 now try `eva_en_crawler.py` after the official crawl. The separate
`CardContentPublish/.runs/<tag>.english-crawl.json` candidate is validated against
official EVA canonical keys and included in the same source transaction:

- `Assets/Resources/UA-Cards/ua_card_text_en.json`
- `Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json` (identical bytes)

The remote TextAsset uses `data/ua_card_text_en` with label `ua-card-text-en`
inside the existing `cards-data` Addressables group on Windows and Android.
Once the client supports this address, later English corrections arrive through
Card Content updates without another player build.

The operator summary reports `English translations: updated|retained|unavailable
(<detail>)`. `updated` means the whole candidate passed; `retained` keeps the last
validated English file after an ExBurst request/parse/identity/conflict failure;
`unavailable` permits the first publication with Japanese fallback. A damaged
existing English file or mismatched mirror stops before the Addressables build.
Both English paths are pinned in receipt hashes, including explicit missing-file
markers, so resume cannot silently add or replace translations. Both crawl caches
are removed only after the source-synced receipt is saved.

The crawler accepts only EVA pages, uses verified HTTPS, a 20-second request
timeout, at most three attempts and at least 0.5 seconds between requests. It
does not call ExBurst's restricted API. Nuxt status references are ignored;
names and Trigger text must agree after whitespace normalization. For effect
text, original BT/ST ordinary printings take priority over ordinary UAPR/UAPB
reprints and alternate art; differences are reported with their sources.
After ordinary-printing selection, the importer corrects 16 explicitly reviewed
EVA first-effect numeric prefixes using the canonical card key and exact prefix
in `VERIFIED_EFFECT_PREFIXES`. For example, `EVA-1-079` loses only the `9 ` before
`[Raid]`; other effects, genuine quantities/costs, unknown cards and changed
source prefixes remain untouched. Do not replace this mapping with a global
number-stripping regex. The reviewed scope is recorded in
`docs/superpowers/plans/2026-11-06-eva-effect-prefix-fix.md`.
Conflicting top-priority ordinary effects, names or Trigger text still reject
the whole candidate. `Source` retains
`https://exburst.dev/ua/series/EVA`; confirm translation redistribution permission
before a public Release. Local validation does not publish a Release.

For an independent cache-only check:

```powershell
python Assets/Resources/UA-Cards/eva_en_crawler.py --official-catalog Assets/Resources/UA-Cards/ua_cards_cloud.json --output CardContentPublish/.runs/eva-english-smoke.json
```

The crawler refuses either formal English path as direct output. Configure a
trusted `REQUESTS_CA_BUNDLE` when the local Python environment uses a private
issuer that is absent from certifi; retain certificate verification.

Set `FYP_UNITY_EDITOR` to the Unity 6000.3.9f1 executable, authenticate the GitHub CLI independently with `gh auth login`, then run from the repository root:

```powershell
python Assets/Resources/UA-Cards/download_images.py
```

Use one of these menu commands:

```text
[4] Complete crawl, sync, build, and publish
[5] Full image verification, then build and publish
```

Both commands perform the same guarded sequence:

```text
gh authentication + immutable-tag preflight
  -> acquire and validate latest predecessor baseline
  -> crawl every official title
  -> try ExBurst EVA English crawl (retain last validated English on failure)
  -> ua_cards_cloud.json
  -> identity synchronization and aligned ua_cards_unity.json
  -> RemoteContent image/data source transaction
  -> Windows + Android full migration build or BuildContentUpdate
  -> local payload validation
  -> exact uppercase PUBLISH confirmation
  -> immutable GitHub Release
```

### Live progress and cancellation

Options 4 and 5 print seven numbered phases. The crawler streams its current
series and every-ten-card count using forced UTF-8 output. Image downloads show
their completed count. Unity prints Windows and Android progress markers plus
a periodic heartbeat; its full output remains in
`Logs/card-content-<tag>.log`. Validation and publication output is streamed
directly.

Card detail pages are fetched by four workers. All title-list, card-list, and
detail request starts share one process-wide limit of three requests per
second. HTTP 429, 500, 502, 503, and 504 responses are retried after 1, 2, and
4 seconds. Connection interruptions and request timeouts use the same retry
schedule; other HTTP and request failures stop the crawl immediately. Worker
results are consumed in the official link order, and the completed JSON still
replaces its target only after the complete crawl passes round-trip validation.

`Ctrl+C` stops the active child. Before source synchronization succeeds, the
formal catalogs and canonical images remain unchanged and the unpublished tag
can be reused. After a receipt exists, rerun the same tag only when the receipt
hash checks pass.

A completed crawl is cached at
`CardContentPublish/.runs/<tag>.crawl.json`. Rerunning the same unpublished tag
without a receipt validates and reuses this file instead of contacting the
official site again. A phase-3 catalog/image synchronization failure retains
the cache for diagnosis and retry; malformed or incomplete cache JSON fails
closed before synchronization. The cache is deleted only after source
synchronization succeeds and the atomic `source-synced` receipt has been
written, at which point the receipt becomes the resume authority.

Option 4 downloads only new cards, changed image URLs, and missing/invalid local images. Option 5 downloads and hashes every current card image before publishing; byte-identical images are not replaced. Neither mode deletes an older card or image merely because one crawl omitted it.

The source transaction replaces `ua_cards_cloud.json`, `ua_cards_unity.json`, the RemoteContent data mirror, and changed images as one rollback-safe unit. The cloud/unity catalogs must remain identity-aligned, and the RemoteContent mirror must be byte-identical to the Unity catalog before Unity is allowed to build.

After each successful phase the tool writes a local tag-scoped receipt under `CardContentPublish/.runs`. A rerun with the same unpublished tag resumes from `source-synced`, `built`, or `validated` only when all recorded source, Addressables, and payload hashes still match. A mismatch, an unknown controlled-file change, a pre-existing release, or unrecognized publish output fails closed. Cancelling at the confirmation prompt retains the validated local payload and receipt; publication occurs only for the exact text `PUBLISH`.

Options 4 and 5 automatically acquire and receipt the latest baseline. They fetch both predecessor manifests and, for schema v2, both content-state files into `CardContentPublish/.runs/<tag>.baseline`. The schema-v2 receipt pins `PreviousTag` and `BaselineHashes`; a resumed run uses that predecessor rather than advancing to a newer `latest`. Cancellation retains the baseline, validated payload, and receipt. A successful publish removes the local baseline and receipt, while retaining the payload. Missing or changed baseline/state files fail closed.

The generated Unity catalog is packaged in the remote `cards-data` group at the fixed Addressables address `data/ua_cards_unity`. At runtime the selected catalog and its JSON are loaded and validated as one versioned pair before `Ready`. A failed update restores the prior catalog/data pair. Older releases without `cards-data` retain the `Resources/UA-Cards/ua_cards_unity` fallback. Card effect text remains descriptive data consumed by `UACardDatabase`; this workflow does not generate executable battle rules from it.

## Build the release payload

The one-click workflow above is the normal path. For diagnosis, the lower-level build can still be run from the repository root after the RemoteContent image and data sources are synchronized:

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -executeMethod FYP.CardContent.Editor.CardContentPublisher.BuildAll -cardContentTag cards-example.1 -cardContentBaselineRoot CardContentPublish/.runs/cards-example.1.baseline -logFile Logs/card-content-build.log
```

This is a real build command, not an offline verification step; use it only for an explicitly requested release with a prepared baseline. `BuildAll` first verifies the Resources and RemoteContent Unity catalogs are byte-identical, configures the `cards-data` entry plus card-image groups, and then builds Windows (`StandaloneWindows64`, published as `WindowsPlayer`) and Android in sequence. It temporarily enables Addressables remote-catalog output, preserves the dedicated `STEIN_GATE` catalog lineage load path needed for content updates, and sets the bundle `RemoteLoadPath` to the new immutable tag URL. It restores the original target, active profile, remote profile values, remote-catalog settings, and content-state build path even when either build fails.

The payload is written atomically to:

```text
CardContentPublish/cards-example.1/
  content-manifest-windows.json
  content-manifest-android.json
  catalog-windows.json
  catalog-android.json
  addressables-content-state-windows.bin
  addressables-content-state-android.bin
  <new/changed Windows bundle assets only>
  <new/changed Android bundle assets only>
```

The fixed manifest names are the only `releases/latest/download` discovery assets. Everything inside either manifest points to `releases/download/<tag>/…`, never to `latest`. `CatalogHash` is SHA-256 of the exact published catalog bytes, truncated to its first 16 bytes and written as 32 lowercase hexadecimal characters. It is deliberately not the Addressables `.hash` file value.

The publisher parses the actual remote Addressables catalog `m_InternalIds` and matches references against current build results or the predecessor's inherited records, including shared bundles and dependencies. Unknown, missing, duplicate, or local/dynamic references fail closed. New bundle names receive `windows-` or `android-` prefixes; inherited identities retain their names and URLs. The rewritten catalogs and manifests represent the complete set, while inherited bundle bytes are omitted from the payload. A pre-existing `CardContentPublish/<tag>` is an error; do not remove it to reuse a tag.

## Validate and publish

First validate the payload without creating a release. This still checks `gh auth status`; it is a useful dry run before the permanent operation.

```powershell
.\Tools\publish-card-content.ps1 -Tag cards-example.1 -Repository JunyuLim2005/FYP-CardContent -PublishRoot .\CardContentPublish\cards-example.1 -PreviousRoot .\CardContentPublish\.runs\cards-example.1.baseline -ValidateOnly
```

Publish only after validation succeeds:

```powershell
.\Tools\publish-card-content.ps1 -Tag cards-example.1 -Repository JunyuLim2005/FYP-CardContent -PublishRoot .\CardContentPublish\cards-example.1 -PreviousRoot .\CardContentPublish\.runs\cards-example.1.baseline
```

Before upload, the script strictly parses both manifests and checks the exact field set, platform and tag, immutable URL, safe/unique file name, size, SHA-256, Hash128 shape, checked total bytes, and local catalog-byte hash. Schema v2 requires `-PreviousRoot` and `PreviousContentVersion` matching that predecessor. Inherited records must exactly match the predecessor and must not be copied locally; current-tag bundles require local size/SHA checks. Both content-state files are required. Unexpected payload files or bundle names shared by Windows and Android fail closed. Set `FYP_PYTHON` to the intended Python executable when the default `python` command is unsuitable.

The script creates the candidate release as a draft, uploads the reduced payload, then publishes it. If creation or upload fails, it removes only that newly created candidate. After publication it uses unauthenticated public downloads, with bounded exponential retry for release propagation, to fetch both `latest` manifests, both tag-pinned catalogs, every current-tag bundle, both content-state files, and at most one inherited bundle sample per platform. Each inherited sample is fetched at its original owner URL. It verifies catalog hashes, all downloaded bundle sizes/SHA-256, and both state files against their local bytes. If that public verification exhausts its retries, candidate-release cleanup applies only to this failed new release; it never deletes a predecessor. Do not add authorization headers to this public-access check.

The script contains no GitHub token. Authenticate `gh` independently (for example `gh auth login`) and use a repository secret only in CI configuration, never in this repository or command line history.

## Immutable-release rule and rollback

Never overwrite, delete, rename, or re-upload assets for an existing card-content tag. Clients may have cached a catalog or bundle URL from that tag; changing bytes under the same URL defeats the integrity contract.

Every new manifest must include all bundles named by its current catalog, but its release uploads only current-tag bundles plus the catalogs, manifests, and state files. Retained bundles stay available from their original releases. Unity cache identity remains `Name + Hash128`.

To roll back, create a **new** tag (for example `cards-v2026.08.20.2-rollback.1`) whose generated catalog and bundle set represent the prior known-good content, validate it, and publish it as a new release. Do not revive or alter the old tag. Existing clients keep their installed immutable content; clients that discover `latest` receive the new rollback release.

## Interrupted downloads and read-only diagnosis

Player downloads use `Cards/staging/<Name>.<Sha256>.part` on Windows (`<persistentDataPath>/CardContent/staging` on other platforms). `.part` files survive interruption and resume with HTTP `Range: bytes=<existing-length>-`. A valid HTTP 206 must have the matching `Content-Range`; a server that ignores Range and returns HTTP 200 causes one restart from zero. Exact size and SHA-256 validation precede cache import. A complete validated part can be imported without another request and is removed only after successful cache registration; corrupt parts are rejected and removed. Preserve `D:\FYP\Cards` when diagnosing updates.

List partial downloads without changing the cache:

```powershell
Get-ChildItem -LiteralPath 'D:\FYP\Cards\staging' -Filter '*.part' -File -ErrorAction SilentlyContinue | Select-Object Name, Length, LastWriteTime
```

Read an installed manifest's bundle owner tags (the tag inside each immutable URL, which can differ from `ContentVersion`):

```powershell
$manifest = Get-Content -LiteralPath 'D:\FYP\Cards\active-manifest.json' -Raw | ConvertFrom-Json
$manifest | Select-Object SchemaVersion, ContentVersion, PreviousContentVersion, TotalBytes
$manifest.Bundles | Select-Object Name, SizeBytes, @{Name='OwnerTag'; Expression={ ($_.Url -split '/releases/download/')[1].Split('/')[0] }}, Url
```

For an unpublished payload, read `CardContentPublish/<tag>/content-manifest-windows.json` instead. An older owner tag is expected for inherited identities and is not evidence of a stale catalog.

## Local script test

The PowerShell test exercises both `-ValidateOnly` and a fully simulated
draft-create → upload → publish flow. Its fake `gh` command and fake public
downloader also cover retry and release-deletion cleanup, so it makes no real
GitHub calls:

```powershell
.\Tools\tests\publish-card-content.tests.ps1
```
