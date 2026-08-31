# Authoritative Attack, Block, Life Selection, and Trigger Design

**Date:** 2026-08-29  
**Status:** Approved design  
**Branch:** `codex/remote-card-art`

## Goal

Correct the Battle Phase sequence so an attack is resolved as a resumable,
Host-authoritative workflow:

1. Rest the declared attacker.
2. Resolve all `[When Attacking]` effects.
3. Let the attacker reserve the opponent Life cards that would be damaged by
   an unblocked attack.
4. Let the defender decide whether to block when an eligible blocker exists.
5. Resolve an unblocked attack or a selected blocker.
6. Reconcile the reserved Life cards with the effective `Impact (n)` amount
   after a won battle.
7. Reveal the final Life set simultaneously and complete Trigger Check.

The design preserves hidden Life identity, supports reconnect/retry, and keeps
unrelated UI and gameplay unchanged.

## Scope

This change includes:

- the authoritative attack substates and progression logic;
- a generic `[When Attacking]` rule hook and continuation point;
- pre-block Life reservation using opaque selection tokens;
- an authoritative block Yes/No decision and blocker-selection state;
- `Cancel Blocking`, which resolves exactly like choosing No;
- `Impact (n)` expansion, reuse, or reduction of the reserved Life set;
- simultaneous reveal and the existing ordered Trigger Check;
- snapshot, transport, presentation, reconnect, privacy, and regression tests.

This change does **not** implement the printed `[When Attacking]` effects of
`EVA-1-018SR`, `EVA-1-026U`, `EVA-1-057R`, or `EVA-1-104SR`. It introduces the
authoritative hook through which those card rules will later run.

`Snipe` attacks and other unimplemented attack targets remain outside this
change.

## Authoritative State Model

The complete authoritative sequence uses these attack substates:

- `WhenAttacking`
- `SelectingInitialLife`
- `AwaitingBlockDecision`
- `SelectingBlocker`
- `ResolveBattleOrDamage`
- `AdjustingImpactLife`
- `TriggerCheck`
- `AttackEnd`

The new `SelectingInitialLife`, `AwaitingBlockDecision`, `SelectingBlocker`, and
`AdjustingImpactLife` values must be appended to the existing enum or assigned
explicit stable numbers. A single attack progression function named
`AdvancePendingAttack` owns automatic transitions. Clients submit intents but
never advance these states locally.

`PendingAttackState` remains the authoritative aggregate and additionally
stores:

- the direct-hit target count after `[When Attacking]` completes;
- the Host-only physical IDs of reserved Life cards;
- the effective post-battle Impact target count when applicable.

Deep clone, canonical state serialization, invariant validation, and snapshot
construction must include the new state consistently.

## Attack Flow

### 1. Declare and rest

`DeclareAttack` continues to require an active Character in the active
player's Front Line. Acceptance rests the attacker and creates the pending
attack before entering `WhenAttacking`.

### 2. Resolve `[When Attacking]`

The EVA rule registry gains a generic `OnWhenAttacking` hook. The attack engine
invokes it after resting the attacker.

If the hook opens an Effect Session, attack progression pauses. Completion of
that effect returns to the central attack progression function. Life selection
and block input are unavailable until all attack-time choices and chained
effects finish.

If the attacker leaves the Front Line or no longer exists while resolving an
attack-time effect, the attack ends without creating a Life reservation.

The direct-hit amount is read only after attack-time effects finish:

- a normal direct hit reserves 1 Life;
- `Damage (n)` replaces that amount with n;
- the target count is capped by the defender's current Life count.

### 3. Reserve initial Life

The attacker receives a hidden-card Effect Session for exactly the direct-hit
target count. Selection uses opaque candidate tokens. Acceptance validates the
tokens, stores the corresponding physical IDs in `PendingAttackState`, and
clears the Effect Session without moving or revealing any Life card.

The reservation is public positional information: both clients may see which
card backs are marked. The identity behind each card back remains hidden.

### 4. Decide whether to block

After initial reservation, the Host evaluates the defender's Front Line.

- If no active, legally eligible blocker exists, the Host automatically
  resolves the attack as unblocked. No block prompt appears.
- Otherwise the attack enters `AwaitingBlockDecision` and only the defending
  player may answer.

The command model adds one append-only command for Yes,
`BeginBlockSelectionCommand`:

- Yes sends `BeginBlockSelectionCommand` and enters `SelectingBlocker`.
- No sends the existing `PassBlockCommand`.
- `PassBlockCommand` is also accepted in `SelectingBlocker`, where it means
  `Cancel Blocking`.
- `DeclareBlockCommand` is accepted only in `SelectingBlocker` and only for an
  active eligible Front Line Character.

This prevents clicking a Character to bypass the Yes/No decision.

### 5. Resolve no block

No, automatic no-block, and `Cancel Blocking` share one authoritative path.
The Host simultaneously moves every initially reserved card from Life to the
revealed-Life area, creates the existing Trigger Check state, and begins
trigger processing.

### 6. Resolve a block

The selected blocker rests, `[When Blocking]` processing occurs, and BP is
compared using existing rules.

- If the attacker does not win, discard the Life reservation without reveal.
- If the attacker wins but has no effective Impact, discard the reservation
  without reveal.
