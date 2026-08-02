using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class MatchCommandProcessor
    {
        public CommandResult Process(
            MatchState state,
            PlayerId authenticatedPlayer,
            MatchCommandEnvelope command)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (command == null)
            {
                return CommandResult.Reject(RejectReason.InvalidCommand);
            }

            if (!string.Equals(
                    state.MatchId,
                    command.MatchId,
                    StringComparison.Ordinal))
            {
                return CommandResult.Reject(RejectReason.MatchMismatch);
            }

            if (state.ProcessedActionIds.Contains(
                    command.ActionId,
                    StringComparer.Ordinal))
            {
                return CommandResult.Reject(RejectReason.DuplicateAction);
            }

            if (command.ExpectedRevision < state.Revision)
            {
                return CommandResult.Reject(RejectReason.StaleRevision);
            }

            if (command.ExpectedRevision > state.Revision)
            {
                return CommandResult.Reject(RejectReason.FutureRevision);
            }

            if (authenticatedPlayer != ExpectedPlayer(state))
            {
                return CommandResult.Reject(RejectReason.WrongPlayer);
            }

            if (!SessionMatches(state, command.Command))
            {
                return CommandResult.Reject(
                    RejectReason.EffectSessionMismatch);
            }

            if (!DecisionMatches(state, command.Command))
            {
                return CommandResult.Reject(RejectReason.DecisionMismatch);
            }

            MatchState working = state.DeepClone();
            DispatchResult dispatch;
            try
            {
                dispatch = Dispatch(
                    working,
                    authenticatedPlayer,
                    command.Command);
            }
            catch (Exception)
            {
                return CommandResult.Reject(RejectReason.RuleError);
            }

            if (!dispatch.Accepted)
            {
                return CommandResult.Reject(dispatch.Reason);
            }

            IReadOnlyList<MatchEvent> events;
            try
            {
                working.RecordProcessedAction(command.ActionId);
                working.Revision = checked(state.Revision + 1);
                MatchStateInvariantValidator.AssertValid(working);
                events = CreateEvents(
                    state,
                    working,
                    command.Command);
            }
            catch (Exception)
            {
                return CommandResult.Reject(RejectReason.InvalidState);
            }

            state.CommitFrom(working);
            return CommandResult.Accept(events);
        }

        private static PlayerId ExpectedPlayer(MatchState state)
        {
            if (state.PendingEffectSession != null)
            {
                return state.PendingEffectSession.Owner;
            }

            if (state.PendingDecision != null)
            {
                return state.PendingDecision.Player;
            }

            return state.ActivePlayer;
        }

        private static bool SessionMatches(
            MatchState state,
            MatchCommand command)
        {
            string expected = state.PendingEffectSession?.Id;
            return string.Equals(
                expected,
                command.EffectSessionId,
                StringComparison.Ordinal);
        }

        private static bool DecisionMatches(
            MatchState state,
            MatchCommand command)
        {
            DecisionKind? expected = command.PendingDecisionKind;
            if (!expected.HasValue)
            {
                return true;
            }

            return state.PendingDecision != null &&
                state.PendingDecision.Kind == expected.Value;
        }

        private static DispatchResult Dispatch(
            MatchState state,
            PlayerId actor,
            MatchCommand command)
        {
            if (command is AdvancePhaseCommand)
            {
                PhaseAdvanceResult result = UAPhaseEngine.Advance(
                    state,
                    actor);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is DecideMulliganCommand mulligan)
            {
                SetupResult result = MatchSetupEngine.DecideMulligan(
                    state,
                    actor,
                    mulligan.Redraw);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is DecideExtraDrawCommand extraDraw)
            {
                PhaseAdvanceResult result = UAPhaseEngine.DecideExtraDraw(
                    state,
                    actor,
                    extraDraw.Draw);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ResolveHandLimitCommand handLimit)
            {
                PhaseAdvanceResult result = UAPhaseEngine.ResolveHandLimit(
                    state,
                    actor,
                    handLimit.EffectSessionId,
                    handLimit.SelectedInstanceIds);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            return DispatchResult.Reject(RejectReason.InvalidCommand);
        }

        private static IReadOnlyList<MatchEvent> CreateEvents(
            MatchState before,
            MatchState after,
            MatchCommand command)
        {
            var events = new List<MatchEvent>
            {
                new MatchEvent(
                    after.Revision,
                    0,
                    MatchEventType.CommandApplied,
                    command.CommandType.ToString())
            };

            MatchEventType eventType;
            string payload;
            if (command is AdvancePhaseCommand)
            {
                eventType = MatchEventType.PhaseAdvanced;
                payload = $"{before.Phase}>{after.Phase}";
            }
            else if (command is DecideMulliganCommand mulligan)
            {
                eventType = MatchEventType.MulliganDecided;
                payload = mulligan.Redraw ? "redraw=1" : "redraw=0";
            }
            else if (command is DecideExtraDrawCommand extraDraw)
            {
                eventType = MatchEventType.ExtraDrawDecided;
                payload = extraDraw.Draw ? "draw=1" : "draw=0";
            }
            else if (command is ResolveHandLimitCommand handLimit)
            {
                eventType = MatchEventType.HandLimitResolved;
                payload = handLimit.EffectSessionId;
            }
            else
            {
                throw new InvalidOperationException(
                    "An accepted command must have a known event type.");
            }

            events.Add(new MatchEvent(
                after.Revision,
                1,
                eventType,
                payload));
            return events;
        }

        private sealed class DispatchResult
        {
            private DispatchResult(bool accepted, RejectReason reason)
            {
                Accepted = accepted;
                Reason = reason;
            }

            public bool Accepted { get; }

            public RejectReason Reason { get; }

            public static DispatchResult From(
                bool accepted,
                RejectReason reason)
            {
                return accepted
                    ? new DispatchResult(true, RejectReason.None)
                    : Reject(reason);
            }

            public static DispatchResult Reject(RejectReason reason)
            {
                return new DispatchResult(false, reason);
            }
        }
    }

    internal static class MatchStateInvariantValidator
    {
        public static void AssertValid(MatchState state)
        {
            if (state.Revision < 0 || state.TurnNumber < 1)
            {
                throw new InvalidOperationException(
                    "Match counters cannot be negative or zero.");
            }

            if (!Enum.IsDefined(typeof(UAPhase), state.Phase) ||
                !Enum.IsDefined(typeof(AttackStep), state.AttackStep) ||
                !Enum.IsDefined(typeof(MatchOutcome), state.Outcome))
            {
                throw new InvalidOperationException(
                    "Match state contains an undefined enum value.");
            }

            if (state.PendingDecision != null &&
                state.PendingEffectSession != null)
            {
                throw new InvalidOperationException(
                    "Only one player input gate may be pending.");
            }

            if (state.RandomDrawBounds.Any(bound => bound <= 0))
            {
                throw new InvalidOperationException(
                    "Random draw bounds must be positive.");
            }

            if (state.ProcessedActionIds.Any(string.IsNullOrWhiteSpace) ||
                state.ProcessedActionIds.Distinct(
                    StringComparer.Ordinal).Count() !=
                state.ProcessedActionIds.Count)
            {
                throw new InvalidOperationException(
                    "Processed action ids must be non-empty and unique.");
            }

            if (state.Players.Count != 2 ||
                state.Player(0).Id != new PlayerId(0) ||
                state.Player(1).Id != new PlayerId(1))
            {
                throw new InvalidOperationException(
                    "A match must contain seats zero and one.");
            }

            var instanceIds = new HashSet<string>(StringComparer.Ordinal);
            AssertPlayer(state.Player(0), instanceIds);
            AssertPlayer(state.Player(1), instanceIds);
        }

        private static void AssertPlayer(
            PlayerMatchState player,
            ISet<string> instanceIds)
        {
            if (player.MaximumActionPoints < 0 ||
                player.AvailableActionPoints < 0 ||
                player.AvailableActionPoints > player.MaximumActionPoints ||
                player.TurnsStarted < 0)
            {
                throw new InvalidOperationException(
                    "Player counters are outside their valid range.");
            }

            AssertZone(player.Deck, CardZone.Deck, instanceIds);
            AssertZone(player.Hand, CardZone.Hand, instanceIds);
            AssertZone(player.Life, CardZone.Life, instanceIds);
            AssertZone(player.FrontLine, CardZone.FrontLine, instanceIds);
            AssertZone(player.EnergyLine, CardZone.EnergyLine, instanceIds);
            AssertZone(player.Outside, CardZone.Outside, instanceIds);
            AssertZone(player.Removed, CardZone.Removed, instanceIds);
        }

        private static void AssertZone(
            IEnumerable<CardState> cards,
            CardZone expectedZone,
            ISet<string> instanceIds)
        {
            foreach (CardState card in cards)
            {
                if (card == null || card.Zone != expectedZone ||
                    !instanceIds.Add(card.InstanceId))
                {
                    throw new InvalidOperationException(
                        "Card zones must agree with unique instances.");
                }
            }
        }
    }
}
