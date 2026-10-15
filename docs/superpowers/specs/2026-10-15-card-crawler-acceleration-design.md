# Card Crawler Acceleration Design

## Goal

Reduce a complete 11,000-card crawl from multiple hours to roughly one hour
without weakening catalog atomicity, overwhelming the official site, or
forcing an operator to repeat a successful crawl after a later pipeline
failure.

## Scope

This change accelerates detail-page fetching and makes completed crawl output
resumable. It does not add incremental catalog discovery, change card parsing,
change preferred-art selection, or alter the exact uppercase `PUBLISH` gate.

## Concurrent fetching and rate limit

The crawler will fetch card detail pages with a standard-library
`ThreadPoolExecutor` using exactly four workers. Title discovery and each
title's card-list request remain sequential. Results are consumed in the
official link order so the final sort, diagnostics, and atomic JSON output stay
deterministic.

A single process-wide limiter permits at most three request starts per second
across all four workers. Production workers use one configured
`requests.Session` per thread so connection pooling is retained without sharing
mutable session state across threads. The fixed one-second sleep after every
detail page is removed; the shared limiter becomes the only normal
detail-request delay.

## Retry behavior

HTTP 429 and transient 500, 502, 503, and 504 responses are retried after
one, two, and four seconds, for at most four total attempts. Every retry also
passes through the global three-requests-per-second limiter. Other HTTP errors
fail immediately and preserve the crawler's existing all-or-nothing output
contract. The final raised error retains the title and detail URL context.

Transport-level connection interruptions and request timeouts use the same
one, two, and four-second retry schedule. This includes a remote server closing
an established connection without a response. Other request exceptions remain
non-retryable so permanent configuration or protocol errors still fail fast.

## Tag-scoped crawl cache

Option 4 or 5 uses the stable cache path
`CardContentPublish/.runs/<tag>.crawl.json` instead of a random temporary
directory. The crawler still writes `<cache>.tmp` and atomically replaces the
cache only after every title and card succeeds, so an interrupted crawl never
looks reusable.

When the same unpublished tag is run again without a receipt, a valid existing
cache skips phase 2 network work and phase 3 consumes it directly. If phase 3
fails, the cache remains for diagnosis and retry. After source synchronization
and its `source-synced` receipt both succeed, the cache is deleted because the
receipt becomes the resume authority. A malformed cache fails closed with a
clear error instead of silently publishing partial data.

## Failure safety

Concurrent worker failures cancel pending detail work and prevent final crawl
JSON replacement. Source synchronization continues to use its existing staged
images and atomic catalog transaction. No formal catalog, canonical image,
Addressables setting, or publish payload changes until its current validation
gate succeeds.

## Testing

Python tests will prove:

- four workers preserve official link order;
- the shared limiter enforces three request starts per second;
- 429 and transient 5xx responses retry with one/two/four-second backoff;
- permanent HTTP errors still fail without replacing output;
- a completed tag cache skips the crawler;
- a phase-3 failure retains the cache;
- successful source synchronization writes the receipt and removes the cache;
- existing crawler transaction, downloader, and fake publisher suites remain
  green without contacting the official site or GitHub.

No automated test performs a real full crawl, Unity content build, or GitHub
Release.
