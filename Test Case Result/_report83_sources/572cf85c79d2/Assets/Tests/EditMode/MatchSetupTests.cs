using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class MatchSetupTests
    {
        [Test]
        public void SetupDealsLifeOnlyAfterOrderedMulligans()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);

            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7));
            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(7));
            Assert.That(state.Player(0).Life, Is.Empty);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(
                state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(0)));

            SetupResult wrongPlayer = MatchSetupEngine.DecideMulligan(
                state,
                new PlayerId(1),
                false);
            Assert.That(wrongPlayer.Accepted, Is.False);
            Assert.That(wrongPlayer.Reason, Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Player(0).Life, Is.Empty);
            Assert.That(state.Player(1).Life, Is.Empty);

            Assert.That(
                MatchSetupEngine.DecideMulligan(
                    state,
                    new PlayerId(0),
                    false).Accepted,
                Is.True);
            Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Player(0).Life, Is.Empty);
            Assert.That(state.Player(1).Life, Is.Empty);

            Assert.That(
                MatchSetupEngine.DecideMulligan(
                    state,
                    new PlayerId(1),
                    false).Accepted,
                Is.True);
            Assert.That(state.PendingDecision, Is.Not.Null);
            Assert.That(
                state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(
                state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Player(0).Life, Has.Count.EqualTo(7));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(7));
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.Player(0).MaximumActionPoints, Is.EqualTo(1));
            Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(1));
            Assert.That(
                state.Player(0).Hand,
                Has.Count.EqualTo(7),
                "Player 0 skips the normal draw on the first turn.");
        }

        [Test]
        public void RepeatedSeedProducesIdenticalShuffledInstanceOrder()
        {
            MatchState first = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
            MatchState second = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
            MatchState different = EvaRedFixture.CreateUnstartedMatch(seed: 4402);

            Assert.That(AllZoneIds(first.Player(0)),
                Is.EqualTo(AllZoneIds(second.Player(0))));
            Assert.That(AllZoneIds(first.Player(1)),
                Is.EqualTo(AllZoneIds(second.Player(1))));
            Assert.That(AllZoneIds(first.Player(0)),
                Is.Not.EqualTo(AllZoneIds(different.Player(0))));
        }

        [Test]
        public void InstanceIdsAreAssignedBeforeShuffleAndRemainUnique()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);

            CardState firstPhysicalCard = state.Player(0).Deck
                .Concat(state.Player(0).Hand)
                .Single(card => card.InstanceId == "p0-c0");
            Assert.That(
                firstPhysicalCard.DefinitionId,
                Is.EqualTo("UA44BT/EVA-1-069C"));
            Assert.That(
                state.Player(0).Deck
                    .Concat(state.Player(0).Hand)
                    .Select(card => card.InstanceId)
                    .Distinct()
                    .Count(),
                Is.EqualTo(50));
        }

        [Test]
        public void RedrawReturnsTheWholeHandAndKeepsStableInstanceIds()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
            string[] originalHand = state.Player(0).Hand
                .Select(card => card.InstanceId)
                .ToArray();

            Assert.That(
                MatchSetupEngine.DecideMulligan(
                    state,
                    new PlayerId(0),
                    true).Accepted,
                Is.True);

            Assert.That(
                state.Player(0).Hand.Select(card => card.InstanceId),
                Is.Not.EqualTo(originalHand));
            Assert.That(
                state.Player(0).Deck
                    .Concat(state.Player(0).Hand)
                    .Select(card => card.InstanceId)
                    .Distinct()
                    .Count(),
                Is.EqualTo(50));
        }

        [Test]
        public void RedrawDrawsReplacementBeforeReturningRejectedHand()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
            string[] rejected = state.Player(0).Hand
                .Select(card => card.InstanceId)
                .ToArray();

            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(0), true).Accepted, Is.True);

            string[] replacement = state.Player(0).Hand
                .Select(card => card.InstanceId)
                .ToArray();
            Assert.That(replacement.Intersect(rejected), Is.Empty,
                "Rejected cards cannot be drawn back into the replacement hand.");
            Assert.That(state.Player(0).Deck.Select(card => card.InstanceId),
                Is.SupersetOf(rejected),
                "Every rejected card returns to the deck after replacements are drawn.");
        }

        [Test]
        public void RedrawOfOnePlayerNeverMutatesTheOtherPlayersHand()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
            string[] clientHand = state.Player(1).Hand
                .Select(card => card.InstanceId)
                .ToArray();
            int clientDeckCount = state.Player(1).Deck.Count;

            Assert.That(
                MatchSetupEngine.DecideMulligan(
                    state,
                    new PlayerId(0),
                    true).Accepted,
                Is.True);

            Assert.That(
                state.Player(1).Hand.Select(card => card.InstanceId),
                Is.EqualTo(clientHand),
                "Host redraw must not touch the client's hand.");
            Assert.That(state.Player(1).Deck.Count,
                Is.EqualTo(clientDeckCount));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7));
        }

        [TestCase(0, 1, 1)]
        [TestCase(0, 2, 2)]
        [TestCase(0, 3, 3)]
        [TestCase(0, 4, 3)]
        [TestCase(1, 1, 2)]
        [TestCase(1, 2, 2)]
        [TestCase(1, 3, 3)]
        [TestCase(1, 4, 3)]
        public void RequiredApUsesTheOfficialPlayerCurve(
            int player,
            int turn,
            int expected)
        {
            Assert.That(
                MatchSetupEngine.RequiredAp(new PlayerId(player), turn),
                Is.EqualTo(expected));
        }

        private static IReadOnlyList<string> AllZoneIds(PlayerMatchState player)
        {
            return player.Hand
                .Concat(player.Deck)
                .Select(card => card.InstanceId)
                .ToArray();
        }
    }
}
