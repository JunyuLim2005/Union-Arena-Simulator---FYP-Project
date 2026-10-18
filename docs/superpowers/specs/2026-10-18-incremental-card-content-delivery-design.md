# Incremental Card Content Delivery Design

## Goal

Make card-content releases incremental after `STEIN_GATE`: unchanged bundles
remain available from their original immutable GitHub Release, players download
only new or changed bundles, and an interrupted bundle download resumes from a
durable `.part` file. Split the current monolithic `UAPR` image bundle by work
code so adding one work's promotional cards does not invalidate every `UAPR`
image.

The existing `D:\FYP\Cards` Unity cache is preserved. `STEIN_GATE` remains the
installed full-content baseline.

## Release Model

GitHub Releases remain immutable. A release owns only the bundles first
introduced by that release, plus its catalogs, manifests, and Addressables
content-state files. A current catalog may therefore contain bundle URLs from
several older release tags.

Every manifest bundle record contains its exact immutable URL, size, Hash128,
and SHA-256. New or changed bundles use the new tag URL. An unchanged bundle
retains the URL recorded by the previous manifest. No bundle URL may use
`latest`.

A new installation reads the latest manifest and follows each bundle's exact
URL across the release lineage. An existing installation uses Unity's bundle
name and Hash128 cache identity, so it downloads only records it does not
already have.

Old releases become runtime dependencies and must not be deleted, renamed, or
have assets replaced. Rollback is always a new immutable tag whose catalog and
manifest refer to previously verified bundle records.

## Manifest Schema

The incremental publisher introduces manifest schema version 2. Version 2 adds
the immediately preceding content version while retaining a complete current
bundle list:

- `SchemaVersion`: `2`.
- `ContentVersion`: the new immutable tag.
- `PreviousContentVersion`: the latest verified predecessor tag.
- `Platform`: `WindowsPlayer` or `Android`.
- `CatalogUrl` and `CatalogHash`: the new platform catalog and its byte hash.
- `TotalBytes`: the checked sum of all current bundle sizes, including inherited
  bundles.
- `Bundles`: the complete current bundle set. Each record's `Url` identifies the
  release that owns its bytes.

The runtime accepts both the current version-1 `STEIN_GATE` manifest and version
2. Version 1 is a valid lineage root. Unknown schema versions fail closed.

## Build Baseline and Content Updates

Each successfully published version includes:

- `addressables-content-state-windows.bin`
- `addressables-content-state-android.bin`

The files are publisher inputs only and are not read by players. The one-click
workflow downloads the latest verified pair before building the next version.
It verifies that the predecessor tag and both platform manifests agree before
using them.

The first incremental migration release performs a full deterministic build
instead of trusting the unpublished `STEIN_GATE` state files. Its result is
compared with the published `STEIN_GATE` manifests by platform-prefixed bundle
name, Hash128, size, and SHA-256. Exact matches inherit their `STEIN_GATE` URL;
new or different bundles use the migration tag URL. The migration release then
publishes its generated content-state files and becomes the trusted baseline
for later `BuildContentUpdate` runs.

Subsequent releases run Unity's `ContentUpdateScript.BuildContentUpdate` once
per platform with the predecessor's matching state file. A build failure,
validation failure, cancelled confirmation, or failed public verification does
not advance the baseline.

Addressables 2.7.6 requires the `RemoteCatalogLoadPath` stored in the prior
content state to equal the value used by every content-update build. The
publisher therefore keeps this build-only value pinned to the `STEIN_GATE`
lineage-root catalog base URL for both the migration build and every later
update. Card bundle group load paths may still use the candidate tag before the
catalog is lineage-rewritten. Players do not discover card catalogs through
the pinned build value; the runtime continues to fetch the latest manifest and
load its exact immutable `CatalogUrl`. The publisher restores the operator's
original Addressables profile values after either success or failure.

The generated catalog is rewritten so every remote bundle InternalId exactly
matches the selected manifest URL. The release payload contains only bundles
whose URL belongs to the new tag. Catalogs, manifests, and both content-state
files are always uploaded for the new tag.

## UAPR Bundle Partitioning

Normal card images retain their current outer-set grouping, such as
`cards-ua44bt` or `cards-ex05bt`. Only the `UAPR` prefix gains a second grouping
component.

For an image name beginning with `UAPR_`, the work code is the first token after
`UAPR_`, ending at the next `-` or `_`:

```text
UAPR_EVA-1-010C.png  -> cards-uapr-eva
UAPR_EVA-P-001.png   -> cards-uapr-eva
UAPR_IMS_AP04.png    -> cards-uapr-ims
UAPR_2026-AP01.png   -> cards-uapr-2026
```

Work-set suffixes such as `-1`, `-3`, `-P`, and `-AP01` do not create separate
groups. Year-only action-point cards use the year as their group key. Invalid or
empty work codes stop configuration before Addressables settings are mutated.

