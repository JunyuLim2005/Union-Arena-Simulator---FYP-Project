# Combat Animation Design

## Goal

Add a short, responsive presentation sequence for attack declaration, blocking,
battle impact, and Life damage in the authoritative UA battle scene.

## Scope

- Animate attack declaration with a lift, forward lunge, flash, and return.
- Animate a blocker moving into the clash point, an impact flash, and the
  defeated blocker leaving the field when applicable.
- Animate damaged Life cards flipping, moving toward Revealed Life, and showing
  a brief Life-loss label.
- Support either player as attacker or defender.
- Keep the authoritative snapshot as the only gameplay state.

Out of scope: card-play animation, Raid animation, phase transitions, sound,
camera post-processing, and changes to MatchCore or network DTOs.

## Architecture

`UACombatAnimationPlanner` compares the previous accepted `PlayerSnapshot` with
the next accepted snapshot. It returns a small ordered list of presentation
cues. Attack cues come from a newly-created pending attack, block cues come
from the authoritative blocker id or a defender Front Line card becoming
rested/sidelined, and Life cues come from cards removed from the defending Life
zone while an attack is pending.

`UACombatAnimationController` is a presentation-only `MonoBehaviour`. Before
the presenter reconciles the next snapshot, it captures lightweight visual
proxies for the cards named by the cues. After reconciliation, it queues Unity
coroutines that animate those proxies above the battle UI. Proxies never send
commands and are destroyed after playback.

`UABattlePresenter` remains responsible for accepting revisions and reconciling
the authoritative board. It asks the planner for cues, captures proxies,
reconciles the snapshot immediately, then queues the animation. Recovery,
disable, and new-match paths cancel presentation work and show the latest
authoritative state without replaying old cues.

## Animation Timing

- Attack declaration: about 0.35 seconds.
- Block clash: about 0.55 seconds.
- Life damage: about 0.55 seconds for one card, with an 0.08-second stagger for
  additional cards.

Animations use Unity coroutines, `RectTransform`, `CanvasGroup`, and UGUI/TMP.
No third-party tween dependency or Animator Controller is introduced.

## Failure and Recovery

- A missing visual suppresses only that visual cue; snapshot reconciliation
  continues.
- A newer cue may queue behind the active cue, while recovery and new matches
  cancel the entire presentation queue.
- The first snapshot never animates because it has no trusted predecessor.
- Recovery snapshots never animate.

## Verification

- PlayMode tests cover snapshot-to-cue planning for attack, block, and Life
  damage.
- A PlayMode coroutine test covers proxy creation and cleanup.
- The existing networking PlayMode assembly must remain green.
- The authored network battle scene is opened and exercised through an
  authoritative attack flow for visual verification.

