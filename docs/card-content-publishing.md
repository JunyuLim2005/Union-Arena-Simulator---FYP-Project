# Card content release publishing

Card art content is published as immutable GitHub Release assets, separately from the player build. A release always contains both platform catalogs and every bundle referenced by each catalog.

## Build the release payload

Run this from the repository root after the card source images have been migrated to `Assets/RemoteContent/UA-Cards/images` (Task 10):

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -executeMethod FYP.CardContent.Editor.CardContentPublisher.BuildAll -cardContentTag cards-v2026.08.20.1 -logFile Logs/card-content-build.log
```

`BuildAll` builds Windows (`StandaloneWindows64`, published as `WindowsPlayer`) and Android in sequence. It configures the remote card groups, sets the active Addressables profile's `RemoteLoadPath` to the immutable tag URL, runs a full Addressables content build for each platform, and restores the original Editor target and profile afterwards.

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

The publisher stages both platforms first and moves the merged payload into place only after both builds succeed. A pre-existing `CardContentPublish/<tag>` is an error; do not remove it to reuse a tag.

## Validate and publish

First validate the payload without creating a release. This still checks `gh auth status`; it is a useful dry run before the permanent operation.

```powershell
.\tools\publish-card-content.ps1 -Tag cards-v2026.08.20.1 -Repository JunyuLim2005/FYP -PublishRoot .\CardContentPublish\cards-v2026.08.20.1 -ValidateOnly
```

Publish only after validation succeeds:

```powershell
.\tools\publish-card-content.ps1 -Tag cards-v2026.08.20.1 -Repository JunyuLim2005/FYP -PublishRoot .\CardContentPublish\cards-v2026.08.20.1
```

Before upload, the script strictly parses both manifests and checks every referenced local catalog and bundle: exact field set, platform and tag, immutable URL, safe/unique file name, size, SHA-256, Hash128 shape, checked total bytes, and catalog-byte hash. It also rejects a release root with unexpected files or a bundle asset name shared by Windows and Android.

The script creates the release as a draft, uploads all assets, then publishes it. If creation or upload fails, it removes the incomplete draft rather than letting a partial release become `latest`. After publication it uses unauthenticated `Invoke-WebRequest` calls to download both `latest` manifests, both tag-pinned catalogs, and one bundle from each platform. It verifies catalog hash and sampled bundle size/SHA-256 again. Do not add authorization headers to this public-access check.

The script contains no GitHub token. Authenticate `gh` independently (for example `gh auth login`) and use a repository secret only in CI configuration, never in this repository or command line history.

## Immutable-release rule and rollback

Never overwrite, delete, rename, or re-upload assets for an existing card-content tag. Clients may have cached a catalog or bundle URL from that tag; changing bytes under the same URL defeats the integrity contract.

Every new tag must include all bundles named by its current catalog, including byte-identical bundles retained from the prior release. Unity may then use its hash cache and avoid downloading those repeated assets.

To roll back, create a **new** tag (for example `cards-v2026.08.20.2-rollback.1`) whose generated catalog and bundle set represent the prior known-good content, validate it, and publish it as a new release. Do not revive or alter the old tag. Existing clients keep their installed immutable content; clients that discover `latest` receive the new rollback release.

## Local script test

The PowerShell test uses a fake `gh` command and `-ValidateOnly`; it makes no GitHub calls:

```powershell
.\tools\tests\publish-card-content.tests.ps1
```
