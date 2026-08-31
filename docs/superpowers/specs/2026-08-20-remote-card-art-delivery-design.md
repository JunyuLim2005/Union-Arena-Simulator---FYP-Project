# Remote Card Art Delivery Design

## Summary

Move all Union Arena card images out of Unity `Resources` and deliver them as
remote Addressables content hosted by public GitHub Releases. A new installation
must download and validate all card-art bundles before entering the game. Later
starts may continue with a complete cached version when an update check or update
download fails.

The system targets Windows first and must preserve a path to Android. Windows and
Android receive separate platform-built bundles so Unity can use the appropriate
texture compression for each platform.

This work also removes the original card images from the main Git repository's
entire history after a verified backup. Generated player content and prefix-based
source PNG archives will live in GitHub Release assets instead of normal Git
commits.

## Current State

- Unity version: 6000.3.9f1.
- `Assets/Resources/UA-Cards` contains 9,439 PNG files, approximately 1.69 GiB.
- Because the PNGs are under `Resources`, Unity includes them in every player
  build.
- `UACardDatabase.GetCardSprite` synchronously calls `Resources.Load<Sprite>`.
- Card metadata and effect rules are small JSON files under `Resources`.
- A partial per-image HTTP cache exists in `BaseCardDatabase`, but current UI
  paths do not use it and it does not provide package versioning or atomic
  updates.
- Git tracks 18,876 image-related files including `.meta` files. The packed Git
  object database is approximately 1.69 GiB.

## Goals

1. Exclude all card images from Windows and Android player builds.
2. Download all required card art on first start with visible byte progress.
3. Cache successful downloads across starts.
4. Download only changed content groups on later content releases.
5. Keep a complete old content version playable if an update fails.
6. Support mobile-data confirmation and recoverable interrupted downloads.
7. Avoid embedding GitHub credentials in the player.
8. Remove card images from the main repository's current tree and Git history.

## Non-goals

- Protecting card images from extraction after they reach a player's device.
- Updating gameplay rules or executable code through the content system.
- Building a custom CDN, authenticated download service, or patch protocol.
- Rewriting Git history before remote backups and recovery checks pass.
- Automatically deleting the existing local repository after migration.

## Chosen Approach

Use Unity Addressables with remote AssetBundles. GitHub Releases provides public
HTTPS hosting, so the player needs no token. A small platform-specific manifest
provides release discovery, immutable catalog URLs, bundle sizes, and hashes.

Raw ZIP delivery was rejected because Android would store and decode the original
1.69 GiB PNG set at runtime and would lose Unity's platform texture import and
compression pipeline. A custom AssetBundle implementation was rejected because
it would duplicate Addressables dependency, cache, and lifetime management.

GitHub Releases is suitable for the expected project scale but is not treated as
a permanent CDN guarantee. All remote base URLs must be configuration values so
the same content format can move to object storage later without changing card
addresses or UI callers.

## Content Layout

### Unity source layout

Move source images from:

`Assets/Resources/UA-Cards/images`

to a locally restored, Git-ignored source directory such as:

`Assets/RemoteContent/UA-Cards/images`

The card JSON and effect-rule JSON remain local `Resources` assets. They are
small and are currently part of the game's gameplay-data contract.

An editor setup command reads a small tracked source-art index and restores the
required prefix-based source archives when a developer clone does not have them.
An unchanged source archive is not uploaded again for every player-content
release. Existing importer behavior must be retained in an editor importer or
deterministic import preset, so restoring PNGs creates equivalent Sprite assets
without depending on historical `.meta` files.

### Addresses and groups

Preserve existing logical paths such as `images/UA44BT_EVA-1-001C` as
Addressable addresses. This minimizes card JSON changes.

Assign each image to a stable group based on the filename prefix before the
first underscore:

- `UA44BT_*` -> `cards-ua44bt`
- `UA47BT_*` -> `cards-ua47bt`
- `UAPR_*` -> `cards-uapr`

