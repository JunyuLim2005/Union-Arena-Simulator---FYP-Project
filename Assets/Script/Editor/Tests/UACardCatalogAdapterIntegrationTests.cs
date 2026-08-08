using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FYP.UA.EditorTests
{
    public sealed class UACardCatalogAdapterIntegrationTests
    {
        private GameObject databaseObject;

        [TearDown]
        public void TearDown()
        {
            if (databaseObject != null)
            {
                Object.DestroyImmediate(databaseObject);
            }
        }

        [Test]
        public void ProductionEvaDeckMapsStableTypedPlayAndRaidMetadata()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();

            Assert.That(deck.CardIds, Has.Count.EqualTo(50));
            Assert.That(deck.CardIds.Distinct().Count(), Is.EqualTo(14));
            Assert.That(deck.Catalog["UA44BT/EVA-1-069C"]
                .EnergyRequirement.Total, Is.Zero);
            Assert.That(deck.Catalog["UA44BT/EVA-1-084C"]
                .EnergyRequirement.Total, Is.Zero);

            AssertNamedRaid(
                deck.Catalog["UA44BT/EVA-1-080SR★"],
                "綾波 レイ");
            AssertNamedRaid(
                deck.Catalog["UA44ST/EVA-1-105SR"],
                "綾波 レイ");
            AssertNamedRaid(
                deck.Catalog["UAPR/EVA-1-079UR"],
                "碇 シンジ");

            CardDefinition eva105 =
                deck.Catalog["UA44ST/EVA-1-105SR"];
            Assert.That(eva105.Keywords,
                Does.Contain(Keyword.DoubleBlock));
            CardDefinition eva079 =
                deck.Catalog["UAPR/EVA-1-079UR"];
            Assert.That(eva079.Keywords, Does.Contain(Keyword.Impact));
            Assert.That(eva079.ImpactDamage, Is.EqualTo(3));
            Assert.That(deck.Catalog.Values.SelectMany(card => card.Keywords),
                Has.None.EqualTo(Keyword.Step),
                "The fixed Eva deck currently has no printed Step card; " +
                "synthetic Step coverage belongs to the pure parser test.");
        }

        [Test]
        public void ProductionTaskEightCardsMapEveryExactRuleAndPrintedType()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            EvaRedRuleRegistry rules = EvaRedRuleRegistry.Create();
            string[] ids =
            {
                "UA44BT/EVA-1-069C",
                "UA44BT/EVA-1-071R",
                "UA44BT/EVA-1-074U",
                "UA44BT/EVA-1-075R",
                "UA44BT/EVA-1-080SR★",
                "UA44BT/EVA-1-084C",
                "UA44BT/EVA-1-085R"
            };

            Assert.That(rules.CardIds, Is.EquivalentTo(ids));
            foreach (string id in ids)
            {
                Assert.That(deck.Catalog.ContainsKey(id), Is.True, id);
                Assert.That(deck.Catalog[id].CardType,
                    Is.EqualTo(CardType.Character), id);
                Assert.That(rules.TryGetRule(id, out EvaRedCardRule rule),
                    Is.True, id);
                Assert.That(rule, Is.Not.Null, id);
            }

            Assert.That(deck.Catalog[ids[0]].Keywords,
                Does.Contain(Keyword.ActivateMain));
            Assert.That(deck.Catalog[ids[0]].Keywords,
                Does.Contain(Keyword.OncePerTurn));
            Assert.That(deck.Catalog[ids[1]].Keywords,
                Does.Contain(Keyword.NullifyImpact));
            Assert.That(deck.Catalog[ids[4]].Keywords,
                Does.Contain(Keyword.Raid));
            Assert.That(deck.Catalog[ids[2]].Trigger,
                Is.EqualTo(TriggerKind.Active));
            Assert.That(deck.Catalog[ids[3]].Trigger,
                Is.EqualTo(TriggerKind.Color));
            Assert.That(deck.Catalog[ids[4]].Trigger,
                Is.EqualTo(TriggerKind.Raid));
            Assert.That(deck.Catalog[ids[5]].Trigger,
                Is.EqualTo(TriggerKind.Draw));
            Assert.That(deck.Catalog[ids[6]].Trigger,
                Is.EqualTo(TriggerKind.Draw));
        }

        [Test]
        public void ProductionZeroTotalCharacterPlaysWithoutEnergy()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            PlayerMatchState player = state.Player(0);
            ClearZones(player);
            SetAvailableActionPoints(player, 1);
            var character = new CardState(
                "production-zero-total",
                deck.Catalog["UA44BT/EVA-1-084C"],
                player.Id,
                CardZone.Hand);
            player.Hand.Add(character);

            CommandResult result = Process(
                state,
                "production-zero-total-play",
                new PlayCharacterCommand(
                    character.InstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.FrontLine.Single().TopInstanceId,
                Is.EqualTo(character.InstanceId));
            Assert.That(player.AvailableActionPoints, Is.Zero);
        }

        [TestCase("UA44BT/EVA-1-080SR★", "UA44BT/EVA-1-069C")]
        [TestCase("UA44ST/EVA-1-105SR", "UA44BT/EVA-1-069C")]
        [TestCase("UAPR/EVA-1-079UR", "UA44BT/EVA-1-074U")]
        public void ProductionRaidCardPerformsAgainstPrintedBaseName(
            string raidCardId,
            string baseCardId)
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            PlayerMatchState player = state.Player(0);
            ClearZones(player);
            SetAvailableActionPoints(player, 1);

            for (int index = 0; index < 4; index++)
            {
                player.EnergyLine.Add(new CardState(
                    $"production-energy-{index}",
                    deck.Catalog["UA44BT/EVA-1-085R"],
                    player.Id,
                    CardZone.EnergyLine)
                {
                    Slot = index
                });
            }

            var baseCard = new CardState(
                "production-raid-base",
                deck.Catalog[baseCardId],
                player.Id,
                CardZone.FrontLine)
            {
                Slot = 0
            };
            player.FrontLine.Add(baseCard);
            var raidCard = new CardState(
                "production-raid-top",
                deck.Catalog[raidCardId],
                player.Id,
                CardZone.Hand);
            player.Hand.Add(raidCard);

            CommandResult result = Process(
                state,
                "production-raid-command",
                new RaidCommand(
                    raidCard.InstanceId,
                    baseCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True, raidCardId);
            Assert.That(player.FrontLine.Single().RaidStack.Count,
                Is.EqualTo(2));
            Assert.That(player.FrontLine.Single().TopInstanceId,
                Is.EqualTo(raidCard.InstanceId));
            Assert.That(player.FrontLine.Single().RaidAbilitiesEnabled,
                Is.True);
        }

        private EvaRedDeckDefinition LoadProductionDeck()
        {
            TextAsset deckJson = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Decks/UA/Eva Red.json");
            Assert.That(deckJson, Is.Not.Null);

            databaseObject = new GameObject("UA adapter integration database");
            UACardDatabase database =
                databaseObject.AddComponent<UACardDatabase>();
            typeof(UACardDatabase).GetMethod(
                    "Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(database, null);
            Assert.That(database.Templates, Is.Not.Empty);
            return EvaRedDeckLoader.Load(deckJson, database);
        }

        private static MatchState CreateMainPhaseMatch(
            EvaRedDeckDefinition deck)
        {
            MatchState state = MatchSetupEngine.Create(
                "production-adapter-integration",
                deck,
                deck,
                4401);
            MatchSetupEngine.DecideMulligan(state, new PlayerId(0), false);
            MatchSetupEngine.DecideMulligan(state, new PlayerId(1), false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            return state;
        }

        private static CommandResult Process(
            MatchState state,
            string actionId,
            MatchCommand command)
        {
            return new MatchCommandProcessor().Process(
                state,
                state.ActivePlayer,
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        private static void ClearZones(PlayerMatchState player)
        {
            player.Deck.Clear();
            player.Hand.Clear();
            player.Life.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
        }

        private static void SetAvailableActionPoints(
            PlayerMatchState player,
            int amount)
        {
            typeof(PlayerMatchState).GetProperty(
                    nameof(PlayerMatchState.MaximumActionPoints))
                .SetValue(player, amount);
            typeof(PlayerMatchState).GetProperty(
                    nameof(PlayerMatchState.AvailableActionPoints))
                .SetValue(player, amount);
        }

        private static void AssertNamedRaid(
            CardDefinition definition,
            string expectedName)
        {
            Assert.That(definition.Keywords, Does.Contain(Keyword.Raid));
            Assert.That(definition.RaidRequirement, Is.Not.Null);
            Assert.That(definition.RaidRequirement.Kind,
                Is.EqualTo(RaidRequirementKind.Name));
            Assert.That(definition.RaidRequirement.Value,
                Is.EqualTo(expectedName));
        }
    }
}
