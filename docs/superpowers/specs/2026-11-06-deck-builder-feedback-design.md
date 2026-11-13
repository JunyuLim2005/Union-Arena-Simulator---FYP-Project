# Deck Builder operation feedback

## Goal

On `new-ui`, Deck Builder must give visible feedback when a player action fails instead of only logging to Console or silently returning. Reuse the existing themed `UAYesNoConfirmationDialog.ShowMessage` already used for rejected saves.

## Presentation

- One reusable modal above the Deck Builder canvas, with a dimmed background, operation-specific title, readable reason and Close button.
- Keep the application's existing English UI and modern card-game styling.
- Reopening updates the same modal rather than stacking duplicate popups.
- Close preserves the player's working deck, name and filters. Scene teardown cleans up the modal.
- No new toast system, new dependencies or Battle Scene changes.

## Covered actions

| Action | Feedback |
| --- | --- |
| Add card | Explain full 50-card deck, four-copy limit across parallel printings, different series, missing card data or unavailable card database. Reuse manager rules instead of duplicating checks in UI. |
| Save | Explain empty or invalid name, invalid deck including official restrictions, unavailable validation data or file-write failure. Preserve the exact validator reason currently shown for save rejection. |
| Save without changes | Show an informational message that this deck is already saved with no changes. |
| Load or initial automatic load | Show missing, malformed, incompatible or unreadable deck errors; preserve the previous working deck on failure. Do not reset the dirty flag or rename the deck after failure. |
| Delete | Show no-selection or file deletion failure; clear or switch the working deck only after deletion succeeds. |
| List saved decks | Explain an inaccessible deck folder and keep dropdown callbacks out of a partially initialized state. |

Normal empty collections and zero search results do not generate errors on startup. An explicit Delete click without a saved deck receives a clear informational popup. Successful operations keep their current behavior.

## Implementation boundary

- Extend the existing Deck Builder feedback helper, retaining compatibility with the current save-error path.
- Return actionable reasons from the shared add-card and delete operations while preserving existing method signatures for other callers.
- Validate loaded data before replacing the current deck; propagate storage errors to the UI.
- Keep diagnostic Console logs where useful, but do not rely on global log interception to display errors.

## Verification

Use focused Unity tests for representative add/save/load/delete errors, unchanged working state after failures, single-modal reuse and Close behavior. Re-run existing save-validation and saved-deck dropdown regressions. Render the real Deck Builder error popup at 1920×1080 and 1280×720 without saving scene changes. Preserve existing uncommitted work and font bytes; no application commit is requested.

## Design review

The recommended approach reuses the existing modal. A separate modal component would duplicate current functionality, and a transient toast would make detailed deck-validation errors harder to read. Scope is player-facing operation feedback, with only the error propagation needed to make it reliable.
