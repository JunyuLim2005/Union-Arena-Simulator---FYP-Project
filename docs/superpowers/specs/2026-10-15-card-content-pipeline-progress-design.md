# Card Content Pipeline Progress Design

**Date:** 2026-10-15

## Goal

Make options 4 and 5 visibly report progress from preflight through public
release verification, without weakening the existing transactional and
immutable-release safeguards.

The change also fixes the Windows child-process encoding failure where the
crawler writes Japanese text such as `・` through a GBK stdout stream.

## Operator experience

The terminal reports seven numbered phases:

1. publishing preflight;
2. complete official-site crawl;
3. catalog alignment and image synchronization;
4. Windows Addressables build;
5. Android Addressables build;
6. local payload validation; and
7. confirmation, upload, and public verification.

Short operations print start and completion messages. Long operations expose
their existing progress or print a periodic elapsed-time heartbeat, so silence
never looks like a hung process.

The crawler keeps its existing per-series headings and every-ten-card progress
messages. Image synchronization reports completed downloads against the total
planned updates and finishes with the existing new/changed/unchanged summary.

## Command output and encoding

The orchestrator uses one standard-library streaming command path for long
child processes. It forwards lines to the terminal immediately and retains a
bounded tail for the final exception if the command fails.

Python crawler children receive UTF-8 and unbuffered I/O through their process
environment. This fixes both sides of the boundary: the child can encode
Japanese output, and the parent can decode it without depending on the Windows
locale.

Unity continues to produce the tag-scoped log under `Logs/`. Its build entry
point emits explicit Windows and Android start/completion markers. The terminal
shows those markers plus a periodic heartbeat while the full Unity log remains
available for diagnosis. Validation and publication PowerShell output is
streamed directly because it is already concise and user-facing.

## Failure and safety behavior

Progress reporting does not change ordering or authorization:

- crawl and download failures still leave formal JSON and canonical images
  unchanged;
- Unity or validation failure still prevents publication;
- publication still requires exact uppercase `PUBLISH`;
- run receipts and controlled-file hashes remain authoritative;
- cancellation propagates to the active child and remains a failed
  pre-publication run; and
- no Git commit, push, or release mutation is added outside the existing
  confirmed publisher.

On failure, the terminal identifies the phase and exit code and includes the
retained output tail. Mojibake or an unencodable progress line must not hide the
underlying failure.

## Testing

Python tests first reproduce the current GBK failure contract and verify that
the crawler is launched with UTF-8, unbuffered output. They also verify phase
ordering, immediate progress forwarding, bounded failure details, heartbeat
behavior, cancellation, and unchanged short-circuit publication semantics.

Existing crawler, downloader, and fake publisher suites remain the regression
gate. Focused Unity tests verify that platform progress markers are emitted in
Windows-then-Android order without changing the built payload.

No test performs a real official-site crawl, Unity content build, or GitHub
Release.
