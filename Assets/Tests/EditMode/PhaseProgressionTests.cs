using System;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class PhaseProgressionTests
    {
        [Test]
        public void MatchUsesExactlyTheFiveOfficialPhases()
        {
            Assert.That(
                Enum.GetNames(typeof(UAPhase)),
                Is.EqualTo(new[] { "Start", "Move", "Main", "Attack", "End" }));
        }

        [Test]
        public void FirstPlayerFirstStartSkipsNormalDrawAndWaitsForExtraDrawChoice()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState player = state.Player(0);
            CardState character = MoveToLine(
                player,
                CardType.Character,
                player.FrontLine);
            CardState field = MoveToLine(
                player,
                CardType.Field,
                player.EnergyLine);
            int handCount = player.Hand.Count;

            PhaseAdvanceResult result = UAPhaseEngine.Advance(
                state,
                new PlayerId(0));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.Hand, Has.Count.EqualTo(handCount));
            Assert.That(player.MaximumActionPoints, Is.EqualTo(1));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
            Assert.That(character.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(field.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Start));
            Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(0)));
        }

        [Test]
        public void ExtraDrawDecisionCanRestOneApAndDrawOneCard()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            int before = state.Player(0).Hand.Count;
            UAPhaseEngine.Advance(state, new PlayerId(0));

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

            UAPhaseEngine.Advance(state, new PlayerId(0));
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
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Start));
            Assert.That(second.TurnsStarted, Is.EqualTo(1));

            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(1)).Accepted, Is.True);
            Assert.That(second.Hand, Has.Count.EqualTo(secondHandBeforeStart + 1));
            Assert.That(second.MaximumActionPoints, Is.EqualTo(2));
            Assert.That(second.AvailableActionPoints, Is.EqualTo(2));
            Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
        }

        [Test]
        public void EndPhasePausesForHandLimitSessionBeforeExpiringAndPassingTurn()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState player = state.Player(0);
            UAPhaseEngine.Advance(state, new PlayerId(0));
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
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Start));
        }

        [Test]
        public void StartExpiresOnlyNextTurnStartEffectsOwnedByActivePlayer()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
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

            UAPhaseEngine.Advance(state, new PlayerId(0));

            Assert.That(
                state.TimedEffects.Select(effect => effect.Id),
                Is.EquivalentTo(new[] { "opponent-next-start", "active-end" }));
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
