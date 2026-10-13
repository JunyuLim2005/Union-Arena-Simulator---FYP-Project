using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class AttackResolutionTests
    {
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();

        [Test]
        public void AttackEndQueueCloneAndCommitDeepCopySources()
        {
            MatchState state = StateReadyForAttackEnd();
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState("queue-source", new PlayerId(0))
                })
            {
                CurrentSourceInstanceId = "queue-source"
            };

            MatchState clone = state.DeepClone();
            clone.PendingAttackEndQueue.CurrentSourceInstanceId =
                "clone-source";

            Assert.That(clone.PendingAttackEndQueue,
                Is.Not.SameAs(state.PendingAttackEndQueue));
            Assert.That(clone.PendingAttackEndQueue.RemainingSources[0],
                Is.Not.SameAs(state.PendingAttackEndQueue.RemainingSources[0]));
            Assert.That(state.PendingAttackEndQueue.CurrentSourceInstanceId,
                Is.EqualTo("queue-source"));

            MatchState committed = StateReadyForAttackEnd();
            committed.CommitFrom(clone);
            clone.PendingAttackEndQueue.CurrentSourceInstanceId =
                "changed-after-commit";

            Assert.That(committed.PendingAttackEndQueue,
                Is.Not.SameAs(clone.PendingAttackEndQueue));
            Assert.That(committed.PendingAttackEndQueue.RemainingSources[0],
                Is.Not.SameAs(clone.PendingAttackEndQueue.RemainingSources[0]));
            Assert.That(committed.PendingAttackEndQueue.CurrentSourceInstanceId,
                Is.EqualTo("clone-source"));
        }

        [Test]
        public void AttackEndDiscoveryScansBothPlayersFrontAndEnergyLines()
        {
            var registry = new EvaRedRuleRegistry(new EvaRedCardRule[]
            {
                new AttackEndProbeRule()
            });
            MatchState state = StateReadyForAttackEnd();
            AddAttackEndCard(state.Player(0).FrontLine, "p0-front", 0,
                CardZone.FrontLine);
            AddAttackEndCard(state.Player(0).EnergyLine, "p0-energy", 0,
                CardZone.EnergyLine);
            AddAttackEndCard(state.Player(1).FrontLine, "p1-front", 1,
                CardZone.FrontLine);
            AddAttackEndCard(state.Player(1).EnergyLine, "p1-energy", 1,
                CardZone.EnergyLine);

            IReadOnlyList<AttackEndSourceState> sources =
                registry.FindAttackEndSources(state, state.PendingAttack);

            Assert.That(sources.Select(item => item.SourceInstanceId),
                Is.EqualTo(new[]
                {
                    "p0-front", "p0-energy", "p1-front", "p1-energy"
                }));
        }

        [Test]
        public void NoAttackEndSourcesReturnsToActionableAttackPhase()
        {
            var registry = new EvaRedRuleRegistry(
                Array.Empty<EvaRedCardRule>());
            var attackEnd = new UAAttackEndEngine(registry);
            MatchState state = StateReadyForAttackEnd();

            RuleResult result = attackEnd.Begin(state);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
        }

        [Test]
        public void SameOwnerChoosesSourceBeforeActivationConfirmation()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("first", 0),
                ("second", 0));
            var attackEnd = new UAAttackEndEngine(registry);

            attackEnd.Begin(state);

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UAAttackEndEngine.SourceSelectionRuleId));
            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(0)));
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void SameOwnerCanSelectSecondSourceForActivation()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("first", 0),
                ("second", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            ResolveSourceAndActivate(
                commandProcessor,
                state,
                "second",
                "select-second-source");

            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { "second" }));
        }

        [Test]
        public void DefenderSourcesWaitUntilAttackerSourcesFinish()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("attacker-owner", 0),
                ("defender-owner", 1));
            var attackEnd = new UAAttackEndEngine(registry);
            attackEnd.Begin(state);

            ResolveActivation(attackEnd, state, yes: false);

            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(state.PendingEffectSession.SourceInstanceId,
                Is.EqualTo("defender-owner"));
        }

        [Test]
        public void YesActivatesAttackEndSourceExactlyOnce()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("confirmed", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            attackEnd.Begin(state);

            ResolveActivation(attackEnd, state, yes: true);
            attackEnd.Resume(state);

            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { "confirmed" }));
            Assert.That(state.PendingAttackEndQueue, Is.Null);
        }

        [Test]
        public void NoSkipsAttackEndSource()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("declined", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            attackEnd.Begin(state);

            ResolveActivation(attackEnd, state, yes: false);

            Assert.That(rule.ActivatedSourceIds, Is.Empty);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NestedEffectCompletionOrCancellationResumesAttackEndQueue(
            bool cancelNested)
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                (AttackEndProbeRule.NestedSourceId, 0));
            var attackEnd = new UAAttackEndEngine(registry);
            var sessions = new EffectSessionEngine();
            attackEnd.Begin(state);

            ResolveActivation(attackEnd, state, yes: true);

            Assert.That(state.PendingAttackEndQueue, Is.Not.Null);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(AttackEndProbeRule.NestedRuleId));
            EffectSessionState nested = state.PendingEffectSession;
            RuleResult completed = cancelNested
                ? sessions.CancelOptionalChoice(
                    state, nested.Owner, nested.Id)
                : sessions.ChooseOption(
                    state,
                    nested.Owner,
                    nested.Id,
                    nested.CandidateTokens.Single());
            Assert.That(completed.Accepted, Is.True);
            Assert.That(registry.ResolveCompletedEffect(state).Accepted,
                Is.True);

            attackEnd.Resume(state);

            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { AttackEndProbeRule.NestedSourceId }));
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
        }

        [Test]
        public void SourceThatLosesAttackEndEligibilityBeforeItsTurnIsSkipped()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                (AttackEndProbeRule.NestedSourceId, 0),
                ("no-longer-eligible", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            EffectSessionState selection = state.PendingEffectSession;
            int nestedIndex = selection.CandidateInstanceIds.ToList().IndexOf(
                AttackEndProbeRule.NestedSourceId);
            Assert.That(Process(
                commandProcessor,
                state,
                selection.Owner,
                "choose-eligible-nested-source",
                new ChooseCardsCommand(selection.Id,
                    new[] { selection.CandidateTokens[nestedIndex] })).Accepted,
                Is.True);

            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(Process(
                commandProcessor,
                state,
                activation.Owner,
                "confirm-eligible-nested-source",
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single())).Accepted,
                Is.True);

            rule.IneligibleSourceId = "no-longer-eligible";
            EffectSessionState nested = state.PendingEffectSession;
            CommandResult completed = Process(
                commandProcessor,
                state,
                nested.Owner,
                "complete-eligible-nested-source",
                new ChooseOptionCommand(
                    nested.Id,
                    nested.CandidateTokens.Single()));

            Assert.That(completed.Accepted, Is.True);
            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { AttackEndProbeRule.NestedSourceId }));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
        }

        [Test]
        public void FutureDefenderEligibilityIsNotCheckedBeforeItsTurn()
        {
            var rule = new AttackEndProbeRule
            {
                NestedSourceIds = new HashSet<string>
                {
                    "attacker-a",
                    "attacker-b"
                },
                DisableOnNestedResolutionSourceId = "attacker-a",
                RestoreOnNestedResolutionSourceId = "attacker-b",
                TemporarilyIneligibleSourceId = "defender-d"
            };
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            MatchState state = StateReadyForAttackEnd();
            AddAttackEndCard(
                state.Player(0).FrontLine,
                "attacker-a",
                0,
                CardZone.FrontLine);
            AddAttackEndCard(
                state.Player(0).FrontLine,
                "attacker-b",
                0,
                CardZone.FrontLine);
            AddAttackEndCard(
                state.Player(1).FrontLine,
                "defender-d",
                1,
                CardZone.FrontLine);
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            ResolveSourceAndActivate(
                commandProcessor,
                state,
                "attacker-a",
                "future-defender-a");
            CompleteNested(
                commandProcessor,
                state,
                "future-defender-a-nested");
            Assert.That(state.PendingAttackEndQueue.RemainingSources.Select(
                source => source.SourceInstanceId),
                Does.Contain("defender-d"));

            ResolveSourceAndActivate(
                commandProcessor,
                state,
                "attacker-b",
                "future-defender-b");
            CompleteNested(
                commandProcessor,
                state,
                "future-defender-b-nested");

            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(state.PendingEffectSession.SourceInstanceId,
                Is.EqualTo("defender-d"));
        }

        [Test]
        public void FrozenSourceThatLeftBothLinesIsSkipped()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("departed", 0),
                ("remaining", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            var sessions = new EffectSessionEngine();
            attackEnd.Begin(state);
            EffectSessionState selection = state.PendingEffectSession;
            int departedIndex = selection.CandidateInstanceIds
                .ToList().IndexOf("departed");
            CardState departed = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "departed");
            state.Player(0).FrontLine.Remove(departed);
            departed.Zone = CardZone.Outside;
            departed.Slot = -1;
            state.Player(0).Outside.Add(departed);

            Assert.That(sessions.ChooseCards(
                state,
                selection.Owner,
                selection.Id,
                new[] { selection.CandidateTokens[departedIndex] }).Accepted,
                Is.True);
            Assert.That(attackEnd.TryResolveSystemSession(
                state, out RuleResult resolved), Is.True);

            Assert.That(resolved.Accepted, Is.True);
            Assert.That(rule.ActivatedSourceIds, Is.Empty);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            Assert.That(state.PendingEffectSession.SourceInstanceId,
                Is.EqualTo("remaining"));
        }

        [Test]
        public void NestedEffectRemovesInvalidSameOwnerSourceBeforeNextStep()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                (AttackEndProbeRule.NestedSourceId, 0),
                ("invalid-b", 0),
                ("valid-c", 0));
            rule.RemoveOnNestedResolutionSourceId = "invalid-b";
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            ResolveSourceAndActivate(
                commandProcessor,
                state,
                AttackEndProbeRule.NestedSourceId,
                "remove-invalid-source");
            CompleteNested(commandProcessor, state, "remove-invalid-source");

            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            Assert.That(state.PendingEffectSession.SourceInstanceId,
                Is.EqualTo("valid-c"));
            Assert.That(state.PendingAttackEndQueue.RemainingSources.Select(
                source => source.SourceInstanceId),
                Is.EqualTo(new[] { "valid-c" }));
            Assert.DoesNotThrow(() => PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)));
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(0))
                .PendingAttackEnd.CandidateInstanceIds,
                Is.EqualTo(new[] { "valid-c" }));
        }

        [Test]
        public void FrozenSourceThatLeavesAndReentersDuringNestedEffectIsSkipped()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                (AttackEndProbeRule.NestedSourceId, 0),
                (AttackEndProbeRule.ReenteredSourceId, 0));
            rule.ReenterOnNestedResolutionId =
                AttackEndProbeRule.ReenteredSourceId;
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            EffectSessionState sourceSelection = state.PendingEffectSession;
            int nestedIndex = sourceSelection.CandidateInstanceIds
                .ToList().IndexOf(AttackEndProbeRule.NestedSourceId);
            Assert.That(Process(
                commandProcessor,
                state,
                sourceSelection.Owner,
                "choose-nested-source",
                new ChooseCardsCommand(
                    sourceSelection.Id,
                    new[]
                    {
                        sourceSelection.CandidateTokens[nestedIndex]
                    })).Accepted, Is.True);

            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(Process(
                commandProcessor,
                state,
                activation.Owner,
                "confirm-nested-source",
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single())).Accepted,
                Is.True);

            EffectSessionState nested = state.PendingEffectSession;
            CommandResult completed = Process(
                commandProcessor,
                state,
                nested.Owner,
                "complete-nested-reentry",
                new ChooseOptionCommand(
                    nested.Id,
                    nested.CandidateTokens.Single()));

            Assert.That(completed.Accepted, Is.True);
            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { AttackEndProbeRule.NestedSourceId }));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.Player(0).FrontLine.Any(card =>
                card.TopInstanceId == AttackEndProbeRule.ReenteredSourceId),
                Is.True);
        }

        [Test]
        public void FrozenRaidTopThatSplitsAndReentersIsSkipped()
        {
            var rule = new AttackEndProbeRule
            {
                ReenterOnNestedResolutionId =
                    AttackEndProbeRule.ReenteredSourceId,
                ReenterWithProductionMovement = true
            };
            var registry = new EvaRedRuleRegistry(new EvaRedCardRule[]
            {
                rule,
                new Eva105Rule()
            });
            MatchState state = StateReadyForAttackEnd();
            AddAttackEndCard(
                state.Player(0).FrontLine,
                AttackEndProbeRule.NestedSourceId,
                0,
                CardZone.FrontLine);
            AddRaidAttackEndCard(
                state.Player(0),
                AttackEndProbeRule.ReenteredSourceId);
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            EffectSessionState selection = state.PendingEffectSession;
            int nestedIndex = selection.CandidateInstanceIds.ToList().IndexOf(
                AttackEndProbeRule.NestedSourceId);
            Assert.That(Process(
                commandProcessor,
                state,
                selection.Owner,
                "choose-split-nested-source",
                new ChooseCardsCommand(selection.Id,
                    new[] { selection.CandidateTokens[nestedIndex] })).Accepted,
                Is.True);

            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(Process(
                commandProcessor,
                state,
                activation.Owner,
                "confirm-split-nested-source",
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single())).Accepted,
                Is.True);

            EffectSessionState nested = state.PendingEffectSession;
            Assert.That(Process(
                commandProcessor,
                state,
                nested.Owner,
                "complete-split-nested-source",
                new ChooseOptionCommand(
                    nested.Id,
                    nested.CandidateTokens.Single())).Accepted,
                Is.True);

            EffectSessionState reentry = state.PendingEffectSession;
            Assert.That(reentry.RuleId,
                Is.EqualTo("eva.105.when-sidelined.line"));
            Assert.That(Process(
                commandProcessor,
                state,
                reentry.Owner,
                "reenter-split-raid-top",
                new ChooseOptionCommand(
                    reentry.Id,
                    reentry.CandidateTokens.Single())).Accepted,
                Is.True);

            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { AttackEndProbeRule.NestedSourceId }));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == AttackEndProbeRule.ReenteredSourceId)
                .RaidStack, Has.Count.EqualTo(1));
        }

        [Test]
        public void FrozenRaidTopThatRebuildsOnSameGenerationBaseIsSkipped()
        {
            var rule = new AttackEndProbeRule
            {
                ReenterOnNestedResolutionId =
                    AttackEndProbeRule.ReenteredSourceId,
                ReenterWithDifferentRaidBase = true,
                ReentryBaseInstanceId = "same-generation-base"
            };
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            MatchState state = StateReadyForAttackEnd();
            AddAttackEndCard(
                state.Player(0).FrontLine,
                AttackEndProbeRule.NestedSourceId,
                0,
                CardZone.FrontLine);
            AddRaidAttackEndCard(
                state.Player(0),
                AttackEndProbeRule.ReenteredSourceId);
            AddRaidBase(state.Player(0), "same-generation-base");
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            ResolveSourceAndActivate(
                commandProcessor,
                state,
                AttackEndProbeRule.NestedSourceId,
                "same-generation-nested");
            CompleteNested(
                commandProcessor,
                state,
                "same-generation-complete");

            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { AttackEndProbeRule.NestedSourceId }));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == AttackEndProbeRule.ReenteredSourceId)
                .RaidStack, Has.Count.EqualTo(2));
        }

        [Test]
        public void FrozenRaidTopRemainsEligibleWhenOnlyAttachmentsChange()
        {
            var rule = new AttackEndProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            MatchState state = StateReadyForAttackEnd();
            AddRaidAttackEndCard(
                state.Player(0),
                AttackEndProbeRule.ReenteredSourceId);
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            CardState source = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == AttackEndProbeRule.ReenteredSourceId);
            var attachment = new CardState(
                "same-field-attachment",
                new CardDefinition(
                    "TEST/SAME-FIELD-ATTACHMENT",
                    CardType.Character,
                    1000,
                    0,
                    EnergyRequirement.None,
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    TriggerKind.None,
                    string.Empty),
                new PlayerId(0),
                CardZone.Outside);
            state.Player(0).Outside.Add(attachment);
            state.Player(0).Outside.Remove(attachment);
            source.AttachFaceDown(attachment);

            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(Process(
                commandProcessor,
                state,
                activation.Owner,
                "confirm-same-field-attachment",
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single())).Accepted,
                Is.True);

            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { AttackEndProbeRule.ReenteredSourceId }));
            Assert.That(state.PendingAttackEndQueue, Is.Null);
        }

        [Test]
        public void ActivationSessionCannotResolveADifferentCurrentSource()
        {
            var rule = new AttackEndProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            MatchState state = StateReadyForAttackEnd();
            AddAttackEndCard(
                state.Player(0).FrontLine,
                "session-source-a",
                0,
                CardZone.FrontLine);
            AddAttackEndCard(
                state.Player(0).FrontLine,
                "session-source-b",
                0,
                CardZone.FrontLine);
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);

            EffectSessionState selection = state.PendingEffectSession;
            Assert.That(Process(
                commandProcessor,
                state,
                selection.Owner,
                "select-session-source-a",
                new ChooseCardsCommand(
                    selection.Id,
                    new[] { selection.CandidateTokens[
                        selection.CandidateInstanceIds.ToList().IndexOf(
                            "session-source-a")] })).Accepted,
                Is.True);

            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(activation.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            state.PendingAttackEndQueue.CurrentSourceInstanceId =
                "session-source-b";
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(
                commandProcessor,
                state,
                activation.Owner,
                "resolve-mismatched-activation",
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single()));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            Assert.That(rule.ActivatedSourceIds, Is.Empty);
        }

        [Test]
        public void CardEnteringAfterAttackEndBeginsIsAbsentFromFrozenQueue()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("initial", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            attackEnd.Begin(state);
            AddAttackEndCard(
                state.Player(0).EnergyLine,
                "late-entry",
                0,
                CardZone.EnergyLine);

            ResolveActivation(attackEnd, state, yes: false);

            Assert.That(rule.ActivatedSourceIds, Is.Empty);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void QueueCompletionPermitsSecondDeclareAttack()
        {
            var registry = new EvaRedRuleRegistry(
                Array.Empty<EvaRedCardRule>());
            var attackEnd = new UAAttackEndEngine(registry);
            var attacks = new UAAttackEngine(registry);
            MatchState state = StateReadyForAttackEnd();
            CardState second = AddFrontCharacter(
                state, 0, "second-attacker", 3000);
            ReplaceLifeWithNoTriggers(state, 1, 4);
            attackEnd.Begin(state);

            RuleResult result = attacks.DeclareAttack(
                state, new PlayerId(0), second.TopInstanceId);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingAttack.AttackerInstanceId,
                Is.EqualTo(second.TopInstanceId));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.SelectingInitialLife));
        }

        [Test]
        public void ActiveTriggerFinishesBeforeOpposingAttackEndDecisionOpens()
        {
            var rule = new AttackEndProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            var commandProcessor = new MatchCommandProcessor(registry);
            MatchState state = CreateAttackMatch();
            state.ActivePlayer = new PlayerId(1);
            ReplaceLifeWithTriggers(state, 0, 2, TriggerKind.Active);
            CardState target = AddFrontCharacter(
                state, 0, "active-trigger-target", 1000);
            state.Player(0).FrontLine.Remove(target);
            target.Zone = CardZone.EnergyLine;
            target.Slot = 0;
            state.Player(0).EnergyLine.Add(target);
            CardState attacker = AddFrontCharacter(state, 1,
                "attack-end-attacker", 3000,
                cardId: AttackEndProbeRule.ProbeCardId);

            Assert.That(Process(commandProcessor, state, new PlayerId(1),
                "cross-player-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted, Is.True);
            EffectSessionState life = state.PendingEffectSession;
            Assert.That(Process(commandProcessor, state, new PlayerId(1),
                "cross-player-life", new SelectLifeCardsCommand(life.Id,
                    new[] { life.CandidateTokens.First() })).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(commandProcessor, state, new PlayerId(0),
                "cross-player-choose", new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens.Single() })).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(Process(commandProcessor, state, new PlayerId(0),
                "cross-player-confirm", new ChooseOptionCommand(confirm.Id,
                    confirm.CandidateTokens.Single())).Accepted, Is.True);

            EffectSessionState active = state.PendingEffectSession;
            Assert.That(active.Kind,
                Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
            Assert.That(active.Owner, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.PendingAttackEndQueue, Is.Null);

            Assert.That(Process(commandProcessor, state, new PlayerId(0),
                "cross-player-active", new ResolveTriggerTargetCommand(active.Id,
                    active.TokenFor(target.TopInstanceId))).Accepted, Is.True);

            Assert.That(state.PendingAttackEndQueue, Is.Not.Null);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
        }

        [Test]
        public void LethalAttackDoesNotOpenAttackEndQueueOrPermitMutation()
        {
            var rule = new AttackEndProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            var commandProcessor = new MatchCommandProcessor(registry);
            MatchState state = CreateAttackMatch();
            ReplaceLifeWithNoTriggers(state, 1, 1);
            CardState attacker = AddFrontCharacter(
                state,
                0,
                "lethal-attack-end-source",
                3000,
                cardId: AttackEndProbeRule.ProbeCardId);

            Assert.That(Process(
                commandProcessor,
                state,
                new PlayerId(0),
                "lethal-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState life = state.PendingEffectSession;

            CommandResult result = Process(
                commandProcessor,
                state,
                new PlayerId(0),
                "lethal-life",
                new SelectLifeCardsCommand(
                    life.Id,
                    new[] { life.CandidateTokens.Single() }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1), commandProcessor);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(rule.ActivatedSourceIds, Is.Empty);
        }

        [Test]
        public void RejectedActivationRollsBackThenRetryActivatesExactlyOnce()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("retry-source", 0));
            rule.RejectNextActivation = true;
            var attackEnd = new UAAttackEndEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            attackEnd.Begin(state);
            EffectSessionState activation = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);
            var command = new MatchCommandEnvelope(
                state.MatchId,
                "retry-activation",
                state.Revision,
                new ChooseOptionCommand(
                    activation.Id,
                    activation.CandidateTokens.Single()));

            CommandResult rejected = commandProcessor.Process(
                state, activation.Owner, command);

            Assert.That(rejected.Accepted, Is.False);
            Assert.That(rejected.Reason, Is.EqualTo(RejectReason.InvalidState));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            Assert.That(state.PendingAttackEndQueue.RemainingSources
                .Select(item => item.SourceInstanceId),
                Is.EqualTo(new[] { "retry-source" }));
            Assert.That(state.PendingEffectSession.Id,
                Is.EqualTo(activation.Id));
            Assert.That(rule.ActivationAttempts, Is.EqualTo(1));
            Assert.That(rule.ActivatedSourceIds, Is.Empty);

            CommandResult retried = commandProcessor.Process(
                state, activation.Owner, command);

            Assert.That(retried.Accepted, Is.True);
            Assert.That(rule.ActivationAttempts, Is.EqualTo(2));
            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { "retry-source" }));
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.ProcessedActionIds,
                Does.Contain("retry-activation"));
        }

        [Test]
        public void ValidAttackEndQueueBlocksAnotherAttackAsPendingDecision()
        {
            AttackEndProbeRule rule;
            EvaRedRuleRegistry registry;
            MatchState state = StateWithAttackEndSources(
                out rule,
                out registry,
                ("queue-blocker", 0));
            var attackEnd = new UAAttackEndEngine(registry);
            attackEnd.Begin(state);

            RuleResult result = new UAAttackEngine(registry).DeclareAttack(
                state,
                new PlayerId(0),
                state.PendingAttack.AttackerInstanceId);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.PendingDecision));
            Assert.That(state.PendingAttackEndQueue, Is.Not.Null);
            Assert.That(state.PendingAttack, Is.Not.Null);
        }

        [Test]
        public void AttackEndQueueWithMismatchedPlayersRejectsAnotherAttackAsInvalidState()
        {
            MatchState state = StateReadyForAttackEnd();
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(1),
                new PlayerId(0),
                new[]
                {
                    new AttackEndSourceState(
                        state.PendingAttack.AttackerInstanceId,
                        new PlayerId(0))
                });

            RuleResult result = new UAAttackEngine().DeclareAttack(
                state,
                new PlayerId(0),
                state.PendingAttack.AttackerInstanceId);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
        }

        [Test]
        public void AttackEndQueueWithDuplicateSourcesRejectsAnotherAttackAsInvalidState()
        {
            MatchState state = StateReadyForAttackEnd();
            string sourceId = state.PendingAttack.AttackerInstanceId;
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState(sourceId, new PlayerId(0)),
                    new AttackEndSourceState(sourceId, new PlayerId(0))
                });

            RuleResult result = new UAAttackEngine().DeclareAttack(
                state,
                new PlayerId(0),
                sourceId);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
        }

        [Test]
        public void AttackEndQueueWithUnknownCurrentSourceRejectsAnotherAttackAsInvalidState()
        {
            MatchState state = StateReadyForAttackEnd();
            state.PendingAttackEndQueue = new AttackEndQueueState(
                new PlayerId(0),
                new PlayerId(1),
                new[]
                {
                    new AttackEndSourceState(
                        state.PendingAttack.AttackerInstanceId,
                        new PlayerId(0))
                })
            {
                CurrentSourceInstanceId = "unknown-source"
            };

            RuleResult result = new UAAttackEngine().DeclareAttack(
                state,
                new PlayerId(0),
                state.PendingAttack.AttackerInstanceId);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
        }

        [Test]
        public void PendingAttackCloneCopiesReservationWithoutSharingItsList()
        {
            MatchState state = BattleState();
            state.PendingAttack.SetReservedLife(new[] { "life-a", "life-b" });
            state.PendingAttack.DirectHitTargetCount = 2;
            state.PendingAttack.EffectiveImpactTargetCount = 1;

            MatchState clone = state.DeepClone();
            clone.PendingAttack.SetReservedLife(new[] { "life-a" });

            CollectionAssert.AreEqual(new[] { "life-a", "life-b" },
                state.PendingAttack.ReservedLifeInstanceIds);
            CollectionAssert.AreEqual(new[] { "life-a" },
                clone.PendingAttack.ReservedLifeInstanceIds);
            Assert.That(clone.PendingAttack.DirectHitTargetCount,
                Is.EqualTo(2));
            Assert.That(clone.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(1));
        }

        [Test]
        public void ReservationSnapshotContainsOnlyOpaqueLifeBackTokens()
        {
            MatchState state = BattleState();
            CardState reserved = state.Player(1).Life[0];
            state.PendingAttack.SetReservedLife(new[] { reserved.TopInstanceId });
            state.PendingAttack.DirectHitTargetCount = 2;
            state.PendingAttack.EffectiveImpactTargetCount = 3;

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state,
                new PlayerId(0));

            Assert.That(snapshot.PendingAttack.DirectHitTargetCount,
                Is.EqualTo(2));
            Assert.That(snapshot.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(3));
            Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
                Is.EqualTo(new[] { snapshot.Players[1].Life.Cards[0].BackToken }));
            Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
                Has.None.EqualTo(reserved.TopInstanceId));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void ReservedLifeRejectsInvalidIdsAndCanBeCleared()
        {
            MatchState state = BattleState();

            Assert.Throws<ArgumentNullException>(() =>
                state.PendingAttack.SetReservedLife(null));
            Assert.Throws<ArgumentException>(() =>
                state.PendingAttack.SetReservedLife(
                    new[] { "life-a", "life-a" }));
            Assert.Throws<ArgumentException>(() =>
                state.PendingAttack.SetReservedLife(
                    new[] { "life-a", " " }));

            state.PendingAttack.SetReservedLife(new[] { "life-a" });
            state.PendingAttack.ClearReservedLife();

            Assert.That(state.PendingAttack.ReservedLifeInstanceIds, Is.Empty);
        }

        [Test]
        public void ReservedLifeAndCountsMustRemainCanonical()
        {
            MatchState missingLife = BattleState();
            missingLife.PendingAttack.SetReservedLife(new[] { "missing-life" });
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(missingLife));

            MatchState negativeDirect = BattleState();
            negativeDirect.PendingAttack.DirectHitTargetCount = -1;
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(negativeDirect));

            MatchState negativeImpact = BattleState();
            negativeImpact.PendingAttack.EffectiveImpactTargetCount = -1;
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(negativeImpact));
        }

        [TestCase(AttackStep.SelectingInitialLife)]
        [TestCase(AttackStep.AwaitingBlockDecision)]
        [TestCase(AttackStep.SelectingBlocker)]
        [TestCase(AttackStep.AdjustingImpactLife)]
        public void StableAttackSubstepsRequirePendingAttack(AttackStep step)
        {
            MatchState state = CreateAttackMatch();
            SetProperty(state, nameof(MatchState.AttackStep), step);

            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(state));
        }

        [Test]
        public void DeclareAttackRestsActiveFrontLineCharacterAndOpensLifeSelection()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 3000);

            CommandResult result = Process(
                state,
                new PlayerId(0),
                "declare",
                new DeclareAttackCommand(attacker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.SelectingInitialLife));
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.LifeDamageSelection));
            Assert.That(state.PendingAttack.AttackerInstanceId,
                Is.EqualTo(attacker.TopInstanceId));
            Assert.That(state.PendingAttack.DefendingPlayer,
                Is.EqualTo(new PlayerId(1)));
        }

        [Test]
        public void DeclareAttackRestsBeforeWhenAttackingAndPausesForItsSession()
        {
            var rule = new WhenAttackingProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            var attackEngine = new UAAttackEngine(registry);
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state,
                0,
                "when-attacking-probe",
                3000,
                cardId: WhenAttackingProbeRule.ProbeCardId);

            RuleResult result = attackEngine.DeclareAttack(
                state,
                new PlayerId(0),
                attacker.TopInstanceId);

            Assert.That(result.Accepted, Is.True);
            Assert.That(attacker.Orientation,
                Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.WhenAttacking));
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(WhenAttackingProbeRule.ProbeRuleId));
        }

        [Test]
        public void AttackTimeSessionRejectsLifeAndBlockCommands()
        {
            var rule = new WhenAttackingProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            var attackEngine = new UAAttackEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state,
                0,
                "gated-attacker",
                3000,
                cardId: WhenAttackingProbeRule.ProbeCardId);
            CardState blocker = AddFrontCharacter(
                state, 1, "gated-blocker", 3000);
            Assert.That(attackEngine.DeclareAttack(
                state,
                new PlayerId(0),
                attacker.TopInstanceId).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session, Is.Not.Null,
                "When Attacking must pause on the probe choice.");
            string before = CanonicalStateWriter.Write(state);

            CommandResult life = commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "life-during-when-attacking",
                    state.Revision,
                    new SelectLifeCardsCommand(
                        session.Id,
                        new[] { session.CandidateTokens[0] })));
            CommandResult block = commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "block-during-when-attacking",
                    state.Revision,
                    new DeclareBlockCommand(blocker.TopInstanceId)));

            Assert.That(life.Accepted, Is.False);
            Assert.That(block.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void WhenAttackingHookRemovingAttackerFinishesWithoutLifeSession()
        {
            var rule = new WhenAttackingProbeRule(removeAttacker: true);
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            var attackEngine = new UAAttackEngine(registry);
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state,
                0,
                "removed-attacker",
                3000,
                cardId: WhenAttackingProbeRule.ProbeCardId);

            RuleResult result = attackEngine.DeclareAttack(
                state,
                new PlayerId(0),
                attacker.TopInstanceId);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine, Is.Empty);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void MixedLifeMayResolvePlainCardBeforeTriggerCard()
        {
            MatchState state = CreateResolvedTwoLifeDamage(
                TriggerKind.Draw, TriggerKind.None);
            EffectSessionState choose = state.PendingEffectSession;
            int selectedIndex = choose.CandidateInstanceIds.ToList().FindIndex(id =>
                state.Player(1).RevealedLife.Single(card =>
                    card.TopInstanceId == id).TopDefinition.Trigger == TriggerKind.None);
            string selectedId = choose.CandidateInstanceIds[selectedIndex];
            string remainingId = choose.CandidateInstanceIds[1 - selectedIndex];

            Assert.That(Process(state, new PlayerId(1), "choose-plain",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[selectedIndex] })).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(confirm.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardSidelineRuleId));
            Assert.That(confirm.SourceInstanceId, Is.EqualTo(selectedId));
            Assert.That(confirm.IsOptional, Is.False);
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Contain(selectedId));

            Assert.That(Process(state, new PlayerId(1), "confirm-plain",
                new ChooseOptionCommand(confirm.Id,
                    confirm.CandidateTokens.Single())).Accepted, Is.True);

            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(selectedId));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Is.EqualTo(new[] { remainingId }));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
        }

        [Test]
        public void ConfirmingTriggerRunsExistingEffectThenOffersRemainingCard()
        {
            MatchState state = CreateResolvedTwoLifeDamage(
                TriggerKind.Draw, TriggerKind.None);
            EffectSessionState choose = state.PendingEffectSession;
            int triggerIndex = choose.CandidateInstanceIds.ToList().FindIndex(id =>
                state.Player(1).RevealedLife.Single(card =>
                    card.TopInstanceId == id).TopDefinition.Trigger == TriggerKind.Draw);
            string triggerId = choose.CandidateInstanceIds[triggerIndex];
            int handBefore = state.Player(1).Hand.Count;
            string drawnId = state.Player(1).Deck[0].TopInstanceId;

            Assert.That(Process(state, new PlayerId(1), "choose-draw",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[triggerIndex] })).Accepted, Is.True);
            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(activation.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            Assert.That(Process(state, new PlayerId(1), "activate-draw",
                new ChooseOptionCommand(activation.Id,
                    activation.CandidateTokens.Single())).Accepted, Is.True);

            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(handBefore + 1));
            Assert.That(state.Player(1).Hand.Select(card => card.TopInstanceId),
                Does.Contain(drawnId));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(triggerId));
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
        }

        [Test]
        public void CancellingTriggerSkipsOnlyCurrentCard()
        {
            MatchState state = CreateResolvedTwoLifeDamage(
                TriggerKind.Draw, TriggerKind.None);
            EffectSessionState choose = state.PendingEffectSession;
            int triggerIndex = choose.CandidateInstanceIds.ToList().FindIndex(id =>
                state.Player(1).RevealedLife.Single(card =>
                    card.TopInstanceId == id).TopDefinition.Trigger == TriggerKind.Draw);
            string triggerId = choose.CandidateInstanceIds[triggerIndex];
            string remainingId = choose.CandidateInstanceIds[1 - triggerIndex];
            int handBefore = state.Player(1).Hand.Count;
            string[] deckBefore = state.Player(1).Deck.Select(card =>
                card.TopInstanceId).ToArray();

            Assert.That(Process(state, new PlayerId(1), "choose-trigger",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[triggerIndex] })).Accepted, Is.True);
            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(activation.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            Assert.That(activation.IsOptional, Is.True);

            Assert.That(Process(state, new PlayerId(1), "cancel-trigger",
                new CancelOptionalChoiceCommand(activation.Id)).Accepted, Is.True);

            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(handBefore));
            Assert.That(state.Player(1).Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(deckBefore));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Is.EqualTo(new[] { triggerId }));
            Assert.That(state.Player(1).RevealedLife.Select(card => card.TopInstanceId),
                Is.EqualTo(new[] { remainingId }));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
        }

        [Test]
        public void EmptyLifeDoesNotDeclareWinnerUntilEveryRevealedCardIsConfirmed()
        {
            MatchState state = CreateResolvedTwoLifeDamage(
                TriggerKind.None, TriggerKind.None);

            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1));

            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
        }

        [Test]
        public void LifeCardChoiceRejectsAttackerAndCancellationWithoutMutation()
        {
            MatchState state = CreateResolvedTwoLifeDamage(
                TriggerKind.None, TriggerKind.None);
            EffectSessionState choose = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);

            CommandResult wrongPlayer = Process(state, new PlayerId(0),
                "attacker-life-choice", new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[0] }));

            Assert.That(wrongPlayer.Reason, Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult cancelled = Process(state, new PlayerId(1),
                "cancel-life-choice", new CancelOptionalChoiceCommand(choose.Id));

            Assert.That(cancelled.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void PlainLifeConfirmationCannotBeCancelled()
        {
            MatchState state = CreateResolvedTwoLifeDamage(
                TriggerKind.None, TriggerKind.None);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, new PlayerId(1), "choose-mandatory-plain",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[0] })).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, new PlayerId(1),
                "cancel-mandatory-plain", new CancelOptionalChoiceCommand(confirm.Id));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [TestCase(TriggerKind.None, false)]
        [TestCase(TriggerKind.Draw, false)]
        [TestCase(TriggerKind.Draw, true)]
        public void LifeConfirmationRejectsWrongPlayerStaleAndRepeatedCommands(
            TriggerKind trigger, bool cancel)
        {
            MatchState state = CreateResolvedTwoLifeDamage(trigger, TriggerKind.None);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, new PlayerId(1), "choose-replay-life",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[0] })).Accepted, Is.True);
            string before = CanonicalStateWriter.Write(state);
            CommandResult oldChoice = Process(state, new PlayerId(1),
                "repeat-life-choice", new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens[0] }));
            Assert.That(oldChoice.Reason, Is.EqualTo(RejectReason.EffectSessionMismatch));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            EffectSessionState confirm = state.PendingEffectSession;
            MatchCommand command = cancel
                ? (MatchCommand)new CancelOptionalChoiceCommand(confirm.Id)
                : new ChooseOptionCommand(confirm.Id, confirm.CandidateTokens.Single());
            CommandResult wrongPlayer = Process(state, new PlayerId(0),
                "attacker-life-confirm", command);
            Assert.That(wrongPlayer.Reason, Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            CommandResult stale = processor.Process(state, new PlayerId(1),
                new MatchCommandEnvelope(state.MatchId, "stale-life-confirm",
                    state.Revision - 1, command));
            Assert.That(stale.Reason, Is.EqualTo(RejectReason.StaleRevision));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(Process(state, new PlayerId(1), "life-confirm-once",
                command).Accepted, Is.True);
            before = CanonicalStateWriter.Write(state);
            CommandResult expired = Process(state, new PlayerId(1),
                "expired-life-confirm", command);
            Assert.That(expired.Reason, Is.EqualTo(RejectReason.EffectSessionMismatch));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            CommandResult duplicate = Process(state, new PlayerId(1),
                "life-confirm-once", command);
            Assert.That(duplicate.Reason, Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void NoTriggerLifeWaitsForDefenderCardChoice()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "per-card-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "declare",
                new DeclareAttackCommand(attacker.TopInstanceId));
            EffectSessionState damage = state.PendingEffectSession;

            CommandResult result = Process(state, new PlayerId(0), "reveal",
                new SelectLifeCardsCommand(damage.Id,
                    damage.CandidateTokens.Take(2).ToArray()));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.PendingEffectSession.MinimumSelections, Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.MaximumSelections, Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.IsOptional, Is.False);
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Is.EquivalentTo(state.Player(1).RevealedLife.Select(card =>
                    card.TopInstanceId)));
        }

        [Test]
        public void MixedLifeChoiceIncludesTriggerAndNoTriggerCards()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "mixed-attacker", 3000, directDamage: 2);
            ReplaceLifeWithTriggers(state, 1, 2, TriggerKind.Draw);
            state.Player(1).Life[1] = new CardState("plain-life",
                new CardDefinition("PLAIN", CardType.Event, 0, 0,
                    EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                    TriggerKind.None, string.Empty),
                new PlayerId(1), CardZone.Life);
            CommandResult declared = Process(state, new PlayerId(0), "declare-mixed",
                new DeclareAttackCommand(attacker.TopInstanceId));
            Assert.That(declared.Accepted, Is.True, declared.Reason.ToString());
            EffectSessionState damage = state.PendingEffectSession;
            CommandResult revealed = Process(state, new PlayerId(0), "reveal-mixed",
                new SelectLifeCardsCommand(damage.Id,
                    damage.CandidateTokens.Take(2).ToArray()));
            Assert.That(revealed.Accepted, Is.True, revealed.Reason.ToString());

            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Is.EquivalentTo(state.Player(1).RevealedLife.Select(card =>
                    card.TopInstanceId)));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                    card.TopDefinition.Trigger),
                Is.EquivalentTo(new[] { TriggerKind.Draw, TriggerKind.None }));
        }

        [Test]
        public void InitialLifeSelectionReservesWithoutRevealThenWaitsForDecision()
        {
            MatchState state = CreateAttackMatch();
            ReplaceLifeWithNoTriggers(state, 1, 4);
            CardState attacker = AddFrontCharacter(
                state, 0, "reservation-source", 3000);
            AddFrontCharacter(state, 1, "active-blocker", 3000);
            Assert.That(Process(
                state,
                new PlayerId(0),
                "reserve-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;
            string selectedId = session.CandidateInstanceIds[0];

            CommandResult result = Process(
                state,
                new PlayerId(0),
                "reserve-life",
                new SelectLifeCardsCommand(
                    session.Id,
                    new[] { session.CandidateTokens[0] }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(4));
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.PendingAttack.ReservedLifeInstanceIds,
                Is.EqualTo(new[] { selectedId }));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AwaitingBlockDecision));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void NoEligibleActiveBlockerAutomaticallyResolvesNoBlock()
        {
            MatchState state = CreateAttackMatch();
            ReplaceLifeWithTrigger(state, 1, TriggerKind.Active);
            CardState attacker = AddFrontCharacter(
                state, 0, "automatic-pass-attacker", 3000);
            AddFrontCharacter(state, 1, "rested-only", 3000)
                .Orientation = CardOrientation.Rested;
            Assert.That(Process(
                state,
                new PlayerId(0),
                "automatic-pass-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;

            CommandResult selected = Process(
                state,
                new PlayerId(0),
                "automatic-pass-life",
                new SelectLifeCardsCommand(
                    session.Id,
                    new[] { session.CandidateTokens[0] }));

            Assert.That(selected.Accepted, Is.True);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
        }

        [Test]
        public void DeclareBlockIsRejectedUntilDefenderAnswersYes()
        {
            MatchState state = CreateAwaitingBlockDecision("yes-gate");
            CardState blocker = state.Player(1).FrontLine.Single();
            string before = CanonicalStateWriter.Write(state);

            CommandResult earlyBlock = Process(
                state,
                new PlayerId(1),
                "block-before-yes",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(earlyBlock.Reason, Is.EqualTo(RejectReason.WrongPhase));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult begin = Process(
                state,
                new PlayerId(1),
                "answer-yes",
                new BeginBlockSelectionCommand());

            Assert.That(begin.Accepted, Is.True);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.SelectingBlocker));
        }

        [Test]
        public void BlockDeclaredEventCarriesBlockerInstanceId()
        {
            MatchState state = CreateAwaitingBlockDecision("block-event-id");
            CardState blocker = state.Player(1).FrontLine.Single();
            Assert.That(Process(state, new PlayerId(1), "block-event-yes",
                new BeginBlockSelectionCommand()).Accepted, Is.True);

            CommandResult result = Process(state, new PlayerId(1),
                "block-event-card", new DeclareBlockCommand(blocker.TopInstanceId));

            MatchEvent declared = result.Events.Single(item =>
                item.EventType == MatchEventType.BlockDeclared);
            Assert.That(declared.Payload, Is.EqualTo(blocker.TopInstanceId));
        }

        [Test]
        public void BeginningBlockSelectionDoesNotEmitBlockDeclared()
        {
            MatchState state = CreateAwaitingBlockDecision("event-semantics");

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "event-semantics-yes",
                new BeginBlockSelectionCommand());

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Events.Select(matchEvent =>
                    matchEvent.EventType),
                Is.EqualTo(new[] { MatchEventType.CommandApplied }));
            Assert.That(result.Events[0].Payload,
                Is.EqualTo(MatchCommandType.BeginBlockSelection.ToString()));
        }

        [Test]
        public void BlockDecisionRejectsWrongPlayerWithoutMutation()
        {
            MatchState state = CreateAwaitingBlockDecision("wrong-player");
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(
                state,
                new PlayerId(0),
                "wrong-player-yes",
                new BeginBlockSelectionCommand());

            Assert.That(result.Reason, Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void SelectingBlockerRejectsRestedCharacterWithoutMutation()
        {
            MatchState state = CreateAwaitingBlockDecision("rested-blocker");
            CardState rested = AddFrontCharacter(
                state, 1, "rested-candidate", 4000);
            rested.Orientation = CardOrientation.Rested;
            Assert.That(Process(
                state,
                new PlayerId(1),
                "rested-answer-yes",
                new BeginBlockSelectionCommand()).Accepted, Is.True);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "choose-rested-blocker",
                new DeclareBlockCommand(rested.TopInstanceId));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void BlockDecisionRejectsStaleAndDuplicateCommandsWithoutMutation()
        {
            MatchState state = CreateAwaitingBlockDecision("replay-safe");
            long revision = state.Revision;
            string beforeStale = CanonicalStateWriter.Write(state);

            CommandResult stale = processor.Process(
                state,
                new PlayerId(1),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "stale-yes",
                    revision - 1,
                    new BeginBlockSelectionCommand()));

            Assert.That(stale.Reason, Is.EqualTo(RejectReason.StaleRevision));
            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(beforeStale));

            CommandResult accepted = processor.Process(
                state,
                new PlayerId(1),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "yes-once",
                    revision,
                    new BeginBlockSelectionCommand()));
            Assert.That(accepted.Accepted, Is.True);
            string beforeDuplicate = CanonicalStateWriter.Write(state);

            CommandResult duplicate = processor.Process(
                state,
                new PlayerId(1),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "yes-once",
                    state.Revision,
                    new BeginBlockSelectionCommand()));

            Assert.That(duplicate.Reason,
                Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(beforeDuplicate));
        }

        [Test]
        public void NoAndCancelBlockingShareUnblockedResolution()
        {
            MatchState noState = CreateAwaitingBlockDecision(
                "answer-no", TriggerKind.Active);
            MatchState cancelState = CreateAwaitingBlockDecision(
                "cancel-block", TriggerKind.Active);

            CommandResult no = Process(
                noState,
                new PlayerId(1),
                "answer-no-pass",
                new PassBlockCommand());
            Assert.That(Process(
                cancelState,
                new PlayerId(1),
                "cancel-answer-yes",
                new BeginBlockSelectionCommand()).Accepted, Is.True);
            CommandResult cancel = Process(
                cancelState,
                new PlayerId(1),
                "cancel-pass",
                new PassBlockCommand());

            Assert.That(no.Accepted, Is.True);
            Assert.That(cancel.Accepted, Is.True);
            Assert.That(noState.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
            Assert.That(cancelState.AttackStep,
                Is.EqualTo(AttackStep.TriggerCheck));
            Assert.That(noState.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(cancelState.Player(1).RevealedLife,
                Has.Count.EqualTo(1));
        }

        [Test]
        public void EqualBpSendsBlockerOutsideAndNeverSendsAttackerOutside()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 3000);
            CardState blocker = AddFrontCharacter(state, 1, "blocker", 3000);
            OpenBlockerSelection(state, attacker, "equal");

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "block",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(blocker.TopInstanceId));
            Assert.That(state.Player(0).FrontLine.Select(card => card.TopInstanceId),
                Does.Contain(attacker.TopInstanceId));
            Assert.That(state.Player(0).Outside.Select(card => card.TopInstanceId),
                Has.None.EqualTo(attacker.TopInstanceId));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
        }

        [Test]
        public void LowerBpAttackerDoesNotSidelineEitherCharacter()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 2500);
            CardState blocker = AddFrontCharacter(state, 1, "blocker", 3000);
            OpenBlockerSelection(state, attacker, "lower");

            CommandResult result = Process(state, new PlayerId(1), "block",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine, Has.Count.EqualTo(1));
            Assert.That(state.Player(1).FrontLine, Has.Count.EqualTo(1));
            Assert.That(state.Player(0).Outside, Is.Empty);
            Assert.That(state.Player(1).Outside, Is.Empty);
        }

        [TestCase(false, 0)]
        [TestCase(true, 0)]
        public void LostBattleOrWonBattleWithoutImpactDiscardsReservation(
            bool attackerWins,
            int impact)
        {
            MatchState state = BlockedState(attackerWins, impact);
            PendingAttackState attack = state.PendingAttack;
            string reserved = attack.ReservedLifeInstanceIds.Single();

            new UAAttackEngine().ResolveBattle(state);

            Assert.That(state.Player(1).Life.Any(card =>
                card.TopInstanceId == reserved), Is.True);
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(attack.ReservedLifeInstanceIds, Is.Empty);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
        }

        [Test]
        public void NullifiedImpactDiscardsReservationWithoutReveal()
        {
            MatchState state = BlockedWinningState(
                impact: 3,
                reservedCount: 1,
                nullifyImpact: true);
            PendingAttackState attack = state.PendingAttack;
            string reserved = attack.ReservedLifeInstanceIds.Single();

            new UAAttackEngine().ResolveBattle(state);

            Assert.That(attack.EffectiveImpactTargetCount,
                Is.EqualTo(0));
            Assert.That(state.Player(1).Life.Any(card =>
                card.TopInstanceId == reserved), Is.True);
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(attack.ReservedLifeInstanceIds, Is.Empty);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
        }

        [TestCase(3, 1, AttackStep.AdjustingImpactLife, 2)]
        [TestCase(1, 1, AttackStep.TriggerCheck, 1)]
        [TestCase(1, 2, AttackStep.AdjustingImpactLife, 1)]
        public void WonBattleReconcilesImpactAgainstInitialReservation(
            int impact,
            int reservedCount,
            AttackStep expectedStep,
            int expectedSelectionCount)
        {
            MatchState state = BlockedWinningState(impact, reservedCount);
            string[] reserved = state.PendingAttack.ReservedLifeInstanceIds
                .ToArray();

            new UAAttackEngine().ResolveBattle(state);

            Assert.That(state.AttackStep, Is.EqualTo(expectedStep));
            Assert.That(state.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(impact));
            Assert.That(state.PendingEffectSession?.RequiredSelectionCount ?? 0,
                Is.EqualTo(expectedSelectionCount));
            if (expectedStep != AttackStep.AdjustingImpactLife)
            {
                return;
            }

            string[] candidates = state.PendingEffectSession
                .CandidateInstanceIds.ToArray();
            if (impact > reservedCount)
            {
                Assert.That(candidates, Has.None.Matches<string>(id =>
                    reserved.Contains(id)));
            }
            else
            {
                Assert.That(candidates, Is.EqualTo(reserved));
            }
        }

        [TestCase(3, 1)]
        [TestCase(1, 2)]
        public void ImpactAdjustmentRevealsOnlyFinalReservationTogether(
            int impact,
            int reservedCount)
        {
            MatchState state = BlockedWinningState(
                impact,
                reservedCount,
                useTriggerLife: true);
            string[] originalLife = state.Player(1).Life
                .Select(card => card.TopInstanceId).ToArray();
            var attackEngine = new UAAttackEngine();
            attackEngine.ResolveBattle(state);
            EffectSessionState session = state.PendingEffectSession;
            int required = impact > reservedCount
                ? impact - reservedCount
                : impact;
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AdjustingImpactLife));
            Assert.That(session.RequiredSelectionCount, Is.EqualTo(required));
            string[] selected = impact > reservedCount
                ? session.CandidateInstanceIds.Take(required).ToArray()
                : session.CandidateInstanceIds.Skip(1).Take(required).ToArray();
            string[] expected = impact > reservedCount
                ? state.PendingAttack.ReservedLifeInstanceIds
                    .Concat(selected)
                    .ToArray()
                : selected;

            RuleResult result = attackEngine.SelectLifeCards(
                state,
                new PlayerId(0),
                session.Id,
                selected);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingAttack.ReservedLifeInstanceIds, Is.Empty);
            Assert.That(state.PendingTriggerCheck.RevealedInstanceIds,
                Is.EqualTo(expected));
            Assert.That(state.Player(1).Life.Select(card => card.TopInstanceId),
                Has.None.Matches<string>(id => expected.Contains(id)));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                    card.TopInstanceId),
                Is.EqualTo(expected));
            int[] revealedOriginalIndices = expected.Select(id =>
                Array.IndexOf(originalLife, id)).ToArray();
            Assert.That(revealedOriginalIndices,
                Is.EqualTo(impact > reservedCount
                    ? new[] { 0, 1, 2 }
                    : new[] { 1 }));
            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
        }

        [Test]
        public void DamageKeywordReplacesDirectOneDamageAndAttackerSelectsAllLifeCards()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "damage-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Owner, Is.EqualTo(new PlayerId(0)));
            Assert.That(session.RequiredSelectionCount, Is.EqualTo(2));
            string[] selected = session.CandidateTokens.Take(2).ToArray();

            CommandResult selectedResult = Process(
                state,
                new PlayerId(0),
                "select-life",
                new SelectLifeCardsCommand(session.Id, selected));

            Assert.That(selectedResult.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1));
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
        }

        [Test]
        public void LifeDamageOwnerViewRedactsEveryHiddenLifeIdentity()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "private-life-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "private-life-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));

            EffectSessionState session = state.PendingEffectSession;
            var engine = new EffectSessionEngine();
            EffectSessionView ownerView = engine.CreateView(
                state,
                new PlayerId(0));

            Assert.That(ownerView, Is.Not.Null);
            Assert.That(ownerView.Candidates, Has.Count.EqualTo(2));
            Assert.That(ownerView.Candidates.Select(item => item.DefinitionId),
                Is.All.Empty);
            Assert.That(ownerView.Candidates.Select(item => item.DisplayText),
                Is.All.Empty);
            Assert.That(session.Id, Does.Not.Contain(attacker.TopInstanceId));
            Assert.That(session.CandidateInstanceIds.All(id =>
                !session.Id.Contains(id)), Is.True);
            Assert.That(ownerView.Candidates.Select(item => item.Token),
                Has.None.EqualTo(session.CandidateInstanceIds[0]));
            Assert.That(engine.CreateView(state, new PlayerId(1)), Is.Null);
        }

        [Test]
        public void LifeDamageRejectsRawIdentityThenOpaqueTokensRevealNormally()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "opaque-life-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "opaque-life-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            EffectSessionState session = state.PendingEffectSession;
            EffectSessionView view = new EffectSessionEngine().CreateView(
                state,
                new PlayerId(0));
            string before = CanonicalStateWriter.Write(state);

            CommandResult raw = Process(
                state,
                new PlayerId(0),
                "raw-life-identity",
                new SelectLifeCardsCommand(
                    session.Id,
                    session.CandidateInstanceIds.Take(2)));

            Assert.That(raw.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult opaque = Process(
                state,
                new PlayerId(0),
                "opaque-life-tokens",
                new SelectLifeCardsCommand(
                    session.Id,
                    view.Candidates.Select(item => item.Token)));

            Assert.That(opaque.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1));
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
        }

        [Test]
        public void LifeSelectionEventsDoNotEchoTokensOrHiddenMappings()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "safe-event-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "safe-event-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            EffectSessionState session = state.PendingEffectSession;
            string[] tokens = session.CandidateTokens.Take(2).ToArray();
            string[] hiddenIds = session.CandidateInstanceIds.ToArray();

            CommandResult result = Process(
                state,
                new PlayerId(0),
                "safe-event-select",
                new SelectLifeCardsCommand(session.Id, tokens));

            Assert.That(result.Accepted, Is.True);
            foreach (MatchEvent item in result.Events)
            {
                Assert.That(tokens.All(token =>
                    !item.Payload.Contains(token)), Is.True);
                Assert.That(hiddenIds.All(id =>
                    !item.Payload.Contains(id)), Is.True);
            }
        }

        [Test]
        public void DoubleBlockReactivatesOnlyAfterItsFirstBlockOfTheTurn()
        {
            MatchState state = CreateAttackMatch();
            CardState first = AddFrontCharacter(state, 0, "attacker-1", 1000);
            CardState second = AddFrontCharacter(state, 0, "attacker-2", 1000);
            CardState blocker = AddFrontCharacter(
                state, 1, "double-blocker", 4000, doubleBlock: true);

            OpenBlockerSelection(state, first, "double-1");
            Process(state, new PlayerId(1), "block-1",
                new DeclareBlockCommand(blocker.TopInstanceId));
            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Active));

            OpenBlockerSelection(state, second, "double-2");
            Process(state, new PlayerId(1), "block-2",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.DoubleBlockUsedInstanceIds,
                Is.EqualTo(new[] { blocker.TopInstanceId }));
        }

        [Test]
        public void AttackPhaseCannotAdvanceWhileBlockDecisionIsPending()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 3000);
            AddFrontCharacter(state, 1, "phase-blocker", 3000);
            OpenBlockDecision(state, attacker, "phase");

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "advance-during-block",
                new AdvancePhaseCommand());

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.WrongPlayer),
                "the defender owns only the block/pass window, not phase control");
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AwaitingBlockDecision));
        }

        [Test]
        public void ReactivatedAttackerGetsFreshLifeSelectionSessionId()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "repeat-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 4);
            Process(state, new PlayerId(0), "first-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            EffectSessionState first = state.PendingEffectSession;
            Process(state, new PlayerId(0), "first-life",
                new SelectLifeCardsCommand(
                    first.Id,
                    first.CandidateTokens.Take(2)));
            ConfirmEveryPlainRevealedLife(state, new PlayerId(1));
            state.Player(0).FrontLine.Single().Orientation =
                CardOrientation.Active;

            Assert.That(Process(state, new PlayerId(0), "second-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted, Is.True);

            Assert.That(state.PendingEffectSession.Id, Is.Not.EqualTo(first.Id));
        }

        private MatchState CreateResolvedTwoLifeDamage(
            params TriggerKind[] triggers)
        {
            MatchState state = CreateAttackMatch();
            PlayerMatchState defender = state.Player(1);
            defender.Life.Clear();
            for (int index = 0; index < triggers.Length; index++)
            {
                TriggerKind trigger = triggers[index];
                var definition = new CardDefinition(
                    "TEST/PER-CARD/" + index, CardType.Event, 0, 0,
                    EnergyRequirement.None, EnergyRequirement.None,
                    string.Empty, string.Empty, trigger, trigger.ToString());
                defender.Life.Add(new CardState(
                    "per-card-life-" + index, definition, defender.Id, CardZone.Life));
            }

            CardState attacker = AddFrontCharacter(state, 0,
                "per-card-attacker", 3000, directDamage: triggers.Length);
            Assert.That(Process(state, new PlayerId(0), "per-card-declare",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted, Is.True);
            EffectSessionState damage = state.PendingEffectSession;
            Assert.That(Process(state, new PlayerId(0), "per-card-select-life",
                new SelectLifeCardsCommand(damage.Id,
                    damage.CandidateTokens.Take(triggers.Length).ToArray())).Accepted,
                Is.True);
            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
            {
                Assert.That(Process(state, new PlayerId(1), "per-card-pass-block",
                    new PassBlockCommand()).Accepted, Is.True);
            }

            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
            return state;
        }

        private void ConfirmEveryPlainRevealedLife(
            MatchState state, PlayerId defender,
            MatchCommandProcessor commandProcessor = null)
        {
            int action = 0;
            while (state.Player(defender).RevealedLife.Count > 0)
            {
                EffectSessionState choose = state.PendingEffectSession;
                Assert.That(choose.RuleId,
                    Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
                Assert.That(Process(commandProcessor ?? processor, state, defender,
                    "choose-plain-" + action, new ChooseCardsCommand(choose.Id,
                        new[] { choose.CandidateTokens[0] })).Accepted, Is.True);
                EffectSessionState confirm = state.PendingEffectSession;
                Assert.That(confirm.RuleId,
                    Is.EqualTo(UATriggerEngine.LifeCardSidelineRuleId));
                Assert.That(Process(commandProcessor ?? processor, state, defender,
                    "confirm-plain-" + action, new ChooseOptionCommand(confirm.Id,
                        confirm.CandidateTokens.Single())).Accepted, Is.True);
                if (state.Player(defender).RevealedLife.Count > 0)
                    Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
                action++;
            }
        }

        private static MatchState CreateAttackMatch()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(
                state,
                state.ActivePlayer,
                false);
            ClearForCombat(state.Player(0));
            ClearForCombat(state.Player(1));
            SetProperty(state, nameof(MatchState.Phase), UAPhase.Attack);
            SetProperty(state, nameof(MatchState.AttackStep), AttackStep.None);
            return state;
        }

        private static MatchState BattleState()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "reservation-attacker", 3000);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            SetProperty(state, nameof(MatchState.AttackStep),
                AttackStep.AwaitingBlockDecision);
            return state;
        }

        private static MatchState StateReadyForAttackEnd()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "attack-end-attacker", 3000);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            SetProperty(state, nameof(MatchState.AttackStep),
                AttackStep.AttackEnd);
            return state;
        }

        private static MatchState StateWithAttackEndSources(
            out AttackEndProbeRule rule,
            out EvaRedRuleRegistry registry,
            params (string InstanceId, int Owner)[] sources)
        {
            rule = new AttackEndProbeRule();
            registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            MatchState state = StateReadyForAttackEnd();
            foreach ((string instanceId, int owner) in sources)
            {
                AddAttackEndCard(
                    state.Player(owner).FrontLine,
                    instanceId,
                    owner,
                    CardZone.FrontLine);
            }

            return state;
        }

        private static void ResolveActivation(
            UAAttackEndEngine attackEnd,
            MatchState state,
            bool yes)
        {
            var sessions = new EffectSessionEngine();
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            RuleResult selected = yes
                ? sessions.ChooseOption(
                    state,
                    session.Owner,
                    session.Id,
                    session.CandidateTokens.Single())
                : sessions.CancelOptionalChoice(
                    state,
                    session.Owner,
                    session.Id);
            Assert.That(selected.Accepted, Is.True);
            Assert.That(attackEnd.TryResolveSystemSession(
                state, out RuleResult resolved), Is.True);
            Assert.That(resolved.Accepted, Is.True);
        }

        private static void ResolveSourceAndActivate(
            MatchCommandProcessor commandProcessor,
            MatchState state,
            string sourceInstanceId,
            string actionPrefix)
        {
            EffectSessionState session = state.PendingEffectSession;
            if (session.RuleId == UAAttackEndEngine.SourceSelectionRuleId)
            {
                int index = session.CandidateInstanceIds.ToList().IndexOf(
                    sourceInstanceId);
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                Assert.That(Process(
                    commandProcessor,
                    state,
                    session.Owner,
                    actionPrefix + "-select",
                    new ChooseCardsCommand(
                        session.Id,
                        new[] { session.CandidateTokens[index] })).Accepted,
                    Is.True);
                session = state.PendingEffectSession;
            }

            Assert.That(session.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            Assert.That(session.SourceInstanceId, Is.EqualTo(sourceInstanceId));
            Assert.That(Process(
                commandProcessor,
                state,
                session.Owner,
                actionPrefix + "-activate",
                new ChooseOptionCommand(
                    session.Id,
                    session.CandidateTokens.Single())).Accepted,
                Is.True);
        }

        private static void CompleteNested(
            MatchCommandProcessor commandProcessor,
            MatchState state,
            string actionId)
        {
            EffectSessionState nested = state.PendingEffectSession;
            Assert.That(nested.RuleId,
                Is.EqualTo(AttackEndProbeRule.NestedRuleId));
            CommandResult result = Process(
                commandProcessor,
                state,
                nested.Owner,
                actionId,
                new ChooseOptionCommand(
                    nested.Id,
                    nested.CandidateTokens.Single()));
            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
        }

        private static MatchState BlockedState(
            bool attackerWins,
            int impact)
        {
            return BlockedState(
                attackerWins,
                impact,
                reservedCount: 1,
                nullifyImpact: false,
                useTriggerLife: false);
        }

        private static MatchState BlockedWinningState(
            int impact,
            int reservedCount,
            bool nullifyImpact = false,
            bool useTriggerLife = false)
        {
            return BlockedState(
                attackerWins: true,
                impact,
                reservedCount,
                nullifyImpact,
                useTriggerLife);
        }

        private static MatchState BlockedState(
            bool attackerWins,
            int impact,
            int reservedCount,
            bool nullifyImpact,
            bool useTriggerLife)
        {
            MatchState state = CreateAttackMatch();
            int lifeCount = Math.Max(4, reservedCount);
            if (useTriggerLife ||
                (attackerWins && impact == reservedCount))
            {
                ReplaceLifeWithTriggers(
                    state,
                    1,
                    lifeCount,
                    TriggerKind.Draw);
            }
            else
            {
                ReplaceLifeWithNoTriggers(state, 1, lifeCount);
            }

            CardState attacker = AddFrontCharacter(
                state,
                0,
                "blocked-attacker",
                attackerWins ? 4000 : 2000,
                impactDamage: impact);
            CardState blocker = AddFrontCharacter(
                state,
                1,
                "blocked-blocker",
                3000,
                nullifyImpact: nullifyImpact);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0),
                new PlayerId(1),
                attacker.TopInstanceId)
            {
                BlockerInstanceId = blocker.TopInstanceId
            };
            state.PendingAttack.SetReservedLife(state.Player(1).Life
                .Take(reservedCount)
                .Select(card => card.TopInstanceId));
            SetProperty(state, nameof(MatchState.AttackStep),
                AttackStep.ResolveBattleOrDamage);
            return state;
        }

        private MatchState CreateAwaitingBlockDecision(
            string actionPrefix,
            TriggerKind lifeTrigger = TriggerKind.None)
        {
            MatchState state = CreateAttackMatch();
            if (lifeTrigger == TriggerKind.None)
            {
                ReplaceLifeWithNoTriggers(state, 1, 4);
            }
            else
            {
                ReplaceLifeWithTrigger(state, 1, lifeTrigger);
            }

            CardState attacker = AddFrontCharacter(
                state, 0, actionPrefix + "-attacker", 3000);
            AddFrontCharacter(state, 1, actionPrefix + "-blocker", 3000);
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-life",
                new SelectLifeCardsCommand(
                    session.Id,
                    new[] { session.CandidateTokens[0] })).Accepted,
                Is.True);
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AwaitingBlockDecision));
            return state;
        }

        private void OpenBlockDecision(
            MatchState state,
            CardState attacker,
            string actionPrefix)
        {
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-life",
                new SelectLifeCardsCommand(
                    session.Id,
                    session.CandidateTokens.Take(
                        session.RequiredSelectionCount))).Accepted,
                Is.True);
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AwaitingBlockDecision));
        }

        private void OpenBlockerSelection(
            MatchState state,
            CardState attacker,
            string actionPrefix)
        {
            OpenBlockDecision(state, attacker, actionPrefix);
            Assert.That(Process(
                state,
                new PlayerId(1),
                actionPrefix + "-yes",
                new BeginBlockSelectionCommand()).Accepted, Is.True);
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.SelectingBlocker));
        }

        private static CardState AddFrontCharacter(
            MatchState state,
            int playerIndex,
            string instanceId,
            int bp,
            int impactDamage = 0,
            int directDamage = 0,
            bool nullifyImpact = false,
            bool doubleBlock = false,
            string cardId = null)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var keywords = new System.Collections.Generic.List<Keyword>();
            if (impactDamage > 0) keywords.Add(Keyword.Impact);
            if (directDamage > 0) keywords.Add(Keyword.Damage);
            if (nullifyImpact) keywords.Add(Keyword.NullifyImpact);
            if (doubleBlock) keywords.Add(Keyword.DoubleBlock);
            var definition = new CardDefinition(
                cardId ?? "TEST/" + instanceId,
                CardType.Character,
                bp,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty,
                keywords,
                instanceId,
                null,
                impactDamage,
                directDamage);
            var card = new CardState(
                instanceId,
                definition,
                player.Id,
                CardZone.FrontLine)
            {
                Slot = player.FrontLine.Count,
                Orientation = CardOrientation.Active
            };
            player.FrontLine.Add(card);
            return card;
        }

        private static void AddAttackEndCard(
            List<CardState> line,
            string instanceId,
            int owner,
            CardZone zone)
        {
            var card = new CardState(instanceId, new CardDefinition(
                AttackEndProbeRule.ProbeCardId,
                CardType.Character,
                1000,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty), new PlayerId(owner), zone)
            {
                Slot = line.Count
            };
            line.Add(card);
        }

        private static void AddRaidAttackEndCard(
            PlayerMatchState player,
            string topInstanceId)
        {
            CardState baseCard = AddRaidBase(
                player,
                "base-" + topInstanceId);
            baseCard.AddRaidLayer(new CardState(
                topInstanceId,
                new CardDefinition(
                    AttackEndProbeRule.ProbeCardId,
                    CardType.Character,
                    1000,
                    0,
                    new EnergyRequirement(1,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Red] = 1
                        }),
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    TriggerKind.None,
                    string.Empty,
                    new[] { Keyword.Raid },
                    "\u7DBE\u6CE2 \u30EC\u30A4",
                    new RaidRequirement(RaidRequirementKind.Name, "base")),
                player.Id,
                CardZone.Hand));
        }

        private static CardState AddRaidBase(
            PlayerMatchState player,
            string instanceId)
        {
            var card = new CardState(
                instanceId,
                new CardDefinition(
                    "TEST/ATTACK-END-BASE/" + instanceId,
                    CardType.Character,
                    1000,
                    0,
                    EnergyRequirement.None,
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    TriggerKind.None,
                    string.Empty,
                    name: "base"),
                player.Id,
                CardZone.Outside);
            card.Zone = CardZone.FrontLine;
            card.Slot = player.FrontLine.Count;
            player.FrontLine.Add(card);
            return card;
        }

        private CommandResult Process(
            MatchState state,
            PlayerId actor,
            string actionId,
            MatchCommand command)
        {
            return Process(processor, state, actor, actionId, command);
        }

        private static CommandResult Process(
            MatchCommandProcessor commandProcessor,
            MatchState state,
            PlayerId actor,
            string actionId,
            MatchCommand command)
        {
            return commandProcessor.Process(
                state,
                actor,
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        private static void ClearForCombat(PlayerMatchState player)
        {
            player.Hand.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
            player.RevealedLife.Clear();
        }

        private static void ReplaceLifeWithNoTriggers(
            MatchState state,
            int playerIndex,
            int count)
        {
            PlayerMatchState player = state.Player(playerIndex);
            player.Life.Clear();
            for (int index = 0; index < count; index++)
            {
                var definition = new CardDefinition(
                    "TEST/NO-TRIGGER/" + index,
                    CardType.Event,
                    0,
                    0,
                    EnergyRequirement.None,
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    TriggerKind.None,
                    string.Empty);
                player.Life.Add(new CardState(
                    "no-trigger-life-" + index,
                    definition,
                    player.Id,
                    CardZone.Life));
            }
        }

        private static void ReplaceLifeWithTriggers(
            MatchState state,
            int playerIndex,
            int count,
            TriggerKind trigger)
        {
            PlayerMatchState player = state.Player(playerIndex);
            player.Life.Clear();
            for (int index = 0; index < count; index++)
            {
                var definition = new CardDefinition(
                    "TEST/TRIGGER/" + trigger + "/" + index,
                    CardType.Event,
                    0,
                    0,
                    EnergyRequirement.None,
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    trigger,
                    trigger.ToString());
                player.Life.Add(new CardState(
                    "trigger-life-" + index,
                    definition,
                    player.Id,
                    CardZone.Life));
            }
        }

        private static void ReplaceLifeWithTrigger(
            MatchState state,
            int playerIndex,
            TriggerKind trigger)
        {
            PlayerMatchState player = state.Player(playerIndex);
            player.Life.Clear();
            var definition = new CardDefinition(
                "TEST/TRIGGER/" + trigger,
                CardType.Event,
                0,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                trigger,
                trigger.ToString());
            player.Life.Add(new CardState(
                "trigger-life-" + trigger,
                definition,
                player.Id,
                CardZone.Life));
        }

        private static void SetProperty<T>(object target, string name, T value)
        {
            typeof(MatchState).GetProperty(
                    name,
                    BindingFlags.Instance | BindingFlags.Public)
                .SetValue(target, value);
        }

        private sealed class AttackEndProbeRule : EvaRedCardRule
        {
            internal const string ProbeCardId = "TEST/ATTACK-END-PROBE";
            internal const string NestedSourceId = "nested-source";
            internal const string ReenteredSourceId = "reentered-source";
            internal const string NestedRuleId = "test.attack-end.nested";

            internal List<string> ActivatedSourceIds { get; } =
                new List<string>();

            internal string ReenterOnNestedResolutionId { get; set; }

            internal bool ReenterWithProductionMovement { get; set; }

            internal bool ReenterWithDifferentRaidBase { get; set; }

            internal string ReentryBaseInstanceId { get; set; }

            internal string IneligibleSourceId { get; set; }

            internal ISet<string> NestedSourceIds { get; set; } =
                new HashSet<string> { NestedSourceId };

            internal string DisableOnNestedResolutionSourceId { get; set; }

            internal string RestoreOnNestedResolutionSourceId { get; set; }

            internal string TemporarilyIneligibleSourceId { get; set; }

            internal string RemoveOnNestedResolutionSourceId { get; set; }

            internal bool RejectNextActivation { get; set; }

            internal int ActivationAttempts { get; private set; }

            internal AttackEndProbeRule() : base(ProbeCardId)
            {
            }

            internal override bool CanTriggerAtAttackEnd(
                MatchState state,
                CardState source,
                PendingAttackState attack)
            {
                return source.TopInstanceId != IneligibleSourceId;
            }

            internal override RuleResult OnAttackEnd(
                MatchState state,
                CardState source)
            {
                ActivationAttempts++;
                if (RejectNextActivation)
                {
                    RejectNextActivation = false;
                    return RuleResult.Reject(RejectReason.InvalidState);
                }

                ActivatedSourceIds.Add(source.TopInstanceId);
                return NestedSourceIds.Contains(source.TopInstanceId)
                    ? EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                        NestedRuleId,
                        source.TopInstanceId,
                        source.Owner,
                        EffectChoiceStepDefinition.ChooseOption(
                            "nested", true, new[] { "yes" })))
                    : RuleResult.Accept();
            }

            internal override RuleResult ResolveCompletedEffect(
                MatchState state,
                EffectSessionResolutionState resolution,
                out bool handled)
            {
                handled = resolution.RuleId == NestedRuleId;
                if (handled)
                {
                    if (resolution.SourceInstanceId ==
                        DisableOnNestedResolutionSourceId)
                    {
                        IneligibleSourceId = TemporarilyIneligibleSourceId;
                    }
                    else if (resolution.SourceInstanceId ==
                        RestoreOnNestedResolutionSourceId)
                    {
                        IneligibleSourceId = null;
                    }

                    if (!string.IsNullOrEmpty(
                        RemoveOnNestedResolutionSourceId))
                    {
                        PlayerMatchState player = state.Player(
                            resolution.Owner);
                        CardState source = player.FrontLine.Single(card =>
                            card.TopInstanceId ==
                                RemoveOnNestedResolutionSourceId);
                        player.FrontLine.Remove(source);
                        source.Zone = CardZone.Outside;
                        source.Slot = -1;
                        player.Outside.Add(source);
                    }

                    if (!string.IsNullOrEmpty(
                        ReenterOnNestedResolutionId))
                    {
                        PlayerMatchState player = state.Player(
                            resolution.Owner);
                        CardState source = player.FrontLine.Single(card =>
                            card.TopInstanceId ==
                                ReenterOnNestedResolutionId);
                        if (ReenterWithDifferentRaidBase)
                        {
                            player.FrontLine.Remove(source);
                            source.Zone = CardZone.Outside;
                            source.Slot = -1;
                            IReadOnlyList<CardState> split = source
                                .SplitRaidStack(CardZone.Outside);
                            CardState top = split.Single(card =>
                                card.TopInstanceId == ReenterOnNestedResolutionId);
                            player.Outside.AddRange(split.Where(card =>
                                !ReferenceEquals(card, top)));
                            CardState baseCard = player.FrontLine.Single(card =>
                                card.TopInstanceId == ReentryBaseInstanceId);
                            baseCard.AddRaidLayer(top);
                        }
                        else
                        if (ReenterWithProductionMovement)
                        {
                            UAAttackEngine.Sideline(state, source);
                            return EvaRuleCards.OpenChoice(
                                state,
                                new EffectChoiceRequest(
                                    "eva.105.when-sidelined.line",
                                    ReenterOnNestedResolutionId,
                                    resolution.Owner,
                                    EffectChoiceStepDefinition.ChooseOption(
                                        "line", false,
                                        new[] { "front" })));
                        }

                        else
                        {
                            int slot = source.Slot;
                            player.FrontLine.Remove(source);
                            source.Zone = CardZone.Outside;
                            source.Slot = -1;
                            player.Outside.Add(source);
                            player.Outside.Remove(source);
                            source.Zone = CardZone.FrontLine;
                            source.Slot = slot;
                            player.FrontLine.Add(source);
                            player.FrontLine.Sort((left, right) =>
                                left.Slot.CompareTo(right.Slot));
                        }
                    }

                    state.CompletedEffectSession = null;
                }

                return RuleResult.Accept();
            }
        }
    }
}
