# Actionable Hand Outline and Global Viewer Dismissal Design

## Goal

Make playable hand cards visibly actionable with a bright-blue outline, and
ensure every user-opened panel remains locally dismissible while remote or
authoritative game decisions update the battle state.

## Playable hand outline

Keep the existing actionable-card presentation path. Only cards in the local
player's `PlayableHandInstanceIds` receive the bright-blue outline. Use a flat
bright cyan-blue (`#00C8FF`) through the existing Unity `Outline` component.
Do not change the gold outline for main-phase activations, selection outlines,
opponent cards, or non-playable hand cards.

## Shared viewer lifecycle

Treat a viewer's visibility as local user intent. AP draw decisions, opponent
effect choices, effect resolution, input gating, and ordinary snapshot updates
may refresh the viewer's contents or mode, but must not disable its Close
action.

Implement this at the shared `UACardSelectionModalUI` viewer lifecycle seam.
The behavior applies to Sideline/Graveyard, Remove Area, under-card viewers,
and future viewers using the same modal. Do not add panel-specific recovery
branches.

When a snapshot updates an open viewer:

1. Preserve the active viewer identity.
2. Replace its displayed contents with the new snapshot data.
3. Restore the viewer's local Close action independently of authoritative
   command input.
4. Keep the viewer open until the user closes it.

When the user closes a viewer, close it immediately and clear its viewer
identity so later snapshots cannot reopen it. A server-driven mandatory
selection remains authoritative and non-cancellable when its request disallows
cancel; it may replace an ordinary viewer according to the existing contract.

## Regression coverage

- A playable local hand card uses `#00C8FF`; non-playable and opponent cards do
  not gain that outline, and main activations remain gold.
- Open the opponent Sideline while the opponent is deciding AP draw, apply the
  snapshot representing a declined AP draw, and prove Close still dismisses
  the refreshed viewer.
- Repeat the input-gated refresh lifecycle with another shared viewer key such
  as Remove Area or under-cards so the fix cannot become Sideline-specific.
- Prove a mandatory authoritative selection still cannot be cancelled.
- Prove a closed viewer is not reopened by a later snapshot.

## Scope

No new modal abstraction, scene object, dependency, or persistence layer is
introduced. The change reuses the current actionable-outline component and
shared modal lifecycle.