The configurator creates `cards-uapr-<work>` groups with the same remote paths,
labels, and `PackTogether` policy as other card groups. It also removes obsolete
managed entries/groups only after the complete new plan validates, while
leaving unrelated user-created Addressables groups untouched.

Moving from `cards-uapr` to the work groups changes every UAPR image's bundle
identity. The migration release therefore causes one accepted download of
approximately 192 MB for existing players. The old monolithic bundle remains in
`STEIN_GATE` but is no longer referenced. Later changes affect only the relevant
work bundle.

## Resumable Bundle Downloads

An incomplete bundle is stored under the existing staging root as:

```text
<safe-bundle-name>.<sha256>.part
```

The SHA-256 in the path prevents bytes from one immutable record being appended
to another. The coordinator still stages bundles sequentially.

Download behavior is:

1. If no `.part` exists, request the complete file.
2. If its length is between zero and the expected size, send
   `Range: bytes=<length>-`.
3. Accept an append only for HTTP `206` with a valid `Content-Range` whose start
   equals the existing length and whose total equals the manifest size.
4. If the server answers `200`, truncate the part and restart that bundle from
   byte zero; this is the compatibility path for servers without Range support.
5. If the part already has the expected size, skip the network request and
   validate it.
6. Reject an oversized part, inconsistent range, wrong final size, or wrong
   SHA-256. Remove only that invalid part and allow a clean retry.
7. Import a validated file into Unity's cache using the manifest bundle name and
   Hash128. Delete the `.part` only after Unity confirms that cache identity.

Cancellation, process exit, timeouts, connection resets, and retryable HTTP
failures preserve the valid partial file. Progress begins at its existing byte
count. Obsolete `.tmp` cleanup must not delete recognized `.part` files.

## Validation and Publication

Before creating a draft release, the publisher validates both complete version-2
manifests and their catalogs:

- Every current-tag bundle has exactly one local payload file with matching
  size, Hash128 shape, and SHA-256.
- Every inherited record is byte-for-byte metadata-identical to a record in the
  predecessor lineage.
- Every catalog remote bundle InternalId equals its manifest URL.
- Every inherited URL names an immutable ancestor tag in the configured public
  repository.
- Platform prefixes remain distinct and Windows/Android state files cannot be
  exchanged.
- Missing ancestors, lineage cycles, mutable URLs, unexpected local files, and
  unreferenced current-tag bundles fail closed.

The publisher creates a draft, uploads the reduced payload, publishes it, and
performs unauthenticated public verification. It verifies both latest manifests,
both new catalogs, every new bundle's metadata, and at least one inherited
record per platform. If verification fails, it removes the new release and does
not advance the local receipt.

The one-click receipt records predecessor manifests, state-file hashes,
lineage-rewritten catalogs, current payload hashes, and the current phase. A
resume is allowed only when all controlled hashes still match.

## Failure and Recovery

- A failed content update leaves the predecessor release and local active
  version usable.
- A candidate catalog/data failure restores the prior catalog/data pair through
  the existing runtime transaction.
- A corrupt partial download affects only its named bundle.
- A missing or unverifiable predecessor state stops before Unity builds.
- The operator may force a new full baseline build under a new tag; this never
  mutates an existing tag.
- No recovery path clears `D:\FYP\Cards` or Unity's valid bundle cache.

## Tests

Editor and Python/PowerShell tests cover:

- Stable `UAPR` work-code parsing, including `EVA-1`, `EVA-P`, `IMS_AP04`, and
  year AP cards.
- Idempotent group configuration and safe retirement of the monolithic managed
  `cards-uapr` group.
- Migration output that reuses unchanged `STEIN_GATE` records and uploads the
  split UAPR bundles only where identities changed.
- A later UAPR-only change that produces the corresponding work bundle plus
  `cards-data`, catalog, manifest, and state artifacts.
- Version-1-to-version-2 parsing and Windows/Android lineage isolation.
- Rejection of missing ancestors, cycles, mutable URLs, altered inherited
  records, wrong-platform state, and extra payload files.
- HTTP `206` append, `200` restart, completed-part validation, cancellation and
  connection-failure preservation, bad range rejection, corrupt part reset,
  successful cache import, and accurate resumed progress.
- A fake end-to-end option 4/5 run that performs no real crawl, Unity build, or
  GitHub release but proves command ordering, receipt safety, reduced payload,
  and exact `PUBLISH` confirmation.

## Out of Scope

- Deleting or compacting historical GitHub Releases.
- Binary delta patches within one AssetBundle.
- Parallel bundle downloads.
- Replacing GitHub Releases with a CDN or object store.
- Changing card addresses or the `ua_cards_unity.json` data contract.
