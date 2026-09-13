# EVA 093/100 Effect Resolution Design

## Goal

Fix two main-phase deadlocks caused by effects that begin after playing
`UA44BT/EVA-1-093C` or `UA44BT/EVA-1-100U` but cannot be completed through the
battle UI.

## Required behavior

- Playing `UA44BT/EVA-1-093C` places the field card rested in the Energy Line,
  opens the existing authoritative card-selection UI for its top-five search,
  allows zero or one eligible character to be added to hand, and requires the
  remaining cards to be ordered onto the bottom of the deck.
- Completing every 093 choice clears the pending effect session. The player can
  then play another card or advance the phase.
- Playing `UA44BT/EVA-1-100U` pays its printed 1 AP and then automatically
  activates 2 AP. The effect does not ask the player to choose a quantity.
- Automatic AP activation cannot raise available AP above maximum AP.
- Resolving 100 leaves no pending effect session. The player can immediately
  play another card or advance the phase.
- The existing life-area `[Final]` trigger on 100 remains unchanged: it restores
  one life from the deck only when the player's life is empty.

## Architecture

Keep the authoritative domain as the source of truth. The 093 rule continues to
open its declarative card/order session, while the presentation layer must route
that session through the already-wired `IUAEffectCardSelectionView`. The 100
normal-play rule becomes an immediate deterministic effect that adds up to two
available AP and returns without opening a session.

Do not add a timeout, generic unlock, alternate UI, or new abstraction. A
pending session remains a valid input lock when the game is genuinely waiting
for a player choice.

## Error handling and state safety

- Existing command cloning and invariant validation retain atomic rollback.
- 093 selection tokens remain opaque and validated by the effect-session
  engine.
- 100 uses the existing maximum/available AP state and clamps the recovered
  amount to the available capacity.

## Tests

- An EditMode regression test proves 100 pays 1 AP, immediately recovers 2 AP,
  creates no pending session, and permits the next main action.
- An EditMode boundary test proves 100 never exceeds maximum AP.
- A PlayMode presentation regression test feeds the real 093 pending-session
  snapshot to the battle presenter, proves the card-selection modal opens, and
  proves selection emits the correct effect command.
- A continuation assertion proves completing the 093 workflow clears the
  pending session and permits phase advancement or another play.
- Run focused EditMode and PlayMode tests, then the complete MatchCore and
  Networking test assemblies.
