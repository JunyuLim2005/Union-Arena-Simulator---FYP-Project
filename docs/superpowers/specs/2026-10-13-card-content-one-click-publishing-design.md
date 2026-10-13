# Card Content One-Click Publishing Design

**Date:** 2026-10-13

## Goal

Add a local interactive workflow that crawls the complete official Union Arena
card list, keeps `ua_cards_cloud.json` and `ua_cards_unity.json` aligned,
updates Addressable card images and runtime card data, builds Windows and
Android remote content, validates the complete payload, and publishes one
immutable GitHub Release only after the operator types `PUBLISH`.

This workflow updates card images, card metadata, and effect text. It does not
translate arbitrary effect text into executable battle rules.

## Scope and constraints

- `Assets/Resources/UA-Cards/download_images.py` is the single interactive
  entry point.
- `Assets/Resources/UA-Cards/ua-crawler.py` remains responsible for extracting
  official-site records.
- Existing Unity Addressables build code and
  `Tools/publish-card-content.ps1` remain the build and publication authorities.
- A release always contains Windows and Android catalogs and every bundle they
  reference.
- Existing release tags and assets are immutable and cannot be reused,
  overwritten, renamed, or deleted by the workflow.
- The workflow never stores a GitHub token and continues to rely on an
  independently authenticated `gh` session.
- The workflow does not run `git reset`, `git clean`, commit, push, merge, or
  history-rewrite commands.
- Unrelated dirty files are allowed. Pre-existing changes to controlled card
  data, Addressables settings/groups, or the selected publish directory stop
  the workflow before it changes anything.
- Official-site omissions never automatically delete existing cards, images,
  or Unity `.meta` files.
- A tag-scoped local run receipt may authorize resuming an interrupted or
  failed run only when every recorded controlled-file hash still matches.

## Operator interface

The downloader menu gains two commands:

```text
[4] Complete crawl, sync, build, and publish
[5] Full image verification, then build and publish
```

Both commands ask for a new tag such as `cards-v2026.10.13.1`. They run every
non-destructive step through local payload validation, print a final summary,
then require the exact uppercase input `PUBLISH`. Any other input exits without
creating a GitHub Release. Command 5 differs only in its image verification
policy.

## Modules and interfaces

### Crawler module

The crawler interface accepts an output path and either produces one complete,
validated JSON array there or exits unsuccessfully. It crawls every title
returned by the official site; it no longer starts at a fixed title.

Any title-list failure, card-list failure, card-detail failure, parse failure,
or interruption fails the whole crawl. The crawler does not write the
production `ua_cards_cloud.json` while crawling and does not turn a partial
result into success. Its command-line process returns a nonzero exit code on
failure so the orchestrator can stop reliably.

### Publishing orchestrator module

`download_images.py` exposes one deep orchestration interface conceptually
equivalent to `run_publish_pipeline(tag, full_image_verification=False)`. It
hides preflight checks, crawl invocation, merge and conversion, image staging,
source synchronization, Unity invocation, local payload validation, operator
confirmation, and final publication.

It delegates rather than reimplementing:

- crawling and parsing to `ua-crawler.py`;
- Addressables group configuration and two-platform content construction to
  `FYP.CardContent.Editor.CardContentPublisher.BuildAll`;
- manifest and release validation, draft creation, upload, publication,
  anonymous download verification, and failed-release cleanup to
  `Tools/publish-card-content.ps1`.

### Runtime card-data module

The Card Content runtime owner holds the validated card-data JSON selected for
the active catalog. The Card Content bootstrap does not report `Ready` for a
new data-enabled content version until its data asset is loaded and validated.
`UACardDatabase` reads this prepared JSON synchronously when its scene starts,
falling back to the built-in Resources JSON only for catalogs that predate the
remote-data address.

## End-to-end data flow

```text
menu command 4 or 5
  -> enter a new immutable tag
  -> preflight tools, authentication, tag, paths, and controlled dirty state
  -> crawl every official title into a temporary cloud JSON
  -> validate and merge with retained existing records
  -> generate a temporary unity JSON
  -> prove cloud/unity alignment
  -> stage required card-image downloads
  -> atomically commit both production JSON files
  -> synchronize changed images into RemoteContent/images
  -> mirror unity JSON into RemoteContent/data
  -> run Unity BuildAll for Windows and Android
  -> run publish-card-content.ps1 -ValidateOnly
  -> print the release summary
  -> require exact PUBLISH confirmation
  -> run publish-card-content.ps1 for the real release
  -> perform the script's anonymous public-download verification
```

