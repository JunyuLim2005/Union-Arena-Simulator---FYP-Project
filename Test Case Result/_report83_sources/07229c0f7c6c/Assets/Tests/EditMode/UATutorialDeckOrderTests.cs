using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class UATutorialDeckOrderTests
    {
        [Test]
        public void OrderedSetupDealsExactTutorialZones()
        {
            EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
            MatchState state = MatchSetupEngine.CreateOrdered(
                "tutorial-order",
                UATutorialDeckOrder.CreatePlayerZero(source),
                UATutorialDeckOrder.CreatePlayerOne(source),
                12012);

            Assert.That(state.Player(0).Hand.Select(CardId), Is.EqualTo(new[]
            {
                "UA44BT/EVA-1-069C", "UA44BT/EVA-1-069C",
                "UA44BT/EVA-1-071R", "UA44BT/EVA-1-074U",
                "UA44BT/EVA-1-080SR★", "UA44BT/EVA-1-094C",
                "UA44BT/EVA-1-100U"
            }));
            Assert.That(state.Player(1).Hand.Select(CardId), Is.EqualTo(new[]
            {
                "UA44BT/EVA-1-074U", "UA44BT/EVA-1-069C",
                "UA44BT/EVA-1-071R", "UA44BT/EVA-1-080SR★",
                "UA44BT/EVA-1-094C", "UA44BT/EVA-1-100U",
                "UA44ST/EVA-1-105SR"
            }));

            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(0), false).Accepted, Is.True);
            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(1), false).Accepted, Is.True);

            Assert.That(state.Player(0).Life.Select(CardId), Is.EqualTo(new[]
            {
                "UA44BT/EVA-1-084C", "UA44BT/EVA-1-075R",
                "UA44BT/EVA-1-071R", "UA44BT/EVA-1-080SR★",
                "UA44BT/EVA-1-094C", "UA44ST/EVA-1-105SR",
                "UAPR/EVA-1-070U"
            }));
            Assert.That(state.Player(1).Life.Select(CardId), Is.EqualTo(new[]
            {
                "UA44BT/EVA-1-069C", "UA44BT/EVA-1-075R",
                "UA44BT/EVA-1-071R", "UA44BT/EVA-1-080SR★",
                "UA44BT/EVA-1-094C", "UA44ST/EVA-1-105SR",
                "UAPR/EVA-1-070U"
            }));
            Assert.That(state.Player(0).Deck.Take(2).Select(CardId),
                Is.EqualTo(new[]
                {
                    "UA44BT/EVA-1-085R", "UA44BT/EVA-1-074U"
                }));
            Assert.That(state.Player(1).Deck.Take(2).Select(CardId),
                Is.EqualTo(new[]
                {
                    "UA44BT/EVA-1-084C", "UA44BT/EVA-1-085R"
                }));
        }

        [Test]
        public void TutorialOrderPreservesExactSourceMultiset()
        {
            EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
            foreach (EvaRedDeckDefinition arranged in new[]
            {
                UATutorialDeckOrder.CreatePlayerZero(source),
                UATutorialDeckOrder.CreatePlayerOne(source)
            })
            {
                Assert.That(arranged.CardIds.Count, Is.EqualTo(50));
                Assert.That(arranged.CardIds.GroupBy(CardNumber.Normalize)
                    .ToDictionary(group => group.Key, group => group.Count()),
                    Is.EqualTo(source.CardIds.GroupBy(CardNumber.Normalize)
                        .ToDictionary(group => group.Key, group => group.Count())));
            }
        }

        private static string CardId(CardState card) => card.Definition.CardId;
    }
}
