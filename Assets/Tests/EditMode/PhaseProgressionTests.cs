using System;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class PhaseProgressionTests
    {
        [Test]
        public void YellowPreventionConsumesOnlyTheNextActivationAttempt()
        {
            PlayerMatchState player = EvaRedFixture.CreateStartedMatch().Player(0);
            CardState card = MoveToLine(
                player, CardType.Character, player.FrontLine);
            UAActivationEngine.PreventNextActivation(card, "yellow:first");
            UAActivationEngine.PreventNextActivation(card, "yellow:second");

            Assert.That(card.Modifiers.Count(modifier =>
                modifier.Expiry == EffectExpiry.NextActivation), Is.EqualTo(1));
            Assert.That(UAActivationEngine.TryActivate(card), Is.False);
            Assert.That(card.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(card.Modifiers.Count(modifier =>
                modifier.Expiry == EffectExpiry.NextActivation), Is.Zero);
            Assert.That(UAActivationEngine.TryActivate(card), Is.True);
            Assert.That(card.Orientation, Is.EqualTo(CardOrientation.Active));
        }

        [TestCase(false, CardType.Character)]
        [TestCase(false, CardType.Field)]
        [TestCase(true, CardType.Character)]
        [TestCase(true, CardType.Field)]
        public void PhaseActivationConsumesYellowPreventionOnce(
            bool atTurnStart,
            CardType cardType)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false);
            state.Phase = UAPhase.End;
            PlayerMatchState player = state.Player(atTurnStart ? 1 : 0);
            CardState card = MoveToLine(player, cardType,
                cardType == CardType.Character
                    ? player.FrontLine
                    : player.EnergyLine);
            UAActivationEngine.PreventNextActivation(card, "yellow:phase");

            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted,
                Is.True);

            Assert.That(card.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(card.Modifiers.Count(modifier =>
                modifier.Expiry == EffectExpiry.NextActivation), Is.Zero);
            Assert.That(UAActivationEngine.TryActivate(card), Is.True);
            Assert.That(card.Orientation, Is.EqualTo(CardOrientation.Active));
        }

        [Test]
        public void AuthoritativePhasesPreserveWireValuesAndAddDraw()
        {
            Assert.That((int)UAPhase.Start, Is.EqualTo(0));
            Assert.That((int)UAPhase.Move, Is.EqualTo(1));
            Assert.That((int)UAPhase.Main, Is.EqualTo(2));
            Assert.That((int)UAPhase.Attack, Is.EqualTo(3));
            Assert.That((int)UAPhase.End, Is.EqualTo(4));
            Assert.That((int)UAPhase.Draw, Is.EqualTo(5));
        }

        [Test]
        public void StartedMatchIsAlreadyInPlayerZeroDrawWithExtraDrawChoice()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState player = state.Player(0);

            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(0)));
            Assert.That(player.Hand, Has.Count.EqualTo(7));
            Assert.That(player.MaximumActionPoints, Is.EqualTo(1));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
        }

        [Test]
        public void ExtraDrawDecisionCanRestOneApAndDrawOneCard()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            int before = state.Player(0).Hand.Count;

            Assert.That(
                UAPhaseEngine.DecideExtraDraw(
                    state,
                    new PlayerId(1),
                    true).Reason,
                Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(
                UAPhaseEngine.DecideExtraDraw(
                    state,
                    new PlayerId(0),
                    true).Accepted,
                Is.True);

            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(before + 1));
            Assert.That(state.Player(0).AvailableActionPoints, Is.Zero);
            Assert.That(state.PendingDecision, Is.Null);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
        }

        [Test]
        public void PhasesAdvanceInOfficialOrderAndPassToPlayerTwoTurnOne()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState second = state.Player(1);
            int secondHandBeforeStart = second.Hand.Count;

            UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Main));
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.End));
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);

            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(second.TurnsStarted, Is.EqualTo(1));
            Assert.That(second.Hand, Has.Count.EqualTo(secondHandBeforeStart + 1));
            Assert.That(second.MaximumActionPoints, Is.EqualTo(2));
            Assert.That(second.AvailableActionPoints, Is.EqualTo(2));
            Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
        }

        [TestCase(UAPhase.Main)]
        [TestCase(UAPhase.Attack)]
        public void SelectPhaseAdvancesFromMoveToRequestedLaterPhase(
            UAPhase target)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Assert.That(UAPhaseEngine.DecideExtraDraw(
                state, state.ActivePlayer, false).Accepted, Is.True);

            PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                state, state.ActivePlayer, target);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(target));
        }

        [Test]
        public void SelectAttackStillRunsMainExitCleanup()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            CardState card = MoveToLine(state.Player(0), CardType.Character,
                state.Player(0).FrontLine);
            card.Modifiers.Add(new CardModifierState(
                "test:end-main", 100, EnergyRequirement.None,
                Array.Empty<Keyword>(), EffectExpiry.EndOfMain));

            PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                state, state.ActivePlayer, UAPhase.Attack);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(card.Modifiers.Any(item =>
                item.Expiry == EffectExpiry.EndOfMain), Is.False);
        }

        [Test]
        public void SelectEndCompletesTurnAndBeginsOpponentDraw()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);

            PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                state, new PlayerId(0), UAPhase.End);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
        }

        [Test]
        public void SelectEndStopsAtMandatoryHandLimitChoice()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            PlayerMatchState player = state.Player(0);
            while (player.Hand.Count <= 8)
            {
                CardState card = player.Deck[player.Deck.Count - 1];
                player.Deck.RemoveAt(player.Deck.Count - 1);
                card.Zone = CardZone.Hand;
                player.Hand.Add(card);
            }

            PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                state, state.ActivePlayer, UAPhase.End);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.End));
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.HandLimit));
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
        }

        [TestCase(UAPhase.Move)]
        [TestCase(UAPhase.Draw)]
        [TestCase(UAPhase.Start)]
        [TestCase((UAPhase)999)]
        public void SelectPhaseRejectsCurrentPastAndNonTurnTargets(UAPhase target)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);

            string before = CanonicalStateWriter.Write(state);
            PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                state, state.ActivePlayer, target);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void SelectPhaseRejectsWhileExtraDrawDecisionIsPending()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();

            PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                state, state.ActivePlayer, UAPhase.Main);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.PendingDecision));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
        }

        [Test]
        public void EndPhasePausesForHandLimitSessionBeforeExpiringAndPassingTurn()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState player = state.Player(0);
            UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), true);
            Assert.That(player.AvailableActionPoints, Is.Zero);
            UAPhaseEngine.Advance(state, new PlayerId(0));
            UAPhaseEngine.Advance(state, new PlayerId(0));
            UAPhaseEngine.Advance(state, new PlayerId(0));
            CardState character = MoveToLine(
                player,
                CardType.Character,
                player.FrontLine);
            CardState field = MoveToLine(
                player,
                CardType.Field,
                player.EnergyLine);
            while (player.Hand.Count < 9)
            {
                CardState card = player.Deck[0];
                player.Deck.RemoveAt(0);
                card.Zone = CardZone.Hand;
                player.Hand.Add(card);
            }
            state.TimedEffects.Add(new TimedEffectState(
                "end-effect",
                new PlayerId(0),
                EffectExpiry.EndOfTurn));

            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);

            Assert.That(state.Phase, Is.EqualTo(UAPhase.End));
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(character.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(field.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(state.TimedEffects, Has.Count.EqualTo(1));
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            Assert.That(state.PendingEffectSession.Owner, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.PendingEffectSession.RequiredSelectionCount, Is.EqualTo(1));

            EffectSessionState session = state.PendingEffectSession;
            string discardId = session.CandidateInstanceIds[0];
            Assert.That(
                UAPhaseEngine.ResolveHandLimit(
                    state,
                    new PlayerId(1),
                    session.Id,
                    new[] { discardId }).Reason,
                Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(
                UAPhaseEngine.ResolveHandLimit(
                    state,
                    new PlayerId(0),
                    session.Id,
                    Array.Empty<string>()).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(
                UAPhaseEngine.ResolveHandLimit(
                    state,
                    new PlayerId(0),
                    session.Id,
                    new[] { discardId }).Accepted,
                Is.True);

            Assert.That(player.Hand, Has.Count.EqualTo(8));
            Assert.That(player.Removed.Select(card => card.InstanceId),
                Does.Contain(discardId));
            Assert.That(
                player.Removed.Single(card => card.InstanceId == discardId).Zone,
                Is.EqualTo(CardZone.Removed));
            Assert.That(player.Outside.Select(card => card.InstanceId),
                Does.Not.Contain(discardId));
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(state.TimedEffects, Is.Empty);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.PendingDecision, Is.Not.Null);
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(1)));
        }

        [Test]
        public void BeginTurnExpiresOnlyNextTurnStartEffectsOwnedByActivePlayer()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch();
            MatchSetupEngine.DecideMulligan(
                state,
                new PlayerId(0),
                false);
            state.TimedEffects.Add(new TimedEffectState(
                "active-next-start",
                new PlayerId(0),
                EffectExpiry.NextTurnStart));
            state.TimedEffects.Add(new TimedEffectState(
                "opponent-next-start",
                new PlayerId(1),
                EffectExpiry.NextTurnStart));
            state.TimedEffects.Add(new TimedEffectState(
                "active-end",
                new PlayerId(0),
                EffectExpiry.EndOfTurn));

            MatchSetupEngine.DecideMulligan(
                state,
                new PlayerId(1),
                false);

            Assert.That(
                state.TimedEffects.Select(effect => effect.Id),
                Is.EquivalentTo(new[] { "opponent-next-start", "active-end" }));
        }

        [Test]
        public void NormalDrawOfLastCardSkipsExtraDrawAndEntersMove()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false);
            UAPhaseEngine.Advance(state, new PlayerId(0));
            UAPhaseEngine.Advance(state, new PlayerId(0));
            UAPhaseEngine.Advance(state, new PlayerId(0));
            PlayerMatchState second = state.Player(1);
            while (second.Deck.Count > 1)
            {
                CardState card = second.Deck[second.Deck.Count - 1];
                second.Deck.RemoveAt(second.Deck.Count - 1);
                card.Zone = CardZone.Removed;
                second.Removed.Add(card);
            }

            int handBefore = second.Hand.Count;

            UAPhaseEngine.Advance(state, new PlayerId(0));

            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(second.Hand, Has.Count.EqualTo(handBefore + 1));
            Assert.That(second.Deck, Is.Empty);
            Assert.That(state.PendingDecision, Is.Null);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
        }

        private static CardState MoveToLine(
            PlayerMatchState player,
            CardType type,
            System.Collections.Generic.IList<CardState> destination)
        {
            CardState card = player.Hand
                .Concat(player.Deck)
                .First(candidate => candidate.Definition.CardType == type);
            player.Hand.Remove(card);
            player.Deck.Remove(card);
            card.Zone = ReferenceEquals(destination, player.FrontLine)
                ? CardZone.FrontLine
                : CardZone.EnergyLine;
            card.Orientation = CardOrientation.Rested;
            destination.Add(card);
            return card;
        }
    }
}