All card images also receive the label `ua-card-images`. A deterministic editor
tool owns address, label, and group assignment. Adding one series must not
reshuffle assets from unrelated groups.

Each group uses a remote build path and remote load path. No player scene,
prefab, `Resources` directory, or local Addressables group may directly include
the card images. Windows and Android content builds use distinct catalog and
bundle names.

## Runtime Components

### `CardContentBootstrapper`

Owns the start-up state machine:

1. Initialize Addressables.
2. Establish whether a complete active content version is cached.
3. Fetch the latest platform manifest.
4. If no complete local version exists, require a successful full download.
5. If a complete version exists, stage only missing or changed bundles.
6. Validate every staged bundle.
7. Activate the new catalog only after all required bundles succeed.
8. Continue to the main scene with the old catalog if an optional update fails.

The bootstrapper exposes explicit states for checking, awaiting mobile-data
consent, insufficient-space warning, downloading, validating, ready, retryable
failure, and fatal first-install failure.

### `CardContentManifest`

The platform manifest contains:

- schema version;
- content version;
- target platform;
- immutable catalog URL and catalog hash;
- total compressed download bytes;
- each bundle's immutable URL, byte size, Addressables/AssetBundle hash, and
  SHA-256 digest.

The fixed discovery URLs are:

- `releases/latest/download/content-manifest-windows.json`
- `releases/latest/download/content-manifest-android.json`

URLs inside a manifest reference the concrete release tag, not `latest`. This
keeps an installed old version reproducible while newer releases exist.

### `UACardSpriteProvider`

Replaces direct card-image `Resources.Load` calls. It accepts the existing
logical image address and loads a `Sprite` asynchronously through Addressables.
It owns handles, coalesces duplicate in-flight requests, returns a shared
placeholder while callers wait, and releases handles when no UI consumer needs
them.

The provider uses bounded caching or reference-counted handles; it must not keep
all 9,439 decoded textures resident. Existing deck builder, battle, selection,
detail, and zone-viewer callers migrate to the provider's asynchronous contract.

### Download UI

The first-start screen shows downloaded bytes, total bytes, percentage, current
group, transfer speed, retry, and exit. Progress uses byte counts rather than
only Addressables operation percentages.

On Android, `CarrierDataNetwork` triggers a clear estimated-size warning and
requires confirmation. The player may proceed on mobile data. Network type
detection is advisory because mobile operating systems can report it
imperfectly.

Available-space checking is best effort and includes a safety margin for cache
metadata and temporary writes. Any platform storage error remains a recoverable,
plain-language download failure even if the preflight estimate was inaccurate.

## Atomic Update Strategy

The currently active catalog remains authoritative while an update is staged.
The updater compares the new manifest with Unity's bundle cache and downloads
only hashes that are not already cached. Completed bundles survive cancellation
or process exit.

The updater must not call the catalog activation/update step until every bundle
required by the new manifest has passed size and hash validation. After success,
it activates the new catalog and atomically replaces a small active-version
record. If staging fails, it removes incomplete temporary data and continues
with the prior locator and cached bundles.

On a first installation there is no fallback version, so failure leaves the
player on the download screen with retry and exit options. On later starts,
failure produces a non-blocking update notice and enters the game with the last
complete version.

Old GitHub Releases must remain available while installed clients can reference
them. Release deletion is a deliberate maintenance operation, not part of the
publisher script.

## Publishing Workflow

An editor/publisher tool performs these steps for both target platforms:

1. Validate source presence, unique addresses, stable group mapping, and importer
   settings.
2. Build or update remote Addressables content for Windows.
3. Build or update remote Addressables content for Android.
4. Generate platform manifests from actual output files.
5. Verify that all manifest sizes and hashes match the files on disk.
6. Create a release tag such as `cards-v2026.08.20.1`.
7. Upload catalogs, hashes, bundles, and manifests as GitHub Release assets,
   using a script or `gh` CLI.
