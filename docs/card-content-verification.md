# Card content verification record

## Status: migration blocked

No card-art source has moved. The legacy source has 9,438 PNG files and 9,438
paired metadata files, not the planned 9,439.

## Local recovery package

The ignored `CardContentPublish/source-archives` staging directory contains a
provisional `cards-v2026.08.24.1` package only. It has 110 ZIP archives plus a
local schema-v2 index, with 9,438 indexed PNG/.meta pairs and 1.699 GiB total
staged bytes. Its URLs are provisional and were not committed as a final index.

The restricted restore tool restored the package to a new empty temporary root.
The post-restore comparison found:

| Check | Result |
| --- | --- |
| PNG files | 9,438 source / 9,438 restored |
| `.png.meta` files | 9,438 source / 9,438 restored |
| Missing or extra files | 0 / 0 |
| Per-file SHA-256 mismatches | 0 |
| Metadata GUID mismatches | 0 |

Focused archive tests passed: 25 total, 25 passed, 0 failed
(`Logs/task10-migration-restore-green.xml`).

## Gates not met

- No authenticated GitHub publisher is available; anonymous repository lookup
  returns 404 and the Git remote has a local TLS issuer-chain failure.
- No anonymous public release asset has been downloaded and verified.
- Android Playback Engine is not present in the installed Unity editor.
- Windows/Android Addressables content, player builds, offline catalog fixture,
  and fault matrix have not been run.

The source tree must remain unchanged until the public-release and Android
build gates are met. TLS validation and repository visibility must not be
changed without explicit authorization.