## Canonical and generated files

The two production authoring JSON files remain:

```text
Assets/Resources/UA-Cards/ua_cards_cloud.json
Assets/Resources/UA-Cards/ua_cards_unity.json
```

`ua_cards_cloud.json` retains official HTTPS image URLs and is the comparison
source for detecting URL changes. It is not consumed directly at runtime.

`ua_cards_unity.json` contains the aligned game-facing card records. Its
`ImageUrl` values use logical addresses such as
`images/UA44BT_EVA-1-001C`. It remains in Resources as a compatibility fallback
and is mirrored byte-for-byte to:

```text
Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json
```

The canonical Addressables image source is:

```text
Assets/RemoteContent/UA-Cards/images/
```

`Assets/Resources/UA-Cards/images` is not used as an intermediate source.

## Crawl merge and alignment rules

The crawler result is normalized before it can replace either production JSON.

1. Records require a non-empty `CardId` and the expected card-data shape.
2. For duplicate `CardId` values, a normal official image is preferred over an
   `_p1` parallel image.
3. If duplicate records remain at the same priority and are not identical, the
   run fails instead of silently choosing one.
4. New `CardId` values are added.
5. Existing `CardId` values are updated from the successful crawl.
6. Old `CardId` values omitted by this crawl are retained and reported. They
   are not deleted automatically.
7. The merged cloud data is the sole input to unity-JSON generation.

Before committing, the two generated arrays must have identical ordered
`CardId` sets and identical game-data fields. Their only intentional difference
is `ImageUrl`: cloud records keep the official HTTPS URL, while unity records
use a unique `images/<safe filename>` address. Invalid filenames, address
collisions, empty records, and ambiguous duplicates fail closed.

Both production JSON files are first written and parsed in temporary storage.
They are committed with replace-and-rollback semantics so a failure during the
second replacement restores the prior pair rather than leaving mismatched
files.

## Image update policies

### Normal incremental mode

Command 4 downloads an image when any of these conditions is true:

- the card is new;
- the official image URL changed from the previous cloud record;
- the canonical RemoteContent PNG is absent;
- the existing file is empty or fails image-header validation.

Other valid existing files are not requested again.

### Full verification mode

Command 5 downloads every current official image into temporary storage and
compares its SHA-256 with the canonical RemoteContent file. Equal files are not
rewritten. Different or missing files are synchronized. This detects server
content changes beneath an unchanged URL, at the cost of potentially several
hours of requests.

### Synchronization guarantees

All required downloads complete and pass content-type, non-empty-file, and
image-header validation before canonical files are modified. Existing PNG
replacement never rewrites or removes its `.meta`, preserving the Unity GUID.
New PNGs are allowed to receive new Unity-generated `.meta` files. Records
retained because they were omitted by the crawl retain their existing images
and `.meta` files.

The two authoring JSON files, the RemoteContent JSON mirror, and every touched
PNG form one source-sync transaction. The orchestrator keeps exact temporary
backups of replaced files and a list of newly created files until every
replacement succeeds. A filesystem failure restores replaced files and removes
only files created by that transaction, before Unity is invoked.

## Addressables data delivery

The group configurator creates or updates a remote group:

```text
Group:   cards-data
Address: data/ua_cards_unity
Asset:   Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json
```

It uses the same remote build/load profile variables as card-image groups. The
publisher therefore places the data bundle, image bundles, and catalog in the
same immutable release tag without changing the strict schema-1 manifest.

At runtime:

1. The coordinator loads the installed catalog, then fetches and compares the
   latest manifest as it does today.
2. Missing bundles are downloaded, hash-verified, and cached.
3. The selected catalog is activated.
4. The runtime loads `data/ua_cards_unity` as an Addressable `TextAsset` and
   validates that it is a JSON array with unique non-empty CardIds and valid
   logical image addresses.
5. Only then does a data-enabled version become `Ready` and permit the next
   scene to load.
6. `UACardDatabase.Awake()` consumes the prepared JSON from the runtime owner.

Image and data selection is atomic at the content-version level. If the latest
version cannot download, activate, or validate, the coordinator may use the
complete previous version, including that version's catalog and data asset. It
must not combine the latest JSON with old image bundles or the reverse.

