using System.Collections.Generic;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class PlayCostModifierTests
    {
        [TestCase("UA44BT/EVA-1-031R")]
        [TestCase("UA44BT/EVA-1-031SR★")]
        public void Eva031ReducesOwnPurpleRequirementByTwoFromHand(
            string cardId)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddHand(player, "eva-031",
                Definition(cardId, CardType.Character, "Eva 031", "-",
                    new EnergyRequirement(4,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Purple] = 4
                        })));

            UAPlayCost result = UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Normal,
                new UAPlayCost(card.TopDefinition.EnergyRequirement, 1));

            Assert.That(result.Energy.Total, Is.EqualTo(2));
            Assert.That(result.Energy.Colors[UAColor.Purple], Is.EqualTo(4));
        }

        [Test]
        public void Eva031DoesNotReduceWhileOnAFieldLine()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddFront(player, "eva-031",
                Definition("UA44BT/EVA-1-031R", CardType.Character,
                    "Eva 031", "-", new EnergyRequirement(4,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Purple] = 4
                        })));

            UAPlayCost result = UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Normal,
                new UAPlayCost(card.TopDefinition.EnergyRequirement, 1));

            Assert.That(result.Energy.Total, Is.EqualTo(4));
        }

        [Test]
        public void CostModifiersClampEnergyAndApAtZero()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddHand(player, "eva-031",
                Definition("UA44BT/EVA-1-031R", CardType.Character,
                    "Eva 031", "-", new EnergyRequirement(1,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Purple] = 1
                        })));

            UAPlayCost result = UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Normal,
                new UAPlayCost(card.TopDefinition.EnergyRequirement, -1));

            Assert.That(result.Energy.Total, Is.Zero);
            Assert.That(result.ActionPoints, Is.Zero);
        }

        [Test]
        public void Wbk024ReducesRaidApWithFiveDistinctWindBreakerNames()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddHand(player, "wbk-024",
                RaidDefinition("Raid Name"));
            AddWindBreakerFields(player, "One", "Two", "Three", "Four",
                "Five");

            UAPlayCost result = UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Raid,
                new UAPlayCost(EnergyRequirement.None, 1));

            Assert.That(result.ActionPoints, Is.Zero);
        }

        [Test]
        public void Wbk024RejectsNormalPlayInsufficientAndDuplicateNames()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddHand(player, "wbk-024",
                RaidDefinition("Raid Name"));
            AddWindBreakerFields(player, "One", "Two", "Three");

            Assert.That(UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Normal,
                new UAPlayCost(EnergyRequirement.None, 1)).ActionPoints,
                Is.EqualTo(1));
            Assert.That(UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Raid,
                new UAPlayCost(EnergyRequirement.None, 1)).ActionPoints,
                Is.EqualTo(1));

            AddWindBreakerFields(player, "Four", "Four");
            Assert.That(UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Raid,
                new UAPlayCost(EnergyRequirement.None, 1)).ActionPoints,
                Is.EqualTo(1));
        }

        [Test]
        public void Wbk024DoesNotReduceAfterAnotherSameNameWasPlayedForZeroAp()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddHand(player, "wbk-024",
                RaidDefinition("Raid Name"));
            AddWindBreakerFields(player, "One", "Two", "Three", "Four",
                "Five");
            player.RecordFreeHandPlay("Raid Name");

            UAPlayCost result = UAPlayCostModifierRegistry.Apply(
                state, player, card, UAPlayKind.Raid,
                new UAPlayCost(EnergyRequirement.None, 1));

            Assert.That(result.ActionPoints, Is.EqualTo(1));
        }

        [Test]
        public void FreeHandPlayRecordClonesCommitsAndClearsForNextTurn()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            state.Player(0).RecordFreeHandPlay("First");
            MatchState clone = state.DeepClone();
            clone.Player(0).RecordFreeHandPlay("Second");

            state.CommitFrom(clone);

            Assert.That(state.Player(0).FreeHandPlayNamesThisTurn,
                Is.EqualTo(new[] { "First", "Second" }));
            state.Player(0).ClearFreeHandPlayNames();
            Assert.That(state.Player(0).FreeHandPlayNamesThisTurn, Is.Empty);
        }

        private static CardDefinition RaidDefinition(string name)
        {
            return new CardDefinition("UA38BT/WBK-1-024R",
                CardType.Character, 1000, 1, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.None,
                string.Empty, new[] { Keyword.Raid }, name,
                new RaidRequirement(RaidRequirementKind.Name, "Base"));
        }

        private static void AddWindBreakerFields(
            PlayerMatchState player,
            params string[] names)
        {
            for (int index = 0; index < names.Length; index++)
            {
                CardDefinition definition = Definition(
                    "TEST/WBK-" + player.FrontLine.Count,
                    CardType.Field, names[index], "不良/防風鈴/Test");
                if (index % 2 == 0)
                {
                    PlayRuleFixture.AddFront(player,
                        "field-front-" + player.FrontLine.Count, definition);
                }
                else
                {
                    PlayRuleFixture.AddEnergy(player,
                        "field-energy-" + player.EnergyLine.Count, definition);
                }
            }
        }

        private static CardDefinition Definition(
            string cardId,
            CardType type,
            string name,
            string traits,
            EnergyRequirement energy = null)
        {
            return new CardDefinition(cardId, type, 1000, 1,
                energy ?? EnergyRequirement.None, EnergyRequirement.None,
                traits, "-", TriggerKind.None, string.Empty, null, name);
        }
    }
}
