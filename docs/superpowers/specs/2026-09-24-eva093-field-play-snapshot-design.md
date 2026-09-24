# EVA-1-093C Field Play Snapshot Design

**Date:** 2026-09-24

## Goal

Playing EVA-1-093C to the energy line must update both players' boards and
show its top-five search choice to the owner. After the owner resolves the
choice and orders the remaining cards, normal actions must resume.

## Failure Boundary

EVA-1-093C shows all five looked-at cards, but only eligible characters have
opaque selection tokens. The domain deliberately represents the other cards
with empty tokens. Snapshot wire validation currently requires every candidate
token to be nonempty, so the host cannot deliver the accepted play snapshot.
The client keeps showing the card in hand and sends subsequent commands from
an obsolete revision. The effect presenter separately treats empty display
tokens as an invalid session and closes the selection view.

## Design

Preserve all five display candidates and the domain's existing eligibility
rules. For card-choice snapshots, the wire format accepts an empty token only
as a nonselectable display entry. Nonempty tokens remain required for option
choices, remain bounded, and must not be duplicated. The effect presenter
ignores empty tokens when checking selectable-token uniqueness and opens the
existing card selection modal. The modal shows tokenless cards but disables
their selection controls; only eligible opaque tokens can be submitted.

No new command, state, fallback unlock, or rule change is needed. A rejected
command must not be used to advance the effect or fabricate a client state.

## Verification

Add regression tests before production changes. A match-state test plays
EVA-1-093C with mixed eligible and ineligible top-five cards, then proves the
owner snapshot round-trips through the network mapper and the field has left
the hand. A PlayMode test feeds that snapshot to the real selection components
and proves all five cards are visible, tokenless cards cannot be chosen, and
the legal choice can be submitted. Resolve the subsequent ordering step and
verify a phase advance is accepted. Also check that malformed nonempty tokens
and option-choice candidates remain rejected by wire validation.
