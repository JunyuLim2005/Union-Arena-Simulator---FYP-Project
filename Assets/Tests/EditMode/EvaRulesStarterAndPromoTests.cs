using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EvaRulesStarterAndPromoTests
    {
        private const string Eva069 = "UA44BT/EVA-1-069C";
        private const string Eva102 = "UA44ST/EVA-1-102R";
        private const string Eva105 = "UA44ST/EVA-1-105SR";
        private const string Eva070Promo = "UAPR/EVA-1-070U";
        private const string Eva070Bt = "UA44BT/EVA-1-070U";
        private const string Eva079Promo = "UAPR/EVA-1-079UR";
        private const string Rei = "\u7DBE\u6CE2 \u30EC\u30A4";
        private const string Shinji = "\u7887 \u30B7\u30F3\u30B8";

        [Test]
        public void RegistryCoversEveryExactEvaRedDeckCardId()
        {
            EvaRedRuleRegistry registry = EvaRedRuleRegistry.Create();
            string[] distinct = EvaRedFixture.CreateDeck().CardIds
                .Distinct(StringComparer.Ordinal).ToArray();

            Assert.That(distinct.Where(id => !registry.HasCoverage(id)),
                Is.Empty);
            Assert.That(registry.CardIds, Has.Count.EqualTo(14));
            Assert.That(registry.TryGetRule(Eva105, out EvaRedCardRule eva105),
                Is.True);
            Assert.That(registry.TryGetRule(
                "UA44ST/EVA-1-105", out EvaRedCardRule eva105Variant),
                Is.True);
            Assert.That(eva105Variant, Is.SameAs(eva105));
            Assert.That(registry.TryGetRule(
                Eva079Promo, out EvaRedCardRule eva079), Is.True);
            Assert.That(registry.TryGetRule(
                "UAPR/EVA-1-079SR", out EvaRedCardRule eva079Variant),
                Is.True);
            Assert.That(eva079Variant, Is.SameAs(eva079));
        }

        [Test]
        public void RegistryUsesExactRuleThenCanonicalReprintFallback()
        {
            EvaRedRuleRegistry registry = EvaRedRuleRegistry.Create();

            Assert.That(registry.TryGetRule(
                Eva070Promo, out EvaRedCardRule exact), Is.True);
            Assert.That(registry.TryGetRule(
                Eva070Bt, out EvaRedCardRule reprint), Is.True);
            Assert.That(reprint, Is.SameAs(exact));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("EVA-1-070U")]
        [TestCase("UA44BT/EVA-1-070U/extra")]
        public void RegistryRejectsMalformedLookupWithoutLeakingFormatError(
            string cardId)
        {
            Assert.That(EvaRedRuleRegistry.Create().TryGetRule(
                cardId, out EvaRedCardRule rule), Is.False);
            Assert.That(rule, Is.Null);
        }

        [Test]
        public void RegistryPreservesActionPointNumberInCanonicalFallback()
        {
            var rule = new ProbeRule("UA19BT/HIQ-1-AP01");
            var registry = new EvaRedRuleRegistry(new[] { rule });

            Assert.That(registry.TryGetRule(
                "UAPR/HIQ-1-AP01", out EvaRedCardRule found), Is.True);
            Assert.That(found, Is.SameAs(rule));
        }

        [Test]
        public void RegistryRejectsCanonicalRuleCollisionWithBothCardIds()
        {
            const string first = "UAPR/EVA-1-070U";
            const string second = "UA44BT/EVA-1-070U";

            ArgumentException exception = Assert.Throws<ArgumentException>(() =>
                new EvaRedRuleRegistry(new EvaRedCardRule[]
                {
                    new ProbeRule(first),
                    new ProbeRule(second)
                }));

            Assert.That(exception.Message, Does.Contain("EVA-1-070"));
            Assert.That(exception.Message, Does.Contain(first));
            Assert.That(exception.Message, Does.Contain(second));
        }

        [Test]
        public void FutureMixedProbeKeepsOrdinaryOnPlayedWhileGatingRaidOnlyBp()
        {
            MatchState state = CreateMainState();
            var rule = new FutureMixedAbilityProbeRule();
            var registry = new EvaRedRuleRegistry(new[] { rule });
            CardState source = Synthetic("future-mixed-probe", "probe", 1000);

            Assert.That(source.RaidAbilitiesEnabled, Is.False);
            Assert.That(rule.RaidRequiredAbilities,
                Is.EqualTo(EvaAbilityKind.Bp));
            Assert.That(registry.OnPlayed(state, new PlayerId(0), source)
                .Accepted, Is.True);
            Assert.That(rule.OnPlayedCount, Is.EqualTo(1));
            Assert.That(registry.CurrentBp(state, source), Is.EqualTo(1000));
            Assert.That(rule.BpAdjustmentCount, Is.Zero);
        }

        [Test]
        public void Eva102KeepsAnyNumberOfTopTwoInChosenOrderAndOutsidesRest()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            CardState source = AddHand(player, Eva102);
            CardState below = AddDeckTop(player, Synthetic(
                "below", "below", 1000));
            CardState second = AddDeckTop(player, Synthetic(
                "second", "second", 1000));
            CardState first = AddDeckTop(player, Synthetic(
                "first", "first", 1000));

            Assert.That(Process(state, 0, "102-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId, Is.EqualTo("eva.102.on-play.top-two"));
            Assert.That(choose.MaximumSelections, Is.EqualTo(2));
            Assert.That(new EffectSessionEngine().CreateView(
                state, new PlayerId(1)), Is.Null);

            Assert.That(Process(state, 0, "102-keep",
                new ChooseCardsCommand(choose.Id, new[]
                {
                    choose.TokenFor(first.TopInstanceId),
                    choose.TokenFor(second.TopInstanceId)
                })).Accepted, Is.True);
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(order.ChoiceKind, Is.EqualTo(
                EffectChoiceKind.OrderCards));
            CommandResult ordered = Process(state, 0, "102-order",
                new OrderCardsCommand(order.Id, new[]
                {
                    order.TokenFor(second.TopInstanceId),
                    order.TokenFor(first.TopInstanceId)
                }));
            Assert.That(ordered.Accepted, Is.True);
            MatchEvent animation = ordered.Events.SingleOrDefault(item =>
                item.EventType.ToString() == "CardsReturnedToDeck");
            Assert.That(animation, Is.Not.Null,
                "Top ordering must describe the return without identities.");
            Assert.That(animation.Payload,
                Is.EqualTo("owner=0;items=EffectSelection:1:Top:0,EffectSelection:0:Top:1"));
            Assert.That(order.CandidateTokens.All(token =>
                !animation.Payload.Contains(token, StringComparison.Ordinal)), Is.True);
            Assert.That(animation.Payload, Does.Not.Contain(first.TopInstanceId));
            Assert.That(animation.Payload, Does.Not.Contain(second.DefinitionId));
            Assert.That(ordered.Events.Select(item => item.EventIndex),
                Is.EqualTo(Enumerable.Range(0, ordered.Events.Count)));

            CollectionAssert.AreEqual(new[]
            {
                second.TopInstanceId, first.TopInstanceId,
                below.TopInstanceId
            }, player.Deck.Select(card => card.TopInstanceId));
            Assert.That(player.Outside, Is.Empty);
        }

        [Test]
        public void Eva102CanKeepNoneAndActiveTriggerUsesPrintedBehavior()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            CardState source = AddHand(player, Eva102);
            CardState second = AddDeckTop(player,
                Synthetic("102-none-second", "second", 1000));
            CardState first = AddDeckTop(player,
                Synthetic("102-none-first", "first", 1000));

            Assert.That(Process(state, 0, "102-none-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, 0, "102-none",
                new ChooseCardsCommand(choose.Id, Array.Empty<string>()))
                .Accepted, Is.True);

            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Deck, Is.Empty);
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Is.EquivalentTo(new[]
                {
                    first.TopInstanceId, second.TopInstanceId
                }));

            Assert.That(EvaRedRuleRegistry.Create().TryGetRule(
                Eva102, out EvaRedCardRule rule), Is.True);
            Assert.That(rule.TriggerMode,
                Is.EqualTo(EvaRedTriggerMode.ActiveFriendlyCharacter));
        }

        [Test]
        public void Eva070PromoOutsidesAtMostOneThenOrdersAllRemainingTopCards()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 1);
            CardState source = AddHand(player, Eva070Promo);
            CardState third = AddDeckTop(player,
                Synthetic("070-third", "third", 1000));
            CardState second = AddDeckTop(player,
                Synthetic("070-second", "second", 1000));
            CardState first = AddDeckTop(player,
                Synthetic("070-first", "first", 1000));

            Assert.That(Process(state, 0, "070-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.MaximumSelections, Is.EqualTo(1));
            Assert.That(Process(state, 0, "070-outside",
                new ChooseCardsCommand(choose.Id, new[]
                {
                    choose.TokenFor(second.TopInstanceId)
                })).Accepted, Is.True);
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(Process(state, 0, "070-order",
                new OrderCardsCommand(order.Id, new[]
                {
                    order.TokenFor(third.TopInstanceId),
                    order.TokenFor(first.TopInstanceId)
                })).Accepted, Is.True);

            CollectionAssert.AreEqual(new[]
            {
                third.TopInstanceId, first.TopInstanceId
            }, player.Deck.Select(card => card.TopInstanceId));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain(second.TopInstanceId));
            Assert.That(EvaRedRuleRegistry.Create().TryGetRule(
                Eva070Promo, out EvaRedCardRule rule), Is.True);
            Assert.That(rule.TriggerMode, Is.EqualTo(EvaRedTriggerMode.Draw));
        }

        [TestCase(Eva070Promo)]
        [TestCase(Eva070Bt)]
        public void Eva070ReprintsOpenSameOnPlaySessionAndKeepPrintedCardId(
            string cardId)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 1);
            CardDefinition promo = EvaRedFixture.CreateDeck().Catalog[Eva070Promo];
            CardDefinition definition = cardId == Eva070Promo
                ? promo
                : WithCardId(promo, cardId);
            var source = new CardState(
                "070-reprint-" + cardId,
                definition,
                player.Id,
                CardZone.Hand);
            player.Hand.Add(source);
            AddDeckTop(player, Synthetic("070-reprint-third", "third", 1000));
            AddDeckTop(player, Synthetic("070-reprint-second", "second", 1000));
            AddDeckTop(player, Synthetic("070-reprint-first", "first", 1000));

            Assert.That(Process(state, 0, "070-reprint-play-" + cardId,
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.070promo.on-play.top-three"));
            Assert.That(player.EnergyLine.Single(card =>
                    card.TopInstanceId == source.TopInstanceId)
                .TopDefinition.CardId, Is.EqualTo(cardId));
        }

        [Test]
        public void NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities()
        {
            MatchState state = CreateMainState();
            CardState eva105 = AddStandaloneToFront(state.Player(0),
                "normal-105", PrintedRaidDefinition(Eva105,
                    Keyword.DoubleBlock));
            CardState eva079 = AddStandaloneToFront(state.Player(0),
                "normal-079", PrintedRaidDefinition(Eva079Promo,
                    Keyword.Impact, 3));
            CardState eva080 = AddStandaloneToFront(state.Player(0),
                "normal-080", "UA44BT/EVA-1-080SR★");
            AddDeckTop(state.Player(0), Synthetic("normal-105-draw-one",
                "draw one", 1000));
            AddDeckTop(state.Player(0), Synthetic("normal-105-draw-two",
                "draw two", 1000));
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, eva079),
                Is.EqualTo(eva079.TopDefinition.BP));
            Attach(eva079, NewCard("normal-079-attachment", Eva069,
                state.Player(0).Id, CardZone.Outside));
            AddOutside(state.Player(0), NewCard("normal-079-rei", Eva069,
                state.Player(0).Id, CardZone.Outside));

            Assert.That(eva105.RaidAbilitiesEnabled, Is.False);
            Assert.That(eva105.TopDefinition.HasKeyword(
                Keyword.DoubleBlock), Is.True,
                "the parsed definition keeps the printed RAID keyword");
            Assert.That(EvaRedRuleRegistry.Shared.HasKeyword(
                eva105, Keyword.DoubleBlock), Is.False);
            Assert.That(eva079.TopDefinition.HasKeyword(Keyword.Impact),
                Is.True,
                "the parsed definition keeps the printed Impact keyword");
            Assert.That(EvaRedRuleRegistry.Shared.CurrentImpactDamage(
                state, eva079), Is.Zero);
            Assert.That(EvaRedRuleRegistry.Shared.FindAttackEndSources(
                state, AttackFor(eva079)), Is.Empty);
            Assert.That(EvaRedRuleRegistry.Shared.ActivateMain(
                state, state.Player(0).Id, eva080.TopInstanceId).Accepted,
                Is.False);

            UAAttackEngine.Sideline(state, eva105,
                EvaRedRuleRegistry.Shared);

            Assert.That(state.Player(0).Hand, Is.Empty,
                "a normally played EVA-105 must not draw cards when sidelined");
            Assert.That(EvaRedRuleRegistry.Shared.OnPlayed(
                state, state.Player(0).Id, eva079).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null,
                "a normally played EVA-079 must not open its attachment session");
        }

        [Test]
        public void RaidStateAuthorizesQueuedEva105SidelinedEffectAtEventTime()
        {
            MatchState state = CreateMainState();
            CardState raided105 = AddRaidStackToFront(state.Player(0),
                "rei-body", "raid-105", Eva105);
            AddDeckTop(state.Player(0), Synthetic("raid-105-draw-one",
                "draw one", 1000));
            AddDeckTop(state.Player(0), Synthetic("raid-105-draw-two",
                "draw two", 1000));
            OpenBlockingEffectSession(state);

            UAAttackEngine.Sideline(state, raided105,
                EvaRedRuleRegistry.Shared);

            Assert.That(state.PendingSidelinedEffectInstanceIds,
                Is.EqualTo(new[] { "raid-105" }));
            Assert.That(state.Player(0).Outside.Single(card =>
                    card.TopInstanceId == "raid-105").RaidAbilitiesEnabled,
                Is.False, "the queued card is now an independent top card");

            CompleteBlockingEffectAndResolve(state);

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.105.when-sidelined.discard"));
        }

        [Test]
        public void Eva105HasRaidTriggerAndDoubleBlocksExactlyTwicePerTurn()
        {
            MatchState state = CreateAttackState();
            CardState first = AddFront(state.Player(0),
                Synthetic("105-attacker-one", "attacker", 1000));
            CardState second = AddFront(state.Player(0),
                Synthetic("105-attacker-two", "attacker", 1000));
            CardState blocker = AddRaidStackToFront(state.Player(1),
                "105-blocker-base", "105-blocker", Eva105);

            OpenBlockerSelection(state, first, "105-one");
            Assert.That(Process(state, 1, "105-block-one",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Active));

            OpenBlockerSelection(state, second, "105-two");
            Assert.That(Process(state, 1, "105-block-two",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));

            Assert.That(EvaRedRuleRegistry.Create().TryGetRule(
                Eva105, out EvaRedCardRule rule), Is.True);
            Assert.That(rule.TriggerMode, Is.EqualTo(EvaRedTriggerMode.Raid));
        }

        [Test]
        public void Eva105WhenSidelinedDrawsTwoThenMayDiscardAndPlayLowCostRedReiRested()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState defender = state.Player(1);
            CardState drawnOne = AddDeckTop(defender,
                SyntheticOwned("105-draw-one", "draw one", defender.Id));
            CardState drawnTwo = AddDeckTop(defender,
                SyntheticOwned("105-draw-two", "draw two", defender.Id));
            CardState eligible = AddOutside(defender, NewCard(
                "105-rei", Eva069, defender.Id, CardZone.Outside));
            CardState blocker = AddRaidStackToFront(defender,
                "105-retired-base", "105-retired", Eva105);
            CardState attacker = AddFront(state.Player(0),
                Synthetic("105-big", "big", 6000));

            OpenBlockerSelection(state, attacker, "105-death");
            Assert.That(Process(state, 1, "105-death-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(defender.Hand.Select(card => card.TopInstanceId),
                Is.EquivalentTo(new[]
                {
                    drawnOne.TopInstanceId, drawnTwo.TopInstanceId
                }));
            EffectSessionState discard = state.PendingEffectSession;
            Assert.That(discard.RuleId,
                Is.EqualTo("eva.105.when-sidelined.discard"));
            Assert.That(Process(state, 1, "105-discard",
                new ChooseCardsCommand(discard.Id, new[]
                {
                    discard.TokenFor(drawnOne.TopInstanceId)
                })).Accepted, Is.True);

            EffectSessionState deploy = state.PendingEffectSession;
            Assert.That(deploy.RuleId,
                Is.EqualTo("eva.105.when-sidelined.deploy"));
            Assert.That(deploy.CandidateInstanceIds,
                Does.Contain(eligible.TopInstanceId));
            Assert.That(Process(state, 1, "105-deploy",
                new ChooseCardsCommand(deploy.Id, new[]
                {
                    deploy.TokenFor(eligible.TopInstanceId)
                })).Accepted, Is.True);
            EffectSessionState line = state.PendingEffectSession;
            Assert.That(ResolveOption(state, 1, "105-line", "front")
                .Accepted, Is.True);

            CardState played = defender.FrontLine.Single(card =>
                card.TopInstanceId == eligible.TopInstanceId);
            Assert.That(played.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(defender.Outside.Select(card => card.TopInstanceId),
                Does.Contain(drawnOne.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        public void Eva105DecliningDiscardDoesNotOfferOutsideDeployment()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddDeckTop(player, Synthetic("105-decline-one", "one", 1000));
            AddDeckTop(player, Synthetic("105-decline-two", "two", 1000));
            CardState source = AddRaidStackToFront(player,
                "105-decline-base", "105-decline", Eva105);

            UAAttackEngine.Sideline(state, source);
            EffectSessionState discard = state.PendingEffectSession;
            Assert.That(Process(state, 0, "105-decline-command",
                new ChooseCardsCommand(discard.Id, Array.Empty<string>()))
                .Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void Eva105DeploymentInvokesThePlayedReisPrintedOnPlayAbility()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            for (int index = 0; index < 5; index++)
            {
                AddDeckTop(player, Synthetic(
                    "105-on-play-deck-" + index, "deck", 1000));
            }
            CardState promo = AddOutside(player, NewCard(
                "105-on-play-promo", Eva070Promo,
                player.Id, CardZone.Outside));
            CardState source = AddRaidStackToFront(player,
                "105-on-play-source-base", "105-on-play-source", Eva105);

            UAAttackEngine.Sideline(state, source);
            EffectSessionState discard = state.PendingEffectSession;
            Assert.That(Process(state, 0, "105-on-play-discard",
                new ChooseCardsCommand(discard.Id, new[]
                {
                    discard.CandidateTokens[0]
                })).Accepted, Is.True);
            EffectSessionState deploy = state.PendingEffectSession;
            Assert.That(Process(state, 0, "105-on-play-deploy",
                new ChooseCardsCommand(deploy.Id, new[]
                {
                    deploy.TokenFor(promo.TopInstanceId)
                })).Accepted, Is.True);
            Assert.That(ResolveOption(state, 0,
                "105-on-play-line", "front").Accepted, Is.True);

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.070promo.on-play.top-three"));
            Assert.That(player.FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
        }

        [Test]
        public void Eva105SidelinedDuringAnotherEffectWaitsUntilThatEffectCompletes()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            PlayerMatchState opponent = state.Player(1);
            AddEnergy(player, 6);
            AddFront(player, Synthetic("105-chain-shinji", Shinji, 1000));
            AddOutside(player, NewCard(
                "105-chain-rei", Eva069, player.Id, CardZone.Outside));
            CardState eventCard = AddHand(player, "UA44BT/EVA-1-094C");
            CardState target = AddRaidStackToFront(opponent,
                "105-chain-target-base", "105-chain-target", Eva105);
            AddDeckTop(opponent, SyntheticOwned(
                "105-chain-draw-one", "draw one", opponent.Id));
            AddDeckTop(opponent, SyntheticOwned(
                "105-chain-draw-two", "draw two", opponent.Id));

            Assert.That(Process(state, 0, "105-chain-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState retire = state.PendingEffectSession;
            Assert.That(Process(state, 0, "105-chain-retire",
                new ChooseCardsCommand(retire.Id, new[]
                {
                    retire.TokenFor(target.TopInstanceId)
                })).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.094.attach"),
                "the resolving event finishes before the sidelined ability");

            MatchState clone = state.DeepClone();
            EffectSessionState attach = clone.PendingEffectSession;
            Assert.That(Process(clone, 0, "105-chain-finish-094",
                new CancelOptionalChoiceCommand(attach.Id)).Accepted,
                Is.True);
            Assert.That(clone.PendingEffectSession.RuleId,
                Is.EqualTo("eva.105.when-sidelined.discard"));
            Assert.That(clone.Player(1).Hand, Has.Count.EqualTo(2));
            MatchStateInvariantValidator.AssertValid(clone);
        }

        [Test]
        public void Eva105SidelinedByImpactWaitsForDamageAndTriggersToFinish()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState defender = state.Player(1);
            AddDeckTop(defender, SyntheticOwned(
                "105-impact-draw-one", "one", defender.Id));
            AddDeckTop(defender, SyntheticOwned(
                "105-impact-draw-two", "two", defender.Id));
            AddLife(defender, 2);
            CardState blocker = AddRaidStackToFront(defender,
                "105-impact-blocker-base", "105-impact-blocker", Eva105);
            CardState attacker = AddFront(state.Player(0),
                ImpactCharacter("105-impact-attacker", new PlayerId(0),
                    6000, 1));

            OpenBlockerSelection(state, attacker, "105-impact");
            Assert.That(Process(state, 1, "105-impact-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId),
                "Impact equality reveals the reservation before queued Sidelined effects");
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(defender.Hand, Is.Empty,
                "Eva105 must wait for the revealed life card to be confirmed");
            ConfirmDamagedLife(state, "105-impact-life");
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.105.when-sidelined.discard"));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(defender.Hand, Has.Count.EqualTo(2));
        }

        [Test]
        public void SidelinedEffectCompletesBeforeEva079AttackEndEffect()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState attacking = state.Player(0);
            PlayerMatchState defending = state.Player(1);
            CardState attacker = AddRaidStackToFront(attacking,
                "079-sequence-base", "079-sequence", Eva079Promo);
            Attach(attacker, NewCard("079-sequence-hidden", Eva069,
                attacking.Id, CardZone.Outside));
            CardState blocker = AddRaidStackToFront(defending,
                "105-sequence-base", "105-sequence", Eva105);
            AddDeckTop(defending, SyntheticOwned(
                "105-sequence-draw-one", "one", defending.Id));
            AddDeckTop(defending, SyntheticOwned(
                "105-sequence-draw-two", "two", defending.Id));

            OpenBlockerSelection(state, attacker, "sequence");
            Assert.That(Process(state, 1, "sequence-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.105.when-sidelined.discard"));
            EffectSessionState discard = state.PendingEffectSession;
            Assert.That(Process(state, 1, "sequence-decline",
                new ChooseCardsCommand(discard.Id, Array.Empty<string>()))
                .Accepted, Is.True);

            ConfirmAttackEndActivation(state, "sequence-confirm");

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.079.attack-end.return"));
        }

        [Test]
        public void Eva079RaidAttachesAtMostOneRedReiPerRequiredEnergy()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 7);
            CardState baseCard = AddFront(player,
                Synthetic("079-base", Shinji, 1000));
            CardState raid = AddHand(player, Eva079Promo);
            CardState zero = AddOutside(player, NewCard(
                "079-rei-zero", Eva069, player.Id, CardZone.Outside));
            CardState one = AddOutside(player, NewCard(
                "079-rei-one", Eva070Promo, player.Id, CardZone.Outside));
            CardState duplicateOne = AddOutside(player, NewCard(
                "079-rei-one-duplicate", Eva070Promo, player.Id,
                CardZone.Outside));

            Assert.That(Process(state, 0, "079-raid",
                new RaidCommand(raid.TopInstanceId,
                    baseCard.TopInstanceId)).Accepted, Is.True);
            EffectSessionState attach = state.PendingEffectSession;
            Assert.That(attach.RuleId, Is.EqualTo("eva.079.on-play.attach"));
            Assert.That(new EffectSessionEngine().CreateView(
                state, new PlayerId(1)), Is.Null);

            string before = CanonicalStateWriter.Write(state);
            CommandResult duplicate = Process(state, 0, "079-duplicate",
                new ChooseCardsCommand(attach.Id, new[]
                {
                    attach.TokenFor(one.TopInstanceId),
                    attach.TokenFor(duplicateOne.TopInstanceId)
                }));
            Assert.That(duplicate.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(Process(state, 0, "079-distinct",
                new ChooseCardsCommand(attach.Id, new[]
                {
                    attach.TokenFor(zero.TopInstanceId),
                    attach.TokenFor(one.TopInstanceId)
                })).Accepted, Is.True);
            CardState host = player.FrontLine.Single(card =>
                card.TopInstanceId == raid.TopInstanceId);
            Assert.That(host.FaceDownCards.Select(layer => layer.InstanceId),
                Is.EquivalentTo(new[]
                {
                    zero.TopInstanceId, one.TopInstanceId
                }));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain(duplicateOne.TopInstanceId));
        }

        [Test]
        public void Eva079WithNoUnderCardsGetsOwnTurnBpAndImpactThreeOnly()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState attackerPlayer = state.Player(0);
            CardState attacker = AddRaidStackToFront(attackerPlayer,
                "079-dynamic-base", "079-dynamic", Eva079Promo);
            AddLife(state.Player(1), 4);
            CardState blocker = AddFront(state.Player(1),
                SyntheticOwned("079-9000", "blocker", new PlayerId(1),
                    9000));

            OpenBlockerSelection(state, attacker, "079-dynamic");
            Assert.That(Process(state, 1, "079-dynamic-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.Player(1).FrontLine, Is.Empty,
                "zero under-cards gives 10000 BP during its owner's turn");
            Assert.That(state.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(3), "winning battle applies Impact (3)");
            Assert.That(state.PendingEffectSession.RequiredSelectionCount,
                Is.EqualTo(2),
                "one reserved Life leaves two additional cards to select");
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Has.None.Matches<string>(id =>
                    state.PendingAttack.ReservedLifeInstanceIds.Contains(
                        id, StringComparer.Ordinal)));
        }

        [Test]
        public void Eva079OneUnderCardRemovesZeroCardBpAndImpactBonuses()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState attackerPlayer = state.Player(0);
            CardState attacker = AddRaidStackToFront(attackerPlayer,
                "079-no-bonus-base", "079-no-bonus", Eva079Promo);
            Attach(attacker, NewCard("079-hidden", Eva069,
                attackerPlayer.Id, CardZone.Outside));
            CardState blocker = AddFront(state.Player(1),
                SyntheticOwned("079-6000", "blocker", new PlayerId(1),
                    6000));

            OpenBlockerSelection(state, attacker, "079-no-bonus");
            Assert.That(Process(state, 1, "079-no-bonus-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.Player(1).FrontLine, Has.Count.EqualTo(1));
            ConfirmAttackEndActivation(state, "079-no-bonus-confirm");
            Assert.That(state.PendingEffectSession, Is.Not.Null,
                "attack-end attachment recovery is the only pending input");
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.079.attack-end.return"));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Eva079BlockingDoesNotOpenAttackEndActivation(int attachmentCount)
        {
            MatchState state = CreateAttackState();
            CardState attacker = AddFront(state.Player(0),
                Synthetic("079-block-opponent", "attacker", 1000));
            PlayerMatchState defender = state.Player(1);
            CardState blocker = AddRaidStackToFront(defender,
                "079-block-base", "079-blocker", Eva079Promo);
            for (int index = 0; index < attachmentCount; index++)
                Attach(blocker, NewCard("079-block-hidden-" + index,
                    Eva069, defender.Id, CardZone.Outside));

            OpenBlockerSelection(state, attacker, "079-block");
            Assert.That(Process(state, 1, "079-declare-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted, Is.True);

            CardState remainingBlocker = state.Player(1).FrontLine.Single(
                card => card.TopInstanceId == blocker.TopInstanceId);
            Assert.That(state.PendingEffectSession, Is.Null,
                "079's own-attack effect must not prompt after it blocks.");
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(remainingBlocker.FaceDownCards, Has.Count.EqualTo(attachmentCount));
        }

        [Test]
        public void Eva079DoesNotTriggerAfterAnotherFriendlyCharactersAttack()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddRaidStackToFront(player,
                "079-idle-base", "079-idle", Eva079Promo);
            Attach(source, NewCard("079-idle-hidden", Eva069,
                player.Id, CardZone.Outside));
            CardState attacker = AddFront(player,
                Synthetic("079-other-attacker", "attacker", 1000));
            CardState blocker = AddFront(state.Player(1),
                SyntheticOwned("079-other-blocker", "blocker", new PlayerId(1), 6000));

            OpenBlockerSelection(state, attacker, "079-other");
            Assert.That(Process(state, 1, "079-other-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted, Is.True);

            Assert.That(state.PendingEffectSession, Is.Null,
                "Only the attacking 079 may offer its own attack-end effect.");
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == source.TopInstanceId).FaceDownCards, Has.Count.EqualTo(1));
        }

        [TestCase(3, true)]
        [TestCase(4, false)]
        public void Eva079TriggerTargetProtectionStartsAtFourUnderCards(
            int attachmentCount,
            bool expectedCandidate)
        {
            MatchState state = CreateTriggerState();
            PlayerMatchState attacker = state.Player(0);
            CardState target = AddRaidStackToFront(attacker,
                "079-protected-base-" + attachmentCount,
                "079-protected-" + attachmentCount, Eva079Promo);
            for (int index = 0; index < attachmentCount; index++)
            {
                Attach(target, NewCard("079-protection-hidden-" + index,
                    Eva069, attacker.Id, CardZone.Outside));
            }
            AddFront(attacker, Synthetic(
                "079-other-" + attachmentCount, "other", 1000));

            CardState trigger = state.Player(1).RevealedLife.Single();
            ResolveTriggerOrder(state, trigger);
            EffectSessionState targetSession = state.PendingEffectSession;
            Assert.That(targetSession, Is.Not.Null);
            Assert.That(targetSession.CandidateInstanceIds.Contains(
                target.TopInstanceId), Is.EqualTo(expectedCandidate));
        }

        [Test]
        public void Eva079AttackEndReturnsUpToTwoOwnerVisibleCardsAndReactivatesOnlyForTwo()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState attackerPlayer = state.Player(0);
            CardState attacker = AddRaidStackToFront(attackerPlayer,
                "079-return-base", "079-return", Eva079Promo);
            CardState first = NewCard("079-return-one", Eva069,
                attackerPlayer.Id, CardZone.Outside);
            CardState second = NewCard("079-return-two", Eva070Promo,
                attackerPlayer.Id, CardZone.Outside);
            Attach(attacker, first);
            Attach(attacker, second);
            AddLife(state.Player(1), 2);

            Assert.That(Process(state, 0, "079-return-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState life = state.PendingEffectSession;
            Assert.That(Process(state, 0, "079-return-life",
                new SelectLifeCardsCommand(life.Id,
                    new[] { life.CandidateTokens[0] })).Accepted, Is.True);

            ConfirmDamagedLife(state, "079-return-life");
            ConfirmAttackEndActivation(state, "079-return-confirm");

            EffectSessionState recover = state.PendingEffectSession;
            Assert.That(recover.RuleId,
                Is.EqualTo("eva.079.attack-end.return"));
            EffectSessionView ownerView = new EffectSessionEngine()
                .CreateView(state, attackerPlayer.Id);
            Assert.That(ownerView.Candidates.Select(item => item.DefinitionId),
                Is.EquivalentTo(new[] { Eva069, Eva070Promo }));
            Assert.That(new EffectSessionEngine().CreateView(
                state, new PlayerId(1)), Is.Null);
            Assert.That(Process(state, 0, "079-return-two",
                new ChooseCardsCommand(recover.Id,
                    recover.CandidateTokens)).Accepted, Is.True);

            CardState current = attackerPlayer.FrontLine.Single();
            Assert.That(current.FaceDownCards, Is.Empty);
            Assert.That(attackerPlayer.Hand.Select(card =>
                card.TopInstanceId), Is.EquivalentTo(new[]
                {
                    first.TopInstanceId, second.TopInstanceId
                }));
            Assert.That(current.Orientation,
                Is.EqualTo(CardOrientation.Active));
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        public void Eva079OwnerCanReorderOnlyTheUnreturnedFaceDownCards()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState owner = state.Player(0);
            CardState attacker = AddRaidStackToFront(owner,
                "079-reorder-base", "079-reorder", Eva079Promo);
            CardState first = NewCard("079-reorder-first", Eva069,
                owner.Id, CardZone.Outside);
            CardState returned = NewCard("079-reorder-returned", Eva070Promo,
                owner.Id, CardZone.Outside);
            CardState third = NewCard("079-reorder-third", Eva102,
                owner.Id, CardZone.Outside);
            Attach(attacker, first);
            Attach(attacker, returned);
            Attach(attacker, third);
            AddLife(state.Player(1), 2);
            OpenAttackEndReturn(state, attacker);

            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, 0, "079-reorder-choose",
                new ChooseCardsCommand(choose.Id, new[]
                {
                    choose.TokenFor(returned.TopInstanceId)
                })).Accepted, Is.True);

            EffectSessionState order = state.PendingEffectSession;
            Assert.That(order, Is.Not.Null);
            Assert.That(order.ChoiceKind,
                Is.EqualTo(EffectChoiceKind.OrderCards));
            Assert.That(order.CandidateInstanceIds, Is.EquivalentTo(new[]
            {
                first.TopInstanceId, third.TopInstanceId
            }));
            EffectSessionView ownerView = new EffectSessionEngine()
                .CreateView(state, owner.Id);
            Assert.That(ownerView.Candidates.Select(item =>
                item.DefinitionId), Is.EquivalentTo(new[]
                {
                    Eva069, Eva102
                }));
            Assert.That(new EffectSessionEngine().CreateView(
                state, new PlayerId(1)), Is.Null);

            Assert.That(Process(state, 0, "079-reorder-submit",
                new OrderCardsCommand(order.Id, new[]
                {
                    order.TokenFor(third.TopInstanceId),
                    order.TokenFor(first.TopInstanceId)
                })).Accepted, Is.True);
            Assert.That(owner.FrontLine.Single().FaceDownCards.Select(
                layer => layer.InstanceId), Is.EqualTo(new[]
                {
                    third.TopInstanceId, first.TopInstanceId
                }));
            Assert.That(owner.Hand.Select(card => card.TopInstanceId),
                Does.Contain(returned.TopInstanceId));
            Assert.That(owner.FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested),
                "returning only one card does not reactivate 079");
        }

        [Test]
        public void Eva079PublicRevealContainsOnlyTheReturnedCards()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState owner = state.Player(0);
            CardState attacker = AddRaidStackToFront(owner,
                "079-public-base", "079-public", Eva079Promo);
            CardState hidden = NewCard("079-public-hidden", Eva069,
                owner.Id, CardZone.Outside);
            CardState returned = NewCard("079-public-returned", Eva070Promo,
                owner.Id, CardZone.Outside);
            Attach(attacker, hidden);
            Attach(attacker, returned);
            AddLife(state.Player(1), 2);
            OpenAttackEndReturn(state, attacker);

            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, 0, "079-public-choose",
                new ChooseCardsCommand(choose.Id, new[]
                {
                    choose.TokenFor(returned.TopInstanceId)
                })).Accepted, Is.True);
            EffectSessionState order = state.PendingEffectSession;
            CommandResult result = Process(state, 0, "079-public-order",
                new OrderCardsCommand(order.Id, order.CandidateTokens));

            Assert.That(result.Accepted, Is.True);
            MatchEvent reveal = result.Events.Single(item =>
                item.Payload.Contains(Eva070Promo));
            Assert.That(reveal.EventType,
                Is.EqualTo(MatchEventType.CardsRevealed));
            Assert.That(reveal.Payload, Does.Not.Contain(Eva069));
            Assert.That(reveal.Payload,
                Does.Not.Contain(hidden.TopInstanceId));
            Assert.That(reveal.Payload,
                Does.Not.Contain(returned.TopInstanceId));
            Assert.That(reveal.Payload,
                Does.Contain("audience=AllPlayers"));
            Assert.That(reveal.Payload,
                Does.Contain("lifetime=CurrentRevision"));

            System.Reflection.PropertyInfo property = typeof(MatchState)
                .GetProperty("PublicCardReveals");
            Assert.That(property, Is.Not.Null,
                "the public reveal must be authoritative match state");
            object last = ((IEnumerable)property.GetValue(state))
                .Cast<object>().Single();
            var definitions = (IReadOnlyList<string>)last.GetType()
                .GetProperty("DefinitionIds").GetValue(last);
            Assert.That(definitions, Is.EqualTo(new[] { Eva070Promo }));
        }

        [Test]
        public void Eva079RaidStackAndAttachmentsLeaveToOwnerOutsideTogether()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState host = AddFront(player, Synthetic(
                "079-leave-base", Shinji, 1000));
            CardState raid = NewCard("079-leave-raid", Eva079Promo,
                player.Id, CardZone.Hand);
            host.AddRaidLayer(raid);
            CardState hidden = NewCard("079-leave-hidden", Eva069,
                player.Id, CardZone.Outside);
            Attach(host, hidden);

            UAAttackEngine.Sideline(state, host);

            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Is.EquivalentTo(new[]
                {
                    host.InstanceId, raid.TopInstanceId,
                    hidden.TopInstanceId
                }));
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        public void QueuedSidelinedEffectMustReferenceARealPhysicalCard()
        {
            MatchState state = CreateMainState();
            state.QueueSidelinedEffect("missing-sidelined-source");

            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(state));
        }

        [Test]
        public void Eva079AttackEndEligibilityRequiresOwnAttackAndFaceDownAttachments()
        {
            EvaRedRuleRegistry registry = EvaRedRuleRegistry.Create();
            MatchState state = CreateAttackState();
            CardState attacker = AddFront(state.Player(0), Synthetic(
                "079-eligibility-attacker", "attacker", 1000));
            CardState eva079 = AddRaidStackToFront(state.Player(0),
                "079-eligibility-base", "079-eligibility-source",
                Eva079Promo);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), eva079.TopInstanceId);
            state.AttackStep = AttackStep.AttackEnd;

            Assert.That(registry.FindAttackEndSources(state,
                state.PendingAttack), Is.Empty);

            CardState attachment = NewCard("079-eligibility-attachment",
                Eva069, new PlayerId(0), CardZone.Outside);
            Attach(eva079, attachment);

            Assert.That(registry.FindAttackEndSources(state,
                    state.PendingAttack).Select(item => item.SourceInstanceId),
                Is.EqualTo(new[] { eva079.TopInstanceId }));

            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            Assert.That(registry.FindAttackEndSources(state,
                state.PendingAttack), Is.Empty);
        }

        [Test]
        public void PendingAttackEndQueueMustMatchTheEndedPendingAttack()
        {
            MatchState noAttack = CreateAttackState();
            CardState real = AddFront(noAttack.Player(0),
                Synthetic("attack-end-real", "real", 1000));
            noAttack.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState(
                        real.TopInstanceId, new PlayerId(0))
                });
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(noAttack));

            MatchState wrongStep = CreateAttackState();
            CardState attacker = AddFront(wrongStep.Player(0),
                Synthetic("attack-end-attacker", "attacker", 1000));
            wrongStep.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            wrongStep.AttackStep = AttackStep.AwaitingBlock;
            wrongStep.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState(
                        attacker.TopInstanceId, new PlayerId(0))
                });
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(wrongStep));

            MatchState mismatch = CreateAttackState();
            CardState expected = AddFront(mismatch.Player(0),
                Synthetic("attack-end-expected", "expected", 1000));
            CardState other = AddFront(mismatch.Player(0),
                Synthetic("attack-end-other", "other", 1000));
            mismatch.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), expected.TopInstanceId);
            mismatch.AttackStep = AttackStep.AttackEnd;
            mismatch.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(1),
                new PlayerId(0),
                new[]
                {
                    new AttackEndSourceState(
                        other.TopInstanceId, new PlayerId(1))
                });
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(mismatch));
        }

        [Test]
        public void InvalidAttackEndResidueRejectsWithoutStatePollution()
        {
            MatchState state = CreateAttackState();
            CardState attacker = AddFront(state.Player(0),
                Synthetic("attack-end-atomic", "attacker", 1000));
            AddLife(state.Player(1), 1);
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState(
                        attacker.TopInstanceId, new PlayerId(0))
                });
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, 0,
                "attack-end-invalid-command",
                new DeclareAttackCommand(attacker.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason,
                Is.EqualTo(RejectReason.InvalidState));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        private static MatchState CreateMainState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Clear(state.Player(0));
            Clear(state.Player(1));
            state.ActivePlayer = new PlayerId(0);
            state.Phase = UAPhase.Main;
            state.AttackStep = AttackStep.None;
            state.PendingDecision = null;
            state.PendingEffectSession = null;
            SetAp(state.Player(0), 3, 3);
            SetAp(state.Player(1), 3, 3);
            return state;
        }

        private static MatchState CreateAttackState()
        {
            MatchState state = CreateMainState();
            state.Phase = UAPhase.Attack;
            return state;
        }

        private static MatchState CreateTriggerState()
        {
            MatchState state = CreateAttackState();
            PlayerMatchState defender = state.Player(1);
            CardState trigger = NewCard("079-special-trigger",
                "UA44BT/EVA-1-094C", defender.Id,
                CardZone.RevealedLife);
            defender.RevealedLife.Add(trigger);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), "trigger-source");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(
                new PlayerId(0), new PlayerId(1),
                new[] { trigger.TopInstanceId });
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void OpenAttackEndReturn(
            MatchState state,
            CardState attacker)
        {
            Assert.That(Process(state, 0, "079-open-attack-" +
                attacker.TopInstanceId,
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState life = state.PendingEffectSession;
            Assert.That(Process(state, 0, "079-open-life-" +
                attacker.TopInstanceId,
                new SelectLifeCardsCommand(life.Id,
                    new[] { life.CandidateTokens[0] })).Accepted, Is.True);
            ConfirmDamagedLife(state, "079-open-life-" + attacker.TopInstanceId);
            ConfirmAttackEndActivation(
                state,
                "079-confirm-" + attacker.TopInstanceId);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.079.attack-end.return"));
        }

        private static void ConfirmDamagedLife(MatchState state, string actionPrefix)
        {
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(Process(state, 1, actionPrefix + "-choose",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens.Single() })).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(confirm.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardSidelineRuleId));
            Assert.That(Process(state, 1, actionPrefix + "-confirm",
                new ChooseOptionCommand(confirm.Id,
                    confirm.CandidateTokens.Single())).Accepted, Is.True);
        }

        private static void ConfirmAttackEndActivation(
            MatchState state,
            string actionId)
        {
            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(activation.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            Assert.That(Process(
                state,
                activation.Owner.Value,
                actionId,
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single())).Accepted,
                Is.True);
        }

        private static void OpenBlockerSelection(
            MatchState state,
            CardState attacker,
            string actionPrefix)
        {
            if (state.Player(1).Life.Count == 0)
            {
                AddLife(state.Player(1), 1);
            }

            Assert.That(Process(
                state,
                0,
                actionPrefix + "-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState life = state.PendingEffectSession;
            Assert.That(Process(
                state,
                0,
                actionPrefix + "-initial-life",
                new SelectLifeCardsCommand(
                    life.Id,
                    life.CandidateTokens.Take(
                        life.RequiredSelectionCount))).Accepted,
                Is.True);
            Assert.That(Process(
                state,
                1,
                actionPrefix + "-yes",
                new BeginBlockSelectionCommand()).Accepted, Is.True);
        }

        private static void ResolveTriggerOrder(
            MatchState state,
            CardState trigger)
        {
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(Process(state, 1, "079-trigger-order",
                new ChooseCardsCommand(session.Id, new[]
                {
                    session.TokenFor(trigger.TopInstanceId)
                })).Accepted, Is.True);
            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(Process(state, 1, "079-trigger-confirm",
                new ChooseOptionCommand(activation.Id,
                    activation.CandidateTokens.Single())).Accepted, Is.True);
        }

        private static CommandResult ResolveOption(
            MatchState state,
            int player,
            string actionId,
            string option)
        {
            EffectSessionState session = state.PendingEffectSession;
            string token = session.CandidateTokens.Single(candidate =>
            {
                return session.TryResolveTokens(new[] { candidate },
                    out string[] values) && values.Single() == option;
            });
            return Process(state, player, actionId,
                new ChooseOptionCommand(session.Id, token));
        }

        private static CommandResult Process(
            MatchState state,
            int player,
            string actionId,
            MatchCommand command)
        {
            return new MatchCommandProcessor().Process(
                state,
                new PlayerId(player),
                new MatchCommandEnvelope(state.MatchId, actionId,
                    state.Revision, command));
        }

        private static CardState NewCard(
            string id,
            string cardId,
            PlayerId owner,
            CardZone zone)
        {
            return new CardState(id,
                EvaRedFixture.CreateDeck().Catalog[cardId], owner, zone);
        }

        private static CardDefinition WithCardId(
            CardDefinition source,
            string cardId)
        {
            return new CardDefinition(
                cardId,
                source.CardType,
                source.BP,
                source.APConsumption,
                source.EnergyRequirement,
                source.GeneratedEnergy,
                source.Traits,
                source.Body,
                source.Trigger,
                source.TriggerEffect,
                source.Keywords,
                source.Name,
                source.RaidRequirement,
                source.ImpactDamage,
                source.DirectDamage);
        }

        private static CardState AddStandaloneToFront(
            PlayerMatchState player,
            string instanceId,
            string cardId)
        {
            return AddFront(player, NewCard(instanceId, cardId,
                player.Id, CardZone.FrontLine));
        }

        private static CardState AddStandaloneToFront(
            PlayerMatchState player,
            string instanceId,
            CardDefinition definition)
        {
            return AddFront(player, new CardState(instanceId, definition,
                player.Id, CardZone.FrontLine));
        }

        private static CardDefinition PrintedRaidDefinition(
            string cardId,
            Keyword keyword,
            int impactDamage = 0)
        {
            return new CardDefinition(cardId, CardType.Character, 5000, 1,
                EnergyRequirement.None, EnergyRequirement.None, "", "",
                TriggerKind.None, string.Empty,
                new[] { Keyword.Raid, keyword }, "Printed raid",
                new RaidRequirement(RaidRequirementKind.Name, "raid base"),
                impactDamage);
        }

        private static CardState AddRaidStackToFront(
            PlayerMatchState player,
            string baseInstanceId,
            string raidInstanceId,
            string raidCardId)
        {
            CardState stack = AddFront(player, SyntheticOwned(
                baseInstanceId, "raid base", player.Id));
            stack.AddRaidLayer(NewCard(raidInstanceId, raidCardId,
                player.Id, CardZone.Hand));
            return stack;
        }

        private static PendingAttackState AttackFor(CardState attacker)
        {
            return new PendingAttackState(attacker.Controller,
                attacker.Controller == new PlayerId(0)
                    ? new PlayerId(1)
                    : new PlayerId(0),
                attacker.TopInstanceId);
        }

        private static void OpenBlockingEffectSession(MatchState state)
        {
            state.PendingEffectSession = new EffectSessionState(
                "raid-sidelined-blocker", new PlayerId(0), 0,
                Array.Empty<string>());
        }

        private static void CompleteBlockingEffectAndResolve(MatchState state)
        {
            state.PendingEffectSession = null;
            EvaRedRuleRegistry.Shared.ResolvePostAttackEffects(state);
        }

        private static CardState Synthetic(
            string id,
            string name,
            int bp)
        {
            return SyntheticOwned(id, name, new PlayerId(0), bp);
        }

        private static CardState SyntheticOwned(
            string id,
            string name,
            PlayerId owner,
            int bp = 1000)
        {
            return new CardState(id, new CardDefinition(
                "TEST/" + id,
                CardType.Character,
                bp,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                "-",
                "-",
                TriggerKind.None,
                string.Empty,
                Array.Empty<Keyword>(),
                name), owner, CardZone.Hand);
        }

        private static CardState ImpactCharacter(
            string id,
            PlayerId owner,
            int bp,
            int impact)
        {
            return new CardState(id, new CardDefinition(
                "TEST/" + id,
                CardType.Character,
                bp,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                "-", "-", TriggerKind.None, string.Empty,
                new[] { Keyword.Impact }, "impact",
                null, impact), owner, CardZone.Hand);
        }

        private static CardState AddHand(
            PlayerMatchState player,
            string cardId)
        {
            CardState card = NewCard("hand-" + cardId,
                cardId, player.Id, CardZone.Hand);
            player.Hand.Add(card);
            return card;
        }

        private static CardState AddDeckTop(
            PlayerMatchState player,
            CardState card)
        {
            card.Zone = CardZone.Deck;
            card.Slot = -1;
            player.Deck.Insert(0, card);
            return card;
        }

        private static CardState AddOutside(
            PlayerMatchState player,
            CardState card)
        {
            card.Zone = CardZone.Outside;
            card.Slot = -1;
            player.Outside.Add(card);
            return card;
        }

        private static CardState AddFront(
            PlayerMatchState player,
            CardState card)
        {
            if (card.Owner != player.Id)
            {
                card = new CardState(card.TopInstanceId,
                    card.TopDefinition, player.Id, CardZone.FrontLine);
            }
            card.Zone = CardZone.FrontLine;
            card.Slot = player.FrontLine.Count;
            card.Orientation = CardOrientation.Active;
            player.FrontLine.Add(card);
            return card;
        }

        private static void AddEnergy(PlayerMatchState player, int amount)
        {
            CardState energy = new CardState("energy-" +
                player.EnergyLine.Count, new CardDefinition(
                    "TEST/energy-" + amount,
                    CardType.Character,
                    1000,
                    0,
                    EnergyRequirement.None,
                    new EnergyRequirement(amount,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Red] = amount
                        }),
                    "-", "-", TriggerKind.None, string.Empty,
                    Array.Empty<Keyword>(), "energy"),
                player.Id, CardZone.EnergyLine)
            {
                Slot = player.EnergyLine.Count
            };
            player.EnergyLine.Add(energy);
        }

        private static void AddLife(PlayerMatchState player, int count)
        {
            for (int index = 0; index < count; index++)
            {
                CardState life = NewCard("life-" + player.Id.Value + "-" +
                    index, Eva069, player.Id, CardZone.Life);
                player.Life.Add(life);
            }
        }

        private static void Attach(CardState host, CardState card)
        {
            card.Controller = host.Controller;
            host.AttachFaceDown(card);
        }

        private static void SetAp(
            PlayerMatchState player,
            int maximum,
            int available)
        {
            player.MaximumActionPoints = maximum;
            player.AvailableActionPoints = available;
        }

        private static void Clear(PlayerMatchState player)
        {
            player.Deck.Clear();
            player.Hand.Clear();
            player.Life.Clear();
            player.RevealedLife.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
        }

        private sealed class FutureMixedAbilityProbeRule : EvaRedCardRule
        {
            internal FutureMixedAbilityProbeRule()
                : base("TEST/future-mixed-probe")
            {
            }

            internal int OnPlayedCount { get; private set; }

            internal int BpAdjustmentCount { get; private set; }

            internal override EvaAbilityKind RaidRequiredAbilities =>
                EvaAbilityKind.Bp;

            internal override RuleResult OnPlayed(MatchState state,
                PlayerId actor, CardState source)
            {
                OnPlayedCount++;
                return RuleResult.Accept();
            }

            internal override int AdjustCurrentBp(MatchState state,
                CardState card, int currentBp)
            {
                BpAdjustmentCount++;
                return currentBp + 1000;
            }
        }

        private sealed class ProbeRule : EvaRedCardRule
        {
            internal ProbeRule(string cardId)
                : base(cardId)
            {
            }
        }
    }
}
