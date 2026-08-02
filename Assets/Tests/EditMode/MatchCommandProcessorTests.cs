using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class MatchCommandProcessorTests
    {
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();

        [Test]
        public void AcceptedCommandCommitsOnceAndDuplicateDoesNotApplyAgain()
        {
            MatchState state = CreateMainPhaseMatch();
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "a-1",
                state.Revision,
                new AdvancePhaseCommand());

            CommandResult first = processor.Process(
                state,
                state.ActivePlayer,
                command);
            string afterFirst = CanonicalStateWriter.Write(state);
            CommandResult duplicate = processor.Process(
                state,
                state.ActivePlayer,
                command);

            Assert.That(first.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(state.ProcessedActionIds, Is.EqualTo(new[] { "a-1" }));
            Assert.That(duplicate.Accepted, Is.False);
            Assert.That(duplicate.Reason, Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(duplicate.Events, Is.Empty);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(afterFirst));
        }

        [Test]
        public void AcceptedCommandEmitsDeterministicallyOrderedCommitEvents()
        {
            MatchState firstState = CreateMainPhaseMatch();
            MatchState secondState = CreateMainPhaseMatch();
            var firstEnvelope = new MatchCommandEnvelope(
                firstState.MatchId,
                "same-action",
                0,
                new AdvancePhaseCommand());
            var secondEnvelope = new MatchCommandEnvelope(
                secondState.MatchId,
                "same-action",
                0,
                new AdvancePhaseCommand());

            CommandResult first = processor.Process(
                firstState,
                firstState.ActivePlayer,
                firstEnvelope);
            CommandResult second = processor.Process(
                secondState,
                secondState.ActivePlayer,
                secondEnvelope);

            Assert.That(first.Events.Select(item => item.EventIndex),
                Is.EqualTo(new[] { 0, 1 }));
            Assert.That(first.Events.Select(item => item.Revision),
                Is.EqualTo(new long[] { 1, 1 }));
            Assert.That(first.Events.Select(item => item.EventType),
                Is.EqualTo(new[]
                {
                    MatchEventType.CommandApplied,
                    MatchEventType.PhaseAdvanced
                }));
            Assert.That(
                first.Events.Select(EventSignature),
                Is.EqualTo(second.Events.Select(EventSignature)));
            Assert.That(
                CanonicalStateWriter.Write(firstState),
                Is.EqualTo(CanonicalStateWriter.Write(secondState)));
        }

        [Test]
        public void WrongPlayerLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = CreateMainPhaseMatch();
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = processor.Process(
                state,
                state.OpponentOf(state.ActivePlayer),
                Advance(state, "wrong-player", state.Revision));

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.WrongPlayer);
        }

        [Test]
        public void MatchMismatchLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = CreateMainPhaseMatch();
            string before = CanonicalStateWriter.Write(state);
            var command = new MatchCommandEnvelope(
                "another-match",
                "match-mismatch",
                state.Revision,
                new AdvancePhaseCommand());

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                command);

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.MatchMismatch);
        }

        [Test]
        public void StaleRevisionLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = CreateMainPhaseMatch();
            Assert.That(
                processor.Process(
                    state,
                    state.ActivePlayer,
                    Advance(state, "first-action", 0)).Accepted,
                Is.True);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                Advance(state, "stale-action", 0));

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.StaleRevision);
        }

        [Test]
        public void FutureRevisionLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = CreateMainPhaseMatch();
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                Advance(state, "future-action", 1));

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.FutureRevision);
        }

        [Test]
        public void RuleRejectionLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Assert.That(
                UAPhaseEngine.Advance(state, state.ActivePlayer).Accepted,
                Is.True);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                Advance(state, "pending-decision", state.Revision));

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.PendingDecision);
        }

        [Test]
        public void PendingSessionMismatchLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = CreateHandLimitMatch();
            EffectSessionState session = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "wrong-session",
                state.Revision,
                new ResolveHandLimitCommand(
                    "not-" + session.Id,
                    new[] { session.CandidateInstanceIds[0] }));

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                command);

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.EffectSessionMismatch);
        }

        [Test]
        public void MatchingSessionCommandCommitsSelectionAndActionIdOnce()
        {
            MatchState state = CreateHandLimitMatch();
            EffectSessionState session = state.PendingEffectSession;
            string selectedId = session.CandidateInstanceIds[0];
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "resolve-hand-limit",
                state.Revision,
                new ResolveHandLimitCommand(
                    session.Id,
                    new[] { selectedId }));

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                command);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(state.ProcessedActionIds,
                Is.EqualTo(new[] { "resolve-hand-limit" }));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(8));
            Assert.That(state.Player(0).Removed.Select(card => card.InstanceId),
                Does.Contain(selectedId));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void ThrownRuleErrorLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = CreateMainPhaseMatch();
            PropertyInfo phaseProperty = typeof(MatchState).GetProperty(
                nameof(MatchState.Phase));
            phaseProperty.SetValue(state, (UAPhase)999);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                Advance(state, "throwing-rule", state.Revision));

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.RuleError);
        }

        private static MatchCommandEnvelope Advance(
            MatchState state,
            string actionId,
            long expectedRevision)
        {
            return new MatchCommandEnvelope(
                state.MatchId,
                actionId,
                expectedRevision,
                new AdvancePhaseCommand());
        }

        private static MatchState CreateMainPhaseMatch()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Assert.That(
                UAPhaseEngine.Advance(state, state.ActivePlayer).Accepted,
                Is.True);
            Assert.That(
                UAPhaseEngine.DecideExtraDraw(
                    state,
                    state.ActivePlayer,
                    false).Accepted,
                Is.True);
            Assert.That(
                UAPhaseEngine.Advance(state, state.ActivePlayer).Accepted,
                Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Main));
            return state;
        }

        private static MatchState CreateHandLimitMatch()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState player = state.Player(0);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            while (player.Hand.Count < 9)
            {
                CardState card = player.Deck[0];
                player.Deck.RemoveAt(0);
                card.Zone = CardZone.Hand;
                player.Hand.Add(card);
            }

            Assert.That(
                UAPhaseEngine.Advance(state, state.ActivePlayer).Accepted,
                Is.True);
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            return state;
        }

        private static void AssertRejectedWithoutMutation(
            MatchState state,
            string before,
            CommandResult result,
            RejectReason reason)
        {
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(reason));
            Assert.That(result.Events, Is.Empty);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        private static string EventSignature(MatchEvent item)
        {
            return string.Join(
                "|",
                item.Revision.ToString(CultureInfo.InvariantCulture),
                item.EventIndex.ToString(CultureInfo.InvariantCulture),
                ((int)item.EventType).ToString(CultureInfo.InvariantCulture),
                item.Payload);
        }
    }

    internal static class CanonicalStateWriter
    {
        public static string Write(MatchState state)
        {
            var writer = new StringBuilder();
            Add(writer, state.MatchId);
            Add(writer, state.Revision);
            Add(writer, state.Seed);
            Add(writer, state.TurnNumber);
            Add(writer, state.ActivePlayer.Value);
            Add(writer, (int)state.Phase);
            Add(writer, (int)state.AttackStep);
            Add(writer, (int)state.Outcome);
            Add(writer, state.WinnerPlayer.HasValue
                ? state.WinnerPlayer.Value.Value
                : -1);
            Add(writer, state.RandomDrawBounds);
            Add(writer, state.ProcessedActionIds);

            if (state.PendingDecision == null)
            {
                Add(writer, "no-decision");
            }
            else
            {
                Add(writer, (int)state.PendingDecision.Kind);
                Add(writer, state.PendingDecision.Player.Value);
            }

            if (state.PendingEffectSession == null)
            {
                Add(writer, "no-session");
            }
            else
            {
                Add(writer, state.PendingEffectSession.Id);
                Add(writer, state.PendingEffectSession.Owner.Value);
                Add(writer, state.PendingEffectSession.RequiredSelectionCount);
                Add(writer, state.PendingEffectSession.CandidateInstanceIds);
            }

            foreach (TimedEffectState effect in state.TimedEffects)
            {
                Add(writer, effect.Id);
                Add(writer, effect.Owner.Value);
                Add(writer, (int)effect.Expiry);
            }

            foreach (PlayerMatchState player in state.Players)
            {
                Add(writer, player.Id.Value);
                Add(writer, player.MaximumActionPoints);
                Add(writer, player.AvailableActionPoints);
                Add(writer, player.TurnsStarted);
                AddZone(writer, player.Deck);
                AddZone(writer, player.Hand);
                AddZone(writer, player.Life);
                AddZone(writer, player.FrontLine);
                AddZone(writer, player.EnergyLine);
                AddZone(writer, player.Outside);
                AddZone(writer, player.Removed);
            }

            return writer.ToString();
        }

        private static void AddZone(
            StringBuilder writer,
            IReadOnlyList<CardState> cards)
        {
            Add(writer, cards.Count);
            foreach (CardState card in cards)
            {
                Add(writer, card.InstanceId);
                Add(writer, card.DefinitionId);
                Add(writer, card.Owner.Value);
                Add(writer, card.Controller.Value);
                Add(writer, (int)card.Zone);
                Add(writer, card.Slot);
                Add(writer, (int)card.Orientation);
            }
        }

        private static void Add<T>(StringBuilder writer, IEnumerable<T> values)
        {
            T[] materialized = values.ToArray();
            Add(writer, materialized.Length);
            foreach (T value in materialized)
            {
                Add(writer, value);
            }
        }

        private static void Add(StringBuilder writer, object value)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture)
                ?? string.Empty;
            writer.Append(text.Length.ToString(CultureInfo.InvariantCulture));
            writer.Append(':');
            writer.Append(text);
            writer.Append(';');
        }
    }
}