8. Upload only new or changed prefix-based source-art archives and update the
   tracked source-art index with their immutable release URLs and SHA-256
   digests.
9. Download the two public `latest` manifests and sample immutable assets to
   verify the published release before announcing it.

Generated Addressables server output and restored source images are ignored by
normal Git. GitHub Actions is not required initially because a local publisher
avoids CI Unity-license setup. Automation can be added later without changing
the player protocol.

## Git Repository Cleanup

The repository is currently used by one developer, so a history rewrite is
acceptable after explicit execution approval. Cleanup occurs only after every
indexed source archive and all player bundles are independently downloadable.

Safety sequence:

1. Preserve unrelated dirty working-tree changes.
2. Create a complete local Git bundle backup and verify that Git can list its
   heads and tags.
3. Publish and verify downloadable source-art archives for every indexed prefix.
4. Commit the new ignore rules, source-restoration tooling, Addressables setup,
   and removal of tracked source art.
5. Create a fresh mirror clone in a temporary directory.
6. Run `git filter-repo` in the mirror to remove the historical
   `Assets/Resources/UA-Cards/images` tree, including historical image metadata.
7. Inspect rewritten refs and repository object size.
8. Force-push rewritten branches and tags from the mirror.
9. Make a fresh normal clone and verify Unity project files, history, and reduced
   object size.
10. Retain the original local repository and Git bundle as recovery copies until
    the new clone and published content have been tested.

No history rewrite, force push, backup deletion, or old-repository deletion is
combined into an unattended command. Exact target paths and refs are printed and
checked before each destructive operation.

Git LFS is not selected. It would add storage and bandwidth quota concerns for
the current art set and would still require a history migration to remove the
existing normal Git blobs.

## Error Handling

- Manifest unavailable with complete cache: enter using the active version and
  show a non-blocking notice.
- Manifest unavailable without complete cache: show retry and exit.
- Interrupted download: retain completed bundles and resume missing hashes.
- Size or digest mismatch: discard that bundle and retry with a bounded count.
- Catalog activation failure: retain the old active version.
- Insufficient storage: show required and available estimates and do not begin
  the full download.
- Card address missing after activation: show the placeholder, log the content
  version and address, and keep the UI functional.
- Cache cleared by the OS: treat the next start as an incomplete installation and
  return to the required download screen.

## Verification

### Edit-mode tests

- Filename prefixes map deterministically to expected groups.
- Addresses are unique and match JSON image paths.
- Manifest serialization, platform selection, size totals, and hashes are
  deterministic.
- Invalid or missing source art fails publishing before upload.

### Play-mode and integration tests

- Clean installation downloads all content and enters the game.
- Process termination resumes without redownloading completed bundles.
- A modified group downloads while unchanged hashes stay cached.
- Manifest, bundle, and catalog failures follow first-install and update fallback
  rules.
- A failed staged update never replaces the active catalog.
- Fast deck scrolling and repeated battle/detail transitions do not leak handles
  or retain unbounded decoded textures.
- Android mobile-data consent, storage failure, and cleared-cache paths work.

### Build verification

- Windows and Android build reports contain no card-art textures or local
  card-art bundles.
- A clean-machine Windows player completes first start against the public
  release.
- An Android development build downloads Android-specific bundles and renders
  representative cards correctly.
- Offline start succeeds after a complete cache and fails clearly before one.
- A fresh clone after history rewriting has a substantially smaller Git object
  database and can restore source art through the documented tool.

## Delivery Order

1. Add Addressables and deterministic remote-content configuration.
2. Add publisher manifest generation and local verification.
3. Implement bootstrap download, staging, activation, and download UI.
4. Implement `UACardSpriteProvider` and migrate UI callers.
5. Produce and test Windows and Android content releases.
6. Verify player builds exclude card art and all fallback paths work.
7. Publish and verify all indexed source-art recovery archives.
8. Commit removal/ignore changes, back up Git, and perform the separately
   verified history rewrite.
