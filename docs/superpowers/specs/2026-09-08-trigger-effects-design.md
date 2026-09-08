# Trigger Effects Design

**Date:** 2026-09-08  
**Branch:** `trigger-effect`  
**Status:** Approved

## Goal

Complete the host-authoritative life Trigger behavior after player damage. The match domain must resolve Get, Draw, Active, all five Color variants, Special, Final, and Raid according to the official Union Arena rules. UI, scene, prefab, and presentation code are out of scope.

## Official Rule Basis

Implementation follows the Japanese official rule manual, Q&A, and card-detail sources captured in `docs/research/2026-09-08-union-arena-trigger-rules.md`.

Key constraints:

- Damage reveals life cards and starts a Trigger Check. The damaged player may decline Triggers and chooses the order of those they activate.
- The zero-life loss check runs only after the entire Trigger Check and effects caused by it finish.
- A revealed Trigger card remains in `RevealedLife` until its Trigger finishes. It moves to `Outside` afterward unless its effect sends it elsewhere.
- Front Line and Energy Line each hold at most four cards. A card may enter a full line only after one existing card on that line moves to `Removed`.
- A card played or raided by a Trigger resolves its When Played effects before the Trigger Check resumes.

## Considered Approaches

### A. Extend the authoritative Trigger engine (selected)

Reuse `UATriggerEngine`, opaque effect sessions, existing commands and snapshots, play/Raid helpers, and the card-rule registry. Add only the missing Color behavior, one-use activation prevention, nested-effect resumption, and end-to-end regression coverage.

This keeps one authoritative rules path, preserves networking and privacy guarantees, and requires no UI changes.

### B. Move every Trigger into the declarative rule database

This would unify effects under the general effect interpreter, but it would migrate already-working Trigger behavior and create a larger regression surface.

### C. Parse Japanese Trigger text at runtime

This could follow printed text without structured metadata, but it would couple gameplay correctness to punctuation and wording variants. Runtime natural-language parsing is rejected.

## Architecture

`UAAttackEngine` remains responsible for damage, moving selected life cards to `RevealedLife`, and starting Trigger Check. `UATriggerEngine` remains responsible for optional ordering, effect dispatch, target legality, source-card disposition, and resuming the attack after every chosen Trigger finishes.

Immediate effects stay immediate. Effects requiring choices use host-authored opaque effect sessions. Purple and Green use the existing declarative choice mechanism for card, destination, and full-line replacement choices. Completed Trigger-owned sessions route back to `UATriggerEngine`. Card-specific When Played sessions continue through the existing rule registry and then resume the suspended Trigger.

Card color becomes structured domain metadata populated by the catalog adapter from printed energy-color data. Trigger behavior does not parse Japanese display text at runtime. A Color Trigger with missing or ambiguous color metadata fails closed instead of choosing an arbitrary effect.

Every submitted choice is revalidated against current canonical state. Opaque candidate tokens remain the only identifiers accepted from clients.

## Trigger Behavior

### Get

Move the revealed Trigger card to its owner's hand. It does not also move to `Outside`.

### Draw

Draw exactly one card from the owner's deck top. The Trigger card then moves to `Outside`. Failure to draw during a Trigger does not itself cause deck-out loss.

### Active

Choose one Character on the owner's Front Line or Energy Line. The target may already be Active. Attempt to make it Active and give it +3000 BP until the current turn ends.

If the target has Yellow's one-use activation prevention, the activation attempt is prevented and consumes that prevention, but the +3000 BP still applies.

### Color: Red

Choose an opponent Front Line Character whose current BP is 2500 or less and sideline it to `Outside`. Current BP and effects that prevent opponent selection are respected.

### Color: Blue

Choose an opponent Front Line Character whose current BP is 3500 or less and return it to its owner's hand. Raid-stack movement follows the existing official stack-zone rules: the top card reaches the hand and underlying cards go to `Outside` unless a more specific card rule overrides it.

### Color: Purple

Choose one purple Character from the owner's `Outside` whose effective required energy is 2 or less and printed AP consumption is 1. Play it Active to the owner's Front Line without paying AP.

The Color Trigger card itself remains in `RevealedLife` throughout target selection and is never part of the `Outside` candidate pool. If the Front Line is full, the player chooses one existing Front Line card to move to `Removed` before the selected Character enters that slot. Resolve the played Character's When Played effects before moving the Color Trigger card to `Outside`.

### Color: Yellow

