# Mulligan Draw Order and Refreshable Modal Lifecycle Design

## Goal

Fix two authoritative battle UI/rules defects:

1. A mulligan must draw a replacement hand from the remaining deck before the old hand is returned and the deck is shuffled.
2. Every panel backed by `UACardSelectionModalUI` must remain open and refresh its contents across snapshot changes while keeping Close or Cancel immediately usable.

## Mulligan behavior

When a player redraws, preserve the seven old hand cards temporarily. Draw seven replacement cards from the current deck first. Then move the old hand cards back into the deck and shuffle that resulting deck.

The replacement hand therefore cannot contain any card from the rejected hand. Card instance IDs remain stable, the other player's zones remain unchanged, and the existing ordered mulligan flow is preserved.

## Shared panel behavior

Treat viewer visibility as user intent and content/mode as snapshot-derived state. A snapshot refresh may replace the visible panel contents or switch it between read-only and authoritative-selection modes, but it must not turn Close or Cancel into a stale or disabled action.

Implement this at the shared `UACardSelectionModalUI` lifecycle seam rather than adding Graveyard-only workarounds. The contract applies to Graveyard, Remove Area, under-card viewers, and future viewers using the same modal.

The panel remains open during refresh. When the user presses Close or Cancel, it closes immediately and clears the active viewer identity so later snapshots do not reopen it unless the user opens it again. Mandatory effect selections remain non-cancellable according to their existing request contract.

## Data flow

1. A zone or card interaction opens a viewer and records its viewer key.
2. A new authoritative snapshot updates the panel's current data.
3. If that viewer is still open, the shared modal refreshes its content and may change mode without losing its dismiss action.
4. Close or Cancel clears modal state, callbacks, and viewer identity in one operation.

## Error handling and scope

Null or missing panel data continues to render as an empty collection. No new panel abstraction, persistence layer, or scene-specific state is introduced. Existing mandatory server-driven selection behavior is unchanged.

## Tests

- An EditMode regression test proves a mulligan replacement hand is drawn before rejected cards return to the deck and that the final deck still contains every rejected instance.
- PlayMode regression tests open a shared modal viewer, refresh it across read-only/selection transitions representing AP draw and opponent-effect completion, and prove Close or Cancel dismisses it immediately.
- Shared lifecycle coverage also exercises a non-Graveyard viewer so the behavior is not implemented as a Graveyard-only exception.
- Run the focused MatchCore EditMode and Networking PlayMode assemblies, followed by diff and debug-marker checks.
