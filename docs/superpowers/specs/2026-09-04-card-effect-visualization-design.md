# Card Effect Visualization Design

- Date: 2026-09-04
- Status: approved in conversation
- Base branch: `codex/ua-attack-end-queue` at `127fbed4`
- Feature branch: `card-effect-visualization`
- Unity: `6000.3.9f1`

## Goal

During the active player's Main Phase, show which local hand cards can be
legally played and which local field cards can legally activate an
`[Activate: Main]` ability. A playable Character or Field card has a static
blue outline. A Character or Field card with a currently legal activated-main
ability has a static gold outline.

The feature must use authoritative legality, including effective AP and Energy
costs, and must not change scene layout, prefabs, input behavior, or unrelated
card rules.

## Visual behavior

- Blue: a local Character or Field in hand has at least one legal normal-play
  or Raid route under the current authoritative state.
- Gold: a local Character or Field on the Front Line or Energy Line can legally
  resolve its `[Activate: Main]` entry check under the current authoritative
  state.
- Both treatments are continuous, static outlines around the visible card
  face. They do not pulse or animate.
- Event cards are not highlighted by this feature.
- No actionable outline is shown outside Main Phase, during the opponent's
  turn, after the match ends, while a decision/effect session is pending, or
  while recovery disables input.
- Each accepted snapshot replaces the prior highlight set. A card that becomes
  illegal loses its outline immediately when that snapshot is presented.
- Existing attack/block/life-selection outlines retain their current behavior.
  Actionable Main Phase highlights and attack-flow highlights are phase
  exclusive.

## Authoritative availability module

A pure MatchCore module exposes one query that accepts `MatchState` and the
viewer `PlayerId`, and returns two read-only sets of physical instance IDs:

1. playable hand Character/Field IDs;
2. activatable Main ability source IDs.

The query returns empty sets unless the viewer is the active player, the phase
is Main, the match is in progress, and no decision or effect session is
pending. It never mutates the supplied state. It evaluates candidate actions on
deep clones through the same `UAPlayEngine` and card-rule registry used for
real commands, so AP, Energy, Raid bases, line capacity, replacement routes,
once-per-turn state, costs, and ability-specific conditions cannot drift from
gameplay.

For a hand Character, the query checks legal normal placement on either line
and legal Raid placement on eligible bases. For a hand Field, it checks legal
Energy Line placement. A card is returned once when any route succeeds.

For a field card, the query invokes the existing activated-main rule entry on a
clone. A source is returned only when the rule accepts in the current state.

## Snapshot and privacy

`PlayerSnapshot` gains viewer-specific playable-hand and activatable-main ID
collections. `PlayerSnapshotBuilder` fills them from the authoritative
availability module for the requested viewer.

The transport DTO and mapper serialize and validate both collections. Values
must be non-blank, unique, and refer only to visible physical cards controlled
by the snapshot viewer in the appropriate zones. They contain no definition
IDs and never include an opponent's hidden instance IDs. Recovery snapshots
carry the same derived data.

`SnapshotPrivacyScanner` verifies the collections against the source state and
viewer, including emptiness when actions are unavailable.

## Presentation module

A small `MonoBehaviour` owns the actionable outline applied to a presented
card. Its interface is one state-setting operation with three states: none,
playable, and activatable-main. The implementation finds the active Front/Image
face, creates or reuses its owned Unity UI `Outline`, assigns the approved
static color, and enables or disables it.

- Playable color: blue.
- Activatable-main color: gold, matching the existing warm selection color.

`UABattlePresenter` maps the two snapshot ID sets to existing visual instances
after reconciliation and attack-presentation cleanup. It clears all actionable
outlines before applying the latest sets, when recovery begins, and when a new
match resets. No prefab or scene edit is required; the presentation module is
added to authoritative card visuals at runtime.

## General play-cost modifier table

The existing EVA-only rule registry remains responsible for complete EVA Red
abilities. A separate internal play-cost modifier table is the seam for
cross-series passive play-cost rules. It is invoked by the existing
`GetPlayCost` path, so actual play validation and availability queries share
one effective cost.

