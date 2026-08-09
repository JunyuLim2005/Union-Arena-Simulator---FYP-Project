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

            Assert.That(rules.CardIds, Is.SupersetOf(ids));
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
        public void ProductionTaskNineCardsMapExactRulesAndPrintedMetadata()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            EvaRedRuleRegistry rules = EvaRedRuleRegistry.Create();
            string[] ids =
            {
                "UA44BT/EVA-1-093C",
                "UA44BT/EVA-1-094C",
                "UA44BT/EVA-1-100U"
            };

            foreach (string id in ids)
            {
                Assert.That(deck.CardIds, Does.Contain(id), id);
                Assert.That(rules.TryGetRule(id, out EvaRedCardRule rule),
                    Is.True, id);
                Assert.That(rule, Is.Not.Null, id);
            }

            Assert.That(deck.Catalog[ids[0]].CardType,
                Is.EqualTo(CardType.Field));
            Assert.That(deck.Catalog[ids[0]].Trigger,
                Is.EqualTo(TriggerKind.Get));
            Assert.That(deck.Catalog[ids[0]].Keywords,
                Does.Contain(Keyword.ActivateMain));
            Assert.That(deck.Catalog[ids[0]].Keywords,
                Does.Contain(Keyword.OncePerTurn));
            Assert.That(deck.Catalog[ids[1]].CardType,
                Is.EqualTo(CardType.Event));
            Assert.That(deck.Catalog[ids[1]].Trigger,
                Is.EqualTo(TriggerKind.Special));
            Assert.That(deck.Catalog[ids[2]].CardType,
                Is.EqualTo(CardType.Event));
            Assert.That(deck.Catalog[ids[2]].Trigger,
                Is.EqualTo(TriggerKind.Final));
        }

        [Test]
        public void ProductionTaskTenCardsCompleteExactDeckRuleCoverage()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            EvaRedRuleRegistry rules = EvaRedRuleRegistry.Create();
            string[] ids =
            {
                "UA44ST/EVA-1-102R",
                "UA44ST/EVA-1-105SR",
                "UAPR/EVA-1-070U",
                "UAPR/EVA-1-079UR"
            };

            Assert.That(deck.CardIds.Distinct().Where(id =>
                !rules.HasCoverage(id)), Is.Empty);
            Assert.That(rules.CardIds, Has.Count.EqualTo(14));
            foreach (string id in ids)
            {
                Assert.That(deck.Catalog.ContainsKey(id), Is.True, id);
                Assert.That(rules.HasCoverage(id), Is.True, id);
            }

            Assert.That(deck.Catalog[ids[0]].Trigger,
                Is.EqualTo(TriggerKind.Active));
            Assert.That(deck.Catalog[ids[1]].Trigger,
                Is.EqualTo(TriggerKind.Raid));
            Assert.That(deck.Catalog[ids[1]].Keywords,
                Does.Contain(Keyword.DoubleBlock));
            Assert.That(deck.Catalog[ids[2]].Trigger,
                Is.EqualTo(TriggerKind.Draw));
            Assert.That(deck.Catalog[ids[3]].Trigger,
                Is.EqualTo(TriggerKind.Raid));
            Assert.That(deck.Catalog[ids[3]].ImpactDamage, Is.EqualTo(3));
        }

        [Test]
        public void ProductionEva093FieldPlayInvokesItsSearchHandler()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            PlayerMatchState player = state.Player(0);
            ClearZones(player);
            SetAvailableActionPoints(player, 1);
            AddProductionLineCard(player, deck, "UA44BT/EVA-1-085R",
                CardZone.EnergyLine);
            AddProductionLineCard(player, deck, "UA44BT/EVA-1-085R",
                CardZone.EnergyLine);
            var field = new CardState(
                "production-093",
                deck.Catalog["UA44BT/EVA-1-093C"],
                player.Id,
                CardZone.Hand);
            player.Hand.Add(field);
            AddProductionDeckCard(player, deck,
                "production-093-unit00", "UA44BT/EVA-1-080SR★");
            AddProductionDeckCard(player, deck,
                "production-093-shinji", "UA44BT/EVA-1-075R");
            AddProductionDeckCard(player, deck,
                "production-093-unit01", "UAPR/EVA-1-079UR");
            AddProductionDeckCard(player, deck,
                "production-093-event", "UA44BT/EVA-1-094C");
            AddProductionDeckCard(player, deck,
                "production-093-rei", "UA44BT/EVA-1-069C");

            CommandResult result = Process(state, "production-093-play",
                new PlayFieldCommand(
                    field.TopInstanceId, CardZone.EnergyLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.093.on-play.search"));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.EqualTo(2));
            EffectSessionView owner = CreateEffectView(state, player.Id);
            Assert.That(owner.Candidates, Has.Count.EqualTo(5));
            Assert.That(owner.Candidates.Count(candidate =>
                !string.IsNullOrEmpty(candidate.Token)), Is.EqualTo(2));
            Assert.That(CreateEffectView(state, state.Player(1).Id), Is.Null);
        }

        [Test]
        public void ProductionEva094And100EventsInvokeTheirTypedHandlers()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState eva094State = CreateMainPhaseMatch(deck);
            PlayerMatchState eva094Player = eva094State.Player(0);
            ClearZones(eva094Player);
            ClearZones(eva094State.Player(1));
            SetAvailableActionPoints(eva094Player, 1);
            for (int index = 0; index < 3; index++)
            {
                AddProductionLineCard(eva094Player, deck,
                    "UA44BT/EVA-1-085R", CardZone.EnergyLine);
            }
            AddProductionLineCard(eva094Player, deck,
                "UA44BT/EVA-1-074U", CardZone.FrontLine);
            AddProductionLineCard(eva094State.Player(1), deck,
                "UA44BT/EVA-1-069C", CardZone.FrontLine);
            var eva094 = new CardState(
                "production-094",
                deck.Catalog["UA44BT/EVA-1-094C"],
                eva094Player.Id,
                CardZone.Hand);
            eva094Player.Hand.Add(eva094);

            Assert.That(eva094Player.FrontLine.Single().TopDefinition.Name,
                Is.EqualTo("\u7887 \u30B7\u30F3\u30B8"));
            Assert.That(eva094.TopDefinition.CardType,
                Is.EqualTo(CardType.Event));
            Assert.That(UAEnergyCalculator.CanMeetEnergy(
                eva094Player, eva094.TopDefinition.EnergyRequirement),
                Is.True);

            CommandResult eva094Result = Process(
                eva094State,
                "production-094-play",
                new PlayEventCommand(eva094.TopInstanceId));
            Assert.That(eva094Result.Accepted, Is.True,
                eva094Result.Reason.ToString());
            Assert.That(eva094State.PendingEffectSession.RuleId,
                Is.EqualTo("eva.094.retire"));

            MatchState eva100State = CreateMainPhaseMatch(deck);
            PlayerMatchState eva100Player = eva100State.Player(0);
            ClearZones(eva100Player);
            SetActionPoints(eva100Player, 3, 2);
            AddProductionLineCard(eva100Player, deck,
                "UA44BT/EVA-1-085R", CardZone.EnergyLine);
            AddProductionLineCard(eva100Player, deck,
                "UA44BT/EVA-1-085R", CardZone.EnergyLine);
            var eva100 = new CardState(
                "production-100",
                deck.Catalog["UA44BT/EVA-1-100U"],
                eva100Player.Id,
                CardZone.Hand);
            eva100Player.Hand.Add(eva100);

            Assert.That(Process(eva100State, "production-100-play",
                new PlayEventCommand(eva100.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(eva100State.PendingEffectSession.RuleId,
                Is.EqualTo("eva.100.activate-ap"));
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

        private static void SetActionPoints(
            PlayerMatchState player,
            int maximum,
            int available)
        {
            typeof(PlayerMatchState).GetProperty(
                    nameof(PlayerMatchState.MaximumActionPoints))
                .SetValue(player, maximum);
            typeof(PlayerMatchState).GetProperty(
                    nameof(PlayerMatchState.AvailableActionPoints))
                .SetValue(player, available);
        }

        private static void AddProductionLineCard(
            PlayerMatchState player,
            EvaRedDeckDefinition deck,
            string cardId,
            CardZone zone)
        {
            var card = new CardState(
                "production-line-" + player.Id.Value + "-" + cardId + "-" +
                    (player.FrontLine.Count + player.EnergyLine.Count),
                deck.Catalog[cardId],
                player.Id,
                zone);
            var line = zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            card.Slot = line.Count;
            line.Add(card);
        }

        private static void AddProductionDeckCard(
            PlayerMatchState player,
            EvaRedDeckDefinition deck,
            string instanceId,
            string cardId)
        {
            player.Deck.Add(new CardState(
                instanceId,
                deck.Catalog[cardId],
                player.Id,
                CardZone.Deck));
        }

        private static EffectSessionView CreateEffectView(
            MatchState state,
            PlayerId viewer)
        {
            System.Type engineType = typeof(EvaRedRuleRegistry).Assembly.GetType(
                "FYP.UA.MatchCore.EffectSessionEngine");
            object engine = System.Activator.CreateInstance(engineType, true);
            return (EffectSessionView)engineType.GetMethod(
                    "CreateView",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(engine, new object[] { state, viewer });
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
