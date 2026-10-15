# AP Card Placeholder Duplicate Design

## Goal

Allow publishing to continue when the official catalog repeats an action-point
card because one printing still uses `comingsoon.png`, without weakening
duplicate validation for gameplay cards.

## Selection rule

The existing duplicate selection remains keyed by exact `CardId`. Normal art
continues to beat numbered `_p<number>` parallel art.

When two records have the same `CardId`, both have `CardType` equal to
`アクションポイント`, and neither is distinguished by the parallel-art rule:

1. a non-`comingsoon.png` image wins over `comingsoon.png`;
2. if both records are placeholders or both are non-placeholder images, the
   first record in official crawl order is retained;
3. processing continues without an ambiguous-duplicate error.

A single AP card whose only image is `comingsoon.png` remains valid. Its image
URL is retained so the existing image synchronization downloads the placeholder
under that card's normal local filename.

## Safety boundary

The exception is based on the exact `CardType`, not an `AP` substring in the
identifier. If either duplicate is not an action-point card, the current
`Ambiguous duplicate CardId` failure remains. Catalog alignment, identity
resolution, image validation, atomic source synchronization, and publishing
gates do not change.

## Testing

Tests cover normal-image preference for the observed
`UA57BT/STG-1-AP01` shape, placeholder-only AP retention, deterministic first
selection for equal-rank AP duplicates, mixed/non-AP duplicate rejection, and
the full UAData regression suite. Tests do not access the official site.
