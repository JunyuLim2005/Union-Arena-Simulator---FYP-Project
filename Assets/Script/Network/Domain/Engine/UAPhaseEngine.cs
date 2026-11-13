using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal static class UAActivationEngine
    {
        internal static bool TryActivate(CardState card)
        {
            CardModifierState prevention = card.Modifiers.FirstOrDefault(
                modifier => modifier.Expiry == EffectExpiry.NextActivation);
            if (prevention != null)
            {
                card.Modifiers.RemoveAll(modifier =>
                    modifier.Expiry == EffectExpiry.NextActivation);
                return false;
            }

            card.Orientation = CardOrientation.Active;
            return true;
        }

        internal static void PreventNextActivation(
            CardState card,
            string modifierId)
        {
            if (card.Modifiers.Any(modifier =>
                modifier.Expiry == EffectExpiry.NextActivation))
            {
                return;
            }

            card.Modifiers.Add(new CardModifierState(
                modifierId,
                0,
                EnergyRequirement.None,
                Array.Empty<Keyword>(),
                EffectExpiry.NextActivation));
        }
    }

    public static class UAPhaseEngine
    {
        private const int HandLimit = 8;

        public static PhaseAdvanceResult Advance(
            MatchState state,
            PlayerId actor)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PhaseAdvanceResult rejection = ValidateAdvanceRequest(state, actor);
            if (rejection != null)
            {
                return rejection;
            }

            switch (state.Phase)
            {
                case UAPhase.Start:
                case UAPhase.Draw:
                    return PhaseAdvanceResult.Reject(
                        RejectReason.InvalidState);
                case UAPhase.Move:
                    state.Phase = UAPhase.Main;
                    break;
                case UAPhase.Main:
                    EvaRedRuleRegistry.Shared.BeforeMainEnds(state);
                    state.Phase = UAPhase.Attack;
                    state.AttackStep = AttackStep.None;
                    break;
                case UAPhase.Attack:
                    if (state.PendingAttack != null &&
                        state.AttackStep != AttackStep.AttackEnd)
                    {
                        return PhaseAdvanceResult.Reject(
                            RejectReason.PendingDecision);
                    }

                    state.Phase = UAPhase.End;
                    state.AttackStep = AttackStep.None;
                    state.PendingAttack = null;
                    break;
                case UAPhase.End:
                    RunEndPhase(state);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unknown UA phase: {state.Phase}.");
            }

            return PhaseAdvanceResult.Accept();
        }

        public static PhaseAdvanceResult AdvanceTo(
            MatchState state,
            PlayerId actor,
            UAPhase target)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PhaseAdvanceResult rejection = ValidateAdvanceRequest(state, actor);
            if (rejection != null)
            {
                return rejection;
            }

            int currentOrder = ForwardOrder(state.Phase);
            int targetOrder = ForwardOrder(target);
            if (currentOrder < 0 || targetOrder <= currentOrder)
            {
                return PhaseAdvanceResult.Reject(RejectReason.InvalidState);
            }

            while (state.Phase != target)
            {
                PhaseAdvanceResult step = Advance(state, actor);
                if (!step.Accepted)
                {
                    return step;
                }

                if (HasRequiredInput(state))
                {
                    return PhaseAdvanceResult.Accept();
                }
            }

            return target == UAPhase.End
                ? Advance(state, actor)
                : PhaseAdvanceResult.Accept();
        }

        private static PhaseAdvanceResult ValidateAdvanceRequest(
            MatchState state,
            PlayerId actor)
        {
            if (actor != state.ActivePlayer)
            {
                return PhaseAdvanceResult.Reject(RejectReason.WrongPlayer);
            }

            if (state.Outcome != MatchOutcome.InProgress)
            {
                return PhaseAdvanceResult.Reject(RejectReason.InvalidState);
            }

            if (state.PendingDecision != null)
            {
                return PhaseAdvanceResult.Reject(RejectReason.PendingDecision);
            }

            if (state.PendingEffectSession != null)
            {
                return PhaseAdvanceResult.Reject(
                    RejectReason.PendingEffectSession);
            }

            if (state.PendingAttackEndQueue != null)
            {
                return PhaseAdvanceResult.Reject(RejectReason.PendingDecision);
            }

            return null;
        }

        private static int ForwardOrder(UAPhase phase) => phase switch
        {
            UAPhase.Move => 0,
            UAPhase.Main => 1,
            UAPhase.Attack => 2,
            UAPhase.End => 3,
            _ => -1
        };

        private static bool HasRequiredInput(MatchState state) =>
            state.PendingDecision != null ||
            state.PendingEffectSession != null ||
            state.PendingAttackEndQueue != null;

        public static PhaseAdvanceResult DecideExtraDraw(
            MatchState state,
            PlayerId player,
            bool draw)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.Phase != UAPhase.Draw)
            {
                return PhaseAdvanceResult.Reject(
                    RejectReason.InvalidState);
            }

            PendingDecisionState pending = state.PendingDecision;
            if (pending == null || pending.Kind != DecisionKind.ExtraDraw)
            {
                return PhaseAdvanceResult.Reject(
                    RejectReason.NoPendingDecision);
            }

            if (pending.Player != player || state.ActivePlayer != player)
            {
                return PhaseAdvanceResult.Reject(RejectReason.WrongPlayer);
            }

            PlayerMatchState playerState = state.Player(player);
            if (draw)
            {
                if (playerState.AvailableActionPoints < 1)
                {
                    return PhaseAdvanceResult.Reject(
                        RejectReason.InsufficientActionPoints);
                }

                if (playerState.Deck.Count == 0)
                {
                    return PhaseAdvanceResult.Reject(RejectReason.EmptyDeck);
                }

                playerState.AvailableActionPoints--;
                MatchSetupEngine.DrawTop(playerState);
            }

            state.PendingDecision = null;
            state.Phase = UAPhase.Move;
            return PhaseAdvanceResult.Accept();
        }

        internal static PhaseAdvanceResult ResolveHandLimit(
            MatchState state,
            PlayerId player,
            string sessionId,
            IEnumerable<string> selectedInstanceIds)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            if (session == null || !string.Equals(
                    session.Id,
                    sessionId,
                    StringComparison.Ordinal))
            {
                return PhaseAdvanceResult.Reject(
                    RejectReason.EffectSessionMismatch);
            }

            if (session.Owner != player || state.ActivePlayer != player)
            {
                return PhaseAdvanceResult.Reject(RejectReason.WrongPlayer);
            }

            if (selectedInstanceIds == null)
            {
                return PhaseAdvanceResult.Reject(
                    RejectReason.InvalidSelection);
            }

            string[] selected = selectedInstanceIds.ToArray();
            var unique = new HashSet<string>(selected, StringComparer.Ordinal);
            var candidates = new HashSet<string>(
                session.CandidateInstanceIds,
                StringComparer.Ordinal);
            PlayerMatchState playerState = state.Player(player);
            if (selected.Length != session.RequiredSelectionCount ||
                unique.Count != selected.Length ||
                selected.Any(id => !candidates.Contains(id)) ||
                selected.Any(id => playerState.Hand.All(
                    card => card.InstanceId != id)))
            {
                return PhaseAdvanceResult.Reject(
                    RejectReason.InvalidSelection);
            }

            foreach (string instanceId in selected)
            {
                CardState card = playerState.Hand.Single(
                    candidate => candidate.InstanceId == instanceId);
                playerState.Hand.Remove(card);
                card.Zone = CardZone.Removed;
                card.Slot = -1;
                playerState.Removed.Add(card);
            }

            state.PendingEffectSession = null;
            FinishEndPhase(state);
            return PhaseAdvanceResult.Accept();
        }

        internal static void BeginTurn(MatchState state)
        {
            PlayerId activePlayer = state.ActivePlayer;
            PlayerMatchState player = state.Player(activePlayer);
            state.TimedEffects.RemoveAll(effect =>
                effect.Owner == activePlayer &&
                effect.Expiry == EffectExpiry.NextTurnStart);
            RemoveCardModifiers(player, EffectExpiry.NextTurnStart);
            ActivateCharactersAndFields(player);
            player.MaximumActionPoints = MatchSetupEngine.RequiredAp(
                activePlayer,
                player.TurnsStarted, state.FirstPlayer);
            player.AvailableActionPoints = player.MaximumActionPoints;
            state.Phase = UAPhase.Draw;

            bool isFirstPlayerFirstTurn =
                activePlayer == state.FirstPlayer && player.TurnsStarted == 1;
            if (!isFirstPlayerFirstTurn)
            {
                if (!MatchSetupEngine.DrawTop(player))
                {
                    UAAttackEngine.SetWinner(
                        state,
                        state.OpponentOf(activePlayer));
                    return;
                }
            }

            if (player.AvailableActionPoints >= 1 && player.Deck.Count > 0)
            {
                state.PendingDecision = new PendingDecisionState(
                    DecisionKind.ExtraDraw,
                    activePlayer);
                return;
            }

            state.Phase = UAPhase.Move;
        }

        private static void RunEndPhase(MatchState state)
        {
            PlayerMatchState player = state.Player(state.ActivePlayer);

            // Card-specific start-of-end effects register explicit state and are
            // resolved before this automatic activation step by the rule layer.
            ActivateCharactersAndFields(player);

            int excessCards = player.Hand.Count - HandLimit;
            if (excessCards > 0)
            {
                state.PendingEffectSession = new EffectSessionState(
                    state.NextSessionId(
                        $"hand-limit:{state.TurnNumber}"),
                    state.ActivePlayer,
                    excessCards,
                    player.Hand.Select(card => card.InstanceId),
                    EffectSessionKind.HandLimit);
                return;
            }

            FinishEndPhase(state);
        }

        private static void ActivateCharactersAndFields(
            PlayerMatchState player)
        {
            foreach (CardState card in player.FrontLine.Concat(player.EnergyLine))
            {
                if (card.Definition.CardType == CardType.Character ||
                    card.Definition.CardType == CardType.Field)
                {
                    UAActivationEngine.TryActivate(card);
                }
            }
        }

        private static void FinishEndPhase(MatchState state)
        {
            PlayerId endingPlayer = state.ActivePlayer;
            state.TimedEffects.RemoveAll(effect =>
                effect.Owner == endingPlayer &&
                effect.Expiry == EffectExpiry.EndOfTurn);
            foreach (PlayerMatchState player in state.Players)
            {
                RemoveCardModifiers(player, EffectExpiry.EndOfTurn);
            }
            state.ClearDoubleBlockUsage();
            PlayerId nextPlayer = state.OpponentOf(endingPlayer);
            state.ActivePlayer = nextPlayer;
            state.Player(nextPlayer).TurnsStarted++;
            state.TurnNumber++;
            state.AttackStep = AttackStep.None;
            state.Player(nextPlayer).ClearFreeHandPlayNames();
            BeginTurn(state);
        }

        private static void RemoveCardModifiers(
            PlayerMatchState player,
            EffectExpiry expiry)
        {
            foreach (CardState card in player.FrontLine.Concat(
                player.EnergyLine))
            {
                card.Modifiers.RemoveAll(modifier =>
                    modifier.Expiry == expiry);
            }
        }
    }
}
