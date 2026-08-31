# Zone Component Top Card and Windows Resolution Design

## Goal

Make both players' Deck, Graveyard, and Remove previews follow their actual
zone UI components instead of fixed screen positions. Each zone shows at most
one top-card preview while retaining its title and count. Windows Player starts
in exclusive fullscreen at 1920 x 1080.

## Scope and constraints

- Work on `codex/remote-card-art` in the existing
  `.worktrees/ua-eva-network-impl` worktree.
- Use the actual zone component `RectTransform` as the preview parent. Do not
  calculate or persist absolute screen coordinates for card previews.
- Apply the same behavior to local and opponent Deck, Graveyard, and Remove.
- Preserve the existing zone positions, dark tile styling, titles, counts, and
  modal viewer behavior.
- Do not move or rebuild Card Content scenes.
- Preserve unrelated user changes, including the currently modified font
  asset.
- Windows-only resolution enforcement must not affect Unity Editor or Android.

## Chosen architecture

`UABattlePresenter` remains responsible for card visual reconciliation. The
scene builder gives it serialized references to the real Deck, Graveyard, and
Remove component `RectTransform`s for both players. This keeps card identity,
art binding, and visual reuse in one presentation layer while the zone panel
continues to own title/count updates and click-to-view behavior.

The presenter must not search by object name at runtime and must not derive a
screen-space destination. A preview is parented directly to its referenced
zone component with `worldPositionStays` disabled. Its `RectTransform` is laid
out relative to that parent, so any anchor, Canvas scaling, or responsive
layout change automatically moves the preview with the component.

The scene builder is the authoritative wiring path. It binds:

- local Deck preview root to the local Deck tile;
- local Graveyard preview root to the local Graveyard tile;
- local Remove preview root to the local Remove tile;
- opponent Deck preview root to the opponent Deck tile;
- opponent Graveyard preview root to the opponent Graveyard tile;
- opponent Remove preview root to the opponent Remove tile.

This replaces the stale opponent `Outside Area` / `Removed Area` references
that currently place cards away from the visible tiles.

## Zone presentation rules

### Deck

- Show no preview when the count is zero.
- Show exactly one generic card-back preview when the count is greater than
  zero.
- Never expose the top card's identity or front art.
- Keep the count visible above the preview.
- Keep the Deck non-interactive.

Because privacy-filtered snapshots do not contain Deck card identities, the
presenter uses one stable synthetic visual key per player for the Deck back.

### Graveyard and Remove

- Show no preview when the zone is empty.
- Show exactly the final card in snapshot order when non-empty; this is the
  zone's top card.
- Show the top card face-up using the existing card-art binding path.
- Keep the title and count visible above the preview.
- Preserve the existing Button and modal viewer containing the complete zone.
- Disable preview raycasts so the preview cannot intercept the tile click.

When the top card changes, the presenter's existing keyed visual pool retires
the previous preview and activates the new one. Non-top cards are represented
only by the count and modal contents, not by main-board visual instances.

## Visual hierarchy and layout

Each tile owns at most one preview child plus its existing Label and Count.
The preview is ordered behind Label and Count. It uses a parent-relative
`RectTransform`; no pixel position derived from the screen or Canvas is stored.
The preview's instance-only interaction is disabled without changing the
shared card prefab.

Moving or resizing a zone component must therefore move or resize its preview
without another presenter reconciliation and without special handling for a
particular resolution.

## Windows Player resolution

Windows Player uses:

- width: 1920;
- height: 1080;
- mode: `FullScreenMode.ExclusiveFullScreen`;
- resizable window: disabled.

Project Player Settings provide the build defaults. A small non-UI,
Windows-Player-only runtime initializer reapplies the same resolution before
the first scene to prevent saved PlayerPrefs or a prior window mode from
overriding the fixed launch requirement. The initializer is excluded in the
Unity Editor and on Android. If the display does not advertise 1920 x 1080,
Unity or the operating system may fall back to a supported display mode; the
game must not invent a stretched fixed-coordinate layout in response.

## Error handling

- Missing required zone component references are build-verifier failures, not
  runtime name-search fallbacks.
- A zero-count zone must not retain a stale preview.
- A non-empty Graveyard or Remove entry without a usable visible identity must
  fail safely by hiding the preview while leaving count and modal data intact.
- Resolution enforcement is Windows Player only and must not throw during
  Editor tests or unsupported-platform builds.

## Verification

Automated coverage will prove:

1. the scene builder binds all six presenter roots to the exact zone tiles;
2. repeated scene-builder execution remains idempotent;
3. each zone produces at most one preview;
4. Deck uses a stable generic back, exposes no identity, and remains
   non-interactive;
5. Graveyard and Remove use the final snapshot card and replace stale previews;
6. Label and Count stay above the preview and tile clicks still open the full
   viewer;
7. moving a component moves its preview because of the parent relationship;
8. empty zones remove their previews;
9. Windows Player settings and runtime initializer request exclusive
   1920 x 1080 while Editor and Android paths do nothing;
10. a Windows Player build succeeds and is launched from `D:\FYP` for visual
    confirmation after the currently running Player has been closed.

Final visual validation covers both players and all three zone types at
1920 x 1080. It must confirm that previews remain attached to their components,
counts remain readable, modal viewers contain all cards, and no fixed-position
or stale `Outside Area` preview remains.
