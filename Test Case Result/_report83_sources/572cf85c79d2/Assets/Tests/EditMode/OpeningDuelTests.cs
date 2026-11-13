using System.Reflection;
using System;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class OpeningDuelTests
    {
        [Test]
        public void NetworkOpeningDoesNotDealHandsOrStartMulligan()
        {
            MethodInfo create = typeof(MatchSetupEngine).GetMethod("CreateForNetwork", BindingFlags.Public | BindingFlags.Static);
            Assert.That(create, Is.Not.Null, "Network matches need a pre-deal opening duel.");
            var deck = EvaRedFixture.CreateDeck();
            var state = (MatchState)create.Invoke(null, new object[] { "opening-test", deck, deck, 4401 });
            Assert.That(state.Player(0).Hand, Is.Empty);
            Assert.That(state.Player(1).Hand, Is.Empty);
            Assert.That(state.PendingDecision, Is.Null);
            Assert.That(state.Player(0).TurnsStarted, Is.Zero);
            Assert.That(state.Player(1).TurnsStarted, Is.Zero);
        }

        [TestCase(0, 0, -1)] [TestCase(0, 1, 1)] [TestCase(0, 2, 0)]
        [TestCase(1, 0, 0)] [TestCase(1, 1, -1)] [TestCase(1, 2, 1)]
        [TestCase(2, 0, 1)] [TestCase(2, 1, 0)] [TestCase(2, 2, -1)]
        public void BothSimultaneousChoicesResolveCorrectly(int zero, int one, int winner)
        {
            MatchState state = NetworkState();
            Assert.That(Send(state, 0, new SubmitRpsChoiceCommand(1, (RpsChoice)zero), 0).Accepted, Is.True);
            Assert.That(Send(state, 1, new SubmitRpsChoiceCommand(1, (RpsChoice)one), 0).Accepted, Is.True);
            if (winner < 0)
            {
                Assert.That(state.OpeningDuel.Round, Is.EqualTo(2));
                Assert.That(state.OpeningDuel.Phase, Is.EqualTo(OpeningDuelPhase.Choosing));
                Assert.That(state.OpeningDuel.Winner, Is.Null);
            }
            else
            {
                Assert.That(state.OpeningDuel.Winner, Is.EqualTo(new PlayerId(winner)));
                Assert.That(state.OpeningDuel.Phase, Is.EqualTo(OpeningDuelPhase.ChoosingTurnOrder));
            }
            Assert.That(state.Player(0).Hand, Is.Empty);
            Assert.That(state.Player(1).Hand, Is.Empty);
        }

        [Test]
        public void OpponentSnapshotNeverIncludesUnrevealedChoice()
        {
            MatchState state = NetworkState();
            Send(state, 0, new SubmitRpsChoiceCommand(1, RpsChoice.Scissors));
            OpeningDuelSnapshot opponent = PlayerSnapshotBuilder.Build(state, new PlayerId(1)).OpeningDuel;
            Assert.That(opponent.OwnChoice, Is.Null);
            Assert.That(opponent.OpponentLocked, Is.True);
            Assert.That(opponent.RevealedZero, Is.Null);
            Assert.That(opponent.RevealedOne, Is.Null);
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(0)).OpeningDuel.OwnChoice, Is.EqualTo(RpsChoice.Scissors));
        }

        [Test]
        public void DuplicateChoiceOldRoundAndGameplayAreRejectedWithoutMutation()
        {
            MatchState state = NetworkState();
            Send(state, 0, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            Assert.That(Send(state, 0, new SubmitRpsChoiceCommand(1, RpsChoice.Paper)).Accepted, Is.False);
            Assert.That(Send(state, 0, new AdvancePhaseCommand()).Accepted, Is.False);
            Assert.That(Send(state, 0, new ChooseTurnOrderCommand(true)).Accepted, Is.False);
            Send(state, 1, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            Assert.That(Send(state, 0, new SubmitRpsChoiceCommand(1, RpsChoice.Paper), 0).Accepted, Is.False);
            Assert.That(Send(state, 0, new SubmitRpsChoiceCommand(2, (RpsChoice)99)).Accepted, Is.False);
            Assert.That(state.Revision, Is.EqualTo(2));
            Assert.That(Send(state, 1, new SubmitRpsChoiceCommand(2, RpsChoice.Scissors)).Accepted, Is.True);
        }

        [TestCase(0, true)] [TestCase(0, false)] [TestCase(1, true)] [TestCase(1, false)]
        public void WinnerAloneSelectsOrderAndRulesFollowFirstPlayer(int winner, bool goFirst)
        {
            MatchState state = NetworkState();
            Send(state, winner, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            Send(state, 1 - winner, new SubmitRpsChoiceCommand(1, RpsChoice.Scissors));
            Assert.That(Send(state, 1 - winner, new ChooseTurnOrderCommand(true)).Accepted, Is.False);
            Assert.That(Send(state, winner, new ChooseTurnOrderCommand(goFirst)).Accepted, Is.True);
            int first = goFirst ? winner : 1 - winner;
            Assert.That(state.FirstPlayer.Value, Is.EqualTo(first));
            Assert.That(state.ActivePlayer.Value, Is.EqualTo(first));
            Assert.That(state.Player(0).Id.Value, Is.EqualTo(0));
            Assert.That(state.Player(1).Id.Value, Is.EqualTo(1));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7));
            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(7));
            Assert.That(state.PendingDecision.Player.Value, Is.EqualTo(first));
            Assert.That(Send(state, winner, new ChooseTurnOrderCommand(!goFirst)).Accepted, Is.False);
            Send(state, first, new DecideMulliganCommand(false));
            Assert.That(state.PendingDecision.Player.Value, Is.EqualTo(1 - first));
            Send(state, 1 - first, new DecideMulliganCommand(false));
            Assert.That(state.Player(first).AvailableActionPoints, Is.EqualTo(1));
            Assert.That(state.Player(first).Hand, Has.Count.EqualTo(7), "First player skips normal opening draw.");
            Assert.That(MatchSetupEngine.RequiredAp(new PlayerId(1 - first), 1, state.FirstPlayer), Is.EqualTo(2));
            Assert.That(state.Player(first).Life, Has.Count.EqualTo(7));
            Assert.That(Send(state, first, new DecideExtraDrawCommand(false)).Accepted, Is.True);
            Assert.That(Send(state, first, new SelectPhaseCommand(UAPhase.End)).Accepted, Is.True);
            Assert.That(state.ActivePlayer.Value, Is.EqualTo(1 - first));
            Assert.That(state.Player(1 - first).AvailableActionPoints, Is.EqualTo(2));
            Assert.That(state.Player(1 - first).Hand, Has.Count.EqualTo(8), "Second player receives the normal opening draw.");
        }

        [Test]
        public void FixedOpeningRemainsAvailableForTutorial()
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch();
            Assert.That(state.OpeningDuel, Is.Null);
            Assert.That(state.FirstPlayer.Value, Is.Zero);
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7));
            Assert.That(state.PendingDecision.Player.Value, Is.Zero);
        }

        private static MatchState NetworkState()
        {
            var deck = EvaRedFixture.CreateDeck();
            return MatchSetupEngine.CreateForNetwork("opening", deck, deck, 4401);
        }
        private static CommandResult Send(MatchState state, int actor, MatchCommand command, long? revision = null)
            => new MatchCommandProcessor().Process(state, new PlayerId(actor),
                new MatchCommandEnvelope(state.MatchId, Guid.NewGuid().ToString("N"), revision ?? state.Revision, command));
    }
}