Catalogs published before `data/ua_cards_unity` existed remain compatible. If
that exact address is absent, the database uses the Resources JSON bundled with
the Player and logs the compatibility fallback. Newly published payloads are
required by editor validation to contain the address, so a missing data asset
in a new build is a build failure rather than a runtime fallback.

Old Player builds continue to understand the unchanged schema-1 manifest and
ignore the extra Addressable asset; they keep using their built-in JSON.

## Preflight and publication safety

Before crawling, the orchestrator verifies:

- the selected tag matches the existing safe-tag contract;
- no GitHub Release already exists for the tag;
- the Unity executable is configured and exists;
- Python dependencies are importable;
- `gh auth status` succeeds;
- the PowerShell publishing script exists;
- controlled source/settings paths have no pre-existing user changes;
- the selected local publish output cannot conflict with mismatched content.

The workflow may reuse a local `CardContentPublish/<tag>` only if the tag does
not exist remotely and a fresh validation proves that every artifact matches
the current synchronized inputs. Otherwise it stops and requires a new tag or
explicit manual cleanup; it does not delete an ambiguous directory.

After source synchronization, the orchestrator writes an ignored, tag-scoped
run receipt containing the workflow phase and SHA-256 values for every
controlled output. If Unity, local validation, confirmation, or publication
stops the run, the same tag may resume only when those hashes match exactly.
Missing receipts, a different tag, or any hash mismatch are treated as
unrecognized user changes and fail the controlled-dirty-state preflight. The
receipt contains no token or credential and is removed after successful public
verification.

The final summary includes tag, total cards, new cards, updated records,
retained omissions, new images, changed images, unchanged images, Windows and
Android build status, and payload validation status.

The real publishing command is unreachable until local validation succeeds and
the operator types exact uppercase `PUBLISH`.

## Failure behavior

- Crawl, parsing, merge, conversion, or image-download failure leaves both
  production JSON files and canonical images unchanged.
- A source-sync success followed by a Unity build failure leaves a complete,
  internally aligned, unpublished source state for diagnosis and retry. It
  never publishes partial content.
- A Unity failure prevents either validation or publication from running.
- A local payload-validation failure prevents release creation and does not
  show the publication confirmation.
- Any confirmation other than exact `PUBLISH` exits successfully without
  creating a Release and retains the locally validated payload.
- The existing publisher creates a draft first and deletes a newly created
  release when creation or upload fails.
- If anonymous public verification fails after publication, the publisher
  deletes the new Release; if cleanup also fails, it reports the exact manual
  deletion command.
- Cancellation is failure at every pre-publication phase and cannot turn staged
  output into production output.

## Testing

Python tests use standard-library `unittest`, temporary directories, fake HTTP
responses, fake Unity, fake PowerShell, and fake `gh`. They never contact the
official site or GitHub and cover:

- complete-title crawling;
- all-or-nothing crawler failure and nonzero process status;
- new, updated, and retained-omission merges;
- normal-over-parallel selection and ambiguous-duplicate rejection;
- exact cloud/unity alignment and address conversion;
- incremental and full-verification image policies;
- equal-hash non-replacement and `.meta` preservation;
- download failure leaving production state untouched;
- source-sync replacement failure rolling the entire source transaction back;
- controlled dirty-state rejection and unrelated dirty-state allowance;
- exact-hash receipt resume and modified-after-receipt rejection;
- nonexistent and pre-existing release tags;
- Unity and ValidateOnly failure short-circuiting;
- exact confirmation handling; and
- exactly one real-publish invocation after confirmation.

Unity EditMode and PlayMode tests cover:

- deterministic `cards-data` group configuration;
- catalog/payload inclusion of `data/ua_cards_unity`;
- valid remote data reaching `UACardDatabase`;
- malformed or duplicate-card remote data preventing a new version from
  becoming Ready;
- complete old-version image-and-data fallback;
- legacy-catalog Resources fallback; and
- new metadata and effect text becoming available through the existing card
  database interface.

The final manual acceptance run uses a new tag, pauses before confirmation for
artifact inspection, publishes once, passes anonymous public verification,
starts a Player to download the update, verifies new art and data, then restarts
offline to prove the installed version remains usable.

## Out of scope

- Converting effect text into executable battle behavior.
- Automatic deletion of cards or images missing from one crawl.
- Background CI publication without operator confirmation.
- A new release-manifest schema.
- Git commits, pushes, merges, or repository-history cleanup.
- Refactoring unrelated card, network, battle, or UI systems.
