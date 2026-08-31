# Card content release publishing

Card content is published from the private game repository to the separate public repository `JunyuLim2005/FYP-CardContent`. Keep the game repository private; clients discover and download only the public repository's immutable Release assets.

Card art content is published as immutable GitHub Release assets, separately from the player build. A release always contains both platform catalogs and every bundle referenced by each catalog.

## Build the release payload

Run this from the repository root after the card source images have been migrated to `Assets/RemoteContent/UA-Cards/images` (Task 10):

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -executeMethod FYP.CardContent.Editor.CardContentPublisher.BuildAll -cardContentTag cards-v2026.08.20.1 -logFile Logs/card-content-build.log
```

`BuildAll` builds Windows (`StandaloneWindows64`, published as `WindowsPlayer`) and Android in sequence. It temporarily enables Addressables remote-catalog output and binds both remote-catalog paths to the configured remote profile variables, then sets the active profile's `RemoteLoadPath` to the immutable tag URL. It restores the original target, active profile, remote profile values, and remote-catalog settings even when either build fails.

The payload is written atomically to:

```text
CardContentPublish/cards-v2026.08.20.1/
  content-manifest-windows.json
  content-manifest-android.json
  catalog-windows.json
  catalog-android.json
  <all Windows bundle assets>
  <all Android bundle assets>
```

The fixed manifest names are the only `releases/latest/download` discovery assets. Everything inside either manifest points to `releases/download/<tag>/…`, never to `latest`. `CatalogHash` is SHA-256 of the exact published catalog bytes, truncated to its first 16 bytes and written as 32 lowercase hexadecimal characters. It is deliberately not the Addressables `.hash` file value.

The publisher parses the actual remote Addressables catalog `m_InternalIds` and requires an exact one-to-one mapping to every remote build result, including shared bundles and dependencies. Unknown, missing, duplicate, or local/dynamic references fail closed. Before copying, it prefixes every published bundle name with `windows-` or `android-` and rewrites the corresponding catalog internal IDs, so the two platform payloads can be merged without changing card groups or addresses. A pre-existing `CardContentPublish/<tag>` is an error; do not remove it to reuse a tag.

## Validate and publish

First validate the payload without creating a release. This still checks `gh auth status`; it is a useful dry run before the permanent operation.

```powershell
.\Tools\publish-card-content.ps1 -Tag cards-v2026.08.20.1 -Repository JunyuLim2005/FYP-CardContent -PublishRoot .\CardContentPublish\cards-v2026.08.20.1 -ValidateOnly
```

Publish only after validation succeeds:

```powershell
.\Tools\publish-card-content.ps1 -Tag cards-v2026.08.20.1 -Repository JunyuLim2005/FYP-CardContent -PublishRoot .\CardContentPublish\cards-v2026.08.20.1
```

Before upload, the script strictly parses both manifests and checks every referenced local catalog and bundle: exact field set, platform and tag, immutable URL, safe/unique file name, size, SHA-256, Hash128 shape, checked total bytes, and catalog-byte hash. It also rejects a release root with unexpected files or a bundle asset name shared by Windows and Android.

The script creates the release as a draft, uploads all assets, then publishes it. If creation or upload fails, it removes the newly created release rather than letting a partial release become `latest`. After publication it uses unauthenticated public downloads, with bounded exponential retry for release propagation, to fetch both `latest` manifests, both tag-pinned catalogs, and one bundle from each platform. It verifies catalog hash and sampled bundle size/SHA-256 again. If that public verification exhausts its retries, the script deletes the new release and reports the manual deletion command if that cleanup also fails. Do not add authorization headers to this public-access check.

The script contains no GitHub token. Authenticate `gh` independently (for example `gh auth login`) and use a repository secret only in CI configuration, never in this repository or command line history.

## Immutable-release rule and rollback

Never overwrite, delete, rename, or re-upload assets for an existing card-content tag. Clients may have cached a catalog or bundle URL from that tag; changing bytes under the same URL defeats the integrity contract.

Every new tag must include all bundles named by its current catalog, including byte-identical bundles retained from the prior release. Unity may then use its hash cache and avoid downloading those repeated assets.

To roll back, create a **new** tag (for example `cards-v2026.08.20.2-rollback.1`) whose generated catalog and bundle set represent the prior known-good content, validate it, and publish it as a new release. Do not revive or alter the old tag. Existing clients keep their installed immutable content; clients that discover `latest` receive the new rollback release.

## Local script test

The PowerShell test exercises both `-ValidateOnly` and a fully simulated
draft-create → upload → publish flow. Its fake `gh` command and fake public
downloader also cover retry and release-deletion cleanup, so it makes no real
GitHub calls:

```powershell
.\Tools\tests\publish-card-content.tests.ps1
```
