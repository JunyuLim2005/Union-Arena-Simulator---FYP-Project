using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class UAAttackEngine
    {
        public RuleResult DeclareAttack(
            MatchState state,
            PlayerId actor,
            string attackerInstanceId)
        {
            RuleResult common = ValidateAttackAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            if (state.PendingAttack != null &&
                state.AttackStep != AttackStep.AttackEnd)
            {
                return RuleResult.Reject(RejectReason.PendingDecision);
            }

            CardState attacker = FindByTopId(
                state.Player(actor).FrontLine,
                attackerInstanceId);
            if (attacker == null ||
                attacker.TopDefinition.CardType != CardType.Character ||
                attacker.Orientation != CardOrientation.Active)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            attacker.Orientation = CardOrientation.Rested;
            state.PendingAttack = new PendingAttackState(
                actor,
                state.OpponentOf(actor),
                attacker.TopInstanceId);
            state.AttackStep = AttackStep.Declared;

            // Card-specific When Attacking effects are introduced by the EVA
            // rule registry. With none queued, advance to the next stable input.
            state.AttackStep = AttackStep.WhenAttacking;
            state.AttackStep = AttackStep.AwaitingBlock;
            return RuleResult.Accept();
        }

        public RuleResult DeclareBlock(
            MatchState state,
            PlayerId actor,
            string blockerInstanceId)
        {
            RuleResult common = ValidateBlockAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            CardState blocker = FindByTopId(
                state.Player(actor).FrontLine,
                blockerInstanceId);
            if (blocker == null ||
                blocker.TopDefinition.CardType != CardType.Character ||
                blocker.Orientation != CardOrientation.Active)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            blocker.Orientation = CardOrientation.Rested;
            state.PendingAttack.BlockerInstanceId = blocker.TopInstanceId;
            state.AttackStep = AttackStep.WhenBlocking;
            if (HasKeyword(blocker, Keyword.DoubleBlock) &&
                state.RecordFirstDoubleBlock(blocker.TopInstanceId))
            {
                blocker.Orientation = CardOrientation.Active;
            }

            state.AttackStep = AttackStep.ResolveBattleOrDamage;
            ResolveBattle(state);
            return RuleResult.Accept();
        }

        public RuleResult PassBlock(MatchState state, PlayerId actor)
        {
            RuleResult common = ValidateBlockAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            state.AttackStep = AttackStep.ResolveBattleOrDamage;
            CardState attacker = FindAttacker(state);
            if (attacker == null)
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            int damage = HasKeyword(attacker, Keyword.Damage) &&
                attacker.TopDefinition.DirectDamage > 0
                ? attacker.TopDefinition.DirectDamage
                : 1;
            BeginLifeDamage(state, damage);
            return RuleResult.Accept();
        }

        internal RuleResult SelectLifeCards(
            MatchState state,
            PlayerId actor,
            string sessionId,
            IReadOnlyList<string> selectedInstanceIds)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            PendingAttackState attack = state.PendingAttack;
            if (session == null ||
                session.Kind != EffectSessionKind.LifeDamageSelection ||
                !string.Equals(session.Id, sessionId, StringComparison.Ordinal) ||
                attack == null)
            {
                return RuleResult.Reject(RejectReason.EffectSessionMismatch);
            }

            if (actor != session.Owner || actor != attack.AttackingPlayer)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (selectedInstanceIds == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            string[] selected = selectedInstanceIds.ToArray();
            var candidates = new HashSet<string>(
                session.CandidateInstanceIds,
                StringComparer.Ordinal);
            if (selected.Length != session.RequiredSelectionCount ||
                selected.Distinct(StringComparer.Ordinal).Count() !=
                    selected.Length ||
                selected.Any(id => !candidates.Contains(id)))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            var cards = new List<CardState>();
            foreach (string id in selected)
            {
                CardState card = defender.Life.FirstOrDefault(candidate =>
                    string.Equals(candidate.TopInstanceId, id,
                        StringComparison.Ordinal));
                if (card == null)
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                cards.Add(card);
            }

            // Remove every chosen card before exposing any trigger. This is the
            // authoritative simultaneous reveal point for multi-damage.
            foreach (CardState card in cards)
            {
                defender.Life.Remove(card);
                card.Zone = CardZone.RevealedLife;
                card.Slot = -1;
                defender.RevealedLife.Add(card);
            }

            state.PendingEffectSession = null;
            state.PendingTriggerCheck = new TriggerCheckState(
                attack.AttackingPlayer,
                attack.DefendingPlayer,
                cards.Select(card => card.TopInstanceId));
            UATriggerEngine.BeginTriggerCheck(state);
            return RuleResult.Accept();
        }

        public void ResolveBattle(MatchState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PendingAttackState attack = state.PendingAttack ??
                throw new InvalidOperationException("No attack is pending.");
            CardState attacker = FindAttacker(state) ??
                throw new InvalidOperationException("The attacker is absent.");
            CardState blocker = FindByTopId(
                state.Player(attack.DefendingPlayer).FrontLine,
                attack.BlockerInstanceId) ??
                throw new InvalidOperationException("The blocker is absent.");

            if (CurrentBp(state, attacker) >= CurrentBp(state, blocker))
            {
                Sideline(state, blocker);
                int impact = HasKeyword(attacker, Keyword.Impact) &&
                    !HasKeyword(blocker, Keyword.NullifyImpact)
                    ? EvaRedRuleRegistry.Shared.CurrentImpactDamage(
                        state, attacker)
                    : 0;
                if (impact > 0)
                {
                    BeginLifeDamage(state, impact);
                    return;
                }
            }

            FinishAttack(state);
        }

        internal static void FinishAttack(MatchState state)
        {
            EffectSessionState deferred = state.PendingEffectSession != null &&
                state.PendingEffectSession.IsDeclarative
                ? state.PendingEffectSession
                : null;
            state.PendingEffectSession = null;
            state.PendingTriggerCheck = null;
            state.AttackStep = AttackStep.AttackEnd;
            state.PendingAttackEndEffectInstanceId =
                state.Outcome == MatchOutcome.InProgress
                    ? state.PendingAttack?.AttackerInstanceId
                    : null;
            if (deferred != null)
            {
                state.PendingEffectSession = deferred;
            }
            else
            {
                EvaRedRuleRegistry.Shared.ResolvePostAttackEffects(state);
            }
        }

        private static RuleResult ValidateAttackAction(
            MatchState state,
            PlayerId actor)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.Outcome != MatchOutcome.InProgress)
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            if (state.ActivePlayer != actor)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (state.PendingDecision != null)
            {
                return RuleResult.Reject(RejectReason.PendingDecision);
            }

            if (state.PendingEffectSession != null)
            {
                return RuleResult.Reject(RejectReason.PendingEffectSession);
            }

            return state.Phase == UAPhase.Attack
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.WrongPhase);
        }

        private static RuleResult ValidateBlockAction(
            MatchState state,
            PlayerId actor)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PendingAttackState attack = state.PendingAttack;
            if (state.Phase != UAPhase.Attack ||
                state.AttackStep != AttackStep.AwaitingBlock ||
                attack == null)
            {
                return RuleResult.Reject(RejectReason.WrongPhase);
            }

            return actor == attack.DefendingPlayer
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.WrongPlayer);
        }

        private static void BeginLifeDamage(MatchState state, int amount)
        {
            PendingAttackState attack = state.PendingAttack;
            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            int revealCount = Math.Min(amount, defender.Life.Count);
            attack.DamageAmount = amount;
            state.AttackStep = AttackStep.TriggerCheck;
            if (revealCount == 0)
            {
                SetWinner(state, attack.AttackingPlayer);
                FinishAttack(state);
                return;
            }

            state.PendingEffectSession = new EffectSessionState(
                state.NextSessionId("life-select"),
                attack.AttackingPlayer,
                revealCount,
                defender.Life.Select(card => card.TopInstanceId),
                EffectSessionKind.LifeDamageSelection);
        }

        internal static void SetWinner(MatchState state, PlayerId winner)
        {
            state.WinnerPlayer = winner;
            state.Outcome = winner.Value == 0
                ? MatchOutcome.PlayerZeroWon
                : MatchOutcome.PlayerOneWon;
        }

        private static int CurrentBp(MatchState state, CardState card)
        {
            return EvaRedRuleRegistry.Shared.CurrentBp(state, card);
        }

        private static bool HasKeyword(CardState card, Keyword keyword)
        {
            return EvaRedRuleRegistry.Shared.HasKeyword(card, keyword);
        }

        private static CardState FindAttacker(MatchState state)
        {
            PendingAttackState attack = state.PendingAttack;
            return attack == null
                ? null
                : FindByTopId(
                    state.Player(attack.AttackingPlayer).FrontLine,
                    attack.AttackerInstanceId);
        }

        private static CardState FindByTopId(
            IEnumerable<CardState> cards,
            string instanceId)
        {
            return cards.FirstOrDefault(card => string.Equals(
                card.TopInstanceId,
                instanceId,
                StringComparison.Ordinal));
        }

        internal static void Sideline(MatchState state, CardState card)
        {
            PlayerMatchState controller = state.Player(card.Controller);
            if (card.Zone == CardZone.FrontLine)
            {
                controller.FrontLine.Remove(card);
            }
            else if (card.Zone == CardZone.EnergyLine)
            {
                controller.EnergyLine.Remove(card);
            }
            else
            {
                throw new InvalidOperationException(
                    "Only a field card can be sidelined.");
            }

            foreach (CardState physical in card.SplitRaidStack(CardZone.Outside))
            {
                state.Player(physical.Owner).Outside.Add(physical);
            }

            for (int index = 0; index < controller.FrontLine.Count; index++)
            {
                controller.FrontLine[index].Slot = index;
            }

            for (int index = 0; index < controller.EnergyLine.Count; index++)
            {
                controller.EnergyLine[index].Slot = index;
            }

            EvaRedRuleRegistry.Shared.OnSidelined(state, card);
        }
    }
}