Choose an opponent Front Line Character, make it Rested, and apply one non-stacking “prevent the next activation” state. The next attempt to make that Character Active—from Start Phase, End Phase, Active Trigger, or another effect—leaves it Rested and consumes the prevention. Repeated Yellow effects before consumption still prevent only one activation.

### Color: Green

Choose one green Character from the owner's hand whose effective required energy is 2 or less and printed AP consumption is 1. Without paying AP, choose Front Line or Energy Line and play it Active there.

If the selected line is full, choose one existing card on that line to move to `Removed` before the Character enters that slot. Resolve the played Character's When Played effects before moving the Color Trigger card to `Outside`.

### Special

Choose any opponent Front Line Character and sideline it to `Outside`, respecting effects that prevent opponent selection.

### Final

At resolution time, if the owner's Life is empty and the deck is not empty, move the deck's top card face down to Life without revealing its identity. If Life is not empty, the effect does nothing. The loss check waits until the entire Trigger Check finishes.

### Raid

Offer adding the revealed Trigger card to hand in every ordinary Raid Trigger session. Also offer each legal Raid when the owner currently satisfies the card's required energy and controls a matching non-Raid base Character.

Raid does not pay AP. The stack becomes Active. A base already on the Front Line stays there. A base on the Energy Line may stay there or move to the Front Line; moving into a full Front Line requires an atomic replacement to `Removed`. Resolve the raided card's When Played effects before the Trigger Check resumes. Card-specific text that makes Raid mandatory remains a separate explicit rule.

## Activation Prevention

The one-use prevention is authoritative, serializable state attached to the current field card object. A single domain activation helper consumes it. All automatic phase activation and effect-driven activation paths use this helper so Yellow cannot be bypassed by a secondary rule path.

Moving the card out of the field clears object-scoped temporary state under the existing movement rules. Snapshots expose only the state needed for deterministic reconnect; no new controls or visual treatment are added.

## Data Flow

1. The attacking player selects life cards through the existing damage session.
2. The host moves them together to `RevealedLife` and creates `TriggerCheckState`.
3. The damaged player submits an ordered subset; omitted cards decline their Triggers.
4. `UATriggerEngine` resolves immediate effects or opens an opaque choice session.
5. Target, line, and replacement submissions are validated on a cloned authoritative state before commit.
6. Played/Raid cards may open nested When Played sessions. Completion returns to the suspended Trigger.
7. The finished Trigger source moves to its correct zone, the next ordered Trigger runs, and only then does the engine check loss and finish the attack.

## Failure and Edge Handling

- A Trigger with no legal target resolves without effect and moves its source to `Outside`.
- Stale, duplicate, foreign-player, wrong-session, tampered-token, wrong-zone, wrong-color, wrong-cost, and no-longer-eligible choices reject without mutation.
- Empty-deck Draw and Final do not throw or fabricate cards.
- Full-line replacement is atomic: either the replacement and play/Raid both commit, or neither does.
- Multiple simultaneous Triggers preserve defender-selected order across nested sessions and reconnects.
- No UI or presentation file changes are permitted.

## Test Strategy

Tests are written first and observed failing before production changes.

- Extend MatchCore EditMode tests for every immediate Trigger and all five Color effects.
- Cover current-BP thresholds, official Purple/Green color-energy-AP restrictions, both Green destinations, full-line replacement, Purple source-zone isolation, and the revealed Trigger card exclusion.
- Cover Yellow consumption from phase activation and effect activation, non-stacking behavior, and Active Trigger's +3000 BP when activation is prevented.
- Cover Raid energy/base legality, Energy-Line stay/move choices, full Front Line replacement, and When Played continuation.
- Add at least one real catalog plus complete attack-chain regression that starts from `DeclareAttackCommand`, reveals a real Trigger card, resolves it, and finishes the attack.
- Extend canonical state, deep-clone, snapshot privacy, transport/reconnect, and invariant tests for any new structured color or activation-prevention state.
- Run the focused MatchCore EditMode assembly, related adapter tests, relevant PlayMode networking/presentation tests without changing presentation code, and the broader safe regression suite available in the unlocked Unity environment.

## Out of Scope

- UI layout, labels, prompts, animations, highlights, scenes, prefabs, and presentation behavior.
- A general Japanese card-text interpreter.
- Unrelated legacy battle-system refactoring.
- Card-specific exceptions not present in the selected card catalog or existing typed rule registry.
