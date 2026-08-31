using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class UAAttackEngine
    {
        private readonly EvaRedRuleRegistry rules;
        private readonly UAAttackEndEngine attackEndEngine;

        public UAAttackEngine()
            : this(EvaRedRuleRegistry.Shared)
        {
        }

        internal UAAttackEngine(EvaRedRuleRegistry rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(
                nameof(rules));
            attackEndEngine = new UAAttackEndEngine(rules);
        }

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
            return AdvancePendingAttack(state);
        }

        internal RuleResult AdvancePendingAttack(MatchState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            while (state.PendingAttack != null &&
                state.PendingEffectSession == null &&
                state.PendingTriggerCheck == null)
            {
                switch (state.AttackStep)
                {
                    case AttackStep.WhenAttacking:
                    {
                        CardState attacker = FindAttacker(state);
                        if (attacker == null)
                        {
                            FinishAttackUsingRules(state);
                            return RuleResult.Accept();
                        }

                        RuleResult result = rules.OnWhenAttacking(
                            state, attacker);
                        if (!result.Accepted ||
                            state.PendingEffectSession != null)
                        {
                            return result;
                        }

                        attacker = FindAttacker(state);
                        if (attacker == null)
                        {
                            FinishAttackUsingRules(state);
                            return RuleResult.Accept();
                        }

                        BeginInitialLifeSelection(state, attacker);
                        return RuleResult.Accept();
                    }
                    case AttackStep.ResolveBattleOrDamage:
                        ResolveBattle(state);
                        return RuleResult.Accept();
                    default:
                        return RuleResult.Accept();
                }
            }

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
            return AdvancePendingAttack(state);
        }

        public RuleResult BeginBlockSelection(
            MatchState state,
            PlayerId actor)
        {
            RuleResult valid = ValidateBlockDecision(
                state, actor, AttackStep.AwaitingBlockDecision);
            if (!valid.Accepted)
            {
                return valid;
            }

            state.AttackStep = AttackStep.SelectingBlocker;
            return RuleResult.Accept();
        }

        public RuleResult PassBlock(MatchState state, PlayerId actor)
        {
            RuleResult common = ValidateBlockDecision(
                state,
                actor,
                AttackStep.AwaitingBlockDecision,
                AttackStep.SelectingBlocker);
            if (!common.Accepted)
            {
                return common;
            }

            return ResolveUnblockedAttack(state);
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

            if (state.AttackStep == AttackStep.SelectingInitialLife)
            {
                attack.SetReservedLife(selected);
                state.PendingEffectSession = null;
                if (HasEligibleBlocker(state))
                {
                    state.AttackStep = AttackStep.AwaitingBlockDecision;
                    return RuleResult.Accept();
                }

                return ResolveUnblockedAttack(state);
            }

            if (state.AttackStep == AttackStep.AdjustingImpactLife)
            {
                bool expanding = attack.EffectiveImpactTargetCount >
                    attack.ReservedLifeInstanceIds.Count;
                attack.SetReservedLife(expanding
                    ? attack.ReservedLifeInstanceIds.Concat(selected)
                    : selected);
                state.PendingEffectSession = null;
                return RevealReservedLife(state);
            }

            attack.SetReservedLife(selected);
            state.PendingEffectSession = null;
            return RevealReservedLife(state);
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

            if (CurrentBp(state, attacker) < CurrentBp(state, blocker))
            {
                DiscardLifeReservation(state);
                FinishAttackUsingRules(state);
                return;
            }

            Sideline(state, blocker, rules);
            BeginImpactReconciliation(state, attacker, blocker);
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
            if (deferred != null)
            {
                state.PendingEffectSession = deferred;
            }
        }

        private void FinishAttackUsingRules(MatchState state)
        {
            FinishAttack(state);
            ResolvePostAttackEffectsIfReady(state);
        }

        internal void ResolvePostAttackEffectsIfReady(MatchState state)
        {
            if (state.PendingAttack != null &&
                state.AttackStep == AttackStep.AttackEnd)
            {
                if (state.Outcome != MatchOutcome.InProgress)
                {
                    state.PendingEffectSession = null;
                    state.CompletedEffectSession = null;
                    state.ClearPendingSidelinedEffects();
                    state.PendingAttackEndQueue = null;
                    state.PendingAttack = null;
                    state.PendingTriggerCheck = null;
                    state.AttackStep = AttackStep.None;
                    return;
                }

                rules.ResolvePostAttackEffects(state);
                if (state.PendingEffectSession == null &&
                    state.CompletedEffectSession == null &&
                    state.PendingAttackEndQueue == null)
                {
                    attackEndEngine.Begin(state);
                }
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

            if (state.PendingAttackEndQueue != null)
            {
                return state.PendingAttack == null ||
                    state.AttackStep != AttackStep.AttackEnd
                    ? RuleResult.Reject(RejectReason.InvalidState)
                    : RuleResult.Reject(RejectReason.PendingDecision);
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
                state.AttackStep != AttackStep.SelectingBlocker ||
                attack == null)
            {
                return RuleResult.Reject(RejectReason.WrongPhase);
            }

            return actor == attack.DefendingPlayer
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.WrongPlayer);
        }

        private static RuleResult ValidateBlockDecision(
            MatchState state,
            PlayerId actor,
            params AttackStep[] expectedSteps)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PendingAttackState attack = state.PendingAttack;
            if (state.Phase != UAPhase.Attack ||
                attack == null ||
                !expectedSteps.Contains(state.AttackStep))
            {
                return RuleResult.Reject(RejectReason.WrongPhase);
            }

            return actor == attack.DefendingPlayer
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.WrongPlayer);
        }

        private static bool HasEligibleBlocker(MatchState state)
        {
            PendingAttackState attack = state.PendingAttack;
            return state.Player(attack.DefendingPlayer).FrontLine.Any(card =>
                card.TopDefinition.CardType == CardType.Character &&
                card.Orientation == CardOrientation.Active);
        }

        private RuleResult ResolveUnblockedAttack(MatchState state)
        {
            return RevealReservedLife(state);
        }

        private void BeginImpactReconciliation(
            MatchState state,
            CardState attacker,
            CardState blocker)
        {
            PendingAttackState attack = state.PendingAttack;
            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            int impact = HasKeyword(attacker, Keyword.Impact) &&
                !HasKeyword(blocker, Keyword.NullifyImpact)
                ? Math.Max(0, rules.CurrentImpactDamage(state, attacker))
                : 0;
            impact = Math.Min(impact, defender.Life.Count);
            attack.EffectiveImpactTargetCount = impact;

            if (impact == 0)
            {
                DiscardLifeReservation(state);
                FinishAttackUsingRules(state);
                return;
            }

            if (impact == attack.ReservedLifeInstanceIds.Count)
            {
                RevealReservedLife(state);
                return;
            }

            bool expanding = impact > attack.ReservedLifeInstanceIds.Count;
            IEnumerable<string> candidates = expanding
                ? defender.Life.Select(card => card.TopInstanceId)
                    .Except(
                        attack.ReservedLifeInstanceIds,
                        StringComparer.Ordinal)
                : attack.ReservedLifeInstanceIds;
            int required = expanding
                ? impact - attack.ReservedLifeInstanceIds.Count
                : impact;
            state.AttackStep = AttackStep.AdjustingImpactLife;
            state.PendingEffectSession = new EffectSessionState(
                state.NextSessionId("impact-life"),
                attack.AttackingPlayer,
                required,
                candidates,
                EffectSessionKind.LifeDamageSelection);
        }

        private RuleResult RevealReservedLife(MatchState state)
        {
            PendingAttackState attack = state.PendingAttack;
            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            CardState[] cards = attack.ReservedLifeInstanceIds.Select(id =>
                    defender.Life.FirstOrDefault(card => string.Equals(
                        card.TopInstanceId, id, StringComparison.Ordinal)))
                .ToArray();
            if (cards.Length == 0 || cards.Any(card => card == null))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            foreach (CardState card in cards)
            {
                defender.Life.Remove(card);
                card.Zone = CardZone.RevealedLife;
                card.Slot = -1;
                defender.RevealedLife.Add(card);
            }

            attack.ClearReservedLife();
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(
                attack.AttackingPlayer,
                attack.DefendingPlayer,
                cards.Select(card => card.TopInstanceId));
            UATriggerEngine.BeginTriggerCheck(state);
            ResolvePostAttackEffectsIfReady(state);
            return RuleResult.Accept();
        }

        private static void DiscardLifeReservation(MatchState state)
        {
            state.PendingAttack.ClearReservedLife();
        }

        private void BeginInitialLifeSelection(
            MatchState state,
            CardState attacker)
        {
            PendingAttackState attack = state.PendingAttack;
            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            int damage = HasKeyword(attacker, Keyword.Damage) &&
                attacker.TopDefinition.DirectDamage > 0
                ? attacker.TopDefinition.DirectDamage
                : 1;
            int targetCount = Math.Min(damage, defender.Life.Count);
            attack.DirectHitTargetCount = targetCount;
            if (targetCount == 0)
            {
                SetWinner(state, attack.AttackingPlayer);
                FinishAttackUsingRules(state);
                return;
            }

            state.AttackStep = AttackStep.SelectingInitialLife;
            state.PendingEffectSession = new EffectSessionState(
                state.NextSessionId("initial-life"),
                attack.AttackingPlayer,
                targetCount,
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

        private int CurrentBp(MatchState state, CardState card)
        {
            return rules.CurrentBp(state, card);
        }

        private bool HasKeyword(CardState card, Keyword keyword)
        {
            return rules.HasKeyword(card, keyword);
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
            Sideline(state, card, EvaRedRuleRegistry.Shared);
        }

        internal static void Sideline(
            MatchState state,
            CardState card,
            EvaRedRuleRegistry rules)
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

            rules.OnSidelined(state, card);
        }
    }
}
