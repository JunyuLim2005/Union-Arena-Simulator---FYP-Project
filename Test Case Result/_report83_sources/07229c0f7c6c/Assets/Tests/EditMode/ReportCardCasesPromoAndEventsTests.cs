using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesPromoAndEventsTests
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
        [Property("ReportCaseId", "UA_EFFECT_070_01")]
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

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_102_01")]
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
        [Property("ReportCaseId", "UA_EFFECT_105_03")]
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

            AddDeckTop(state.Player(1), SyntheticOwned("105-next-turn-draw", "draw", new PlayerId(1)));
            AddDeckTop(state.Player(0), Synthetic("105-next-own-turn-draw", "draw", 1000));
            state.Phase = UAPhase.End;
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);
            state.PendingDecision = null;
            state.Phase = UAPhase.End;
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(1)).Accepted, Is.True);
            state.PendingDecision = null;
            state.Phase = UAPhase.Attack;
            CardState third = AddFront(state.Player(0), Synthetic("105-attacker-new-turn", "attacker", 1000));
            OpenBlockerSelection(state, third, "105-new-turn");
            Assert.That(Process(state, 1, "105-block-new-turn",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted, Is.True);
            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Active), "The first-block refresh resets at turn end.");

            Assert.That(EvaRedRuleRegistry.Create().TryGetRule(
                Eva105, out EvaRedCardRule rule), Is.True);
            Assert.That(rule.TriggerMode, Is.EqualTo(EvaRedTriggerMode.Raid));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_105_04")]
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
        [Property("ReportCaseId", "UA_EFFECT_105_05")]
        public void Eva105DecliningDiscardDoesNotOfferOutsideDeployment()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState eligible = AddOutside(player, NewCard("105-decline-eligible", Eva069, player.Id, CardZone.Outside));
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
            Assert.That(player.Outside.Select(card => card.TopInstanceId), Does.Contain(eligible.TopInstanceId));
            Assert.That(player.FrontLine.Concat(player.EnergyLine).Any(card => card.TopInstanceId == eligible.TopInstanceId), Is.False);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_079_02")]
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

        [TestCase(3, true)]
        [TestCase(4, false)]
        [Property("ReportCaseId", "UA_EFFECT_079_04")]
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
        [Property("ReportCaseId", "UA_EFFECT_079_06")]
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

    }
}

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesEventsTests
    {
        private const string Eva069 = "UA44BT/EVA-1-069C";
        private const string Eva074 = "UA44BT/EVA-1-074U";
        private const string Eva093 = "UA44BT/EVA-1-093C";
        private const string Eva094 = "UA44BT/EVA-1-094C";
        private const string Eva100 = "UA44BT/EVA-1-100U";
        private const string Rei = "\u7DBE\u6CE2 \u30EC\u30A4";
        private const string Shinji = "\u7887 \u30B7\u30F3\u30B8";
        private const string Unit00 = "\u96F6\u53F7\u6A5F";
        private const string Unit01 = "\u521D\u53F7\u6A5F";

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_01")]
        public void Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState field = AddHandCard(player, Eva093);
            CardState unit00 = AddDeckTop(player,
                Synthetic("top-unit00", CardType.Character, Unit00));
            CardState namedEvent = AddDeckTop(player,
                Synthetic("top-named-event", CardType.Event,
                    "event " + Unit01));
            CardState unit01 = AddDeckTop(player,
                Synthetic("top-unit01", CardType.Character,
                    "Eva " + Unit01));
            CardState ordinary = AddDeckTop(player,
                Synthetic("top-ordinary", CardType.Character, "ordinary"));
            CardState sixth = AddDeckTop(player,
                Synthetic("top-sixth", CardType.Character, "sixth"));
            // Insert-at-zero means the top five are sixth, ordinary, unit01,
            // namedEvent, unit00.

            CommandResult play = Process(state, 0, "093-play",
                new PlayFieldCommand(field.TopInstanceId,
                    CardZone.EnergyLine));

            Assert.That(play.Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId, Is.EqualTo("eva.093.on-play.search"));
            Assert.That(choose.CandidateInstanceIds,
                Is.EquivalentTo(new[]
                {
                    unit00.TopInstanceId, unit01.TopInstanceId
                }));
            EffectSessionView ownerView = new EffectSessionEngine()
                .CreateView(state, new PlayerId(0));
            Assert.That(ownerView.Candidates, Has.Count.EqualTo(5),
                "the owner must see every looked card before choosing");
            Assert.That(ownerView.Candidates.Count(item =>
                !string.IsNullOrEmpty(item.Token)), Is.EqualTo(2));
            Assert.That(ownerView.Candidates.Where(item =>
                    !string.IsNullOrEmpty(item.Token))
                .Select(item => item.DefinitionId), Is.EquivalentTo(new[]
                {
                    unit00.DefinitionId, unit01.DefinitionId
                }));
            Assert.That(new EffectSessionEngine().CreateView(
                state, new PlayerId(1)), Is.Null,
                "the opponent must not see the private top-five session");
            Assert.That(choose.CandidateTokens,
                Has.None.EqualTo(unit01.TopInstanceId));

            Assert.That(Process(state, 0, "093-choose",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.TokenFor(unit01.TopInstanceId) }))
                .Accepted, Is.True);

            EffectSessionState order = state.PendingEffectSession;
            Assert.That(order.ChoiceKind,
                Is.EqualTo(EffectChoiceKind.OrderCards));
            Assert.That(order.CandidateInstanceIds, Is.EquivalentTo(new[]
            {
                sixth.TopInstanceId,
                ordinary.TopInstanceId,
                namedEvent.TopInstanceId,
                unit00.TopInstanceId
            }));
            string[] desiredBottomOrder =
            {
                unit00.TopInstanceId,
                namedEvent.TopInstanceId,
                ordinary.TopInstanceId,
                sixth.TopInstanceId
            };
            Assert.That(Process(state, 0, "093-order",
                new OrderCardsCommand(order.Id,
                    desiredBottomOrder.Select(order.TokenFor)))
                .Accepted, Is.True);

            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Does.Contain(unit01.TopInstanceId));
            CollectionAssert.AreEqual(desiredBottomOrder,
                player.Deck.Select(card => card.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_02")]
        public void Eva093AllowsChoosingNoneAndRequiresCompleteOrdering()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState field = AddHandCard(player, Eva093);
            var topFive = new List<CardState>();
            for (int index = 0; index < 5; index++)
            {
                topFive.Insert(0, AddDeckTop(player, Synthetic(
                    "optional-" + index,
                    CardType.Character,
                    index == 2 ? Unit00 : "ordinary-" + index)));
            }

            Assert.That(Process(state, 0, "093-none-play",
                new PlayFieldCommand(field.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, 0, "093-none",
                new ChooseCardsCommand(choose.Id, Array.Empty<string>()))
                .Accepted, Is.True);

            EffectSessionState order = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);
            CommandResult incomplete = Process(state, 0,
                "093-incomplete-order", new OrderCardsCommand(
                    order.Id, order.CandidateTokens.Take(4)));
            Assert.That(incomplete.Accepted, Is.False);
            Assert.That(incomplete.Reason,
                Is.EqualTo(RejectReason.IncompleteOrdering));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(Process(state, 0, "093-complete-order",
                new OrderCardsCommand(order.Id,
                    order.CandidateTokens.Reverse())).Accepted, Is.True);
            Assert.That(player.Hand, Has.Count.EqualTo(0));
            Assert.That(player.Deck, Has.Count.EqualTo(5));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_04")]
        public void Eva093ActivateMainActivesOneEnergyCardOnlyOncePerTurn()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState field = AddLineCard(player, Eva093,
                CardZone.EnergyLine, CardOrientation.Active);
            CardState rested = AddLineCard(player, Eva069,
                CardZone.EnergyLine, CardOrientation.Rested);

            Assert.That(Process(state, 0, "093-activate",
                new ActivateMainCommand(field.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.CandidateTokens,
                Has.None.EqualTo(rested.TopInstanceId));
            Assert.That(Process(state, 0, "093-activate-target",
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor(rested.TopInstanceId) }))
                .Accepted, Is.True);
            Assert.That(player.EnergyLine.Single(card =>
                card.TopInstanceId == rested.TopInstanceId).Orientation,
                Is.EqualTo(CardOrientation.Active));

            CommandResult second = Process(state, 0, "093-activate-again",
                new ActivateMainCommand(field.TopInstanceId));
            Assert.That(second.Accepted, Is.False);
            Assert.That(second.Reason,
                Is.EqualTo(RejectReason.OncePerTurnUsed));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_05")]
        public void Eva093GetTriggerMovesTheExactCardToHand()
        {
            MatchState state = CreateTriggerState(Eva093);
            CardState trigger = state.Player(1).RevealedLife.Single();

            ResolveOrderedTriggers(state, trigger);

            Assert.That(state.Player(1).Hand.Select(card =>
                card.TopInstanceId), Does.Contain(trigger.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null,
                "Get Trigger must not open the When Played search.");
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
        }

        [TestCase(Shinji)]
        [TestCase("pilot " + Unit01)]
        [Property("ReportCaseId", "UA_EFFECT_094_01")]
        public void Eva094MayBeUsedWithEitherPrintedFieldCondition(
            string qualifyingName)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6, qualifyingName);
            CardState eventCard = AddHandCard(player, Eva094);
            AddLineCard(state.Player(1), Eva069, CardZone.FrontLine,
                CardOrientation.Active);

            CommandResult result = Process(state, 0, "094-condition-" +
                qualifyingName.Length, new PlayEventCommand(
                    eventCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.094.retire"));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_01")]
        public void Eva094RejectsWithoutShinjiOrUnit01AndRollsBackCosts()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6, "ordinary");
            CardState eventCard = AddHandCard(player, Eva094);
            int ap = player.AvailableActionPoints;
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, 0, "094-no-condition",
                new PlayEventCommand(eventCard.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(ap));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_03")]
        public void Eva094RetiresBp5000ThenOptionallyAttachesOutsideReiFaceDown()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState shinji = AddLineCard(player,
                Synthetic("eligible-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            CardState blockedShinji = AddLineCard(player,
                Synthetic("blocked-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            AttachFaceDownForTest(blockedShinji,
                Synthetic("existing-under", CardType.Character, "hidden"),
                player.Id);
            CardState rei = AddOutsideCard(player,
                Synthetic("outside-rei", CardType.Character, Rei));
            AddOutsideCard(player,
                Synthetic("outside-other", CardType.Character, "other"));
            CardState eventCard = AddHandCard(player, Eva094);
            CardState bp5000 = AddLineCard(state.Player(1),
                Synthetic("bp5000", CardType.Character, "enemy", 5000),
                CardZone.FrontLine, CardOrientation.Active);
            CardState bp5500 = AddLineCard(state.Player(1),
                Synthetic("bp5500", CardType.Character, "enemy", 5500),
                CardZone.FrontLine, CardOrientation.Active);
            AddLineCard(state.Player(1),
                Synthetic("full-three", CardType.Character, "enemy", 3000),
                CardZone.FrontLine, CardOrientation.Active);
            AddLineCard(state.Player(1),
                Synthetic("full-four", CardType.Character, "enemy", 3000),
                CardZone.FrontLine, CardOrientation.Active);

            Assert.That(Process(state, 0, "094-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState retire = state.PendingEffectSession;
            Assert.That(retire.CandidateInstanceIds,
                Does.Contain(bp5000.TopInstanceId));
            Assert.That(retire.CandidateInstanceIds,
                Does.Not.Contain(bp5500.TopInstanceId));
            Assert.That(Process(state, 0, "094-retire",
                new ChooseCardsCommand(retire.Id,
                    new[] { retire.TokenFor(bp5000.TopInstanceId) }))
                .Accepted, Is.True);

            EffectSessionState chooseRei = state.PendingEffectSession;
            Assert.That(chooseRei.RuleId, Is.EqualTo("eva.094.attach"));
            Assert.That(chooseRei.CandidateInstanceIds,
                Is.EqualTo(new[] { rei.TopInstanceId }));
            Assert.That(chooseRei.CandidateTokens,
                Has.None.EqualTo(rei.TopInstanceId));
            Assert.That(Process(state, 0, "094-rei",
                new ChooseCardsCommand(chooseRei.Id,
                    new[] { chooseRei.TokenFor(rei.TopInstanceId) }))
                .Accepted, Is.True);

            EffectSessionState chooseShinji = state.PendingEffectSession;
            Assert.That(chooseShinji.RuleId, Is.EqualTo("eva.094.attach"));
            Assert.That(chooseShinji.StepId, Is.EqualTo("shinji"));
            Assert.That(chooseShinji.MinimumSelections, Is.EqualTo(1));
            Assert.That(chooseShinji.MaximumSelections, Is.EqualTo(1));
            Assert.That(chooseShinji.IsOptional, Is.False);
            string beforeEmptyShinji = CanonicalStateWriter.Write(state);
            long revisionBeforeEmptyShinji = state.Revision;
            CommandResult emptyShinji = Process(state, 0,
                "094-empty-shinji", new ChooseCardsCommand(
                    chooseShinji.Id, Array.Empty<string>()));
            Assert.That(emptyShinji.Accepted, Is.False);
            Assert.That(emptyShinji.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.Revision, Is.EqualTo(revisionBeforeEmptyShinji));
            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(beforeEmptyShinji));
            Assert.That(chooseShinji.CandidateInstanceIds,
                Is.EqualTo(new[] { shinji.TopInstanceId }));
            Assert.That(Process(state, 0, "094-shinji",
                new ChooseCardsCommand(chooseShinji.Id,
                    new[] { chooseShinji.TokenFor(shinji.TopInstanceId) }))
                .Accepted, Is.True);

            shinji = EvaRuleCards.FindField(player, shinji.TopInstanceId);
            Assert.That(FaceDownIds(shinji),
                Is.EqualTo(new[] { rei.TopInstanceId }));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Not.Contain(rei.TopInstanceId));
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(bp5000.TopInstanceId));
            Assert.That(CanonicalStateWriter.Write(state.DeepClone()),
                Is.EqualTo(CanonicalStateWriter.Write(state)));
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_03")]
        public void Eva094MayChooseNoReiAndEndsWithoutShinjiChoice()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            AddLineCard(player,
                Synthetic("optional-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            AddOutsideCard(player,
                Synthetic("optional-rei", CardType.Character, Rei));
            CardState eventCard = AddHandCard(player, Eva094);
            CardState target = AddLineCard(state.Player(1), Eva069,
                CardZone.FrontLine, CardOrientation.Active);

            Process(state, 0, "094-none-play",
                new PlayEventCommand(eventCard.TopInstanceId));
            EffectSessionState retire = state.PendingEffectSession;
            Process(state, 0, "094-none-retire",
                new ChooseCardsCommand(retire.Id,
                    new[] { retire.TokenFor(target.TopInstanceId) }));
            EffectSessionState rei = state.PendingEffectSession;
            CommandResult result = Process(state, 0, "094-none-rei",
                new ChooseCardsCommand(rei.Id, Array.Empty<string>()));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Outside.Select(card => card.Definition.Name),
                Does.Contain(Rei));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_04")]
        public void Eva094SpecialCanRetireAnyBpFromAFullEnemyFrontLine()
        {
            MatchState state = CreateTriggerState(Eva094);
            PlayerMatchState attacker = state.Player(0);
            CardState high = null;
            for (int index = 0; index < 4; index++)
            {
                CardState card = AddLineCard(attacker, Synthetic(
                    "special-" + index, CardType.Character, "enemy",
                    6000 + index), CardZone.FrontLine,
                    CardOrientation.Active);
                if (index == 3)
                {
                    high = card;
                }
            }
            CardState trigger = state.Player(1).RevealedLife.Single();

            ResolveOrderedTriggers(state, trigger);
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.Kind,
                Is.EqualTo(EffectSessionKind.SpecialTriggerTarget));
            Assert.That(target.CandidateInstanceIds, Has.Count.EqualTo(4));
            CommandResult result = Process(state, 1, "094-special-target",
                new ResolveTriggerTargetCommand(target.Id,
                    target.TokenFor(high.TopInstanceId)));

            Assert.That(result.Accepted, Is.True);
            Assert.That(attacker.Outside.Select(card => card.TopInstanceId),
                Does.Contain(high.TopInstanceId));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_100_01")]
        public void Eva100PaysOneThenImmediatelyActivatesTwoAp()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            SetActionPoints(player, maximum: 3, available: 2);
            CardState eventCard = AddHandCard(player, Eva100);

            Assert.That(Process(state, 0, "100-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(3));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(Process(state, 0, "100-next-phase",
                new AdvancePhaseCommand()).Accepted, Is.True);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_100_01")]
        public void Eva100AutomaticRecoveryNeverExceedsMaximumActionPoints()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            SetActionPoints(player, maximum: 3, available: 3);
            CardState eventCard = AddHandCard(player, Eva100);

            Assert.That(Process(state, 0, "100-capped-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(3));
            Assert.That(state.PendingEffectSession, Is.Null);
            MatchStateInvariantValidator.AssertValid(state);
        }

        private static MatchState CreateMainState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            ClearPlayer(state.Player(0));
            ClearPlayer(state.Player(1));
            state.ActivePlayer = new PlayerId(0);
            state.Phase = UAPhase.Main;
            state.PendingDecision = null;
            state.PendingEffectSession = null;
            SetActionPoints(state.Player(0), 3, 3);
            return state;
        }

        private static MatchState CreateTriggerState(params string[] cardIds)
        {
            MatchState state = CreateMainState();
            state.Phase = UAPhase.Attack;
            PlayerMatchState defender = state.Player(1);
            foreach (string cardId in cardIds)
            {
                CardState card = NewCard("trigger-" +
                    defender.RevealedLife.Count, cardId, defender.Id,
                    CardZone.RevealedLife);
                defender.RevealedLife.Add(card);
            }

            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), "task9-attacker");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(
                new PlayerId(0), new PlayerId(1),
                defender.RevealedLife.Select(card => card.TopInstanceId));
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void ResolveOrderedTriggers(
            MatchState state,
            params CardState[] cards)
        {
            for (int index = 0; index < cards.Length; index++)
            {
                EffectSessionState order = state.PendingEffectSession;
                CommandResult result = Process(state, 1,
                    "trigger-order-task9-" + index,
                    new ChooseCardsCommand(order.Id,
                        new[] { order.TokenFor(cards[index].TopInstanceId) }));
                Assert.That(result.Accepted, Is.True);
                EffectSessionState activation = state.PendingEffectSession;
                Assert.That(Process(state, 1, "trigger-confirm-task9-" + index,
                    new ChooseOptionCommand(activation.Id,
                        activation.CandidateTokens.Single())).Accepted, Is.True);
            }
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
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        private static CardState AddHandCard(
            PlayerMatchState player,
            string cardId)
        {
            CardState card = NewCard("hand-" + cardId + "-" +
                player.Hand.Count, cardId, player.Id, CardZone.Hand);
            player.Hand.Add(card);
            return card;
        }

        private static CardState AddOutsideCard(
            PlayerMatchState player,
            CardState card)
        {
            card.Zone = CardZone.Outside;
            player.Outside.Add(card);
            return card;
        }

        private static CardState AddDeckTop(
            PlayerMatchState player,
            string cardId)
        {
            return AddDeckTop(player, NewCard("deck-" + cardId + "-" +
                player.Deck.Count, cardId, player.Id, CardZone.Deck));
        }

        private static CardState AddDeckTop(
            PlayerMatchState player,
            CardState card)
        {
            card.Zone = CardZone.Deck;
            player.Deck.Insert(0, card);
            return card;
        }

        private static CardState AddLineCard(
            PlayerMatchState player,
            string cardId,
            CardZone zone,
            CardOrientation orientation)
        {
            return AddLineCard(player, NewCard("line-" + cardId + "-" +
                (player.FrontLine.Count + player.EnergyLine.Count), cardId,
                player.Id, zone), zone, orientation);
        }

        private static CardState AddLineCard(
            PlayerMatchState player,
            CardState card,
            CardZone zone,
            CardOrientation orientation)
        {
            if (card.Owner != player.Id)
            {
                card = new CardState(card.TopInstanceId, card.TopDefinition,
                    player.Id, zone);
            }

            List<CardState> line = zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            card.Zone = zone;
            card.Slot = line.Count;
            card.Orientation = orientation;
            line.Add(card);
            return card;
        }

        private static CardState NewCard(
            string instanceId,
            string cardId,
            PlayerId owner,
            CardZone zone)
        {
            return new CardState(instanceId,
                EvaRedFixture.CreateDeck().Catalog[cardId], owner, zone);
        }

        private static CardState Synthetic(
            string instanceId,
            CardType type,
            string name,
            int bp = 1000)
        {
            return new CardState(instanceId, new CardDefinition(
                "TEST/" + instanceId,
                type,
                bp,
                1,
                EnergyRequirement.None,
                EnergyRequirement.None,
                "-",
                "-",
                TriggerKind.None,
                string.Empty,
                Array.Empty<Keyword>(),
                name), new PlayerId(0), CardZone.Hand);
        }

        private static void AddEnergy(
            PlayerMatchState player,
            int generated,
            string name = "battery")
        {
            CardState card = new CardState("energy-" +
                player.EnergyLine.Count, new CardDefinition(
                    "TEST/energy-" + generated + "-" + name,
                    CardType.Character,
                    1000,
                    1,
                    EnergyRequirement.None,
                    new EnergyRequirement(generated,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Red] = generated
                        }),
                    "-",
                    "-",
                    TriggerKind.None,
                    string.Empty,
                    Array.Empty<Keyword>(),
                    name), player.Id, CardZone.EnergyLine)
            {
                Slot = player.EnergyLine.Count
            };
            player.EnergyLine.Add(card);
        }

        private static void AddLife(PlayerMatchState player, int count)
        {
            for (int index = 0; index < count; index++)
            {
                CardState card = NewCard("life-task9-" + index,
                    Eva069, player.Id, CardZone.Life);
                player.Life.Add(card);
            }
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

        private static IReadOnlyList<string> FaceDownIds(CardState card)
        {
            PropertyInfo property = typeof(CardState).GetProperty(
                "FaceDownCards");
            Assert.That(property, Is.Not.Null,
                "Task 9 requires authoritative face-down attachment state");
            var layers = (IEnumerable<CardLayerState>)property.GetValue(card);
            return layers.Select(layer => layer.InstanceId).ToArray();
        }

        private static void AttachFaceDownForTest(
            CardState host,
            CardState attachment,
            PlayerId controller)
        {
            MethodInfo method = typeof(CardState).GetMethod(
                "AttachFaceDown",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null,
                "Task 9 requires a canonical face-down attachment operation");
            attachment.Controller = controller;
            method.Invoke(host, new object[] { attachment });
        }

        private static void ClearPlayer(PlayerMatchState player)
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
    }
}

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesLimitedPoolTests
    {
        private const string Eva069 = "UA44BT/EVA-1-069C";
        private const string Eva070 = "UAPR/EVA-1-070U";
        private const string Eva074 = "UA44BT/EVA-1-074U";
        private const string Eva079 = "UAPR/EVA-1-079UR";
        private const string Eva093 = "UA44BT/EVA-1-093C";
        private const string Eva102 = "UA44ST/EVA-1-102R";
        private const string Eva105 = "UA44ST/EVA-1-105SR";

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [Property("ReportCaseId", "UA_EFFECT_070_03")]
        public void Eva070ReportCase03ShortDeckAndPrivateInspection(
            int deckCount, bool sidelineOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 1);
            CardState source = AddHand(player, Eva070);
            CardState[] looked = AddDeck(player, deckCount);

            AssertAccepted(Process(state, 0, "070-play",
                new PlayCharacterCommand(source.TopInstanceId, CardZone.EnergyLine)));
            if (deckCount == 0)
            {
                Assert.That(state.PendingEffectSession, Is.Null);
            }
            else
            {
                AssertPrivateSelection(state, 0, looked.Length);
                EffectSessionState choice = state.PendingEffectSession;
                string[] selected = sidelineOne
                    ? new[] { choice.TokenFor(looked[0].TopInstanceId) }
                    : Array.Empty<string>();
                AssertAccepted(Process(state, 0, "070-sideline",
                    new ChooseCardsCommand(choice.Id, selected)));

                CardState[] remaining = looked.Skip(sidelineOne ? 1 : 0)
                    .Reverse().ToArray();
                CompleteOrderIfPending(state, 0, remaining);
                Assert.That(player.Deck.Select(card => card.TopInstanceId),
                    Is.EqualTo(remaining.Select(card => card.TopInstanceId)));
                Assert.That(player.Outside.Select(card => card.TopInstanceId),
                    Is.EqualTo(sidelineOne
                        ? new[] { looked[0].TopInstanceId }
                        : Array.Empty<string>()));
            }

            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Removed, Is.Empty,
                "The printed Japanese effect says 場外 (Sideline), not Removal Area.");
            AssertConservation(player, looked);
            AssertPrivateSnapshots(state);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_070_04")]
        public void Eva070ReportCase04DrawTriggerDrawsOneWithoutOnPlay()
        {
            MatchState state = CreateTriggerState(Eva070);
            PlayerMatchState player = state.Player(1);
            CardState[] deck = AddDeck(player, 2);

            OpenCurrentTrigger(state);

            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Is.EqualTo(new[] { deck[0].TopInstanceId }));
            Assert.That(player.Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(new[] { deck[1].TopInstanceId }));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain("report-trigger"));
            Assert.That(player.RevealedLife, Is.Empty);
            Assert.That(player.Removed, Is.Empty);
            Assert.That(state.PendingEffectSession, Is.Null,
                "A Draw Trigger must not open the card's When Played inspection.");
            Assert.That(player.FrontLine.Concat(player.EnergyLine)
                .Any(card => card.TopInstanceId == "report-trigger"), Is.False);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [Property("ReportCaseId", "UA_EFFECT_102_02")]
        public void Eva102ReportCase02ShortDeckPreservesEveryCard(
            int deckCount, bool keepOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            CardState source = AddHand(player, Eva102);
            CardState[] looked = AddDeck(player, deckCount);

            AssertAccepted(Process(state, 0, "102-play",
                new PlayCharacterCommand(source.TopInstanceId, CardZone.EnergyLine)));
            if (deckCount > 0)
            {
                EffectSessionState choice = state.PendingEffectSession;
                Assert.That(choice.MaximumSelections, Is.EqualTo(deckCount));
                AssertAccepted(Process(state, 0, "102-keep",
                    new ChooseCardsCommand(choice.Id, keepOne
                        ? new[] { choice.TokenFor(looked[0].TopInstanceId) }
                        : Array.Empty<string>())));
                CompleteOrderIfPending(state, 0, keepOne ? looked : Array.Empty<CardState>());
            }

            Assert.That(player.Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(keepOne
                    ? looked.Select(card => card.TopInstanceId)
                    : Array.Empty<string>()));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Is.EquivalentTo(keepOne
                    ? Array.Empty<string>()
                    : looked.Select(card => card.TopInstanceId)));
            Assert.That(state.PendingEffectSession, Is.Null);
            AssertConservation(player, looked);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        [Property("ReportCaseId", "UA_EFFECT_093_03")]
        public void Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(
            int deckCount, bool takeOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 4);
            CardState source = AddHand(player, Eva093);
            CardState[] looked = AddDeck(player, deckCount, Eva105);

            AssertAccepted(Process(state, 0, "093-play",
                new PlayFieldCommand(source.TopInstanceId, CardZone.EnergyLine)));
            if (deckCount > 0)
            {
                EffectSessionState choice = state.PendingEffectSession;
                Assert.That(choice.CandidateInstanceIds,
                    Is.EqualTo(new[] { looked[0].TopInstanceId }));
                AssertAccepted(Process(state, 0, "093-select",
                    new ChooseCardsCommand(choice.Id, takeOne
                        ? new[] { choice.TokenFor(looked[0].TopInstanceId) }
                        : Array.Empty<string>())));
                CompleteOrderIfPending(state, 0,
                    looked.Skip(takeOne ? 1 : 0).Reverse().ToArray());
            }

            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Is.EqualTo(takeOne
                    ? new[] { looked[0].TopInstanceId }
                    : Array.Empty<string>()));
            Assert.That(player.Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(looked.Skip(takeOne ? 1 : 0)
                    .Reverse().Select(card => card.TopInstanceId)));
            Assert.That(state.PendingEffectSession, Is.Null);
            AssertConservation(player, looked);
        }

        [TestCase("wrong-base")]
        [TestCase("insufficient-ap")]
        [TestCase("insufficient-energy")]
        [TestCase("invalid-move-replacement")]
        [Property("ReportCaseId", "UA_EFFECT_105_02")]
        public void Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges(string variation)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            if (variation != "insufficient-energy") AddEnergy(player, 4);
            if (variation == "insufficient-ap") player.AvailableActionPoints = 0;
            CardState baseCard = PlayRuleFixture.AddEnergy(player, "report-base",
                variation == "wrong-base" ? Eva074 : Eva069);
            CardState raidCard = AddHand(player, Eva105);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, 0, "105-invalid-raid",
                new RaidCommand(raidCard.TopInstanceId, baseCard.TopInstanceId,
                    variation == "invalid-move-replacement" ? "missing-front-card" : null));

            Assert.That(result.Accepted, Is.False, variation);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before), variation);
            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Does.Contain(raidCard.TopInstanceId));
            Assert.That(baseCard.RaidStack, Has.Count.EqualTo(1));
        }

        [TestCase("hand")]
        [TestCase("raid-stay")]
        [TestCase("raid-move")]
        [TestCase("insufficient-energy")]
        [TestCase("wrong-base")]
        [Property("ReportCaseId", "UA_EFFECT_105_06")]
        public void Eva105ReportCase06RaidTriggerBranchesAndEligibility(string variation)
        {
            AssertRaidTriggerBranch(Eva105, Eva069, 4, variation);
        }

        [TestCase("hand")]
        [TestCase("raid-stay")]
        [TestCase("raid-move")]
        [TestCase("insufficient-energy")]
        [TestCase("wrong-base")]
        [Property("ReportCaseId", "UA_EFFECT_079_07")]
        public void Eva079ReportCase07RaidTriggerBranchesAndEligibility(string variation)
        {
            AssertRaidTriggerBranch(Eva079, Eva074, 7, variation);
        }

        private static void AssertRaidTriggerBranch(
            string cardId, string legalBaseId, int energy, string variation)
        {
            MatchState state = CreateTriggerState(cardId);
            PlayerMatchState player = state.Player(1);
            player.MaximumActionPoints = 3;
            player.AvailableActionPoints = 0;
            if (variation != "insufficient-energy") AddEnergy(player, energy);
            CardState baseCard = PlayRuleFixture.AddEnergy(player, "report-trigger-base",
                variation == "wrong-base"
                    ? (legalBaseId == Eva069 ? Eva074 : Eva069)
                    : legalBaseId);
            baseCard.Orientation = CardOrientation.Rested;
            OpenCurrentTrigger(state);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Kind, Is.EqualTo(EffectSessionKind.RaidTriggerChoice));
            bool unavailable = variation == "insufficient-energy" || variation == "wrong-base";
            if (unavailable)
            {
                Assert.That(session.CandidateInstanceIds.Any(value =>
                    RaidTriggerChoiceTokenCodec.TryDecode(value, out RaidTriggerChoiceToken decoded) &&
                    (decoded.Choice == RaidTriggerChoice.PerformRaidStay ||
                     decoded.Choice == RaidTriggerChoice.PerformRaidMoveToFront)), Is.False);
                string before = CanonicalStateWriter.Write(state);
                Assert.That(Process(state, 1, "forged-raid",
                    new ResolveRaidTriggerCommand(session.Id,
                        RaidTriggerChoiceTokenCodec.Encode(RaidTriggerChoice.PerformRaidStay,
                            baseCard.TopInstanceId, null))).Accepted, Is.False);
                Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            }

            RaidTriggerChoice requested = unavailable || variation == "hand"
                ? RaidTriggerChoice.AddToHand
                : variation == "raid-move"
                    ? RaidTriggerChoice.PerformRaidMoveToFront
                    : RaidTriggerChoice.PerformRaidStay;
            string token = session.TokenMatching(value =>
                RaidTriggerChoiceTokenCodec.TryDecode(value, out RaidTriggerChoiceToken decoded) &&
                decoded.Choice == requested);
            AssertAccepted(Process(state, 1, "resolve-raid-branch",
                new ResolveRaidTriggerCommand(session.Id, token)));

            Assert.That(player.RevealedLife, Is.Empty);
            Assert.That(player.AvailableActionPoints, Is.Zero,
                "A Raid Trigger must not require or spend a normal play AP.");
            Assert.That(state.PendingEffectSession, Is.Null);
            if (requested == RaidTriggerChoice.AddToHand)
            {
                Assert.That(player.Hand.Select(card => card.TopInstanceId),
                    Is.EqualTo(new[] { "report-trigger" }));
                Assert.That(baseCard.RaidStack, Has.Count.EqualTo(1));
            }
            else
            {
                CardState raided = player.FrontLine.Concat(player.EnergyLine)
                    .Single(card => card.TopInstanceId == "report-trigger");
                Assert.That(raided.TopDefinition.CardId, Is.EqualTo(cardId));
                Assert.That(raided.RaidStack, Has.Count.EqualTo(2));
                Assert.That(raided.Orientation, Is.EqualTo(CardOrientation.Active));
                Assert.That(raided.Zone, Is.EqualTo(requested == RaidTriggerChoice.PerformRaidMoveToFront
                    ? CardZone.FrontLine : CardZone.EnergyLine));
                Assert.That(player.Hand, Is.Empty);
            }
            MatchStateInvariantValidator.AssertValid(state);
        }

        private static MatchState CreateMainState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            foreach (PlayerMatchState player in state.Players)
            {
                player.Deck.Clear();
                player.Hand.Clear();
                player.Life.Clear();
                player.RevealedLife.Clear();
                player.FrontLine.Clear();
                player.EnergyLine.Clear();
                player.Outside.Clear();
                player.Removed.Clear();
                player.MaximumActionPoints = 3;
                player.AvailableActionPoints = 3;
                player.Life.Add(NewCard("report-life-" + player.Id.Value,
                    Eva069, player.Id, CardZone.Life));
            }
            state.ActivePlayer = new PlayerId(0);
            state.Phase = UAPhase.Main;
            state.PendingDecision = null;
            state.PendingEffectSession = null;
            return state;
        }

        private static MatchState CreateTriggerState(string cardId)
        {
            MatchState state = CreateMainState();
            state.Phase = UAPhase.Attack;
            CardState trigger = NewCard("report-trigger", cardId, new PlayerId(1), CardZone.RevealedLife);
            state.Player(1).RevealedLife.Add(trigger);
            state.PendingAttack = new PendingAttackState(new PlayerId(0), new PlayerId(1), "report-attacker");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(new PlayerId(0), new PlayerId(1),
                new[] { trigger.TopInstanceId });
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void OpenCurrentTrigger(MatchState state)
        {
            EffectSessionState choice = state.PendingEffectSession;
            AssertAccepted(Process(state, 1, "select-trigger",
                new ChooseCardsCommand(choice.Id, new[] { choice.TokenFor("report-trigger") })));
            EffectSessionState activation = state.PendingEffectSession;
            AssertAccepted(Process(state, 1, "activate-trigger",
                new ChooseOptionCommand(activation.Id, activation.CandidateTokens.Single())));
        }

        private static void CompleteOrderIfPending(MatchState state, int seat, CardState[] ordered)
        {
            if (state.PendingEffectSession == null) return;
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.ChoiceKind, Is.EqualTo(EffectChoiceKind.OrderCards));
            AssertAccepted(Process(state, seat, "order-cards",
                new OrderCardsCommand(session.Id,
                    ordered.Select(card => session.TokenFor(card.TopInstanceId)).ToArray())));
        }

        private static void AssertPrivateSelection(MatchState state, int seat, int count)
        {
            Assert.That(state.PendingEffectSession.CandidateInstanceIds, Has.Count.EqualTo(count));
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(seat)), Is.Not.Null);
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(1 - seat)), Is.Null);
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(1 - seat)).PendingEffectSession, Is.Null);
            AssertPrivateSnapshots(state);
        }

        private static void AssertPrivateSnapshots(MatchState state)
        {
            foreach (int seat in new[] { 0, 1 })
            {
                var viewer = new PlayerId(seat);
                Assert.That(SnapshotPrivacyScanner.Scan(PlayerSnapshotBuilder.Build(state, viewer),
                    state, viewer), Is.Empty);
            }
        }

        private static void AssertConservation(PlayerMatchState player, CardState[] looked)
        {
            var ids = new HashSet<string>(looked.Select(card => card.TopInstanceId));
            string[] actual = player.Deck.Concat(player.Hand).Concat(player.Outside).Concat(player.Removed)
                .Where(card => ids.Contains(card.TopInstanceId)).Select(card => card.TopInstanceId).ToArray();
            Assert.That(actual, Is.EquivalentTo(ids));
            Assert.That(actual.Distinct().Count(), Is.EqualTo(actual.Length));
        }

        private static CardState[] AddDeck(PlayerMatchState player, int count, string firstId = Eva069)
        {
            var cards = Enumerable.Range(0, count).Select(index =>
                NewCard("report-secret-" + index, index == 0 ? firstId : Eva069,
                    player.Id, CardZone.Deck)).ToArray();
            player.Deck.AddRange(cards);
            return cards;
        }

        private static CardState AddHand(PlayerMatchState player, string cardId)
        {
            return PlayRuleFixture.AddHand(player, "report-source-" + cardId, cardId);
        }

        private static CardState NewCard(string id, string cardId, PlayerId owner, CardZone zone)
        {
            return new CardState(id, EvaRedFixture.CreateDeck().Catalog[cardId], owner, zone);
        }

        private static void AddEnergy(PlayerMatchState player, int count)
        {
            var definition = new CardDefinition("TEST/report-energy", CardType.Character,
                1000, 0, EnergyRequirement.None,
                new EnergyRequirement(count, new Dictionary<UAColor, int> { [UAColor.Red] = count }),
                "-", "-", TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "report energy");
            PlayRuleFixture.AddEnergy(player, "report-energy", definition);
        }

        private static CommandResult Process(MatchState state, int seat, string action, MatchCommand command)
        {
            return new MatchCommandProcessor().Process(state, new PlayerId(seat),
                new MatchCommandEnvelope(state.MatchId, action, state.Revision, command));
        }

        private static void AssertAccepted(CommandResult result)
        {
            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
        }
    }
}

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesPromoAndEventsTests
    {
        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_070_01")]
        [Property("ReportCaseId", "UA_EFFECT_070_02")]
        public void TopThreeOptionalSidelineAndInvalidSelectionsAreAtomic(bool sidelineOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 1);
            CardState source = AddHand(player, Eva070Promo);
            CardState[] deck = Enumerable.Range(0, 4).Select(i =>
                NewCard("070-deck-" + i, Eva069, player.Id, CardZone.Deck)).ToArray();
            player.Deck.AddRange(deck);
            Accept(Process(state, 0, "070-play-optional", new PlayCharacterCommand(source.TopInstanceId, CardZone.EnergyLine)));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.CandidateInstanceIds, Is.EqualTo(deck.Take(3).Select(c => c.TopInstanceId)));
            RejectUnchanged(state, 0, new ChooseCardsCommand(choose.Id,
                choose.CandidateTokens.Take(2)));
            RejectUnchanged(state, 0, new ChooseCardsCommand(choose.Id, new[] { deck[3].TopInstanceId }));
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(1)), Is.Null);
            Accept(Process(state, 0, "070-optional-choice", new ChooseCardsCommand(choose.Id,
                sidelineOne ? new[] { choose.TokenFor(deck[1].TopInstanceId) } : Array.Empty<string>())));
            CardState[] retained = deck.Take(3).Where(c => !sidelineOne || c != deck[1]).Reverse().ToArray();
            EffectSessionState order = state.PendingEffectSession;
            RejectUnchanged(state, 0, new OrderCardsCommand(order.Id, order.CandidateTokens.Take(1)));
            RejectUnchanged(state, 0, new OrderCardsCommand(order.Id,
                Enumerable.Repeat(order.CandidateTokens[0], order.CandidateTokens.Count)));
            Accept(Process(state, 0, "070-optional-order", new OrderCardsCommand(order.Id,
                retained.Select(c => order.TokenFor(c.TopInstanceId)))));
            Assert.That(player.Deck.Select(c => c.TopInstanceId), Is.EqualTo(retained.Concat(new[] { deck[3] }).Select(c => c.TopInstanceId)));
            Assert.That(player.Outside.Select(c => c.TopInstanceId), Is.EqualTo(sidelineOne ? new[] { deck[1].TopInstanceId } : Array.Empty<string>()));
            Assert.That(player.Removed, Is.Empty, "070 moves cards to Sideline, as printed.");
            AssertPrivacy(state);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [Property("ReportCaseId", "UA_EFFECT_102_01")]
        public void TopTwoDistributionRetainsZeroOneOrTwo(int keep)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            CardState source = AddHand(player, Eva102);
            CardState[] deck = Enumerable.Range(0, 3).Select(i => NewCard("102-dist-" + i, Eva069, player.Id, CardZone.Deck)).ToArray();
            player.Deck.AddRange(deck);
            Accept(Process(state, 0, "102-distribution", new PlayCharacterCommand(source.TopInstanceId, CardZone.EnergyLine)));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.CandidateInstanceIds, Is.EqualTo(deck.Take(2).Select(c => c.TopInstanceId)));
            CardState[] retained = deck.Take(keep).Reverse().ToArray();
            Accept(Process(state, 0, "102-retain", new ChooseCardsCommand(choose.Id, retained.Select(c => choose.TokenFor(c.TopInstanceId)))));
            if (state.PendingEffectSession != null)
            {
                EffectSessionState order = state.PendingEffectSession;
                Accept(Process(state, 0, "102-retain-order", new OrderCardsCommand(order.Id, retained.Select(c => order.TokenFor(c.TopInstanceId)))));
            }
            Assert.That(player.Deck.Select(c => c.TopInstanceId), Is.EqualTo(retained.Concat(new[] { deck[2] }).Select(c => c.TopInstanceId)));
            Assert.That(player.Outside.Select(c => c.TopInstanceId), Is.EquivalentTo(deck.Skip(keep).Take(2 - keep).Select(c => c.TopInstanceId)));
            Assert.That(player.Removed, Is.Empty);
        }

        [TestCase(Eva105, Eva069, 4, false)]
        [TestCase(Eva105, Eva069, 4, true)]
        [Property("ReportCaseId", "UA_EFFECT_105_01")]
        [TestCase(Eva079Promo, Eva074, 7, false)]
        [TestCase(Eva079Promo, Eva074, 7, true)]
        [Property("ReportCaseId", "UA_EFFECT_079_01")]
        public void PrintedRaidPaysApActivatesAndUsesLegalBase(string raidId, string baseId, int energy, bool energyBase)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, energy);
            CardState baseCard = energyBase
                ? PlayRuleFixture.AddEnergy(player, "raid-report-base", baseId)
                : AddFront(player, NewCard("raid-report-base", baseId, player.Id, CardZone.FrontLine));
            baseCard.Orientation = CardOrientation.Rested;
            CardState raid = AddHand(player, raidId);
            int apBefore = player.AvailableActionPoints;
            Accept(Process(state, 0, "raid-report-legal", new RaidCommand(raid.TopInstanceId, baseCard.TopInstanceId)));
            if (energyBase) PlayRuleFixture.ResolveRaidPosition(state);
            CardState host = player.FrontLine.Single(c => c.TopInstanceId == raid.TopInstanceId);
            Assert.That(host.RaidStack.Select(c => c.InstanceId), Is.EqualTo(new[] { baseCard.InstanceId, raid.TopInstanceId }));
            Assert.That(host.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(host.RaidAbilitiesEnabled, Is.True);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(apBefore - raid.TopDefinition.APConsumption));
            Assert.That(player.Hand, Is.Empty);
            MatchStateInvariantValidator.AssertValid(state);
        }

        [TestCase("wrong-base")]
        [TestCase("ap")]
        [TestCase("energy")]
        [TestCase("illegal-move")]
        [Property("ReportCaseId", "UA_EFFECT_079_01")]
        public void ShinjiRaidRejectsInvalidInputsAtomically(string variation)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            if (variation != "energy") AddEnergy(player, 7);
            CardState baseCard = PlayRuleFixture.AddEnergy(player, "079-invalid-base", variation == "wrong-base" ? Eva069 : Eva074);
            CardState raid = AddHand(player, Eva079Promo);
            if (variation == "ap") player.AvailableActionPoints = 0;
            RejectUnchanged(state, 0, new RaidCommand(raid.TopInstanceId, baseCard.TopInstanceId, variation == "illegal-move" ? "missing-front" : null));
        }

        [TestCase(0, true)]
        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(1, false)]
        [Property("ReportCaseId", "UA_EFFECT_079_03")]
        public void ZeroAttachmentBpAndImpactRequireControllersTurn(int count, bool ownTurn)
        {
            MatchState state = CreateMainState();
            CardState host = AddRaidStackToFront(state.Player(0), "079-bonus-base", "079-bonus", Eva079Promo);
            if (count > 0) Attach(host, NewCard("079-bonus-hidden", Eva069, host.Owner, CardZone.Outside));
            state.ActivePlayer = new PlayerId(ownTurn ? 0 : 1);
            bool bonus = count == 0 && ownTurn;
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, host), Is.EqualTo(host.TopDefinition.BP + (bonus ? 5000 : 0)));
            Assert.That(EvaRedRuleRegistry.Shared.CurrentImpactDamage(state, host), Is.EqualTo(bonus ? 3 : 0));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [Property("ReportCaseId", "UA_EFFECT_079_05")]
        public void AttackEndRetrievalRevealsSelectedAndActivatesOnlyForTwo(int take)
        {
            MatchState state = CreateAttackState();
            PlayerMatchState player = state.Player(0);
            CardState host = AddRaidStackToFront(player, "079-retrieve-base", "079-retrieve", Eva079Promo);
            CardState[] attached = { NewCard("079-retrieve-a", Eva069, player.Id, CardZone.Outside), NewCard("079-retrieve-b", Eva070Promo, player.Id, CardZone.Outside) };
            foreach (CardState card in attached) Attach(host, card);
            AddLife(state.Player(1), 2);
            OpenAttackEndReturn(state, host);
            EffectSessionState choose = state.PendingEffectSession;
            RejectUnchanged(state, 0, new ChooseCardsCommand(choose.Id, new[] { "not-an-underlying-card" }));
            CommandResult selected = Process(state, 0, "079-retrieve-selection", new ChooseCardsCommand(choose.Id,
                attached.Take(take).Select(c => choose.TokenFor(c.TopInstanceId))));
            Accept(selected);
            CommandResult completed = selected;
            if (state.PendingEffectSession != null)
            {
                EffectSessionState order = state.PendingEffectSession;
                completed = Process(state, 0, "079-retrieve-order", new OrderCardsCommand(order.Id, order.CandidateTokens.Reverse()));
                Accept(completed);
            }
            host = player.FrontLine.Single();
            Assert.That(player.Hand.Select(c => c.TopInstanceId), Is.EquivalentTo(attached.Take(take).Select(c => c.TopInstanceId)));
            Assert.That(host.FaceDownCards.Select(c => c.InstanceId), Is.EquivalentTo(attached.Skip(take).Select(c => c.TopInstanceId)));
            Assert.That(host.Orientation, Is.EqualTo(take == 2 ? CardOrientation.Active : CardOrientation.Rested));
            if (take > 0)
            {
                MatchEvent reveal = completed.Events.Single(e => e.EventType == MatchEventType.CardsRevealed);
                foreach (CardState card in attached.Take(take)) Assert.That(reveal.Payload, Does.Contain(card.DefinitionId));
                foreach (CardState card in attached.Skip(take)) Assert.That(reveal.Payload, Does.Not.Contain(card.DefinitionId));
            }
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, host), Is.EqualTo(host.TopDefinition.BP + (take == 2 ? 5000 : 0)));
            Assert.That(EvaRedRuleRegistry.Shared.CurrentImpactDamage(state, host), Is.EqualTo(take == 2 ? 3 : 0));
            AssertPrivacy(state);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_079_06")]
        public void AttachmentCountUpdatesProtectionAndBothSnapshotsProtectUnrevealedIdentities()
        {
            MatchState state = CreateMainState();
            CardState host = AddRaidStackToFront(state.Player(0), "079-count-base", "079-count", Eva079Promo);
            for (int i = 0; i < 4; i++) Attach(host, NewCard("079-secret-" + i, Eva069, host.Owner, CardZone.Outside));
            Assert.That(EvaRedRuleRegistry.Shared.CanBeSelectedByOpponentTrigger(state, host, new PlayerId(1)), Is.False);
            CardSnapshot owner = PlayerSnapshotBuilder.Build(state, new PlayerId(0)).Players[0].FrontLine.Cards.Single();
            CardSnapshot opponent = PlayerSnapshotBuilder.Build(state, new PlayerId(1)).Players[0].FrontLine.Cards.Single();
            Assert.That(owner.FaceDownAttachments.Select(c => c.DefinitionId), Is.All.EqualTo(Eva069));
            Assert.That(opponent.FaceDownAttachments.All(c => string.IsNullOrEmpty(c.DefinitionId) && string.IsNullOrEmpty(c.InstanceId)), Is.True);
            state.Player(0).Hand.AddRange(host.DetachFaceDown(new[] { "079-secret-0" }, CardZone.Hand));
            Assert.That(EvaRedRuleRegistry.Shared.CanBeSelectedByOpponentTrigger(state, host, new PlayerId(1)), Is.True);
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, host), Is.EqualTo(host.TopDefinition.BP));
            state.Player(0).Hand.AddRange(host.DetachFaceDown(host.FaceDownCards.Select(c => c.InstanceId).ToArray(), CardZone.Hand));
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, host), Is.EqualTo(host.TopDefinition.BP + 5000));
            Assert.That(EvaRedRuleRegistry.Shared.CurrentImpactDamage(state, host), Is.EqualTo(3));
            AssertPrivacy(state);
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_105_05")]
        public void RecoveryMayBeDeclinedAndIneligibleSidelineCardsCannotBeSelected(bool declineDeploy)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState eligible = AddOutside(player, NewCard("105-valid", Eva069, player.Id, CardZone.Outside));
            CardState wrongName = AddOutside(player, NewCard("105-wrong-name", Eva074, player.Id, CardZone.Outside));
            CardState tooExpensive = AddOutside(player, NewCard("105-too-expensive", "UA44BT/EVA-1-071R", player.Id, CardZone.Outside));
            CardState wrongColour = AddOutside(player, SyntheticOwned("105-no-red", "\u7DBE\u6CE2 \u30EC\u30A4", player.Id));
            CardState removed = NewCard("105-removal-area", Eva069, player.Id, CardZone.Removed);
            player.Removed.Add(removed);
            AddDeckTop(player, Synthetic("105-recovery-draw-a", "draw", 1000));
            AddDeckTop(player, Synthetic("105-recovery-draw-b", "draw", 1000));
            CardState source = AddRaidStackToFront(player, "105-options-base", "105-options", Eva105);
            UAAttackEngine.Sideline(state, source);
            EffectSessionState discard = state.PendingEffectSession;
            Accept(Process(state, 0, "105-optional-discard", new ChooseCardsCommand(discard.Id, new[] { discard.CandidateTokens[0] })));
            EffectSessionState deploy = state.PendingEffectSession;
            Assert.That(deploy.CandidateInstanceIds, Does.Contain(eligible.TopInstanceId));
            foreach (CardState invalid in new[] { wrongName, tooExpensive, wrongColour, removed })
            {
                Assert.That(deploy.CandidateInstanceIds, Does.Not.Contain(invalid.TopInstanceId));
                RejectUnchanged(state, 0, new ChooseCardsCommand(deploy.Id, new[] { invalid.TopInstanceId }));
            }
            Accept(Process(state, 0, "105-optional-recovery", new ChooseCardsCommand(deploy.Id,
                declineDeploy ? Array.Empty<string>() : new[] { deploy.TokenFor(eligible.TopInstanceId) })));
            if (!declineDeploy) Accept(ResolveOption(state, 0, "105-optional-line", "energy"));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Removed.Select(c => c.TopInstanceId), Is.EqualTo(new[] { removed.TopInstanceId }));
            Assert.That(player.Outside.Any(c => c.TopInstanceId == eligible.TopInstanceId), Is.EqualTo(declineDeploy));
            if (!declineDeploy) Assert.That(player.EnergyLine.Single(c => c.TopInstanceId == eligible.TopInstanceId).Orientation, Is.EqualTo(CardOrientation.Rested));
        }

        private static void Accept(CommandResult result) { Assert.That(result.Accepted, Is.True, result.Reason.ToString()); }
        private static void RejectUnchanged(MatchState state, int seat, MatchCommand command)
        {
            string before = CanonicalStateWriter.Write(state);
            CommandResult rejected = Process(state, seat, "reject-" + Guid.NewGuid().ToString("N"), command);
            Assert.That(rejected.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }
        private static void AssertPrivacy(MatchState state)
        {
            foreach (int seat in new[] { 0, 1 })
                Assert.That(SnapshotPrivacyScanner.Scan(PlayerSnapshotBuilder.Build(state, new PlayerId(seat)), state, new PlayerId(seat)), Is.Empty);
        }
    }
}

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesEventsTests
    {
        [TestCase(CardZone.FrontLine)]
        [TestCase(CardZone.EnergyLine)]
        [Property("ReportCaseId", "UA_EFFECT_102_03")]
        public void ActiveTriggerValidatesFriendlyCharacterAndExpiresAtTurnEnd(CardZone line)
        {
            MatchState state = CreateTriggerState("UA44ST/EVA-1-102R");
            PlayerMatchState player = state.Player(1);
            AddLife(player, 1);
            CardState legal = AddLineCard(player, Eva069, line, CardOrientation.Rested);
            CardState field = AddLineCard(player, Eva093, CardZone.EnergyLine, CardOrientation.Rested);
            CardState enemy = AddLineCard(state.Player(0), NewCard("102-enemy-character", Eva069, new PlayerId(0), CardZone.FrontLine), CardZone.FrontLine, CardOrientation.Rested);
            CardState hand = AddHandCard(player, Eva069);
            ResolveOrderedTriggers(state, player.RevealedLife.Single());
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.Kind, Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
            Assert.That(target.CandidateInstanceIds, Does.Contain(legal.TopInstanceId));
            foreach (CardState invalid in new[] { field, enemy, hand })
            {
                Assert.That(target.CandidateInstanceIds, Does.Not.Contain(invalid.TopInstanceId));
                RejectUnchanged(state, 1, new ResolveTriggerTargetCommand(target.Id, invalid.TopInstanceId));
            }
            int bpBefore = legal.TopDefinition.BP;
            Accept(Process(state, 1, "102-active-target", new ResolveTriggerTargetCommand(target.Id, target.TokenFor(legal.TopInstanceId))));
            legal = EvaRuleCards.FindField(player, legal.TopInstanceId);
            Assert.That(legal.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, legal), Is.EqualTo(bpBefore + 3000));
            Assert.That(field.Orientation, Is.EqualTo(CardOrientation.Rested));
            AddDeckTop(player, Eva069);
            state.Phase = UAPhase.End;
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);
            Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, legal), Is.EqualTo(bpBefore));
            Assert.That(legal.Modifiers.Where(m => m.BPDelta == 3000), Is.Empty);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_01")]
        public void SearchMakesTheSelectedCharacterPubliclyRevealed()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 4);
            CardState source = AddHandCard(player, Eva093);
            CardState eligible = AddDeckTop(player, Synthetic("093-reveal-unit", CardType.Character, Unit00));
            AddDeckTop(player, Synthetic("093-reveal-other", CardType.Event, Unit00));
            Accept(Process(state, 0, "093-reveal-play", new PlayFieldCommand(source.TopInstanceId, CardZone.EnergyLine)));
            EffectSessionState choose = state.PendingEffectSession;
            Accept(Process(state, 0, "093-reveal-select", new ChooseCardsCommand(choose.Id, new[] { choose.TokenFor(eligible.TopInstanceId) })));
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(state.PublicCardReveals, Is.Empty,
                "The privately viewed cards must not be revealed before search resolution.");
            CommandResult result = Process(state, 0, "093-reveal-order", new OrderCardsCommand(order.Id, order.CandidateTokens));
            Accept(result);
            Assert.That(player.Hand.Select(c => c.TopInstanceId), Does.Contain(eligible.TopInstanceId));
            Assert.That(result.Events.Any(e => e.EventType == MatchEventType.CardsRevealed && e.Payload.Contains(eligible.DefinitionId)), Is.True,
                "The report requires the searched character to be revealed to both players.");
            PublicCardRevealState publicReveal = state.PublicCardReveals.Single();
            Assert.That(publicReveal.DefinitionIds,
                Is.EqualTo(new[] { eligible.DefinitionId }));
            Assert.That(publicReveal.Audience, Is.EqualTo(RevealAudience.AllPlayers));
            Assert.That(publicReveal.Lifetime, Is.EqualTo(RevealLifetime.CurrentRevision));
            Assert.That(publicReveal.Revision, Is.EqualTo(state.Revision));
            foreach (int seat in new[] { 0, 1 })
            {
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, new PlayerId(seat));
                RevealedIdentitySnapshot revealed = snapshot.RevealedIdentities.Single();
                Assert.That(revealed.DefinitionId, Is.EqualTo(eligible.DefinitionId));
                Assert.That(revealed.IdentityToken,
                    Is.EqualTo(player.Hand.Single().HiddenZoneToken));
                Assert.That(revealed.Audience, Is.EqualTo(RevealAudience.AllPlayers));
                Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, new PlayerId(seat)),
                    Is.Empty);
            }
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(1))
                .Players[0].Hand.Cards.Single().DefinitionId, Is.Null,
                "A public reveal must not permanently turn the private hand into a public zone.");
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_02")]
        public void SearchRejectsWrongTypeNameAndExcessSelectionsAndBottomsBelowUntouchedDeck()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 4);
            CardState source = AddHandCard(player, Eva093);
            CardState[] deck = {
                Synthetic("093-eligible-a", CardType.Character, Unit00),
                Synthetic("093-eligible-b", CardType.Character, Unit01),
                Synthetic("093-named-event", CardType.Event, Unit00),
                Synthetic("093-wrong-name", CardType.Character, "ordinary"),
                Synthetic("093-named-field", CardType.Field, Unit01),
                Synthetic("093-untouched", CardType.Character, Unit00)
            };
            foreach (CardState card in deck) { card.Zone = CardZone.Deck; player.Deck.Add(card); }
            Accept(Process(state, 0, "093-reject-play", new PlayFieldCommand(source.TopInstanceId, CardZone.EnergyLine)));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.CandidateInstanceIds, Is.EquivalentTo(deck.Take(2).Select(c => c.TopInstanceId)));
            foreach (CardState invalid in deck.Skip(2)) RejectUnchanged(state, 0, new ChooseCardsCommand(choose.Id, new[] { invalid.TopInstanceId }));
            RejectUnchanged(state, 0, new ChooseCardsCommand(choose.Id, choose.CandidateTokens));
            Accept(Process(state, 0, "093-reject-none", new ChooseCardsCommand(choose.Id, Array.Empty<string>())));
            EffectSessionState order = state.PendingEffectSession;
            Accept(Process(state, 0, "093-reject-order", new OrderCardsCommand(order.Id, deck.Take(5).Reverse().Select(c => order.TokenFor(c.TopInstanceId)))));
            Assert.That(player.Deck.Select(c => c.TopInstanceId), Is.EqualTo(new[] { deck[5] }.Concat(deck.Take(5).Reverse()).Select(c => c.TopInstanceId)));
            Assert.That(player.Hand, Is.Empty);
        }

        [TestCase(UAPhase.Move)]
        [TestCase(UAPhase.Attack)]
        [TestCase(UAPhase.End)]
        [Property("ReportCaseId", "UA_EFFECT_093_04")]
        public void FieldActivationRejectsWrongPhaseWithoutMutation(UAPhase phase)
        {
            MatchState state = CreateMainState();
            CardState source = AddLineCard(state.Player(0), Eva093, CardZone.EnergyLine, CardOrientation.Active);
            AddLineCard(state.Player(0), Eva069, CardZone.EnergyLine, CardOrientation.Rested);
            state.Phase = phase;
            RejectUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_093_04")]
        public void FieldActivationExcludesOtherZonesAndResetsAfterTurnEnd()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddLineCard(player, Eva093, CardZone.EnergyLine, CardOrientation.Active);
            CardState legal = AddLineCard(player, Eva069, CardZone.EnergyLine, CardOrientation.Rested);
            CardState front = AddLineCard(player, Eva069, CardZone.FrontLine, CardOrientation.Rested);
            CardState enemy = AddLineCard(state.Player(1), Eva069, CardZone.EnergyLine, CardOrientation.Rested);
            CardState hand = AddHandCard(player, Eva069);
            Accept(Process(state, 0, "093-precise-activate", new ActivateMainCommand(source.TopInstanceId)));
            EffectSessionState choice = state.PendingEffectSession;
            Assert.That(choice.CandidateInstanceIds, Is.EquivalentTo(new[] { source.TopInstanceId, legal.TopInstanceId }));
            foreach (CardState invalid in new[] { front, enemy, hand }) RejectUnchanged(state, 0, new ChooseCardsCommand(choice.Id, new[] { invalid.TopInstanceId }));
            Accept(Process(state, 0, "093-precise-target", new ChooseCardsCommand(choice.Id, new[] { choice.TokenFor(legal.TopInstanceId) })));
            RejectUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId));
            AddDeckTop(state.Player(0), NewCard("093-reset-draw-zero", Eva069, new PlayerId(0), CardZone.Deck));
            AddDeckTop(state.Player(1), NewCard("093-reset-draw-one", Eva069, new PlayerId(1), CardZone.Deck));
            state.Phase = UAPhase.End;
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted, Is.True);
            state.PendingDecision = null;
            state.Phase = UAPhase.End;
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(1)).Accepted, Is.True);
            state.PendingDecision = null;
            state.Phase = UAPhase.Main;
            legal = EvaRuleCards.FindField(player, legal.TopInstanceId);
            legal.Orientation = CardOrientation.Rested;
            Accept(Process(state, 0, "093-new-turn-activate", new ActivateMainCommand(source.TopInstanceId)));
            choice = state.PendingEffectSession;
            Accept(Process(state, 0, "093-new-turn-target", new ChooseCardsCommand(choice.Id, new[] { choice.TokenFor(legal.TopInstanceId) })));
            legal = EvaRuleCards.FindField(player, legal.TopInstanceId);
            Assert.That(legal.Orientation, Is.EqualTo(CardOrientation.Active));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_02")]
        public void EventRetiresAtMost5000BpOnlyFromOpponentFrontLine()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6, Shinji);
            CardState source = AddHandCard(player, Eva094);
            CardState friendly = AddLineCard(player, Eva069, CardZone.FrontLine, CardOrientation.Active);
            CardState energy = AddLineCard(state.Player(1), Eva069, CardZone.EnergyLine, CardOrientation.Active);
            CardState tooHigh = AddLineCard(state.Player(1), Synthetic("094-over-limit", CardType.Character, "enemy", 5001), CardZone.FrontLine, CardOrientation.Active);
            CardState legal = AddLineCard(state.Player(1), Synthetic("094-at-limit", CardType.Character, "enemy", 5000), CardZone.FrontLine, CardOrientation.Active);
            CardState enemyHand = AddHandCard(state.Player(1), Eva069);
            Accept(Process(state, 0, "094-boundary-play", new PlayEventCommand(source.TopInstanceId)));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.CandidateInstanceIds, Is.EqualTo(new[] { legal.TopInstanceId }));
            foreach (CardState invalid in new[] { friendly, energy, tooHigh, enemyHand }) RejectUnchanged(state, 0, new ChooseCardsCommand(choose.Id, new[] { invalid.TopInstanceId }));
            Accept(Process(state, 0, "094-boundary-select", new ChooseCardsCommand(choose.Id, new[] { choose.TokenFor(legal.TopInstanceId) })));
            Assert.That(state.Player(1).Outside.Select(c => c.TopInstanceId), Does.Contain(legal.TopInstanceId));
            Assert.That(state.Player(1).FrontLine.Select(c => c.TopInstanceId), Does.Contain(tooHigh.TopInstanceId));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_04")]
        public void SpecialTriggerIgnoresNormalPrerequisiteAndBpLimitButRejectsWrongZones()
        {
            MatchState state = CreateTriggerState(Eva094);
            AddLife(state.Player(1), 1);
            CardState legal = AddLineCard(state.Player(0), Synthetic("094-special-high", CardType.Character, "ordinary", 12000), CardZone.FrontLine, CardOrientation.Active);
            CardState energy = AddLineCard(state.Player(0), Eva069, CardZone.EnergyLine, CardOrientation.Active);
            CardState friendly = AddLineCard(state.Player(1), Eva069, CardZone.FrontLine, CardOrientation.Active);
            ResolveOrderedTriggers(state, state.Player(1).RevealedLife.Single());
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.CandidateInstanceIds, Is.EqualTo(new[] { legal.TopInstanceId }));
            RejectUnchanged(state, 1, new ResolveTriggerTargetCommand(target.Id, energy.TopInstanceId));
            RejectUnchanged(state, 1, new ResolveTriggerTargetCommand(target.Id, friendly.TopInstanceId));
            Accept(Process(state, 1, "094-special-high-target", new ResolveTriggerTargetCommand(target.Id, target.TokenFor(legal.TopInstanceId))));
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Does.Contain(legal.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase(1, 2)]
        [TestCase(2, 3)]
        [TestCase(3, 3)]
        [Property("ReportCaseId", "UA_EFFECT_100_01")]
        public void EventRestoresTwoApAfterPayingOneAndCapsAtMaximum(int initial, int expected)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            SetActionPoints(player, 3, initial);
            CardState source = AddHandCard(player, Eva100);
            Accept(Process(state, 0, "100-numeric-ap", new PlayEventCommand(source.TopInstanceId)));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(expected));
            Assert.That(player.Outside.Select(c => c.TopInstanceId), Does.Contain(source.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_100_02")]
        public void FinalAtZeroLifeRestoresTopCardBeforeVictoryIsDetermined()
        {
            MatchState state = CreateTriggerState(Eva100);
            PlayerMatchState player = state.Player(1);
            CardState top = AddDeckTop(player, Eva069);
            int ap = player.AvailableActionPoints;
            Assert.That(player.Life, Is.Empty);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            EffectSessionState order = state.PendingEffectSession;
            Accept(Process(state, 1, "100-final-order", new ChooseCardsCommand(order.Id, order.CandidateTokens)));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress), "Victory must wait while Final activation is pending.");
            EffectSessionState activate = state.PendingEffectSession;
            Accept(Process(state, 1, "100-final-activate", new ChooseOptionCommand(activate.Id, activate.CandidateTokens.Single())));
            Assert.That(player.Life.Select(c => c.TopInstanceId), Is.EqualTo(new[] { top.TopInstanceId }));
            Assert.That(player.Deck, Is.Empty);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(ap));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_100_03")]
        public void FinalWithRemainingLifeDoesNotAddLifeOrExecuteEventApRecovery()
        {
            MatchState state = CreateTriggerState(Eva100);
            PlayerMatchState player = state.Player(1);
            AddLife(player, 1);
            CardState existingLife = player.Life.Single();
            CardState top = AddDeckTop(player, Eva069);
            SetActionPoints(player, 3, 0);
            ResolveOrderedTriggers(state, player.RevealedLife.Single());
            Assert.That(player.Life.Select(c => c.TopInstanceId), Is.EqualTo(new[] { existingLife.TopInstanceId }));
            Assert.That(player.Deck.Select(c => c.TopInstanceId), Is.EqualTo(new[] { top.TopInstanceId }));
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(player.RevealedLife, Is.Empty);
            Assert.That(player.Outside.Select(c => c.DefinitionId), Does.Contain(Eva100));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        private static void Accept(CommandResult result) { Assert.That(result.Accepted, Is.True, result.Reason.ToString()); }
        private static void RejectUnchanged(MatchState state, int seat, MatchCommand command)
        {
            string before = CanonicalStateWriter.Write(state);
            CommandResult rejected = Process(state, seat, "reject-" + Guid.NewGuid().ToString("N"), command);
            Assert.That(rejected.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }
    }
}

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesPromoAndEventsTests
    {
        private const string Eva074 = "UA44BT/EVA-1-074U";

        [TestCase(0)]
        [TestCase(1)]
        [Property("ReportCaseId", "UA_EFFECT_079_02")]
        public void AttachReiAllowsFewerAndExcludesWrongNameColourTypeAndZone(int count)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 7);
            CardState baseCard = AddFront(player, NewCard("079-optional-base", Eva074, player.Id, CardZone.FrontLine));
            CardState raid = AddHand(player, Eva079Promo);
            CardState eligible = AddOutside(player, NewCard("079-optional-rei", Eva069, player.Id, CardZone.Outside));
            CardState wrongName = AddOutside(player, NewCard("079-optional-shinji", Eva074, player.Id, CardZone.Outside));
            CardState wrongColour = AddOutside(player, Synthetic("079-optional-colour", Rei, 1000));
            CardState wrongType = new CardState("079-optional-event", new CardDefinition("TEST/079-named-event", CardType.Event, 0, 1,
                new EnergyRequirement(1, new Dictionary<UAColor, int> { [UAColor.Red] = 1 }), EnergyRequirement.None,
                "", "", TriggerKind.None, "", Array.Empty<Keyword>(), Rei), player.Id, CardZone.Outside);
            AddOutside(player, wrongType);
            CardState wrongZone = NewCard("079-optional-removed", Eva069, player.Id, CardZone.Removed);
            player.Removed.Add(wrongZone);
            Accept(Process(state, 0, "079-optional-raid", new RaidCommand(raid.TopInstanceId, baseCard.TopInstanceId)));
            EffectSessionState choice = state.PendingEffectSession;
            Assert.That(choice.CandidateInstanceIds, Is.EqualTo(new[] { eligible.TopInstanceId }));
            foreach (CardState invalid in new[] { wrongName, wrongColour, wrongType, wrongZone })
                RejectUnchanged(state, 0, new ChooseCardsCommand(choice.Id, new[] { invalid.TopInstanceId }));
            Accept(Process(state, 0, "079-optional-attach", new ChooseCardsCommand(choice.Id,
                count == 0 ? Array.Empty<string>() : new[] { choice.TokenFor(eligible.TopInstanceId) })));
            CardState host = player.FrontLine.Single(c => c.TopInstanceId == raid.TopInstanceId);
            Assert.That(host.FaceDownCards.Select(c => c.InstanceId), Is.EqualTo(count == 0 ? Array.Empty<string>() : new[] { eligible.TopInstanceId }));
            Assert.That(player.Outside.Any(c => c.TopInstanceId == eligible.TopInstanceId), Is.EqualTo(count == 0));
            AssertPrivacy(state);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_079_04")]
        public void FourAttachmentsProtectOnlyFromOpponentTriggers()
        {
            MatchState state = CreateMainState();
            CardState host = AddRaidStackToFront(state.Player(0), "079-normal-base", "079-normal", Eva079Promo);
            for (int i = 0; i < 4; i++) Attach(host, NewCard("079-normal-hidden-" + i, Eva069, host.Owner, CardZone.Outside));
            Assert.That(EvaRedRuleRegistry.Shared.CanBeSelectedByOpponentTrigger(state, host, new PlayerId(1)), Is.False);
            Assert.That(EvaRedRuleRegistry.Shared.CanBeSelectedByOpponentTrigger(state, host, new PlayerId(0)), Is.True);
            state.ActivePlayer = new PlayerId(1);
            PlayerMatchState opponent = state.Player(1);
            AddEnergy(opponent, 6);
            AddFront(opponent, SyntheticOwned("079-normal-shinji", Shinji, opponent.Id));
            CardState eventCard = AddHand(opponent, "UA44BT/EVA-1-094C");
            Accept(Process(state, 1, "079-normal-event", new PlayEventCommand(eventCard.TopInstanceId)));
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.CandidateInstanceIds, Does.Contain(host.TopInstanceId),
                "A normal Event may target the same protected character.");
            Accept(Process(state, 1, "079-normal-target", new ChooseCardsCommand(target.Id, new[] { target.TokenFor(host.TopInstanceId) })));
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Does.Contain(host.TopInstanceId));
        }
    }

    public sealed partial class ReportCardCasesEventsTests
    {
        [Test]
        [Property("ReportCaseId", "UA_EFFECT_094_03")]
        public void AttachmentChoicesRejectForeignReiAndOccupiedOrWrongNamedHosts()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState legalHost = AddLineCard(player, Synthetic("094-valid-host", CardType.Character, Shinji), CardZone.EnergyLine, CardOrientation.Active);
            CardState occupied = AddLineCard(player, Synthetic("094-occupied-host", CardType.Character, Shinji), CardZone.FrontLine, CardOrientation.Active);
            occupied.AttachFaceDown(NewCard("094-occupied-hidden", Eva069, player.Id, CardZone.Outside));
            CardState wrongHost = AddLineCard(player, NewCard("094-wrong-host", Eva069, player.Id, CardZone.FrontLine), CardZone.FrontLine, CardOrientation.Active);
            CardState foreignHost = AddLineCard(state.Player(1), Synthetic("094-foreign-host", CardType.Character, Shinji), CardZone.FrontLine, CardOrientation.Active);
            CardState eligible = AddOutsideCard(player, NewCard("094-valid-rei", Eva069, player.Id, CardZone.Outside));
            CardState wrongRei = AddOutsideCard(player, NewCard("094-wrong-rei", Eva074, player.Id, CardZone.Outside));
            CardState foreignRei = AddOutsideCard(state.Player(1), NewCard("094-foreign-rei", Eva069, new PlayerId(1), CardZone.Outside));
            CardState target = AddLineCard(state.Player(1), Synthetic("094-target-first", CardType.Character, "enemy"), CardZone.FrontLine, CardOrientation.Active);
            CardState eventCard = AddHandCard(player, Eva094);
            Accept(Process(state, 0, "094-invalid-attach-play", new PlayEventCommand(eventCard.TopInstanceId)));
            EffectSessionState retire = state.PendingEffectSession;
            Accept(Process(state, 0, "094-invalid-attach-retire", new ChooseCardsCommand(retire.Id, new[] { retire.TokenFor(target.TopInstanceId) })));
            EffectSessionState rei = state.PendingEffectSession;
            Assert.That(rei.CandidateInstanceIds, Is.EqualTo(new[] { eligible.TopInstanceId }));
            foreach (CardState invalid in new[] { wrongRei, foreignRei }) RejectUnchanged(state, 0, new ChooseCardsCommand(rei.Id, new[] { invalid.TopInstanceId }));
            Accept(Process(state, 0, "094-invalid-attach-rei", new ChooseCardsCommand(rei.Id, new[] { rei.TokenFor(eligible.TopInstanceId) })));
            EffectSessionState host = state.PendingEffectSession;
            Assert.That(host.CandidateInstanceIds, Is.EqualTo(new[] { legalHost.TopInstanceId }));
            foreach (CardState invalid in new[] { occupied, wrongHost, foreignHost }) RejectUnchanged(state, 0, new ChooseCardsCommand(host.Id, new[] { invalid.TopInstanceId }));
            Accept(Process(state, 0, "094-invalid-attach-host", new ChooseCardsCommand(host.Id, new[] { host.TokenFor(legalHost.TopInstanceId) })));
            Assert.That(EvaRuleCards.FindField(player, legalHost.TopInstanceId).FaceDownCards.Select(c => c.InstanceId), Is.EqualTo(new[] { eligible.TopInstanceId }));
            foreach (int seat in new[] { 0, 1 })
                Assert.That(SnapshotPrivacyScanner.Scan(PlayerSnapshotBuilder.Build(state, new PlayerId(seat)), state, new PlayerId(seat)), Is.Empty);
        }
    }
}

namespace FYP.UA.MatchCore.Tests
{
    public sealed partial class ReportCardCasesEventsTests
    {
        [TestCase("hand")]
        [TestCase("sideline")]
        [TestCase("opponent")]
        [TestCase("field-card")]
        [Property("ReportCaseId", "UA_EFFECT_094_01")]
        public void EventNamePrerequisiteRequiresOwnFieldCharacter(string variation)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState named = Synthetic("094-condition-location", variation == "field-card" ? CardType.Field : CardType.Character, Shinji);
            if (variation == "hand") player.Hand.Add(named);
            else if (variation == "sideline") AddOutsideCard(player, named);
            else AddLineCard(state.Player(variation == "opponent" ? 1 : 0), named, CardZone.FrontLine, CardOrientation.Active);
            CardState eventCard = AddHandCard(player, Eva094);
            RejectUnchanged(state, 0, new PlayEventCommand(eventCard.TopInstanceId));
        }
    }
}
