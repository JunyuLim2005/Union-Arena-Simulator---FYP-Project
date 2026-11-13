using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class RaidTests
    {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void EnergyLineRaidWaitsForPositionChoice(bool move, bool fullFront)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState basis = PlayRuleFixture.AddEnergy(player, "position-base",
                "UA44BT/EVA-1-069C");
            basis.Orientation = CardOrientation.Rested;
            CardState raid = PlayRuleFixture.AddHand(player, "position-raid",
                "UA44BT/EVA-1-080SR★");
            if (fullFront)
                for (int index = 0; index < 4; index++)
                    PlayRuleFixture.AddFront(player, "front-" + index,
                        EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-071R"]);

            Assert.That(PlayRuleFixture.Process(state, "position-raid",
                new RaidCommand(raid.TopInstanceId, basis.TopInstanceId))
                .Accepted, Is.True);

            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
            CardState stack = player.EnergyLine.Single(card =>
                card.TopInstanceId == raid.TopInstanceId);
            Assert.That(stack.RaidAbilitiesEnabled, Is.True);
            Assert.That(stack.Orientation, Is.EqualTo(CardOrientation.Active));
            EffectSessionState choice = state.PendingEffectSession;
            Assert.That(choice, Is.Not.Null,
                "An Energy Line Raid must offer stay/move before changing lines.");
            Assert.That(choice.ChoiceKind, Is.EqualTo(EffectChoiceKind.Option));
            Assert.That(choice.TryResolveTokens(choice.CandidateTokens,
                out string[] options), Is.True);
            Assert.That(options,
                Is.EquivalentTo(new[] { "stay", "move" }));
            Assert.That(new EffectSessionEngine().CreateView(state,
                new PlayerId(1)), Is.Null);

            Assert.That(PlayRuleFixture.Process(state, "choose-position",
                new ChooseOptionCommand(choice.Id,
                    choice.CandidateTokens[Array.IndexOf(options,
                        move ? "move" : "stay")])).Accepted, Is.True);
            if (move && fullFront)
            {
                EffectSessionState replacement = state.PendingEffectSession;
                Assert.That(replacement.ChoiceKind, Is.EqualTo(EffectChoiceKind.Cards));
                Assert.That(PlayRuleFixture.Process(state, "choose-replacement",
                    new ChooseCardsCommand(replacement.Id,
                        new[] { replacement.TokenFor("front-0") })).Accepted,
                    Is.True);
                Assert.That(player.Removed.Select(card => card.TopInstanceId),
                    Does.Contain("front-0"));
            }

            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
            Assert.That(player.FrontLine.Any(card =>
                card.TopInstanceId == raid.TopInstanceId), Is.EqualTo(move));
            Assert.That(player.EnergyLine.Any(card =>
                card.TopInstanceId == raid.TopInstanceId), Is.EqualTo(!move));
            if (!move)
                Assert.That(player.Removed, Is.Empty);
            MatchStateInvariantValidator.AssertValid(state);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EnergyRaidRunsWhenPlayedOnlyAfterPositionChoice(bool move)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState basis = PlayRuleFixture.AddEnergy(player, "shinji-base",
                "UA44BT/EVA-1-074U");
            CardState raid = PlayRuleFixture.AddHand(player, "raid-079",
                "UAPR/EVA-1-079UR");
            player.Outside.Add(new CardState("outside-rei",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-069C"],
                player.Id, CardZone.Outside));

            Assert.That(PlayRuleFixture.Process(state, "raid-079",
                new RaidCommand(raid.TopInstanceId, basis.TopInstanceId))
                .Accepted, Is.True);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("system.raid.position"));
            PlayRuleFixture.ResolveRaidPosition(state, move);

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.079.on-play.attach"));
            Assert.That(state.PendingEffectSession.SourceInstanceId,
                Is.EqualTo(raid.TopInstanceId));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
        }

        [Test]
        public void NamedRaidStacksPaysCostsAndMovesActiveToFront()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState baseCard = PlayRuleFixture.AddEnergy(
                player,
                "rei-base",
                "UA44BT/EVA-1-069C");
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "eva-zero-raid",
                "UA44BT/EVA-1-080SR★");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "raid-zero",
                new RaidCommand(
                    raidCard.InstanceId,
                    baseCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            PlayRuleFixture.ResolveRaidPosition(state);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
            Assert.That(player.EnergyLine.Select(card => card.TopInstanceId),
                Does.Not.Contain(raidCard.InstanceId));
            CardState stack = player.FrontLine.Single();
            Assert.That(stack.RaidStack, Has.Count.EqualTo(2));
            Assert.That(stack.TopInstanceId, Is.EqualTo(raidCard.InstanceId));
            Assert.That(stack.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(stack.RaidAbilitiesEnabled, Is.True);
        }

        [Test]
        public void RaidRejectsWrongNameWithoutPayingOrChangingZones()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState wrongBase = PlayRuleFixture.AddFront(
                player,
                "shinji-base",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-074U"]);
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "eva-zero-raid",
                "UA44BT/EVA-1-080SR★");
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "raid-wrong-name",
                new RaidCommand(
                    raidCard.InstanceId,
                    wrongBase.TopInstanceId));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void RaidCannotStackOnCharacterThatCarriesRaid()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState raidCapableBase = PlayRuleFixture.AddFront(
                player,
                "raid-capable-base",
                EvaRedFixture.CreateDeck().Catalog["UA44ST/EVA-1-105SR"]);
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "eva-zero-raid",
                "UA44BT/EVA-1-080SR★");
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "raid-on-raid",
                new RaidCommand(
                    raidCard.InstanceId,
                    raidCapableBase.TopInstanceId));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void TraitRaidAcceptsCharacterWithRequiredTrait()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardDefinition baseDefinition = PlayRuleFixture.Definition(
                "TEST/TRAIT-BASE",
                CardType.Character,
                traits: "Pilot / NERV");
            CardDefinition raidDefinition = new CardDefinition(
                "TEST/TRAIT-RAID",
                CardType.Character,
                4000,
                1,
                EnergyRequirement.None,
                EnergyRequirement.None,
                "-",
                "-",
                TriggerKind.None,
                string.Empty,
                new[] { Keyword.Raid },
                "Trait Raider",
                new RaidRequirement(RaidRequirementKind.Trait, "NERV"));
            CardState baseCard = PlayRuleFixture.AddFront(
                player,
                "trait-base",
                baseDefinition);
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "trait-raid",
                raidDefinition);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "trait-raid",
                new RaidCommand(
                    raidCard.InstanceId,
                    baseCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.FrontLine.Single().RaidAbilitiesEnabled,
                Is.True);
        }

        [Test]
        public void NormalPlayOfRaidCardDoesNotEnableRaidBoxAbilities()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "normal-eva-zero",
                "UA44BT/EVA-1-080SR★");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "normal-raid-card-play",
                new PlayCharacterCommand(
                    raidCard.InstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            CardState played = player.FrontLine.Single();
            Assert.That(played.RaidStack, Has.Count.EqualTo(1));
            Assert.That(played.RaidAbilitiesEnabled, Is.False);
            Assert.That(played.Orientation, Is.EqualTo(CardOrientation.Rested));
        }

        [Test]
        public void RaidFailureAfterFullFrontSelectionIsAtomic()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(0);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState baseCard = PlayRuleFixture.AddEnergy(
                player,
                "rei-base",
                "UA44BT/EVA-1-069C");
            for (int index = 0; index < 4; index++)
            {
                PlayRuleFixture.AddFront(
                    player,
                    $"front-{index}",
                    EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-071R"]);
            }

            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "eva-zero-raid",
                "UA44BT/EVA-1-080SR★");
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "unaffordable-full-front-raid",
                new RaidCommand(
                    raidCard.InstanceId,
                    baseCard.TopInstanceId,
                    player.FrontLine[0].TopInstanceId));

            Assert.That(result.Reason,
                Is.EqualTo(RejectReason.InsufficientActionPoints));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void ReplacingRaidStackSendsTopToRemovalAndBaseToOutside()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(3);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState baseCard = PlayRuleFixture.AddEnergy(
                player,
                "rei-under-raid",
                "UA44BT/EVA-1-069C");
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "raid-top-to-remove",
                "UA44BT/EVA-1-080SR★");
            Assert.That(PlayRuleFixture.Process(
                state,
                "build-raid-stack",
                new RaidCommand(
                    raidCard.InstanceId,
                    baseCard.TopInstanceId)).Accepted, Is.True);
            PlayRuleFixture.ResolveRaidPosition(state);

            for (int index = 0; index < 3; index++)
            {
                PlayRuleFixture.AddFront(
                    player,
                    $"front-filler-{index}",
                    EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-071R"]);
            }

            CardState entering = PlayRuleFixture.AddHand(
                player,
                "new-front-card",
                "UA44BT/EVA-1-071R");
            CardState raidStack = player.FrontLine.Single(card =>
                card.TopInstanceId == raidCard.InstanceId);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "replace-raid-stack",
                new PlayCharacterCommand(
                    entering.InstanceId,
                    CardZone.FrontLine,
                    raidStack.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.Removed.Select(card => card.TopInstanceId),
                Does.Contain(raidCard.InstanceId));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain(baseCard.InstanceId));
            Assert.That(player.Removed.SelectMany(card => card.RaidStack),
                Has.None.Property(nameof(CardLayerState.InstanceId))
                    .EqualTo(baseCard.InstanceId));
        }

        [Test]
        public void AcceptedPlayPreservesEnergyModifierThroughCloneCommit()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState energy = PlayRuleFixture.AddEnergy(
                player,
                "modified-energy",
                "UA44BT/EVA-1-085R");
            energy.Modifiers.Add(new CardModifierState(
                "energy-plus-two",
                0,
                new EnergyRequirement(
                    2,
                    new Dictionary<UAColor, int> { [UAColor.Red] = 2 }),
                new[] { Keyword.Step },
                EffectExpiry.EndOfTurn));
            CardState field = PlayRuleFixture.AddHand(
                player,
                "four-energy-field",
                "UA44BT/EVA-1-093C");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "modifier-backed-play",
                new PlayFieldCommand(
                    field.InstanceId,
                    CardZone.EnergyLine));

            Assert.That(result.Accepted, Is.True);
            CardState committedEnergy = player.EnergyLine.Single(card =>
                card.TopInstanceId == energy.InstanceId);
            Assert.That(committedEnergy.Modifiers, Has.Count.EqualTo(1));
            Assert.That(committedEnergy.Modifiers[0].Id,
                Is.EqualTo("energy-plus-two"));
            Assert.That(committedEnergy.Modifiers[0].GeneratedEnergyBonus.Total,
                Is.EqualTo(2));
            Assert.That(committedEnergy.Modifiers[0].GrantedKeywords,
                Does.Contain(Keyword.Step));
        }

        [Test]
        public void RaidDisablesModifiersThatBelongedToBaseCharacter()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState baseCard = PlayRuleFixture.AddEnergy(
                player,
                "modified-rei-base",
                "UA44BT/EVA-1-069C");
            baseCard.Modifiers.Add(new CardModifierState(
                "base-character-effect",
                3000,
                new EnergyRequirement(
                    1,
                    new Dictionary<UAColor, int> { [UAColor.Red] = 1 }),
                new[] { Keyword.Step },
                EffectExpiry.EndOfTurn));
            CardState raidCard = PlayRuleFixture.AddHand(
                player,
                "raid-over-modified-base",
                "UA44BT/EVA-1-080SR★");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "raid-clears-base-effects",
                new RaidCommand(
                    raidCard.InstanceId,
                    baseCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            PlayRuleFixture.ResolveRaidPosition(state);
            Assert.That(player.FrontLine.Single().Modifiers, Is.Empty);
        }

        [Test]
        public void AddRaidLayerRejectsSecondRaidBeforeMutation()
        {
            CardDefinition baseDefinition =
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-069C"];
            CardDefinition raidDefinition =
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-080SR★"];
            var stack = new CardState(
                "raid-base",
                baseDefinition,
                new PlayerId(0),
                CardZone.FrontLine);
            var firstRaid = new CardState(
                "first-raid",
                raidDefinition,
                new PlayerId(0),
                CardZone.Hand);
            var secondRaid = new CardState(
                "second-raid",
                raidDefinition,
                new PlayerId(0),
                CardZone.Hand);
            MethodInfo addRaidLayer = RaidLayerMethod();
            addRaidLayer.Invoke(stack, new object[] { firstRaid });

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(() =>
                    addRaidLayer.Invoke(stack, new object[] { secondRaid }));

            Assert.That(exception.InnerException,
                Is.TypeOf<InvalidOperationException>());
            Assert.That(stack.RaidStack, Has.Count.EqualTo(2));
            Assert.That(stack.TopInstanceId, Is.EqualTo("first-raid"));
        }

        [Test]
        public void AddRaidLayerRejectsRaidCapableBaseBeforeMutation()
        {
            CardDefinition raidDefinition =
                EvaRedFixture.CreateDeck().Catalog["UA44ST/EVA-1-105SR"];
            CardDefinition topDefinition =
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-080SR★"];
            var invalidBase = new CardState(
                "raid-capable-base",
                raidDefinition,
                new PlayerId(0),
                CardZone.FrontLine);
            var raidTop = new CardState(
                "raid-top",
                topDefinition,
                new PlayerId(0),
                CardZone.Hand);

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(() =>
                    RaidLayerMethod().Invoke(
                        invalidBase,
                        new object[] { raidTop }));

            Assert.That(exception.InnerException,
                Is.TypeOf<InvalidOperationException>());
            Assert.That(invalidBase.RaidStack, Has.Count.EqualTo(1));
            Assert.That(invalidBase.RaidAbilitiesEnabled, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ProcessorInvariantRejectsMalformedRaidWithoutCommit(
            bool tripleStack)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardDefinition baseDefinition = tripleStack
                ? EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-069C"]
                : EvaRedFixture.CreateDeck().Catalog["UA44ST/EVA-1-105SR"];
            CardDefinition raidDefinition =
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-080SR★"];
            CardState malformed = PlayRuleFixture.AddFront(
                player,
                "malformed-base",
                baseDefinition);
            AppendLayerWithoutRules(malformed, "malformed-top", raidDefinition);
            if (tripleStack)
            {
                AppendLayerWithoutRules(
                    malformed,
                    "malformed-third",
                    raidDefinition);
            }

            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                tripleStack ? "reject-triple-raid" : "reject-raid-base",
                new AdvancePhaseCommand());

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void SecondRaidCommandRejectsWithoutCanonicalMutation()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(3);
            PlayerMatchState player = state.Player(0);
            AddSixRedEnergy(player);
            CardState baseCard = PlayRuleFixture.AddEnergy(
                player,
                "command-raid-base",
                "UA44BT/EVA-1-069C");
            CardState firstRaid = PlayRuleFixture.AddHand(
                player,
                "command-first-raid",
                "UA44BT/EVA-1-080SR★");
            Assert.That(PlayRuleFixture.Process(
                state,
                "first-command-raid",
                new RaidCommand(
                    firstRaid.InstanceId,
                    baseCard.TopInstanceId)).Accepted, Is.True);
            PlayRuleFixture.ResolveRaidPosition(state);
            CardState secondRaid = PlayRuleFixture.AddHand(
                player,
                "command-second-raid",
                "UA44BT/EVA-1-080SR★");
            CardState target = player.FrontLine.Single();
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "second-command-raid",
                new RaidCommand(
                    secondRaid.InstanceId,
                    target.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        private static MethodInfo RaidLayerMethod()
        {
            return typeof(CardState).GetMethod(
                "AddRaidLayer",
                BindingFlags.Instance | BindingFlags.NonPublic);
        }

        private static void AppendLayerWithoutRules(
            CardState stack,
            string instanceId,
            CardDefinition definition)
        {
            var source = new CardState(
                instanceId,
                definition,
                new PlayerId(0),
                CardZone.Hand);
            FieldInfo field = typeof(CardState).GetField(
                "raidStack",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var layers = (IList)field.GetValue(stack);
            layers.Add(source.RaidStack[0]);
            typeof(CardState).GetProperty(
                    nameof(CardState.RaidAbilitiesEnabled),
                    BindingFlags.Instance | BindingFlags.Public)
                .SetValue(stack, true);
        }

        private static void AddSixRedEnergy(PlayerMatchState player)
        {
            for (int index = 0; index < 3; index++)
            {
                PlayRuleFixture.AddEnergy(
                    player,
                    $"six-red-{index}",
                    "UA44BT/EVA-1-085R");
            }
        }
    }
}
