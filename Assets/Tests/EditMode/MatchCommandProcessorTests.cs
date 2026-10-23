using System;
using System.Collections;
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
        public void SelectPhaseCommandCommitsWholeJumpAsOneRevision()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            long beforeRevision = state.Revision;

            CommandResult result = processor.Process(state, new PlayerId(0),
                new MatchCommandEnvelope(state.MatchId, "select-attack",
                    state.Revision, new SelectPhaseCommand(UAPhase.Attack)));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.Revision, Is.EqualTo(beforeRevision + 1));
            Assert.That(result.Events.Single(item =>
                item.EventType == MatchEventType.PhaseAdvanced).Payload,
                Is.EqualTo("Move>Attack"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("owner=0;items=")]
        [TestCase("owner=-1;items=Hand:0:Top:0")]
        [TestCase("owner=0;items=Hand:-1:Top:0")]
        [TestCase("owner=0;items=Hand:0:Top:-1")]
        [TestCase("owner=0;items=Hand:0:Top:0,Hand:0:Bottom:0")]
        [TestCase("owner=0;items=Hand:0:Top:0,Outside:0:Top:0")]
        [TestCase("owner=0;items=Life:0:Top:0")]
        [TestCase("owner=0;items=Hand:0:Middle:0")]
        [TestCase("owner=0;items=0:0:0:0")]
        [TestCase("owner=0;items=Hand:0:Top:0;secret=instance-id")]
        [TestCase("owner=0;items=Hand:0:Top:0|owner=1;items=Hand:0:Bottom:0")]
        [TestCase("owner=+0;items=Hand:0:Top:0")]
        [TestCase("owner=0;items=Hand: 0:Top:0")]
        [TestCase("owner=2147483648;items=Hand:0:Top:0")]
        [TestCase("owner=2;items=Hand:0:Top:0")]
        public void ReturnToDeckCodecRejectsMalformedOrdinalsAndDuplicateSources(string payload)
        {
            Type codec = typeof(MatchCommandProcessor).Assembly.GetType(
                "FYP.UA.MatchCore.UAReturnToDeckEventCodec");
            Assert.That(codec, Is.Not.Null, "An identity-free event codec is required.");
            object[] args = { payload, null };
            Assert.That(codec.GetMethod("TryDecode").Invoke(null, args), Is.False);
            Assert.That((IEnumerable)args[1], Is.Empty);
        }

        [Test]
        public void ReturnToDeckItemRejectsOwnerOutsideTwoPlayerSeats()
        {
            Assert.That(() => new UAReturnToDeckEventItem(
                2,
                UAReturnToDeckSourceKind.Hand,
                0,
                UAReturnToDeckDestination.Top,
                0), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void MulliganShuffleNeverEmitsReturnToDeckPresentationEvent()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 1);
            CommandResult result = processor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "mulligan-return-regression",
                    state.Revision,
                    new DecideMulliganCommand(true)));

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Events.Any(item =>
                item.EventType == MatchEventType.CardsReturnedToDeck), Is.False);
        }

        [Test]
        public void VisibleOrderCandidateUsesOnlyEffectSelectionSource()
        {
            MatchState before = CreateMainPhaseMatch();
            PlayerMatchState player = before.Player(0);
            CardState returned = player.Hand[0];
            Assert.That(new EffectSessionEngine().OpenChoice(before,
                new EffectChoiceRequest(
                    "visible-return-probe",
                    returned.TopInstanceId,
                    player.Id,
                    EffectChoiceStepDefinition.OrderCards(
                        "top",
                        EffectCandidateQuery.FixedInstances(new[]
                        {
                            returned.TopInstanceId
                        })))).Accepted, Is.True);
            EffectSessionState session = before.PendingEffectSession;
            MatchState after = before.DeepClone();
            CardState afterReturned = after.Player(0).Hand[0];
            after.Player(0).Hand.RemoveAt(0);
            afterReturned.Zone = CardZone.Deck;
            afterReturned.Slot = -1;
            after.Player(0).Deck.Insert(0, afterReturned);
            after.PendingEffectSession = null;

            MatchEvent animation = ReturnEvents(
                before,
                after,
                new OrderCardsCommand(session.Id, session.CandidateTokens)).Single();
            Assert.That(animation.Payload,
                Is.EqualTo("owner=0;items=EffectSelection:0:Top:0"));
        }

        [Test]
        public void VisibleEdgeWithoutOriginalDeckAnchorIsNotInferred()
        {
            MatchState before = CreateMainPhaseMatch();
            PlayerMatchState player = before.Player(0);
            CardState ordered = player.Deck[0];
            CardState coincidental = player.Hand[0];
            Assert.That(new EffectSessionEngine().OpenChoice(before,
                new EffectChoiceRequest(
                    "anchor-return-probe",
                    ordered.TopInstanceId,
                    player.Id,
                    EffectChoiceStepDefinition.OrderCards(
                        "top",
                        EffectCandidateQuery.FixedInstances(new[]
                        {
                            ordered.TopInstanceId
                        })))).Accepted, Is.True);
            EffectSessionState session = before.PendingEffectSession;
            MatchState after = before.DeepClone();
            CardState afterCoincidental = after.Player(0).Hand[0];
            after.Player(0).Hand.RemoveAt(0);
            afterCoincidental.Zone = CardZone.Deck;
            afterCoincidental.Slot = -1;
            after.Player(0).Deck.Clear();
            after.Player(0).Deck.Add(afterCoincidental);
            after.PendingEffectSession = null;

            MatchEvent animation = ReturnEvents(
                before,
                after,
                new OrderCardsCommand(session.Id, session.CandidateTokens)).Single();
            Assert.That(animation.Payload,
                Is.EqualTo("owner=0;items=EffectSelection:0:Top:0"));
        }

        [TestCase(CardZone.Hand, 1, "Hand")]
        [TestCase(CardZone.FrontLine, 3, "FrontLine")]
        [TestCase(CardZone.EnergyLine, 2, "EnergyLine")]
        [TestCase(CardZone.Outside, 1, "Outside")]
        [TestCase(CardZone.Removed, 1, "Removed")]
        public void VisibleDeckEdgesAreIgnoredWithoutExplicitReturnSemantic(
            CardZone zone, int position, string sourceKind)
        {
            MatchState before = CreateMainPhaseMatch();
            PlayerMatchState player = before.Player(0);
            List<CardState> source = ReturnSource(player, zone);
            source.Clear();
            bool field = zone == CardZone.FrontLine || zone == CardZone.EnergyLine;
            for (int index = 0; index < (field ? 1 : 4); index++)
            {
                var card = new CardState("return-secret-" + index,
                    PlayRuleFixture.Definition("TEST/return-secret-" + index,
                        CardType.Character), player.Id, zone);
                if (field) card.Slot = position;
                source.Add(card);
            }
            MatchState after = before.DeepClone();
            List<CardState> afterSource = ReturnSource(after.Player(0), zone);
            CardState returned = afterSource[field ? 0 : position];
            afterSource.Remove(returned);
            returned.Zone = CardZone.Deck;
            returned.Slot = -1;
            after.Player(0).Deck.Insert(0, returned);
            Assert.That(ReturnEvents(before, after), Is.Empty,
                $"{sourceKind} entering a deck edge is not enough to infer a return.");

            after.Player(0).Deck.Remove(returned);
            after.Player(0).Deck.Add(returned);
            Assert.That(ReturnEvents(before, after), Is.Empty,
                $"{sourceKind} entering a deck edge is not enough to infer a return.");

            after.Player(0).Deck.Remove(returned);
            after.Player(0).Deck.Insert(1, returned);
            Assert.That(ReturnEvents(before, after), Is.Empty,
                "Interior insertion has no supported deck destination.");
        }

        [Test]
        public void MatchEndDoesNotInferMixedVisibleReturnsFromDeckEdges()
        {
            MatchState before = CreateMainPhaseMatch();
            MatchState after = before.DeepClone();
            foreach (PlayerMatchState player in after.Players)
            {
                CardState top = player.Hand[1];
                CardState bottom = player.Hand[0];
                player.Hand.Remove(top);
                player.Hand.Remove(bottom);
                top.Zone = bottom.Zone = CardZone.Deck;
                player.Deck.Insert(0, top);
                player.Deck.Add(bottom);
            }
            after.Outcome = MatchOutcome.PlayerZeroWon;
            after.WinnerPlayer = new PlayerId(0);
            IReadOnlyList<MatchEvent> events = GeneratedEvents(before, after);
            Assert.That(events.Select(item => item.EventIndex),
                Is.EqualTo(Enumerable.Range(0, events.Count)));
            Assert.That(events.Last().EventType, Is.EqualTo(MatchEventType.MatchEnded));
            Assert.That(events.Any(item => item.EventType ==
                MatchEventType.CardsReturnedToDeck), Is.False);
        }

        [TestCase("top", "Top")]
        [TestCase("bottom", "Bottom")]
        public void OrderReturnUsesBeforeCandidateOrdinalsAndCommandOrder(
            string step, string destination)
        {
            MatchState before = CreateMainPhaseMatch();
            string[] ids = before.Player(0).Deck.Take(3)
                .Select(card => card.TopInstanceId).ToArray();
            Assert.That(new EffectSessionEngine().OpenChoice(before,
                new EffectChoiceRequest("return-order-probe", ids[0], new PlayerId(0),
                    EffectChoiceStepDefinition.OrderCards(step,
                        EffectCandidateQuery.FixedInstances(ids)))).Accepted, Is.True);
            EffectSessionState session = before.PendingEffectSession;
            var command = new OrderCardsCommand(session.Id, new[]
            {
                session.CandidateTokens[2], session.CandidateTokens[0],
                session.CandidateTokens[1]
            });
            MatchState after = before.DeepClone();
            after.PendingEffectSession = null;
            MatchEvent animation = GeneratedEvents(before, after, command)
                .SingleOrDefault(item => item.EventType.ToString() == "CardsReturnedToDeck");
            Assert.That(animation, Is.Not.Null);
            Assert.That(animation.Payload, Is.EqualTo(
                $"owner=0;items=EffectSelection:2:{destination}:0,EffectSelection:0:{destination}:1,EffectSelection:1:{destination}:2"));
            Assert.That(session.CandidateTokens.Concat(ids).All(value =>
                !animation.Payload.Contains(value, StringComparison.Ordinal)), Is.True);
        }

        [Test]
        public void NonDeckOrderStepDoesNotEmitReturn()
        {
            MatchState before = CreateMainPhaseMatch();
            CardState card = before.Player(0).Deck[0];
            new EffectSessionEngine().OpenChoice(before,
                new EffectChoiceRequest("return-order-probe", card.TopInstanceId,
                    new PlayerId(0), EffectChoiceStepDefinition.OrderCards("attachments",
                        EffectCandidateQuery.FixedInstances(new[] { card.TopInstanceId }))));
            EffectSessionState session = before.PendingEffectSession;
            Assert.That(ReturnEvents(before, before.DeepClone(),
                new OrderCardsCommand(session.Id, session.CandidateTokens)), Is.Empty);
        }

        private static List<CardState> ReturnSource(PlayerMatchState player, CardZone zone)
        {
            switch (zone)
            {
                case CardZone.Hand: return player.Hand;
                case CardZone.FrontLine: return player.FrontLine;
                case CardZone.EnergyLine: return player.EnergyLine;
                case CardZone.Outside: return player.Outside;
                case CardZone.Removed: return player.Removed;
                default: throw new ArgumentOutOfRangeException(nameof(zone));
            }
        }

        private static IReadOnlyList<MatchEvent> GeneratedEvents(MatchState before,
            MatchState after, MatchCommand command = null)
        {
            return (IReadOnlyList<MatchEvent>)typeof(MatchCommandProcessor)
                .GetMethod("CreateEvents", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { before, after, command ?? new AdvancePhaseCommand() });
        }

        private static MatchEvent[] ReturnEvents(MatchState before, MatchState after,
            MatchCommand command = null) => GeneratedEvents(before, after, command)
                .Where(item => item.EventType.ToString() == "CardsReturnedToDeck").ToArray();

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
        public void OrderedMulligansUseAuthenticatedPlayersAndCommitOnceEach()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch();
            var firstCommand = new MatchCommandEnvelope(
                state.MatchId,
                "mulligan-p0",
                0,
                new DecideMulliganCommand(true));
            string beforeWrongPlayer = CanonicalStateWriter.Write(state);

            CommandResult wrongPlayer = processor.Process(
                state,
                new PlayerId(1),
                firstCommand);

            AssertRejectedWithoutMutation(
                state,
                beforeWrongPlayer,
                wrongPlayer,
                RejectReason.WrongPlayer);

            CommandResult first = processor.Process(
                state,
                new PlayerId(0),
                firstCommand);
            string afterFirst = CanonicalStateWriter.Write(state);
            CommandResult duplicate = processor.Process(
                state,
                new PlayerId(0),
                firstCommand);

            Assert.That(first.Accepted, Is.True);
            Assert.That(first.Events.Select(item => item.EventType),
                Is.EqualTo(new[]
                {
                    MatchEventType.CommandApplied,
                    MatchEventType.MulliganDecided
                }));
            Assert.That(first.Events.Select(item => item.EventIndex),
                Is.EqualTo(new[] { 0, 1 }));
            Assert.That(first.Events.Select(item => item.Revision),
                Is.EqualTo(new long[] { 1, 1 }));
            Assert.That(first.Events.Select(item => item.Payload),
                Is.EqualTo(new[] { "DecideMulligan", "redraw=1" }));
            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.Mulligan));
            Assert.That(state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(duplicate.Reason,
                Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(afterFirst));

            var secondCommand = new MatchCommandEnvelope(
                state.MatchId,
                "mulligan-p1",
                1,
                new DecideMulliganCommand(false));
            CommandResult second = processor.Process(
                state,
                new PlayerId(1),
                secondCommand);

            Assert.That(second.Accepted, Is.True);
            Assert.That(second.Events.Select(item => item.EventIndex),
                Is.EqualTo(new[] { 0, 1 }));
            Assert.That(state.Revision, Is.EqualTo(2));
            Assert.That(state.ProcessedActionIds,
                Is.EqualTo(new[] { "mulligan-p0", "mulligan-p1" }));
            Assert.That(state.PendingDecision, Is.Not.Null);
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.Player(0).Life, Has.Count.EqualTo(7));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(7));
        }

        [Test]
        public void AcceptedExtraDrawCommitsPaymentAndDrawOnlyOnce()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            int handBefore = state.Player(0).Hand.Count;
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "take-extra-draw",
                0,
                new DecideExtraDrawCommand(true));

            CommandResult accepted = processor.Process(
                state,
                new PlayerId(0),
                command);
            string afterAccepted = CanonicalStateWriter.Write(state);
            CommandResult duplicate = processor.Process(
                state,
                new PlayerId(0),
                command);

            Assert.That(accepted.Accepted, Is.True);
            Assert.That(accepted.Events.Select(item => item.EventType),
                Is.EqualTo(new[]
                {
                    MatchEventType.CommandApplied,
                    MatchEventType.ExtraDrawDecided
                }));
            Assert.That(accepted.Events.Select(item => item.EventIndex),
                Is.EqualTo(new[] { 0, 1 }));
            Assert.That(accepted.Events.Select(item => item.Revision),
                Is.EqualTo(new long[] { 1, 1 }));
            Assert.That(accepted.Events.Select(item => item.Payload),
                Is.EqualTo(new[] { "DecideExtraDraw", "draw=1" }));
            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(handBefore + 1));
            Assert.That(state.Player(0).AvailableActionPoints, Is.Zero);
            Assert.That(state.PendingDecision, Is.Null);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
            Assert.That(duplicate.Reason,
                Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(afterAccepted));
        }

        [Test]
        public void DeclinedExtraDrawCommitsThroughProcessorWithoutPayment()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            int handBefore = state.Player(0).Hand.Count;
            int apBefore = state.Player(0).AvailableActionPoints;

            CommandResult result = processor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "decline-extra-draw",
                    state.Revision,
                    new DecideExtraDrawCommand(false)));

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Events.Select(item => item.EventType),
                Is.EqualTo(new[]
                {
                    MatchEventType.CommandApplied,
                    MatchEventType.ExtraDrawDecided
                }));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(handBefore));
            Assert.That(state.Player(0).AvailableActionPoints,
                Is.EqualTo(apBefore));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
        }

        [Test]
        public void WrongPlayerExtraDrawLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            string before = CanonicalStateWriter.Write(state);
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "wrong-extra-draw-player",
                0,
                new DecideExtraDrawCommand(true));

            CommandResult result = processor.Process(
                state,
                new PlayerId(1),
                command);

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.WrongPlayer);
        }

        [Test]
        public void RejectedExtraDrawLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PropertyInfo availableApProperty = typeof(PlayerMatchState)
                .GetProperty(nameof(PlayerMatchState.AvailableActionPoints));
            availableApProperty.SetValue(state.Player(0), 0);
            string before = CanonicalStateWriter.Write(state);
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "unaffordable-extra-draw",
                0,
                new DecideExtraDrawCommand(true));

            CommandResult result = processor.Process(
                state,
                new PlayerId(0),
                command);

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.InsufficientActionPoints);
        }

        [Test]
        public void DecisionCommandForDifferentPendingKindIsRejectedAtomically()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch();
            string before = CanonicalStateWriter.Write(state);
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "wrong-decision-kind",
                0,
                new DecideExtraDrawCommand(false));

            CommandResult result = processor.Process(
                state,
                new PlayerId(0),
                command);

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.DecisionMismatch);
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
        public void CanonicalStateAndClonePreserveNextActivationModifier()
        {
            MatchState state = CreateMainPhaseMatch();
            CardState card = PlayRuleFixture.AddFront(
                state.Player(0), "yellow-canonical",
                PlayRuleFixture.Definition("TEST/yellow", CardType.Character));
            card.Orientation = CardOrientation.Rested;
            UAActivationEngine.PreventNextActivation(card, "yellow:canonical");
            string before = CanonicalStateWriter.Write(state);
            MatchState clone = state.DeepClone();
            CardState clonedCard = clone.Player(0).FrontLine.Single();

            Assert.That(CanonicalStateWriter.Write(clone), Is.EqualTo(before));
            Assert.That(clonedCard.Modifiers.Single().Expiry,
                Is.EqualTo(EffectExpiry.NextActivation));

            clonedCard.Modifiers.Clear();
            clonedCard.Modifiers.Add(new CardModifierState(
                "yellow:canonical", 0, EnergyRequirement.None,
                Array.Empty<Keyword>(), EffectExpiry.EndOfTurn));

            Assert.That(CanonicalStateWriter.Write(clone), Is.Not.EqualTo(before));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            Assert.That(processor.Process(state, state.ActivePlayer,
                Advance(state, "preserve-yellow", state.Revision)).Accepted,
                Is.True);
            Assert.That(state.Player(0).FrontLine.Single().Modifiers.Single().Expiry,
                Is.EqualTo(EffectExpiry.NextActivation));
        }

        [Test]
        public void CanonicalWriterIncludesEveryLayerResidencyGeneration()
        {
            MatchState first = CreateMainPhaseMatch();
            PlayerMatchState player = first.Player(0);
            CardState host = PlayRuleFixture.AddFront(
                player,
                "canonical-host",
                PlayRuleFixture.Definition(
                    "TEST/canonical-host", CardType.Character));
            CardState raid = new CardState(
                "canonical-raid",
                new CardDefinition(
                    "TEST/canonical-raid",
                    CardType.Character,
                    1000,
                    0,
                    EnergyRequirement.None,
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    TriggerKind.None,
                    string.Empty,
                    new[] { Keyword.Raid },
                    "canonical raid",
                    new RaidRequirement(
                        RaidRequirementKind.Name,
                        host.TopDefinition.Name)),
                player.Id,
                CardZone.Outside);
            host.AddRaidLayer(raid);
            var attachment = new CardState(
                "canonical-attachment",
                PlayRuleFixture.Definition(
                    "TEST/canonical-attachment", CardType.Character),
                player.Id,
                CardZone.Outside);
            host.AttachFaceDown(attachment);
            MatchState second = first.DeepClone();

            second.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "canonical-raid")
                .RaidStack[0].FieldResidencyGeneration++;
            second.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "canonical-raid")
                .FaceDownCards.Single().FieldResidencyGeneration++;

            Assert.That(CanonicalStateWriter.Write(second),
                Is.Not.EqualTo(CanonicalStateWriter.Write(first)));
        }

        [Test]
        public void CanonicalWriterChangesWhenAttackEndQueueProgressChanges()
        {
            MatchState state = CreateMainPhaseMatch();
            CardState source = state.Player(0).Hand[0];
            state.Player(0).Hand.Remove(source);
            source.Zone = CardZone.FrontLine;
            source.Slot = 0;
            state.Player(0).FrontLine.Add(source);
            state.PendingAttack = new PendingAttackState(new PlayerId(0),
                new PlayerId(1), source.TopInstanceId);
            state.AttackStep = AttackStep.AttackEnd;
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0), new PlayerId(1), new[]
                {
                    new AttackEndSourceState(source.TopInstanceId,
                        new PlayerId(0))
                });
            string before = CanonicalStateWriter.Write(state);

            state.PendingAttackEndQueue.CurrentSourceInstanceId =
                source.TopInstanceId;

            Assert.That(CanonicalStateWriter.Write(state),
                Is.Not.EqualTo(before));
        }

        [TestCase(false, RejectReason.PendingDecision)]
        [TestCase(true, RejectReason.PendingEffectSession)]
        public void AdvancePhaseRejectsWhileAttackEndQueueOrSystemSessionPending(
            bool openSystemSession,
            RejectReason expectedReason)
        {
            MatchState state = CreateMainPhaseMatch();
            Assert.That(UAPhaseEngine.Advance(
                state, state.ActivePlayer).Accepted, Is.True);
            CardState source = state.Player(0).Hand
                .Concat(state.Player(0).Deck)
                .First();
            state.Player(0).Hand.Remove(source);
            state.Player(0).Deck.Remove(source);
            source.Zone = CardZone.FrontLine;
            source.Slot = 0;
            state.Player(0).FrontLine.Add(source);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), source.TopInstanceId);
            state.AttackStep = AttackStep.AttackEnd;
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState(
                        source.TopInstanceId, new PlayerId(0))
                });
            if (openSystemSession)
            {
                Assert.That(new EffectSessionEngine().OpenChoice(
                    state,
                    new EffectChoiceRequest(
                        UAAttackEndEngine.ActivationRuleId,
                        source.TopInstanceId,
                        new PlayerId(0),
                        EffectChoiceStepDefinition.ChooseOption(
                            "activate", true, new[] { "yes" }))).Accepted,
                    Is.True);
            }

            PhaseAdvanceResult result = UAPhaseEngine.Advance(
                state, state.ActivePlayer);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(expectedReason));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.PendingAttackEndQueue, Is.Not.Null);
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
                    new[] { session.CandidateTokens[0] }));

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
            string selectedToken = session.CandidateTokens[0];
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "resolve-hand-limit",
                state.Revision,
                new ResolveHandLimitCommand(
                    session.Id,
                    new[] { selectedToken }));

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
        public void MutateThenThrowRuleErrorLeavesCanonicalStateByteEquivalent()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(
                state,
                state.ActivePlayer,
                false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            PlayerMatchState player = state.Player(0);
            CardState character = player.Hand
                .Concat(player.Deck)
                .First(card => card.Definition.CardType == CardType.Character);
            player.Hand.Remove(character);
            player.Deck.Remove(character);
            character.Zone = CardZone.FrontLine;
            character.Orientation = CardOrientation.Rested;
            player.FrontLine.Add(character);
            state.TimedEffects.Add(new TimedEffectState(
                "must-survive-rule-error",
                new PlayerId(0),
                EffectExpiry.NextTurnStart));
            PlayerMatchState nextPlayer = state.Player(1);
            PropertyInfo turnsProperty = typeof(PlayerMatchState).GetProperty(
                nameof(PlayerMatchState.TurnsStarted));
            turnsProperty.SetValue(nextPlayer, -1);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = processor.Process(
                state,
                state.ActivePlayer,
                Advance(state, "mutate-then-throw", state.Revision));

            AssertRejectedWithoutMutation(
                state,
                before,
                result,
                RejectReason.RuleError);
            Assert.That(character.Orientation,
                Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.TimedEffects.Select(effect => effect.Id),
                Does.Contain("must-survive-rule-error"));
            Assert.That(nextPlayer.TurnsStarted, Is.EqualTo(-1));
            Assert.That(state.Revision, Is.Zero);
            Assert.That(state.ProcessedActionIds, Is.Empty);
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
            Add(writer, state.SessionSequence);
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
            Add(writer, state.DoubleBlockUsedInstanceIds);
            Add(writer, state.PendingSidelinedEffectInstanceIds);
            if (state.PendingAttackEndQueue == null)
            {
                Add(writer, "no-attack-end-queue");
            }
            else
            {
                Add(writer,
                    state.PendingAttackEndQueue.AttackingPlayer.Value);
                Add(writer,
                    state.PendingAttackEndQueue.DefendingPlayer.Value);
                Add(writer,
                    state.PendingAttackEndQueue.CurrentSourceInstanceId ??
                    "no-current-attack-end-source");
                foreach (AttackEndSourceState source in
                    state.PendingAttackEndQueue.RemainingSources)
                {
                    Add(writer, source.SourceInstanceId);
                    Add(writer, source.Owner.Value);
                    Add(writer, source.FieldResidencyGeneration);
                }
            }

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
                Add(writer, (int)state.PendingEffectSession.Kind);
                Add(writer, state.PendingEffectSession.RuleId);
                Add(writer, state.PendingEffectSession.SourceInstanceId);
                Add(writer, state.PendingEffectSession.Step);
                Add(writer, state.PendingEffectSession.StepId);
                Add(writer, (int)state.PendingEffectSession.ChoiceKind);
                Add(writer, state.PendingEffectSession.MinimumSelections);
                Add(writer, state.PendingEffectSession.MaximumSelections);
                Add(writer, state.PendingEffectSession.RequiredSelectionCount);
                Add(writer, state.PendingEffectSession.IsOptional ? 1 : 0);
                Add(writer, state.PendingEffectSession.DeadlineUtcTicks.HasValue
                    ? state.PendingEffectSession.DeadlineUtcTicks.Value
                    : -1);
                Add(writer, state.PendingEffectSession.CandidateTokens);
                Add(writer, state.PendingEffectSession.CandidateInstanceIds);
                Add(writer, state.PendingEffectSession.DisplayInstanceIds);
            }

            if (state.CompletedEffectSession == null)
            {
                Add(writer, "no-completed-session");
            }
            else
            {
                Add(writer, state.CompletedEffectSession.SessionId);
                Add(writer, state.CompletedEffectSession.RuleId);
                Add(writer, state.CompletedEffectSession.SourceInstanceId);
                Add(writer, state.CompletedEffectSession.Owner.Value);
                Add(writer, state.CompletedEffectSession.Cancelled ? 1 : 0);
                Add(writer, state.CompletedEffectSession.Selections.Count);
                foreach (KeyValuePair<string, IReadOnlyList<string>> pair in
                    state.CompletedEffectSession.Selections.OrderBy(
                        item => item.Key,
                        StringComparer.Ordinal))
                {
                    Add(writer, pair.Key);
                    Add(writer, pair.Value);
                }
            }

            if (state.PendingAttack == null)
            {
                Add(writer, "no-attack");
            }
            else
            {
                Add(writer, state.PendingAttack.AttackingPlayer.Value);
                Add(writer, state.PendingAttack.DefendingPlayer.Value);
                Add(writer, state.PendingAttack.AttackerInstanceId);
                Add(writer, (object)state.PendingAttack.BlockerInstanceId);
                Add(writer, state.PendingAttack.DamageAmount);
            }

            if (state.PendingTriggerCheck == null)
            {
                Add(writer, "no-trigger-check");
            }
            else
            {
                Add(writer, state.PendingTriggerCheck.DamageSourcePlayer.Value);
                Add(writer, state.PendingTriggerCheck.DamagedPlayer.Value);
                Add(writer, state.PendingTriggerCheck.RevealedInstanceIds);
                Add(writer,
                    state.PendingTriggerCheck.OrderedTriggerInstanceIds);
                Add(writer, state.PendingTriggerCheck.NextTriggerIndex);
                Add(writer,
                    (object)state.PendingTriggerCheck.CurrentTriggerInstanceId);
            }

            foreach (TimedEffectState effect in state.TimedEffects)
            {
                Add(writer, effect.Id);
                Add(writer, effect.Owner.Value);
                Add(writer, (int)effect.Expiry);
            }

            foreach (PublicCardRevealState reveal in state.PublicCardReveals)
            {
                Add(writer, reveal.Owner.Value);
                Add(writer, (int)reveal.Audience);
                Add(writer, (int)reveal.Lifetime);
                Add(writer, reveal.Revision);
                Add(writer, reveal.InstanceIds);
                Add(writer, reveal.DefinitionIds);
                Add(writer, reveal.IdentityTokens);
                Add(writer, reveal.RevocationRevisions.Select(value =>
                    value.HasValue
                        ? value.Value.ToString(
                            System.Globalization.CultureInfo.InvariantCulture)
                        : "none").ToArray());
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
                AddZone(writer, player.RevealedLife);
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
                Add(writer, card.RaidAbilitiesEnabled ? 1 : 0);
                Add(writer, card.RaidStack.Count);
                foreach (CardLayerState layer in card.RaidStack)
                {
                    Add(writer, layer.InstanceId);
                    Add(writer, layer.Definition.CardId);
                    Add(writer, layer.Owner.Value);
                    Add(writer, layer.Controller.Value);
                    Add(writer, layer.FieldResidencyGeneration);
                }

                Add(writer, card.FaceDownCards.Count);
                foreach (CardLayerState layer in card.FaceDownCards)
                {
                    Add(writer, layer.InstanceId);
                    Add(writer, layer.Definition.CardId);
                    Add(writer, layer.Owner.Value);
                    Add(writer, layer.Controller.Value);
                    Add(writer, layer.FieldResidencyGeneration);
                }

                Add(writer, card.Modifiers.Count);
                foreach (CardModifierState modifier in card.Modifiers)
                {
                    Add(writer, modifier.Id);
                    Add(writer, modifier.BPDelta);
                    Add(writer, modifier.GeneratedEnergyBonus.Total);
                    Add(writer, modifier.GeneratedEnergyBonus.Colors.Count);
                    foreach (KeyValuePair<UAColor, int> color in
                        modifier.GeneratedEnergyBonus.Colors.OrderBy(item => item.Key))
                    {
                        Add(writer, (int)color.Key);
                        Add(writer, color.Value);
                    }

                    Add(writer, modifier.GrantedKeywords.Select(item => (int)item));
                    Add(writer, (int)modifier.Expiry);
                }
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
