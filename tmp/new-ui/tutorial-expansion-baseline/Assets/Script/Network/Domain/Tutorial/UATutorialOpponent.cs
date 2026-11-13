using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class UATutorialOpponent
    {
        private static readonly PlayerId Opponent = new PlayerId(1);

        public MatchCommand NextCommand(MatchState state, UATutorialStep step)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (step == UATutorialStep.Complete || step == UATutorialStep.Failed ||
                step == UATutorialStep.DrawTriggerResult)
                return null;

            EffectSessionState session = state.PendingEffectSession;
            if (session != null)
            {
                if (session.Owner != Opponent)
                    return null;
                if (state.AttackStep == AttackStep.SelectingInitialLife)
                    return SelectLocalLife(state, step, session);
                if (session.RuleId == "eva.074.on-play.top")
                    return new CancelOptionalChoiceCommand(session.Id);
                if (session.RuleId == "system.life-card.choose")
                    return new ChooseCardsCommand(session.Id, session.CandidateTokens.Take(1));
                if (session.RuleId == "system.life-card.confirm-sideline" ||
                    session.RuleId == "system.life-trigger.confirm-activation")
                    return new ChooseOptionCommand(session.Id, session.CandidateTokens.Single());
                throw new InvalidOperationException($"Unexpected tutorial opponent session: {session.RuleId}");
            }

            if (state.PendingDecision != null)
            {
                if (state.PendingDecision.Player != Opponent)
                    return null;
                if (state.PendingDecision.Kind == DecisionKind.Mulligan)
                    return new DecideMulliganCommand(false);
                if (state.PendingDecision.Kind == DecisionKind.ExtraDraw)
                    return new DecideExtraDrawCommand(false);
                throw new InvalidOperationException("Unexpected tutorial opponent decision.");
            }

            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
                return state.PendingAttack.DefendingPlayer == Opponent ? new PassBlockCommand() : null;
            if (state.AttackStep == AttackStep.SelectingBlocker || state.ActivePlayer != Opponent)
                return null;

            return step == UATutorialStep.OpponentFirstTurn ? FirstTurn(state) : SecondTurn(state, step);
        }

        private static MatchCommand FirstTurn(MatchState state)
        {
            PlayerMatchState opponent = state.Player(1);
            if (state.Phase == UAPhase.Move)
                return new AdvancePhaseCommand();
            if (state.Phase == UAPhase.Main)
            {
                if (!Has(opponent.FrontLine, UATutorialDeckOrder.Eva074))
                    return new PlayCharacterCommand(Hand(opponent, UATutorialDeckOrder.Eva074), CardZone.FrontLine);
                if (!Has(opponent.EnergyLine, UATutorialDeckOrder.Eva069))
                    return new PlayCharacterCommand(Hand(opponent, UATutorialDeckOrder.Eva069), CardZone.EnergyLine);
                return new SelectPhaseCommand(UAPhase.End);
            }
            return new AdvancePhaseCommand();
        }

        private static MatchCommand SecondTurn(MatchState state, UATutorialStep step)
        {
            PlayerMatchState opponent = state.Player(1);
            if (state.Phase == UAPhase.Move)
            {
                CardState energy = opponent.EnergyLine.FirstOrDefault(card =>
                    card.Definition.CardId == UATutorialDeckOrder.Eva069);
                return energy != null
                    ? new MoveCardsCommand(new[] { new MoveSelection(energy.TopInstanceId, CardZone.FrontLine) })
                    : new AdvancePhaseCommand();
            }
            if (state.Phase == UAPhase.Main)
                return new SelectPhaseCommand(UAPhase.Attack);
            if (state.Phase == UAPhase.Attack)
            {
                string attacker = step == UATutorialStep.OpponentDirectAttack
                    ? UATutorialDeckOrder.Eva069 : UATutorialDeckOrder.Eva074;
                return new DeclareAttackCommand(opponent.FrontLine.Single(card =>
                    card.Definition.CardId == attacker).TopInstanceId);
            }
            throw new InvalidOperationException("Unexpected tutorial opponent phase.");
        }

        private static MatchCommand SelectLocalLife(
            MatchState state, UATutorialStep step, EffectSessionState session)
        {
            // Host-only lookup: player snapshots keep these Life identities opaque.
            string instanceId = step == UATutorialStep.OpponentDirectAttack
                ? state.Player(0).Life.First(card => card.Definition.CardId == UATutorialDeckOrder.Eva084).TopInstanceId
                : session.CandidateInstanceIds.First();
            int index = session.CandidateInstanceIds.ToList().IndexOf(instanceId);
            return new SelectLifeCardsCommand(session.Id, new[] { session.CandidateTokens[index] });
        }

        private static bool Has(IEnumerable<CardState> cards, string cardId) =>
            cards.Any(card => card.Definition.CardId == cardId);

        private static string Hand(PlayerMatchState player, string cardId) =>
            player.Hand.First(card => card.Definition.CardId == cardId).TopInstanceId;
    }
}
