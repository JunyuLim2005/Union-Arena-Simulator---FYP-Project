# Battle UI and AP Draw Design

## Scope

Update the authoritative UA network Battle Zone to satisfy these requirements:

1. Move the opponent AP display from the top-right corner to the location indicated by the arrow in the user's second reference image: the open area to the left of the opponent rows, vertically opposite the local AP/Energy display.
2. Raise the local hand so the player can see and identify each card.
3. Render Life and Revealed Life cards horizontally at `-90` degrees.
4. Place an `AP 抽卡` button below `跳过阻挡`.
5. Allow that button only during the local player's Extra Draw decision window. It costs 1 AP and draws one card through the existing authoritative command path.
6. Keep every unaffected Life card at the same parent, sibling order, and position when an AP-draw snapshot is applied.

The attached images are visual references only. The numbered user requirements are authoritative.

## Selected Approach

Keep the existing scene hierarchy and authoritative network model, while making presentation reconciliation idempotent.

This is preferred over forcing a layout rebuild after button clicks, which would mask the movement bug, and over introducing fixed Life slots, which would expand the scope into a broader zone-layout refactor.

## Scene Layout

`UANetworkSceneBuilder.EnsureBattlePassBlockButton` remains the idempotent scene-migration entry point and will own these layout settings:

- Reparent `Opponent Action Points` to `Right_Battle_Field` and set its anchored position to `(-380, -275)`, which maps its centre to approximately `(785, 455)` in the supplied 1920x1080 reference image. Use a 20-pixel screen-space tolerance in visual validation.
- Set `Player_Hand_Area` anchored Y to `-760`, raising it 90 units from the current attempted `-850` position so the full identifying portion of portrait cards remains visible at 1920x1080 with the existing Canvas scaler.
- Keep `Pass Block Button` below the phase controls.
- Create or reuse exactly one `AP Draw Button`, parent it to `Phase Section`, and place it immediately below `Pass Block Button`.
- Increase `Phase Section` height as needed without moving unrelated board zones.
- Preserve idempotency: running the migration twice must not create duplicate buttons or progressively change positions.

The generated `UA Battle Zone.unity` scene must contain the same serialized positions and presenter references as the builder produces.

## AP Draw Interaction

`UABattlePresenter` owns button visibility/interactivity derived from the latest authoritative snapshot. The button is interactable only when all conditions are true:

- the match is in progress;
- the pending decision is `ExtraDraw`;
- that decision belongs to the local player;
- the local player has at least 1 available AP;
- the local deck contains at least one card.

Clicking an interactable button emits exactly one `DecideExtraDrawCommand(true)` through `UAInputCommandAdapter`. The existing authoritative phase engine remains solely responsible for paying 1 AP and drawing one card. The presenter must not mutate AP, deck, or hand locally.

The existing Next Phase control resolves a local Extra Draw decision with `DecideExtraDrawCommand(false)` instead of also emitting a legacy phase-advance command.

## Stable Life Presentation

Life and Revealed Life visuals are always rotated to `Quaternion.Euler(0, 0, -90)` regardless of their ordinary active/rested orientation.

The movement defect is caused by snapshot reconciliation reapplying `SetParent` to visuals that are already children of a layout-controlled Life root. That marks the `VerticalLayoutGroup` dirty and allows an unrelated AP-draw snapshot to reposition cards.

Reconciliation will therefore be idempotent:

- call `SetParent(parent, false)` only when the resolved parent actually changes;
- preserve the current sibling order for a card that remains in the same zone and slot;
- do not reset a layout-controlled card's local position during an unchanged-zone snapshot;
- continue resetting position for fixed field slots where the parent changes or no layout group owns placement;
- reuse the same visual object for the same presentation key.

An AP draw changes AP, deck, and hand only. It must not alter the object identity, parent, sibling index, or local position of any existing Life visual.

## Error and Edge Handling

- A null or stale snapshot cannot enable the AP Draw button.
- A resolved decision disables the button on the next accepted snapshot.
- Clicking a disabled button emits no command.
- An empty deck or zero available AP disables the button even if an Extra Draw decision is pending.
- Reapplying an older or equal snapshot revision remains ignored by the existing revision guard.
- Missing scene references continue to fail the builder validation with explicit errors rather than creating partially wired UI.

## Test Strategy

Tests are written or tightened before production changes and observed failing for the missing behavior.

PlayMode presenter tests will verify:

- the AP Draw button emits exactly one draw decision only during the local Extra Draw window;
- the button is disabled outside that window, at zero AP, and with an empty deck;
- Next Phase skips Extra Draw with one decline command;
- Life and Revealed Life cards render at `-90` degrees;
- applying an AP-draw result snapshot keeps existing Life visual identity, parent, sibling index, and local position unchanged.

Editor/scene tests will verify:

- the opponent AP anchored position is exactly `(-380, -275)`;
- the local hand anchored Y is exactly `-760`;
- `AP Draw Button` is directly below `Pass Block Button`;
- presenter references are wired;
- running the builder twice produces one of each button and stable coordinates.

Finally, run the focused EditMode and PlayMode assemblies, rebuild/validate the scene through the project helper, and inspect the generated Battle Zone at the target resolution.