The modifier input includes match state, player state, card state, and play
kind (normal or Raid). The output is the effective Energy requirement and AP
cost. Costs never fall below zero.

### `UA44BT/EVA-1-031`

When this card is used from hand, reduce its own purple Energy requirement by
2. The modifier is registered by canonical card number so later normal and
parallel print definitions of `UA44BT/EVA-1-031` receive the same rule.

The printed source in the current local card data is:

> 手札と場外にあるこのカードの必要エナジーを[紫×2]減らす。

Current play commands use cards from hand. The rule table also keeps the zone
condition explicit so a future supported play-from-outside path can reuse the
same modifier without changing its semantics.

### `UA38BT/WBK-1-024`

When this card Raids from hand, reduce its AP cost by 1 only when both
conditions hold:

- the player's Front Line and Energy Line contain at least five distinct card
  names whose exact parsed trait list contains `防風鈴`;
- the player has not previously used another `櫻 遙` from hand this turn with
  an effective AP cost of zero.

The checked card text is from the user-supplied Chinese card-table page:

> 此卡從手牌進行突襲的時候，自己場上的［特徵：防風鈴］的卡名有５種或以上的情況下，AP消耗-1。如果本回合中，有從手牌使用過其他〈櫻 遙〉而沒有支付費用，此效果無效。

Source: <https://rugiacreation.com/ua/search?Name=HK&Find1=UA38BT%2FWBK-1-024>

The rule is registered now but does not add WBK card definitions, art, or deck
content. It becomes reachable when a future catalog supplies the matching
definition.

## Minimal turn record for WBK-1-024

Each `PlayerMatchState` records the names of cards previously used from hand
this turn with effective AP cost zero. Successful Character, Field, Event, and
Raid plays update this record after their cost is validated and paid. Rejected
or simulated actions cannot affect the authoritative record because legality
queries operate on clones.

The record participates in deep clone and commit, and is cleared for the next
player at turn transition. It is authoritative state but does not need to be
sent to clients; clients receive only the derived availability IDs.

## Failure handling

- Unknown or unsupported card definitions simply have no modifier or
  activated-main rule and are not falsely highlighted.
- A malformed actionable-ID collection is rejected by DTO validation rather
  than partially applied.
- Presenter IDs with no current visual are ignored; the next accepted snapshot
  performs a full replacement.
- Missing `Graphic` faces produce no outline and do not alter card interaction.
- Highlight evaluation exceptions must not partially mutate the match because
  all probes run on disposable clones.

## Verification

EditMode tests cover:

- EVA-1-031 purple Energy reduction, canonical/parallel IDs, wrong zone, and
  non-negative requirements;
- WBK-1-024 Raid-only AP reduction, five distinct `防風鈴` names, insufficient
  names, duplicate names, prior free `櫻 遙`, and turn reset;
- real play validation and availability sharing the same modified costs;
- playable normal, replacement, and Raid routes plus their negative AP,
  Energy, phase, player, and pending-state cases;
- activated-main eligibility including EVA-1-071 conditions, EVA-1-080 zone,
  and once-per-turn state;
- availability queries leaving the supplied `MatchState` unchanged;
- snapshot privacy and clone/commit invariants.

PlayMode tests cover:

- DTO round-trip and malformed collection rejection;
- blue hand outlines and gold field outlines;
- clearing on phase, active-player, pending-state, recovery, removal, and new
  match changes;
- opponent and Event cards receiving no actionable outline;
- existing attack-flow outlines remaining unchanged.

Final verification runs focused red/green tests, the complete MatchCore
EditMode assembly, the complete Networking PlayMode assembly, and a fresh diff
review limited to this feature branch.

## Out of scope

- Adding WBK card data, art, or a WBK deck.
- Highlighting Event cards.
- New animations, sounds, tooltips, badges, scene layout, or prefab artwork.
- Parsing arbitrary printed card text at runtime.
- Expanding complete gameplay support beyond the two requested passive cost
  modifiers and existing registered abilities.
