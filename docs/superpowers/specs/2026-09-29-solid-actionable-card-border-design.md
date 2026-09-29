# Solid Actionable Card Border Design

## Goal

Make actionable cards use the solid rectangular frame shown by the Sideline
reference while preserving the existing rules that decide when a frame is
visible.

## Visual behavior

- A playable card in the local player's hand has a solid cyan-blue frame using
  `Color32(0, 200, 255, 255)`.
- A locally activatable character or field card on the board has a solid gold
  frame using `Color32(255, 196, 64, 255)`.
- The frame extends 5 UI units beyond every side of the card.
- The frame is a plain rectangle behind the card. It does not derive its shape
  or transparency from the card-art sprite.
- The frame does not receive raycasts and therefore does not alter card input.

## Implementation

`UAActionableCardOutline` will own one child `Image` named
`ActionableOutline`. The child will stretch to the card root, use offsets of
`(-5, -5)` and `(5, 5)`, render as the first sibling behind the card face, and
switch between the existing blue and gold colors. Clearing actionable state
will disable this image.

The presenter, snapshots, action eligibility, and state-transition logic will
not change.

## Verification

PlayMode tests will verify the child image's name, color, offsets, sibling
order, disabled state, and disabled raycast behavior. The networking PlayMode
assembly will then be run in full.
