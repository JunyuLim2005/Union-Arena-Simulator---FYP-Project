# Actionable Card Outline Style Design

## Goal

Make actionable cards in hand and on the field use the same visual treatment
as the activatable Sideline button while preserving their existing semantic
colors.

## Visual Rules

- A playable card in hand keeps its existing blue color:
  `Color32(40, 150, 255, 255)`.
- A card with an activatable Main Phase effect keeps the same gold as the
  Sideline button: `Color32(255, 196, 64, 255)`.
- Both card states use Unity UI `Outline` on the visible card face.
- Both use the Sideline outline offset: `effectDistance = (5, -5)`.
- The outline never blocks pointer input.

## Implementation Boundary

Replace the custom expanded `ActionableOutline` child `Image` owned by
`UAActionableCardOutline` with an `Outline` component on the card's visible
`Graphic`. Reuse an existing face `Outline` when present so attack, block, and
Main Phase visuals do not create duplicate components. No eligibility,
selection, command, snapshot, or networking behavior changes.

## State Interaction

- `Playable` sets the shared face outline to blue and enables it.
- `ActivatableMain` sets it to gold and enables it.
- `None` disables only the outline reference managed by
  `UAActionableCardOutline`.
- Attack and block presentation remains authoritative outside Main Phase and
  may reuse the same component with its existing gold styling.
- A visual without a usable face `Graphic` remains without an actionable
  outline.

## Verification

PlayMode coverage must demonstrate that:

- hand and field actionable states use `Outline`, not the custom border image;
- blue and gold colors remain distinct and exact;
- both use `(5, -5)` and do not add duplicate `Outline` components;
- clearing actionable state disables the effect;
- attack-selection outline behavior remains intact.

No scene or prefab serialization change is required because the component is
configured at runtime.