- If `Nullify Impact` makes the effective Impact amount zero, discard the
  reservation without reveal.
- If the attacker wins with effective `Impact (n)`, reconcile the reservation
  to n targets.

The attacker is never sidelined merely for losing the BP comparison, preserving
the existing Union Arena battle rule.

## Impact Reconciliation

Let `r` be the number of initially reserved Life cards and `n` be the effective
Impact amount, capped by the defender's current Life count.

- `n > r`: retain all reserved cards and open a selection for `n - r`
  additional cards from the unreserved Life cards.
- `n == r`: retain the reservation without another selection.
- `n < r`: open a selection containing only the reserved cards and require the
  attacker to choose exactly n of them.

No Life card is revealed while this adjustment is pending. After the final set
is known, all selected cards leave Life simultaneously and enter Trigger Check
as one damage event.

### Example: `Impact (3)` after one-card reservation

The attacker initially reserves one Life card. If unblocked, only that card is
revealed. If blocked and the attacker wins, the first card remains reserved and
the attacker selects two additional Life cards. All three are then revealed
simultaneously.

### Example: `Damage (2)` and `Impact (1)`

The attacker initially reserves two Life cards. If unblocked, both are
revealed. If blocked and the attacker wins, the Impact amount is one, so the
attacker chooses one of the two previously reserved cards. Only that final card
is revealed.

## Trigger Check

The current trigger engine remains responsible for:

- recognizing the printed Trigger category;
- allowing the damaged player to order multiple Trigger resolutions;
- completing one trigger and its nested choices before the next;
- moving non-trigger and completed-trigger cards to the correct zone;
- checking zero Life only after the complete Trigger Check, so Final Trigger
  can still prevent defeat.

The attack cannot end and the phase cannot advance while any Life selection,
block decision, blocker selection, Impact adjustment, or Trigger choice is
pending.

## Snapshot and Privacy Contract

The Host stores reserved physical IDs. Player snapshots must never expose those
IDs or the hidden definitions.

Snapshots may expose the stable opaque card-back tokens corresponding to the
reserved Life positions so both clients can restore selection outlines. The
privacy scanner must verify that:

- no Life definition is exposed before reveal;
- no physical instance ID is exposed through the reservation;
- no Effect Session token-to-card mapping is echoed in events or snapshots;
- the attacker alone receives actionable Life selection sessions;
- the defender alone receives actionable block controls.

## Presentation

All newly introduced dialogs and instructions use English.

### Initial Life selection

Examples:

- `Choose 1 Life Card`
- `Choose 2 Life Cards`

Selected cards retain their card backs and gain a visible outline.

### Block decision

Only the defender sees:

- title: `Block`;
- prompt: `Block this attack?`;
- actions: `Yes` and `No`.

While the decision is pending, Character clicks cannot submit a block.

### Blocker selection

After Yes, only eligible active Front Line Characters are actionable and
visually marked. The defender may click `Cancel Blocking`, which sends
`PassBlockCommand`. All unrelated field, phase, and hand actions remain locked.

### Impact adjustment

Examples:

- `Choose 2 more Life Cards for Impact (3)`
- `Choose 1 of the previously selected Life Cards for Impact (1)`

## Reconnect, Retry, and Rejection

Every UI state is derived from the authoritative snapshot. No local-only latch
may determine whether the block prompt, blocker mode, reservation outline, or
Impact adjustment is active.

After submitting a command, relevant controls become disabled until a newer
snapshot arrives. If the command is rejected, or recovery returns the same
pending state, the same UI is restored and becomes actionable again. Duplicate,
stale, wrong-player, wrong-state, and invalid-target commands must leave the
canonical match state unchanged.

## Validation

### EditMode domain coverage

- attack rests the Character before entering `WhenAttacking`;
- a pending attack-time Effect Session prevents Life and block input;
- the current Damage amount is read after attack-time completion;
- initial selection reserves but does not reveal Life;
- automatic no-block occurs when no eligible active blocker exists;
- Yes is required before `DeclareBlock`;
- No and `Cancel Blocking` share the unblocked result;
- rested or otherwise illegal blockers are rejected;
- attacker loss, no Impact, and nullified Impact discard the reservation;
- Impact expansion, equality, and reduction produce the correct final set;
- multi-card reveal is simultaneous before ordered Trigger resolution;
- attack-related pending states prevent phase advancement;
- clone, canonical writer, invariant validator, and privacy scanner cover the
  new state.

### PlayMode and transport coverage

- new enum and command values round-trip without renumbering existing values;
- English block prompt appears only for the defending local player;
- blocker clicks are ignored before Yes;
- only eligible blockers are actionable after Yes;
- `Cancel Blocking` emits the unblocked command;
- reconnect restores prompts, selection modes, and opaque Life outlines;
- rejected or unchanged snapshots re-enable the same controls;
- the two approved Impact/Damage examples pass through the real presentation
  and command path;
- existing Direct Damage, Impact, Nullify Impact, Double Block, Trigger order,
  and LAN acceptance tests remain green.

## Acceptance Criteria

The change is accepted when both approved examples produce the specified Life
sets and trigger ordering, block interaction cannot be bypassed, hidden Life
identity remains private, reconnect can resume every attack substate, and no
unrelated phase or card-effect behavior changes.
