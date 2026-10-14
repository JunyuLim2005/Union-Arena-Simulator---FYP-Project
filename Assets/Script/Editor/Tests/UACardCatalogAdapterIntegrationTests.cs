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
        private const string YellowColor = "UA44BT/EVA-1-017R";
        private const string PurpleColor = "UA44BT/EVA-1-039SR";
        private const string RedColor = "UA44BT/EVA-1-075R";
        private const string PurpleCharacter = "UA44BT/EVA-1-037C";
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
        public void NormalProductionRaidCardsDoNotExposeRaidOnlyPrintedAbilities()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            ClearZones(state.Player(0));
            ClearZones(state.Player(1));
            var eva105 = new CardState("normal-production-105",
                deck.Catalog["UA44ST/EVA-1-105SR"], new PlayerId(0),
                CardZone.FrontLine);
            var eva079 = new CardState("normal-production-079",
                deck.Catalog["UAPR/EVA-1-079UR"], new PlayerId(0),
                CardZone.FrontLine);
            state.Player(0).FrontLine.Add(eva105);
            state.Player(0).FrontLine.Add(eva079);
            EvaRedRuleRegistry rules = EvaRedRuleRegistry.Create();

            Assert.That(eva105.TopDefinition.HasKeyword(
                Keyword.DoubleBlock), Is.True);
            Assert.That(eva079.TopDefinition.HasKeyword(Keyword.Impact),
                Is.True);
            Assert.That(eva079.TopDefinition.ImpactDamage, Is.EqualTo(3));
            Assert.That(HasKeyword(rules, eva105, Keyword.DoubleBlock),
                Is.False);
            Assert.That(HasKeyword(rules, eva079, Keyword.Impact), Is.False);
            Assert.That(CurrentImpactDamage(rules, state, eva079), Is.Zero);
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
            Assert.That(eva100Player.AvailableActionPoints, Is.EqualTo(3));
            Assert.That(eva100State.PendingEffectSession, Is.Null);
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

        [Test]
        public void ProductionEva102UsesItsRealDefinitionForTopTwoOrdering()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            PlayerMatchState player = state.Player(0);
            ClearZones(player);
            ClearZones(state.Player(1));
            SetAvailableActionPoints(player, 1);
            for (int index = 0; index < 3; index++)
            {
                AddProductionLineCard(player, deck,
                    "UA44BT/EVA-1-085R", CardZone.EnergyLine);
            }

            var source = new CardState("production-102",
                deck.Catalog["UA44ST/EVA-1-102R"], player.Id,
                CardZone.Hand);
            player.Hand.Add(source);
            AddProductionDeckCard(player, deck, "production-102-first",
                "UA44BT/EVA-1-069C");
            AddProductionDeckCard(player, deck, "production-102-second",
                "UA44BT/EVA-1-071R");
            AddProductionDeckCard(player, deck, "production-102-below",
                "UA44BT/EVA-1-074U");

            Assert.That(Process(state, "production-102-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, "production-102-choose",
                new ChooseCardsCommand(choose.Id, choose.CandidateTokens))
                .Accepted, Is.True);
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(Process(state, "production-102-order",
                new OrderCardsCommand(order.Id,
                    order.CandidateTokens.Reverse())).Accepted, Is.True);

            CollectionAssert.AreEqual(new[]
            {
                "production-102-second", "production-102-first",
                "production-102-below"
            }, player.Deck.Select(card => card.TopInstanceId));
            Assert.That(player.Outside, Is.Empty);
        }

        [Test]
        public void ProductionEva070UsesItsRealDefinitionForOutsideAndOrdering()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            PlayerMatchState player = state.Player(0);
            ClearZones(player);
            ClearZones(state.Player(1));
            SetAvailableActionPoints(player, 1);
            AddProductionLineCard(player, deck,
                "UA44BT/EVA-1-085R", CardZone.EnergyLine);
            var source = new CardState("production-070",
                deck.Catalog["UAPR/EVA-1-070U"], player.Id, CardZone.Hand);
            player.Hand.Add(source);
            AddProductionDeckCard(player, deck, "production-070-first",
                "UA44BT/EVA-1-069C");
            AddProductionDeckCard(player, deck, "production-070-second",
                "UA44BT/EVA-1-071R");
            AddProductionDeckCard(player, deck, "production-070-third",
                "UA44BT/EVA-1-074U");

            Assert.That(Process(state, "production-070-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            EffectSessionView chooseView = CreateEffectView(state, player.Id);
            Assert.That(Process(state, "production-070-outside",
                new ChooseCardsCommand(choose.Id, new[]
                {
                    chooseView.Candidates.Single(candidate =>
                        candidate.DefinitionId == "UA44BT/EVA-1-071R").Token
                })).Accepted, Is.True);
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(Process(state, "production-070-order",
                new OrderCardsCommand(order.Id,
                    order.CandidateTokens.Reverse())).Accepted, Is.True);

            CollectionAssert.AreEqual(new[]
            {
                "production-070-third", "production-070-first"
            }, player.Deck.Select(card => card.TopInstanceId));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain("production-070-second"));
        }

        [Test]
        public void ProductionEva105RunsItsRealWhenSidelinedChainThroughCommands()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState state = CreateMainPhaseMatch(deck);
            ClearZones(state.Player(0));
            ClearZones(state.Player(1));
            SetMatchProperty(state, nameof(MatchState.Phase),
                FYP.UA.MatchCore.UAPhase.Attack);
            AddProductionRaidStack(state.Player(0), deck,
                "UA44BT/EVA-1-069C", "UA44ST/EVA-1-105SR");
            AddProductionRaidStack(state.Player(1), deck,
                "UA44BT/EVA-1-069C", "UA44ST/EVA-1-105SR");
            AddProductionDeckCard(state.Player(1), deck,
                "production-105-draw-one", "UA44BT/EVA-1-071R");
            AddProductionDeckCard(state.Player(1), deck,
                "production-105-draw-two", "UA44BT/EVA-1-075R");
            var rei = new CardState("production-105-rei",
                deck.Catalog["UAPR/EVA-1-070U"], new PlayerId(1),
                CardZone.Outside);
            state.Player(1).Outside.Add(rei);
            state.Player(1).Life.Add(new CardState("production-105-life",
                deck.Catalog["UA44BT/EVA-1-069C"], new PlayerId(1),
                CardZone.Life));
            CardState attacker = state.Player(0).FrontLine.Single();
            CardState blocker = state.Player(1).FrontLine.Single();

            Assert.That(ProcessAs(state, new PlayerId(0),
                "production-105-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            ReserveProductionLifeAndBeginBlock(state, "production-105");
            Assert.That(ProcessAs(state, new PlayerId(1),
                "production-105-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(2));
            EffectSessionState discard = state.PendingEffectSession;
            Assert.That(discard.RuleId,
                Is.EqualTo("eva.105.when-sidelined.discard"));
            Assert.That(ProcessAs(state, new PlayerId(1),
                "production-105-discard", new ChooseCardsCommand(discard.Id,
                    new[] { discard.CandidateTokens[0] })).Accepted, Is.True);
            EffectSessionState deploy = state.PendingEffectSession;
            EffectSessionView deployView = CreateEffectView(
                state, new PlayerId(1));
            Assert.That(ProcessAs(state, new PlayerId(1),
                "production-105-deploy", new ChooseCardsCommand(deploy.Id,
                    new[] { deployView.Candidates.Single(candidate =>
                        candidate.DefinitionId == "UAPR/EVA-1-070U")
                        .Token })).Accepted,
                Is.True);
            EffectSessionState line = state.PendingEffectSession;
            EffectSessionView view = CreateEffectView(state, new PlayerId(1));
            string frontToken = view.Candidates.Single(option =>
                option.DisplayText == "front").Token;
            Assert.That(ProcessAs(state, new PlayerId(1),
                "production-105-line",
                new ChooseOptionCommand(line.Id, frontToken)).Accepted,
                Is.True);

            CardState deployed = state.Player(1).FrontLine.Single();
            Assert.That(deployed.TopDefinition.CardId,
                Is.EqualTo("UAPR/EVA-1-070U"));
            Assert.That(deployed.Orientation, Is.EqualTo(CardOrientation.Rested));
        }

        [Test]
        public void ProductionEva079UsesDynamicImpactAndGroupsRealAttachments()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            MatchState impact = CreateMainPhaseMatch(deck);
            ClearZones(impact.Player(0));
            ClearZones(impact.Player(1));
            SetMatchProperty(impact, nameof(MatchState.Phase),
                FYP.UA.MatchCore.UAPhase.Attack);
            AddProductionRaidStack(impact.Player(0), deck,
                "UA44BT/EVA-1-074U", "UAPR/EVA-1-079UR");
            AddProductionRaidStack(impact.Player(1), deck,
                "UA44BT/EVA-1-069C", "UA44ST/EVA-1-105SR");
            for (int index = 0; index < 4; index++)
            {
                impact.Player(1).Life.Add(new CardState(
                    "production-079-life-" + index,
                    deck.Catalog["UA44BT/EVA-1-084C"], new PlayerId(1),
                    CardZone.Life));
            }
            CardState impactAttacker = impact.Player(0).FrontLine.Single();
            CardState impactBlocker = impact.Player(1).FrontLine.Single();

            Assert.That(ProcessAs(impact, new PlayerId(0),
                "production-079-attack",
                new DeclareAttackCommand(impactAttacker.TopInstanceId))
                .Accepted, Is.True);
            ReserveProductionLifeAndBeginBlock(impact, "production-079");
            Assert.That(ProcessAs(impact, new PlayerId(1),
                "production-079-block",
                new DeclareBlockCommand(impactBlocker.TopInstanceId))
                .Accepted, Is.True);
            Assert.That(impact.Player(1).FrontLine, Is.Empty,
                "zero attached cards grants the production 079 its BP bonus");
            Assert.That(impact.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(3));
            Assert.That(impact.PendingEffectSession.RequiredSelectionCount,
                Is.EqualTo(2), "One Life was already reserved before blocking.");

            MatchState grouping = CreateMainPhaseMatch(deck);
            PlayerMatchState owner = grouping.Player(0);
            ClearZones(owner);
            ClearZones(grouping.Player(1));
            SetAvailableActionPoints(owner, 1);
            for (int index = 0; index < 4; index++)
            {
                AddProductionLineCard(owner, deck,
                    "UA44BT/EVA-1-085R", CardZone.EnergyLine);
            }
            AddProductionLineCard(owner, deck,
                "UA44BT/EVA-1-074U", CardZone.FrontLine);
            var raid = new CardState("production-079-raid",
                deck.Catalog["UAPR/EVA-1-079UR"], owner.Id, CardZone.Hand);
            owner.Hand.Add(raid);
            var zero = new CardState("production-079-zero",
                deck.Catalog["UA44BT/EVA-1-069C"], owner.Id,
                CardZone.Outside);
            var one = new CardState("production-079-one",
                deck.Catalog["UAPR/EVA-1-070U"], owner.Id,
                CardZone.Outside);
            var duplicateOne = new CardState("production-079-one-copy",
                deck.Catalog["UAPR/EVA-1-070U"], owner.Id,
                CardZone.Outside);
            owner.Outside.Add(zero);
            owner.Outside.Add(one);
            owner.Outside.Add(duplicateOne);

            Assert.That(Process(grouping, "production-079-raid-command",
                new RaidCommand(raid.TopInstanceId,
                    owner.FrontLine.Single().TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState attach = grouping.PendingEffectSession;
            EffectSessionView attachView = CreateEffectView(grouping, owner.Id);
            string[] oneTokens = attachView.Candidates.Where(candidate =>
                    candidate.DefinitionId == "UAPR/EVA-1-070U")
                .Select(candidate => candidate.Token).ToArray();
            string zeroToken = attachView.Candidates.Single(candidate =>
                candidate.DefinitionId == "UA44BT/EVA-1-069C").Token;
            long beforeRevision = grouping.Revision;
            int beforeOutsideCount = owner.Outside.Count;
            Assert.That(Process(grouping, "production-079-duplicate",
                new ChooseCardsCommand(attach.Id, oneTokens)).Accepted,
                Is.False);
            Assert.That(grouping.Revision, Is.EqualTo(beforeRevision));
            Assert.That(owner.Outside, Has.Count.EqualTo(beforeOutsideCount));
            Assert.That(grouping.PendingEffectSession.Id, Is.EqualTo(attach.Id));
            Assert.That(Process(grouping, "production-079-distinct",
                new ChooseCardsCommand(attach.Id, new[]
                {
                    zeroToken,
                    oneTokens[0]
                })).Accepted, Is.True);
            Assert.That(owner.FrontLine.Single().FaceDownCards,
                Has.Count.EqualTo(2));
        }

        // Official Color effects, Q85 and full-line replacement: see
        // docs/research/2026-09-08-union-arena-trigger-rules.md.
        [TestCase(YellowColor, UAColor.Yellow, "UA44BT/EVA-1-071R")]
        [TestCase(RedColor, UAColor.Red, "UA44BT/EVA-1-085R")]
        public void ProductionRemovalColorCompletesRealAttackChain(
            string triggerId, UAColor color, string targetId)
        {
            EvaRedDeckDefinition deck = LoadProductionTriggerDeck();
            MatchState state = CreateColorAttackMatch(deck, triggerId);
            AddProductionLineCard(state.Player(0), deck, targetId,
                CardZone.FrontLine);
            string targetInstanceId = state.Player(0).FrontLine.Last()
                .TopInstanceId;
            Assert.That(deck.Catalog[triggerId].Colors,
                Is.EqualTo(new[] { color }));

            EffectSessionSnapshot target = OpenProductionColorTrigger(state);
            Assert.That(state.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.EqualTo("production-color-life"));
            Assert.That(target.RuleId,
                Is.EqualTo(nameof(EffectSessionKind.ColorTriggerTarget)),
                "The helper must select the life card and confirm activation before returning its effect.");
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.ColorTriggerTarget));
            string token = target.Candidates.Single(candidate =>
                candidate.DefinitionId == targetId).Token;
            CommandResult resolved = ProcessAs(state, new PlayerId(1),
                "production-color-target", new ResolveTriggerTargetCommand(
                    target.Id, token));
            Assert.That(resolved.Accepted, Is.True, resolved.Reason.ToString());

            PlayerMatchState opponent = state.Player(0);
            if (color == UAColor.Yellow)
            {
                CardState rested = opponent.FrontLine.Single(card =>
                    card.TopInstanceId == targetInstanceId);
                Assert.That(rested.Orientation,
                    Is.EqualTo(CardOrientation.Rested));
                Assert.That(rested.Modifiers.Single().Expiry,
                    Is.EqualTo(EffectExpiry.NextActivation));
                Assert.That(rested.Modifiers.Single().Id,
                    Is.EqualTo(target.Id + ":prevent-active"));
                Assert.That(opponent.Outside, Is.Empty);
            }
            else
            {
                Assert.That(opponent.FrontLine.Select(card =>
                    card.TopInstanceId), Does.Not.Contain(targetInstanceId));
                Assert.That(opponent.Outside.Single().TopInstanceId,
                    Is.EqualTo(targetInstanceId));
                Assert.That(opponent.Outside.Single().Zone,
                    Is.EqualTo(CardZone.Outside));
                Assert.That(opponent.Removed, Is.Empty);
            }
            AssertProductionTriggerComplete(state, triggerId);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ProductionPurpleCompletesRealAttackFromOutsideToFront(
            bool fullFront)
        {
            EvaRedDeckDefinition deck = LoadProductionTriggerDeck();
            MatchState state = CreateColorAttackMatch(deck, PurpleColor);
            PlayerMatchState defender = state.Player(1);
            defender.Outside.Add(new CardState("production-purple-candidate",
                deck.Catalog[PurpleCharacter], defender.Id, CardZone.Outside));
            defender.Removed.Add(new CardState("production-purple-removed",
                deck.Catalog[PurpleCharacter], defender.Id, CardZone.Removed));
            defender.Outside.Add(new CardState("production-purple-wrong-color",
                deck.Catalog["UA44BT/EVA-1-069C"], defender.Id,
                CardZone.Outside));
            if (fullFront)
            {
                for (int index = 0; index < 4; index++)
                {
                    AddProductionLineCard(defender, deck,
                        "UA44BT/EVA-1-069C", CardZone.FrontLine);
                    defender.FrontLine.Last().Orientation = CardOrientation.Rested;
                }
            }
            int apBefore = defender.AvailableActionPoints;
            string replacementId = fullFront
                ? defender.FrontLine[0].TopInstanceId : null;

            EffectSessionSnapshot choice = OpenProductionColorTrigger(state);
            Assert.That(choice.RuleId, Is.EqualTo("system.trigger.color.purple"));
            Assert.That(choice.Candidates.Select(candidate => candidate.DefinitionId),
                Is.EqualTo(new[] { PurpleCharacter }));
            Assert.That(choice.SourceInstanceId, Is.EqualTo("production-color-life"));
            Assert.That(state.Player(1).RevealedLife.Single().DefinitionId,
                Is.EqualTo(PurpleColor),
                "The Trigger source remains revealed, outside its own candidate pool.");
            CommandResult played = ProcessAs(state, new PlayerId(1),
                "production-purple-play", new ChooseCardsCommand(choice.Id,
                    new[] { choice.Candidates.Single().Token }));
            Assert.That(played.Accepted, Is.True, played.Reason.ToString());
            if (fullFront)
            {
                EffectSessionSnapshot replacement = PlayerSnapshotBuilder.Build(
                    state, new PlayerId(1)).PendingEffectSession;
                Assert.That(replacement.RuleId,
                    Is.EqualTo("system.trigger.color.replace.front"));
                Assert.That(state.Player(1).RevealedLife.Single().DefinitionId,
                    Is.EqualTo(PurpleColor));
                CommandResult replaced = ProcessAs(state, new PlayerId(1),
                    "production-purple-replace", new ChooseCardsCommand(
                        replacement.Id, new[] { replacement.Candidates[0].Token }));
                Assert.That(replaced.Accepted, Is.True, replaced.Reason.ToString());
            }

            defender = state.Player(1);
            CardState deployed = defender.FrontLine.Single(card =>
                card.DefinitionId == PurpleCharacter);
            Assert.That(deployed.TopInstanceId,
                Is.EqualTo("production-purple-candidate"));
            Assert.That(deployed.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(deployed.Slot, Is.Zero);
            Assert.That(defender.FrontLine, Has.Count.EqualTo(fullFront ? 4 : 1));
            Assert.That(defender.EnergyLine, Is.Empty);
            Assert.That(defender.AvailableActionPoints, Is.EqualTo(apBefore));
            Assert.That(defender.Removed.Select(card => card.TopInstanceId),
                Is.EquivalentTo(fullFront
                    ? new[] { "production-purple-removed", replacementId }
                    : new[] { "production-purple-removed" }));
            Assert.That(defender.Outside.Select(card => card.TopInstanceId),
                Is.EquivalentTo(new[]
                {
                    "production-purple-wrong-color", "production-color-life"
                }));
            AssertProductionTriggerComplete(state, PurpleColor);
        }

        private EvaRedDeckDefinition LoadProductionTriggerDeck()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            return new EvaRedDeckDefinition(deck.CardIds,
                UACardCatalogAdapter.Adapt(
                    databaseObject.GetComponent<UACardDatabase>(),
                    deck.CardIds.Concat(new[]
                    {
                        YellowColor, PurpleColor, RedColor, PurpleCharacter
                    })), deck.Sha256);
        }

        private static MatchState CreateColorAttackMatch(
            EvaRedDeckDefinition deck, string triggerId)
        {
            MatchState state = CreateMainPhaseMatch(deck);
            ClearZones(state.Player(0));
            ClearZones(state.Player(1));
            SetMatchProperty(state, nameof(MatchState.Phase),
                FYP.UA.MatchCore.UAPhase.Attack);
            AddProductionLineCard(state.Player(0), deck, RedColor,
                CardZone.FrontLine);
            PlayerMatchState defender = state.Player(1);
            defender.Life.Add(new CardState("production-color-life",
                deck.Catalog[triggerId], defender.Id, CardZone.Life));
            defender.Life.Add(new CardState("production-color-unselected-life",
                deck.Catalog["UA44BT/EVA-1-069C"], defender.Id, CardZone.Life));
            return state;
        }

        private static void ReserveProductionLifeAndBeginBlock(
            MatchState state, string actionPrefix)
        {
            EffectSessionSnapshot life = PlayerSnapshotBuilder.Build(state,
                new PlayerId(0)).PendingEffectSession;
            CommandResult reserved = ProcessAs(state, new PlayerId(0),
                actionPrefix + "-reserve", new SelectLifeCardsCommand(life.Id,
                    new[] { life.Candidates[0].Token }));
            Assert.That(reserved.Accepted, Is.True, reserved.Reason.ToString());
            CommandResult beginBlock = ProcessAs(state, new PlayerId(1),
                actionPrefix + "-begin-block", new BeginBlockSelectionCommand());
            Assert.That(beginBlock.Accepted, Is.True, beginBlock.Reason.ToString());
        }

        private static EffectSessionSnapshot OpenProductionColorTrigger(
            MatchState state)
        {
            CommandResult attack = ProcessAs(state, new PlayerId(0),
                "production-color-attack", new DeclareAttackCommand(
                    state.Player(0).FrontLine[0].TopInstanceId));
            Assert.That(attack.Accepted, Is.True, attack.Reason.ToString());
            EffectSessionSnapshot life = PlayerSnapshotBuilder.Build(state,
                new PlayerId(0)).PendingEffectSession;
            Assert.That(life.Candidates.All(candidate =>
                string.IsNullOrEmpty(candidate.DefinitionId)), Is.True);
            CommandResult selected = ProcessAs(state, new PlayerId(0),
                "production-color-select-life", new SelectLifeCardsCommand(
                    life.Id, new[] { life.Candidates[0].Token }));
            Assert.That(selected.Accepted, Is.True, selected.Reason.ToString());
            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
            {
                Assert.That(ProcessAs(state, new PlayerId(1),
                    "production-color-pass-block", new PassBlockCommand())
                    .Accepted, Is.True);
            }
            Assert.That(state.PendingAttack.BlockerInstanceId, Is.Null);
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.Player(1).RevealedLife.Single().TopInstanceId,
                Is.EqualTo("production-color-life"));
            EffectSessionSnapshot choice = PlayerSnapshotBuilder.Build(state,
                new PlayerId(1)).PendingEffectSession;
            Assert.That(choice.RuleId,
                Is.EqualTo("system.life-card.choose"));
            CommandResult chosen = ProcessAs(state, new PlayerId(1),
                "production-color-choose", new ChooseCardsCommand(
                    choice.Id, new[] { choice.Candidates.Single().Token }));
            Assert.That(chosen.Accepted, Is.True, chosen.Reason.ToString());
            Assert.That(state.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.EqualTo("production-color-life"));
            EffectSessionSnapshot activation = PlayerSnapshotBuilder.Build(state,
                new PlayerId(1)).PendingEffectSession;
            Assert.That(activation.RuleId,
                Is.EqualTo("system.life-trigger.confirm-activation"));
            CommandResult activated = ProcessAs(state, new PlayerId(1),
                "production-color-activate", new ChooseOptionCommand(
                    activation.Id, activation.Candidates.Single().Token));
            Assert.That(activated.Accepted, Is.True, activated.Reason.ToString());
            return PlayerSnapshotBuilder.Build(state, new PlayerId(1))
                .PendingEffectSession;
        }

        private static void AssertProductionTriggerComplete(
            MatchState state, string triggerId)
        {
            Assert.That(state.Player(1).Outside.Single(card =>
                card.TopInstanceId == "production-color-life").DefinitionId,
                Is.EqualTo(triggerId));
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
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
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            return state;
        }

        private static CommandResult Process(
            MatchState state,
            string actionId,
            MatchCommand command)
        {
            return ProcessAs(state, state.ActivePlayer, actionId, command);
        }

        private static CommandResult ProcessAs(
            MatchState state,
            PlayerId actor,
            string actionId,
            MatchCommand command)
        {
            return new MatchCommandProcessor().Process(
                state,
                actor,
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        private static void SetMatchProperty(
            MatchState state,
            string propertyName,
            object value)
        {
            typeof(MatchState).GetProperty(propertyName).SetValue(state, value);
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

        private static CardState AddProductionRaidStack(
            PlayerMatchState player,
            EvaRedDeckDefinition deck,
            string baseCardId,
            string raidCardId)
        {
            int index = player.FrontLine.Count + player.EnergyLine.Count;
            var stack = new CardState("production-raid-base-" +
                player.Id.Value + "-" + index,
                deck.Catalog[baseCardId], player.Id, CardZone.FrontLine)
            {
                Slot = player.FrontLine.Count
            };
            var raid = new CardState("production-raid-top-" +
                player.Id.Value + "-" + index,
                deck.Catalog[raidCardId], player.Id, CardZone.Hand);
            typeof(CardState).GetMethod("AddRaidLayer",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(
                    stack, new object[] { raid });
            player.FrontLine.Add(stack);
            return stack;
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

        private static bool HasKeyword(
            EvaRedRuleRegistry rules,
            CardState card,
            Keyword keyword)
        {
            return (bool)typeof(EvaRedRuleRegistry).GetMethod("HasKeyword",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(rules,
                new object[] { card, keyword });
        }

        private static int CurrentImpactDamage(
            EvaRedRuleRegistry rules,
            MatchState state,
            CardState card)
        {
            return (int)typeof(EvaRedRuleRegistry).GetMethod(
                "CurrentImpactDamage",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(rules,
                new object[] { state, card });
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
