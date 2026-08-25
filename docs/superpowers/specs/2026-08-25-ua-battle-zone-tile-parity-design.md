# UA Battle Zone Tile Parity Design

## Goal

Make the player Deck, Graveyard, and Remove controls use the same tile
appearance and interaction structure as the existing opponent controls in the
UA Battle Zone. The player controls must remain at their current authored
positions.

## Scope

- Use the `codex/ua-eva-network-impl` UI update as the visual reference for
  the Battle Zone scene.
- Give both player and opponent zone controls the same dark `Image` tile,
  title text, count text, and TMP font styling.
- Preserve the current player anchors and dimensions for Deck, Graveyard, and
  Remove. Do not mirror or otherwise reposition them.
- Keep Deck display-only. Keep Graveyard and Remove clickable for each
  respective player, opening that panel's card-definition list.
- Retain the two authoritative panels (`Player` and `Opponent`) and their
  existing presenter bindings.

## Non-goals

- No change to battle rules, zone counts, selection-modal data, or networking.
- No redesign of the opponent zone positions or the rest of the Battle Screen.
- No changes to remote-card-art Addressables, build-scene order, or Git
  history.

## Design

`UANetworkSceneBuilder.EnsureAuthoritativeZonePanels` will normalize the
existing player zone RectTransforms into the same tile structure currently
created for the opponent:

1. Reuse each player zone's current RectTransform and preserve its position.
2. Apply the shared tile builder to create or update its background, `Label`,
   and `Count` children.
3. Use the player tile count text and interactive buttons when binding the
   `Player` `UAAuthoritativeZonePanelUI`.
4. Apply that same shared builder to the mirrored opponent tile RectTransforms
   before binding the `Opponent` panel.

The common builder is idempotent: re-running the Battle Scene builder updates
the same UI objects without creating duplicate `Image`, `Button`, `Label`, or
`Count` components. It will ensure a non-interactive Deck tile does not carry
an interactive `Button` component from a legacy scene layout.

## Compatibility and Failure Handling

- Existing legacy player controls must still be located before conversion;
  missing required RectTransforms or bindings cause the builder to throw a
  clear `InvalidOperationException` rather than produce a partially wired
  scene.
- The legacy `UABattleZonePanelUI` remains disabled after the authoritative
  player panel is bound, preventing two components from updating the same
  controls.
- The builder continues to wire `UABattlePresenter.localZonePanelProvider` to
  the player panel and `opponentZonePanelProvider` to the opponent panel.

## Verification

Editor tests will assert that rebuilding the Battle Scene:

- leaves the player Deck, Graveyard, and Remove RectTransform positions
  unchanged;
- gives player and opponent tiles equal visual structure and dark background
  color;
- makes both Deck tiles non-interactive and both Graveyard and Remove tiles
  interactive;
- retains exactly two authoritative zone panels with their correct provider
  bindings; and
- remains repeatable without duplicate tile children or components.

The relevant EditMode tests and the project's supported batch-mode Unity test
command will be run after regenerating the Battle Scene.
