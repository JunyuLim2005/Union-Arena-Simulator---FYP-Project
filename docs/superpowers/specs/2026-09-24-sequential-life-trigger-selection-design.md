# Sequential Life Trigger Selection Design

**Date:** 2026-09-24

## Goal

When multiple Life Triggers are revealed together, the damaged player chooses
and resolves exactly one Trigger at a time. After that Trigger and every nested
choice it creates have finished, the game presents the remaining Triggers in a
new `Trigger Effect` selection panel. This repeats until no Trigger remains or
the player selects `Cancel`.

## Authoritative State Flow

`UATriggerEngine` remains the only authority for Life Trigger progression.
`BeginTriggerCheck` creates a `LifeTriggerOrder` effect session from the
currently revealed, unresolved Trigger cards. The session is optional but has
`MinimumSelections = 1` and `MaximumSelections = 1`, so Confirm requires one
selection while Cancel remains available.

Submitting one candidate executes only that Trigger. Other candidates remain
in `RevealedLife`. Immediate effects finish in the same command. Effects that
open target, Raid, declarative, or When Played sessions remain suspended until
their complete nested effect chain finishes. At the common Trigger completion
boundary, the engine checks `RevealedLife` again:

- if another unresolved Trigger exists, it creates a fresh
  `LifeTriggerOrder` session containing all remaining Trigger candidates;
- otherwise it completes Trigger Check, performs the zero-Life victory check,
  and finishes the attack.

Every new panel has a new session id, so snapshots, reconnect recovery, stale
command rejection, and host authority continue to use the existing mechanisms.

## Selection and Cancel Semantics

The existing `OrderLifeTriggersCommand` remains the wire command. No DTO,
command type, or transport change is required.

- Exactly one valid opaque candidate token selects the next Trigger.
- An empty token list means Cancel. The server moves all remaining revealed
  cards to `Outside`, completes Trigger Check, and resumes the normal victory
  and attack-finish flow.
- More than one token, duplicate tokens, unknown tokens, stale session ids,
  and submissions from the wrong player are rejected without state mutation.
- Cancel affects only unresolved Triggers. Effects from previously completed
  Triggers are not rolled back.

The presenter continues to label the panel `Trigger Effect`. It renders the
session as a single-card optional selection, submits the chosen token through
`OrderLifeTriggersCommand`, and submits an empty token list for Cancel.

## Scope

The change is limited to the existing Trigger engine, legacy effect-session
selection bounds, presenter behavior needed to enforce one selection, and
their tests. It does not introduce a new queue abstraction, command, DTO, or
client-owned Trigger state.

## Test Coverage

Automated tests must prove:

1. Two revealed Triggers produce a one-selection session.
2. Selecting one immediate Trigger executes only it and opens a new session
   for the remaining Trigger.
3. A target, Raid, declarative, or nested When Played choice completes before
   the next Trigger selection session opens.
4. Cancel before any selection declines all remaining Triggers.
5. Cancel after one or more completed Triggers declines only the unresolved
   remainder and does not roll back completed effects.
6. A submission containing multiple tokens is rejected without changing the
   match state.
7. The presenter allows one candidate per confirmation, retains the
   `Trigger Effect` title, and emits an empty order command for Cancel.
8. Existing Trigger resolution, snapshots, reconnect behavior, and network
   command round trips remain green.

