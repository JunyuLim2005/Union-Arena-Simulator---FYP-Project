using System;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EffectSessionTests
    {
        private readonly EffectSessionEngine engine =
            new EffectSessionEngine();
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();

        [Test]
        public void NewAttackStatesAppendWithoutRenumberingExistingValues()
        {
            Assert.That((int)AttackStep.None, Is.EqualTo(0));
            Assert.That((int)AttackStep.AttackEnd, Is.EqualTo(7));
            Assert.That((int)AttackStep.SelectingInitialLife, Is.EqualTo(8));
            Assert.That((int)AttackStep.AwaitingBlockDecision, Is.EqualTo(9));
            Assert.That((int)AttackStep.SelectingBlocker, Is.EqualTo(10));
            Assert.That((int)AttackStep.AdjustingImpactLife, Is.EqualTo(11));
        }

        [Test]
        public void RuleRegistryCompositionRejectsNullAndDuplicateRules()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new EvaRedRuleRegistry(null));
            Assert.Throws<ArgumentException>(() =>
                new EvaRedRuleRegistry(new EvaRedCardRule[] { null }));
            Assert.Throws<ArgumentException>(() =>
                new EvaRedRuleRegistry(new EvaRedCardRule[]
                {
                    new WhenAttackingProbeRule(),
                    new WhenAttackingProbeRule()
                }));
        }

        [Test]
        public void PlayCharacterFromEffectRejectsWrongLineReplacementBeforeMutation()
        {
            MatchState state = CreateReadyState();
            PlayerMatchState player = state.Player(0);
            player.Hand.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
            CardState source = AddEffectPlayCard(
                player, "effect-source", CardZone.Outside);
            for (int index = 0; index < 4; index++)
            {
                AddEffectPlayCard(
                    player, "effect-front-" + index, CardZone.FrontLine);
            }
            CardState wrongLine = AddEffectPlayCard(
                player, "effect-energy", CardZone.EnergyLine);
            string before = CanonicalStateWriter.Write(state);
            MethodInfo operation = typeof(UAPlayEngine).GetMethod(
                "PlayCharacterFromEffect",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[]
                {
                    typeof(MatchState),
                    typeof(PlayerId),
                    typeof(string),
                    typeof(CardZone),
                    typeof(CardZone),
                    typeof(string),
                    typeof(CardOrientation)
                },
                null);

            Assert.That(operation, Is.Not.Null,
                "Task 4 requires the validated play-by-effect operation");
            var playEngine = new UAPlayEngine(new EvaRedRuleRegistry(
                Array.Empty<EvaRedCardRule>()));
            var result = (RuleResult)operation.Invoke(
                playEngine,
                new object[]
                {
                    state,
                    player.Id,
                    source.TopInstanceId,
                    CardZone.Outside,
                    CardZone.FrontLine,
                    wrongLine.TopInstanceId,
                    CardOrientation.Active
                });

            Assert.That(result.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void ComposedRegistryKeepsEva080NestedSideliningOnItsOwningRegistry()
        {
            var sidelinedRule = new OwningRegistrySidelinedProbeRule();
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { new Eva080Rule(), sidelinedRule });
            var commandProcessor = new MatchCommandProcessor(registry);
            MatchState state = CreateReadyState();
            SetMatchProperty(state, nameof(MatchState.Phase), UAPhase.Main);
            CardState source = AddProbeFrontCharacter(
                state,
                new PlayerId(0),
                "composed-eva-080-base",
                "TEST/COMPOSED-EVA-080-BASE");
            source.AddRaidLayer(new CardState("composed-eva-080",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-080SR★"],
                new PlayerId(0), CardZone.Hand));
            CardState target = AddProbeFrontCharacter(
                state,
                new PlayerId(1),
                "composed-sideline-target",
                OwningRegistrySidelinedProbeRule.ProbeCardId);

            Assert.That(commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "composed-eva-080-activate",
                    state.Revision,
                    new ActivateMainCommand(source.TopInstanceId))).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;

            Assert.That(commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "composed-eva-080-target",
                    state.Revision,
                    new ChooseCardsCommand(
                        session.Id,
                        new[] { session.TokenFor(target.TopInstanceId) })))
                .Accepted, Is.True);

            Assert.That(sidelinedRule.InvocationCount, Is.EqualTo(1),
                "the real EVA-080 rule must dispatch its nested OnSidelined " +
                "through the injected registry, not Shared");
        }

        [Test]
        public void CompletingWhenAttackingReadsUpdatedDamageThenSelectsLife()
        {
            var rule = new WhenAttackingProbeRule(grantDamage: true);
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { rule });
            var attackEngine = new UAAttackEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            MatchState state = CreateAttackState();
            CardState attacker = AddProbeAttacker(state, directDamage: 2);
            ReplaceLife(state, 3);
            Assert.That(attackEngine.DeclareAttack(
                state,
                new PlayerId(0),
                attacker.TopInstanceId).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session, Is.Not.Null,
                "When Attacking must pause before Life selection.");

            CommandResult result = commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "complete-when-attacking",
                    state.Revision,
                    new ChooseOptionCommand(
                        session.Id,
                        session.CandidateTokens[0])));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.SelectingInitialLife));
            Assert.That(state.PendingAttack.DirectHitTargetCount,
                Is.EqualTo(2));
            Assert.That(state.PendingEffectSession.RequiredSelectionCount,
                Is.EqualTo(2));
        }

        [Test]
        public void CompletingWhenAttackingDefersSidelinedEffectUntilAttackEnd()
        {
            var deferredRule = new DeferredSidelinedProbeRule();
            var attackingRule = new WhenAttackingProbeRule(
                sidelineCardId: DeferredSidelinedProbeRule.ProbeCardId);
            var registry = new EvaRedRuleRegistry(
                new EvaRedCardRule[] { attackingRule, deferredRule });
            var attackEngine = new UAAttackEngine(registry);
            var commandProcessor = new MatchCommandProcessor(registry);
            MatchState state = CreateAttackState();
            CardState attacker = AddProbeAttacker(state, directDamage: 0);
            CardState sidelined = AddProbeFrontCharacter(
                state,
                new PlayerId(1),
                "deferred-sidelined-probe",
                DeferredSidelinedProbeRule.ProbeCardId);
            ReplaceLife(state, 1);
            Assert.That(attackEngine.DeclareAttack(
                state,
                new PlayerId(0),
                attacker.TopInstanceId).Accepted, Is.True);
            EffectSessionState whenAttacking = state.PendingEffectSession;

            CommandResult completed = commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "complete-when-attacking-with-sideline",
                    state.Revision,
                    new ChooseOptionCommand(
                        whenAttacking.Id,
                        whenAttacking.CandidateTokens[0])));

            Assert.That(completed.Accepted, Is.True);
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.SelectingInitialLife));
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.LifeDamageSelection));
            Assert.That(state.PendingSidelinedEffectInstanceIds,
                Is.EqualTo(new[] { sidelined.TopInstanceId }));
            Assert.That(deferredRule.InvocationCount, Is.Zero);

            EffectSessionState life = state.PendingEffectSession;
            CommandResult selected = commandProcessor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "resolve-initial-life-after-sideline",
                    state.Revision,
                    new SelectLifeCardsCommand(
                        life.Id,
                        new[] { life.CandidateTokens[0] })));

            Assert.That(selected.Accepted, Is.True);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(commandProcessor.Process(state, choose.Owner,
                new MatchCommandEnvelope(state.MatchId, "choose-sidelined-life",
                    state.Revision, new ChooseCardsCommand(choose.Id,
                        new[] { choose.CandidateTokens.Single() }))).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(commandProcessor.Process(state, confirm.Owner,
                new MatchCommandEnvelope(state.MatchId, "confirm-sidelined-life",
                    state.Revision, new ChooseOptionCommand(confirm.Id,
                        confirm.CandidateTokens.Single()))).Accepted, Is.True);
            Assert.That(state.Outcome,
                Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(deferredRule.InvocationCount, Is.Zero);
            Assert.That(state.PendingSidelinedEffectInstanceIds, Is.Empty);
        }

        [Test]
        public void OpenChoiceCreatesStableOpaqueOwnerOnlyCandidateView()
        {
            MatchState state = CreateReadyState();
            string[] hiddenIds = state.Player(0).Deck
                .Take(5)
                .Select(card => card.TopInstanceId)
                .ToArray();

            RuleResult opened = engine.OpenChoice(
                state,
                new EffectChoiceRequest(
                    "eva.look-five",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseCards(
                        "pick",
                        0,
                        1,
                        true,
                        EffectCandidateQuery.OwnerDeckTop(5))));

            Assert.That(opened.Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("eva.look-five"));
            Assert.That(session.SourceInstanceId, Is.EqualTo("source-card"));
            Assert.That(session.Step, Is.EqualTo(0));
            Assert.That(session.MinimumSelections, Is.EqualTo(0));
            Assert.That(session.MaximumSelections, Is.EqualTo(1));
            Assert.That(session.IsOptional, Is.True);
            Assert.That(session.CandidateTokens, Has.Count.EqualTo(5));
            Assert.That(session.CandidateTokens.Intersect(hiddenIds),
                Is.Empty);
            Assert.That(session.CandidateTokens.Any(token =>
                hiddenIds.Any(id => token.Contains(id))), Is.False);

            EffectSessionView first = engine.CreateView(
                state,
                new PlayerId(0));
            EffectSessionView second = engine.CreateView(
                state,
                new PlayerId(0));
            Assert.That(first.Candidates.Select(candidate => candidate.Token),
                Is.EqualTo(second.Candidates.Select(candidate => candidate.Token)));
            Assert.That(first.Candidates.All(candidate =>
                !string.IsNullOrWhiteSpace(candidate.DefinitionId)), Is.True);
            Assert.That(engine.CreateView(state, new PlayerId(1)), Is.Null);
        }

        [TestCase("target", EffectChoiceKind.Cards, 1, 1,
            "Choose a target", "Choose 1 card(s)", "Confirm")]
        [TestCase("discard", EffectChoiceKind.Cards, 2, 2,
            "Discard cards", "Choose 2 card(s) to move to the sideline",
            "Discard")]
        [TestCase("outside", EffectChoiceKind.Cards, 0, 2,
            "Choose cards from the top of the deck",
            "Choose up to 2 card(s) for the sideline", "Confirm")]
        [TestCase("top", EffectChoiceKind.OrderCards, 2, 2,
            "Order cards on top of the deck",
            "Select cards in top-to-bottom order", "Confirm order")]
        [TestCase("add", EffectChoiceKind.Cards, 0, 1,
            "Choose a character to add to your hand",
            "Choose up to 1 card(s) from the top of the deck",
            "Confirm")]
        [TestCase("bottom", EffectChoiceKind.OrderCards, 2, 2,
            "Order cards on the bottom of the deck",
            "Select cards in top-to-bottom order on the bottom of the deck",
            "Confirm bottom order")]
        public void EffectSessionCardCopyProjectsSentenceCaseSelectionModel(
            string stepId, EffectChoiceKind choiceKind, int minimum,
            int maximum, string expectedTitle, string expectedDescription,
            string expectedConfirm)
        {
            EffectSessionSnapshot session = CreatePresentationSnapshot(
                "copy-" + stepId, "test-rule", stepId, choiceKind,
                minimum, maximum, false, new[] { "Add to hand" });
            Type presenter = Type.GetType(
                "UAEffectSessionPresenter, FYP.UA.Presentation", true);
            string title = (string)presenter.GetMethod("BuildCardTitle",
                BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { session });
            string description = (string)presenter.GetMethod(
                "BuildCardDescription", BindingFlags.Static |
                BindingFlags.NonPublic).Invoke(null, new object[] { session });
            string confirm = (string)presenter.GetMethod(
                "BuildCardConfirmText", BindingFlags.Static |
                BindingFlags.NonPublic).Invoke(null, new object[] { session });

            Assert.That(title, Is.EqualTo(expectedTitle));
            Assert.That(description, Is.EqualTo(expectedDescription));
            Assert.That(confirm, Is.EqualTo(expectedConfirm));
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(title), Is.True, title);
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(description), Is.True, description);
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(confirm), Is.True, confirm);
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase("Cancel"), Is.True);
        }

        [TestCase(UATriggerEngine.LifeCardChoiceRuleId,
            EffectChoiceKind.Cards, false, "Choose a life card",
            "Choose 1 card to resolve", "Choose a life card")]
        [TestCase(UATriggerEngine.LifeCardSidelineRuleId,
            EffectChoiceKind.Option, false, "Resolve life card", "Confirm",
            "Resolve life card")]
        [TestCase(UATriggerEngine.LifeTriggerActivationRuleId,
            EffectChoiceKind.Option, true, "Trigger effect: cancel skips this card", "Activate trigger",
            "Resolve life card")]
        public void PerCardLifeRulesUsePlayerFacingCopy(string ruleId,
            EffectChoiceKind kind, bool optional, string expectedTitle,
            string expectedAction, string expectedStatus)
        {
            EffectSessionSnapshot session = CreatePresentationSnapshot(
                "life-copy", ruleId,
                kind == EffectChoiceKind.Cards ? "card" : "confirm",
                kind, kind == EffectChoiceKind.Cards ? 1 : 0, 1, optional,
                new[] { kind == EffectChoiceKind.Cards ? "Life card" : "confirm" });
            Type presenter = Type.GetType(
                "UAEffectSessionPresenter, FYP.UA.Presentation", true);

            string title = kind == EffectChoiceKind.Cards
                ? InvokeCopy(presenter, "BuildCardTitle", session)
                : InvokeCopy(presenter, "BuildOptionTitle", session);
            string action = kind == EffectChoiceKind.Cards
                ? InvokeCopy(presenter, "BuildCardDescription", session)
                : InvokeOptionCopy(presenter, session);

            Assert.That(title, Is.EqualTo(expectedTitle));
            Assert.That(action, Is.EqualTo(expectedAction));
            Assert.That(InvokeCopy(presenter, "BuildPendingEffectStatus", session),
                Is.EqualTo(expectedStatus));
            Assert.That(session.IsOptional, Is.EqualTo(optional));
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(title), Is.True, title);
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(action), Is.True, action);
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(expectedStatus), Is.True, expectedStatus);
        }

        private static string InvokeOptionCopy(Type presenter,
            EffectSessionSnapshot session)
        {
            return (string)presenter.GetMethod("BuildOptionDisplayText",
                    BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { session, session.Candidates[0], 0 });
        }

        [Test]
        public void LifeTriggerSelectionUsesTriggerEffectTitle()
        {
            EffectSessionSnapshot session = CreatePresentationSnapshot(
                "life-trigger-title",
                EffectSessionKind.LifeTriggerOrder.ToString(),
                "legacy", EffectChoiceKind.Cards, 1, 1, false,
                new[] { "Draw trigger" });
            Type presenter = Type.GetType(
                "UAEffectSessionPresenter, FYP.UA.Presentation", true);

            string title = (string)presenter.GetMethod("BuildCardTitle",
                BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { session });

            Assert.That(title, Is.EqualTo("Trigger Effect"));
        }

        [TestCase(EffectSessionKind.HandLimit,
            "Discard to hand limit", "Choose 1 card(s) to move to the sideline",
            "Discard", "Discard to hand limit")]
        [TestCase(EffectSessionKind.LifeDamageSelection,
            "Choose life cards", "Choose 1 card(s)", "Confirm", "")]
        [TestCase(EffectSessionKind.LifeTriggerOrder,
            "Trigger Effect", "Choose 1 card(s)", "Confirm",
            "Choose trigger order")]
        [TestCase(EffectSessionKind.ActiveTriggerTarget,
            "Choose an active trigger target", "Choose 1 card(s)", "Confirm",
            "Choose an active trigger target")]
        [TestCase(EffectSessionKind.ColorTriggerTarget,
            "Choose a color trigger target", "Choose 1 card(s)", "Confirm",
            "Choose a color trigger target")]
        [TestCase(EffectSessionKind.SpecialTriggerTarget,
            "Choose a special trigger target", "Choose 1 card(s)", "Confirm",
            "Choose a special trigger target")]
        [TestCase(EffectSessionKind.RaidTriggerChoice,
            "Choose cards", "Choose 1 card(s)", "Confirm",
            "Choose a raid trigger effect")]
        [TestCase(EffectSessionKind.Generic,
            "Choose cards", "Choose 1 card(s)", "Confirm", "Choose cards")]
        public void LegacySelectionCopyUsesPlayerFacingKindText(
            EffectSessionKind kind, string title, string description,
            string confirm, string status)
        {
            EffectSessionSnapshot session = CreatePresentationSnapshot(
                "legacy-" + kind, kind.ToString(), "legacy",
                EffectChoiceKind.Cards, 1, 1, false,
                new[] { "Candidate" });
            Type presenter = Type.GetType(
                "UAEffectSessionPresenter, FYP.UA.Presentation", true);

            Assert.That(InvokeCopy(presenter, "BuildCardTitle", session),
                Is.EqualTo(title));
            Assert.That(InvokeCopy(presenter, "BuildCardDescription", session),
                Is.EqualTo(description));
            Assert.That(InvokeCopy(presenter, "BuildCardConfirmText", session),
                Is.EqualTo(confirm));
            Assert.That(InvokeCopy(presenter, "BuildPendingEffectStatus", session),
                Is.EqualTo(status));
        }

        [TestCase("Add to hand")]
        [TestCase("Skip trigger and move to sideline")]
        public void EffectSessionOptionCopyPreservesSentenceCaseModelText(
            string expectedOption)
        {
            EffectSessionSnapshot session = CreatePresentationSnapshot(
                "copy-option", "test-rule", "option",
                EffectChoiceKind.Option, 0, 1, false,
                new[] { expectedOption });
            Type presenter = Type.GetType(
                "UAEffectSessionPresenter, FYP.UA.Presentation", true);
            string title = (string)presenter.GetMethod("BuildOptionTitle",
                BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { session });
            Type candidateType = typeof(EffectSessionCandidateSnapshot);
            object candidate = Activator.CreateInstance(candidateType,
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { "option-token", null, expectedOption }, null);
            string option = (string)presenter.GetMethod(
                "BuildOptionDisplayText", BindingFlags.Static |
                BindingFlags.NonPublic).Invoke(null,
                new[] { (object)session, candidate, 0 });

            Assert.That(title, Is.EqualTo("Choose an effect"));
            Assert.That(option, Is.EqualTo(expectedOption));
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(title), Is.True, title);
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(option), Is.True, option);
        }

        [TestCase("front", "Front line")]
        [TestCase("energy", "Energy line")]
        [TestCase("eva.093.internal_option", "Option 1")]
        [TestCase("EVA.093.bottom", "Option 1")]
        [TestCase("Front Line", "Option 1")]
        [TestCase("Internal", "Option 1")]
        [TestCase("Front", "Option 1")]
        [TestCase("移動先", "Option 1")]
        public void EffectSessionOptionCopyHidesInternalAndNonEnglishText(
            string rawText, string expectedText)
        {
            EffectSessionSnapshot session = CreatePresentationSnapshot(
                "copy-option-fallback", "test-rule", "option",
                EffectChoiceKind.Option, 0, 1, false,
                new[] { rawText });
            Type presenter = Type.GetType(
                "UAEffectSessionPresenter, FYP.UA.Presentation", true);
            string actual = (string)presenter.GetMethod(
                "BuildOptionDisplayText", BindingFlags.Static |
                BindingFlags.NonPublic).Invoke(null,
                new object[] { session, session.Candidates[0], 0 });

            Assert.That(actual, Is.EqualTo(expectedText));
            Assert.That(FYP.UA.Tests.EditMode.UAEnglishUiAuditTests
                .SceneCopyIsSentenceCase(actual), Is.True, actual);
        }

        private static EffectSessionSnapshot CreatePresentationSnapshot(
            string id, string ruleId, string stepId,
            EffectChoiceKind choiceKind, int minimum, int maximum,
            bool optional, string[] displayTexts)
        {
            Type candidateType = typeof(EffectSessionCandidateSnapshot);
            Array candidates = Array.CreateInstance(candidateType,
                displayTexts.Length);
            for (int index = 0; index < displayTexts.Length; index++)
            {
                object candidate = Activator.CreateInstance(candidateType,
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { "candidate-" + index, "DEF/" + index,
                        displayTexts[index] }, null);
                candidates.SetValue(candidate, index);
            }

            ConstructorInfo constructor = typeof(EffectSessionSnapshot)
                .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(item => item.GetParameters().Length == 12);
            return (EffectSessionSnapshot)constructor.Invoke(new object[]
            {
                id, ruleId, "source", new PlayerId(0), 0, stepId,
                choiceKind, minimum, maximum, optional, null, candidates
            });
        }

        private static string InvokeCopy(Type presenter, string methodName,
            EffectSessionSnapshot session)
        {
            MethodInfo method = presenter.GetMethod(methodName,
                BindingFlags.Static | BindingFlags.NonPublic |
                BindingFlags.Public);
            Assert.That(method, Is.Not.Null, methodName);
            return (string)method.Invoke(null, new object[] { session });
        }

        [Test]
        public void ChooseCardsRejectsWrongOwnerSessionAndCardinality()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            EffectSessionState session = state.PendingEffectSession;

            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(1),
                    session.Id,
                    new[] { session.CandidateTokens[0] }).Reason,
                Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(0),
                    session.Id + "-stale",
                    new[] { session.CandidateTokens[0] }).Reason,
                Is.EqualTo(RejectReason.EffectSessionMismatch));
            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(0),
                    session.Id,
                    Array.Empty<string>()).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(0),
                    session.Id,
                    new[]
                    {
                        session.CandidateTokens[0],
                        session.CandidateTokens[0]
                    }).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.PendingEffectSession.Id, Is.EqualTo(session.Id));
        }

        [Test]
        public void TopDeckChoiceCanSelectThenOrderTheCompleteRemainder()
        {
            MatchState state = CreateReadyState();
            var request = new EffectChoiceRequest(
                "eva.look-five",
                "source-card",
                new PlayerId(0),
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "pick",
                        0,
                        1,
                        true,
                        EffectCandidateQuery.OwnerDeckTop(5)),
                    EffectChoiceStepDefinition.OrderCards(
                        "order-rest",
                        EffectCandidateQuery.RemainingFromStep("pick"))
                });
            Assert.That(engine.OpenChoice(state, request).Accepted, Is.True);
            string firstSessionId = state.PendingEffectSession.Id;
            string pickedToken = state.PendingEffectSession.CandidateTokens[0];

            Assert.That(engine.ChooseCards(
                state,
                new PlayerId(0),
                firstSessionId,
                new[] { pickedToken }).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.Step, Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.EqualTo(4));

            string[] ordering = state.PendingEffectSession.CandidateTokens.ToArray();
            Assert.That(engine.OrderCards(
                    state,
                    new PlayerId(0),
                    firstSessionId,
                    ordering.Take(3).ToArray()).Reason,
                Is.EqualTo(RejectReason.IncompleteOrdering));
            Assert.That(engine.OrderCards(
                    state,
                    new PlayerId(0),
                    firstSessionId,
                    ordering.Concat(new[] { ordering[0] }).ToArray()).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(engine.OrderCards(
                state,
                new PlayerId(0),
                firstSessionId,
                ordering.Reverse().ToArray()).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);

            Assert.That(engine.OpenChoice(state, request).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.Id, Is.Not.EqualTo(firstSessionId));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.None.EqualTo(pickedToken));
        }

        [Test]
        public void OptionalChoiceCanBeCancelledButMandatoryChoiceCannot()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 0, maximum: 1, optional: true);
            string optionalId = state.PendingEffectSession.Id;

            Assert.That(engine.CancelOptionalChoice(
                state,
                new PlayerId(0),
                optionalId).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);

            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            Assert.That(engine.CancelOptionalChoice(
                    state,
                    new PlayerId(0),
                    state.PendingEffectSession.Id).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.PendingEffectSession, Is.Not.Null);
        }

        [Test]
        public void ChooseOptionAcceptsOnlyCurrentOpaqueOptionToken()
        {
            MatchState state = CreateReadyState();
            Assert.That(engine.OpenChoice(
                state,
                new EffectChoiceRequest(
                    "eva.destination",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseOption(
                        "destination",
                        false,
                        new[] { "hand", "outside" }))).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;

            Assert.That(session.CandidateTokens,
                Has.None.EqualTo("hand").And.None.EqualTo("outside"));
            Assert.That(engine.ChooseOption(
                    state,
                    new PlayerId(0),
                    session.Id,
                    "hand").Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(engine.ChooseOption(
                state,
                new PlayerId(0),
                session.Id,
                session.CandidateTokens[0]).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void CommandProcessorRevalidatesEligibilityAndLeavesNoRejectedMutation()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            EffectSessionState session = state.PendingEffectSession;
            string token = session.CandidateTokens[0];
            string mappedId = session.CandidateInstanceIds[0];
            CardState moved = state.Player(0).Hand.Single(card =>
                card.TopInstanceId == mappedId);
            state.Player(0).Hand.Remove(moved);
            moved.Zone = CardZone.Outside;
            state.Player(0).Outside.Add(moved);
            long revision = state.Revision;

            CommandResult result = Process(
                state,
                "stale-candidate",
                new ChooseCardsCommand(session.Id, new[] { token }));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(state.ProcessedActionIds,
                Has.None.EqualTo("stale-candidate"));
            Assert.That(state.PendingEffectSession.Id, Is.EqualTo(session.Id));
        }

        [Test]
        public void SuccessfulChoiceCommandIsAtomicRevisionedAndIdempotent()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            EffectSessionState session = state.PendingEffectSession;
            var command = new ChooseCardsCommand(
                session.Id,
                new[] { session.CandidateTokens[0] });
            long revision = state.Revision;

            CommandResult accepted = Process(state, "choose-once", command);
            Assert.That(accepted.Accepted, Is.True);
            Assert.That(state.Revision, Is.EqualTo(revision + 1));
            Assert.That(accepted.Events.Select(item => item.EventType),
                Does.Contain(MatchEventType.EffectChoiceResolved));

            CommandResult duplicate = processor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "choose-once",
                    state.Revision,
                    command));
            Assert.That(duplicate.Reason, Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(state.Revision, Is.EqualTo(revision + 1));
        }

        [Test]
        public void EffectSessionMutationSurfaceIsInternalToMatchCore()
        {
            Assert.That(typeof(EffectSessionEngine).IsPublic, Is.False);
            Assert.That(typeof(EffectSessionResolutionState).IsPublic,
                Is.False);
            Assert.That(typeof(EffectSessionState).GetProperty(
                    nameof(EffectSessionState.CandidateInstanceIds),
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic)
                .GetMethod.IsAssembly, Is.True);
            Assert.That(typeof(MatchState).GetProperty(
                    "CompletedEffectSession",
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic)
                .GetMethod.IsAssembly, Is.True);
            foreach (Type commandType in new[]
            {
                typeof(ResolveHandLimitCommand),
                typeof(SelectLifeCardsCommand),
                typeof(OrderLifeTriggersCommand),
                typeof(ResolveTriggerTargetCommand),
                typeof(ResolveRaidTriggerCommand)
            })
            {
                Assert.That(commandType.GetProperties(
                        BindingFlags.Instance | BindingFlags.Public)
                    .Select(property => property.Name)
                    .Any(name => name.Contains("InstanceId")),
                    Is.False,
                    commandType.Name);
            }

            foreach (string methodName in new[]
            {
                "OpenChoice",
                "ChooseOption",
                "ChooseCards",
                "OrderCards",
                "CancelOptionalChoice",
                "CreateView"
            })
            {
                MethodInfo[] methods = typeof(EffectSessionEngine)
                    .GetMethods(BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic)
                    .Where(method => method.Name == methodName)
                    .ToArray();
                Assert.That(methods, Is.Not.Empty, methodName);
                Assert.That(methods, Has.All.Matches<MethodInfo>(method =>
                    method.IsAssembly), methodName);
            }

            Assert.That(typeof(UAPhaseEngine).GetMethod(
                    "ResolveHandLimit",
                    BindingFlags.Static | BindingFlags.NonPublic)
                .IsAssembly, Is.True);
            Assert.That(typeof(UAAttackEngine).GetMethod(
                    "SelectLifeCards",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .IsAssembly, Is.True);
            foreach (string methodName in new[]
            {
                "OrderLifeTriggers",
                "ResolveTriggerTarget",
                "ResolveRaidTrigger"
            })
            {
                Assert.That(typeof(UATriggerEngine).GetMethod(
                        methodName,
                        BindingFlags.Static | BindingFlags.NonPublic)
                    .IsAssembly, Is.True, methodName);
            }
        }

        [Test]
        public void FailedNextStepPopulationLeavesDirectStateUnchanged()
        {
            MatchState state = CreateReadyState();
            string disappearingId = state.Player(0).Deck[0].TopInstanceId;
            string remainingId = state.Player(0).Deck[1].TopInstanceId;
            var request = new EffectChoiceRequest(
                "test.atomic-next-step",
                "source-card",
                new PlayerId(0),
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "first",
                        1,
                        1,
                        false,
                        EffectCandidateQuery.OwnerZone(CardZone.Hand)),
                    EffectChoiceStepDefinition.ChooseCards(
                        "missing",
                        2,
                        2,
                        false,
                        EffectCandidateQuery.FixedInstances(
                            new[] { disappearingId, remainingId }))
                });
            Assert.That(engine.OpenChoice(state, request).Accepted, Is.True);
            string firstToken = state.PendingEffectSession.CandidateTokens[0];
            CardState disappearing = state.Player(0).Deck[0];
            state.Player(0).Deck.RemoveAt(0);
            string before = CanonicalStateWriter.Write(state);

            RuleResult result = engine.ChooseCards(
                state,
                new PlayerId(0),
                state.PendingEffectSession.Id,
                new[] { firstToken });

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            state.Player(0).Deck.Insert(0, disappearing);
        }

        [Test]
        public void OpenChoiceWithNoLegalTargetCompletesWithoutPanel()
        {
            MatchState state = CreateReadyState();

            RuleResult result = engine.OpenChoice(state,
                new EffectChoiceRequest(
                    "test.no-target",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseCards(
                        "target",
                        1,
                        1,
                        false,
                        EffectCandidateQuery.FixedInstances(
                            new[] { "missing-target" }))));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null,
                "A zero-target effect must not open an unusable panel.");
            Assert.That(state.CompletedEffectSession, Is.Null,
                "An effect with no initial legal target simply fizzles.");
        }

        [Test]
        public void ChosenOptionWithNoLegalTargetCompletesWithoutPanel()
        {
            MatchState state = CreateReadyState();
            Assert.That(engine.OpenChoice(state,
                new EffectChoiceRequest(
                    "test.option-no-target",
                    "source-card",
                    new PlayerId(0),
                    new[]
                    {
                        EffectChoiceStepDefinition.ChooseOption(
                            "activate", false, new[] { "yes" }),
                        EffectChoiceStepDefinition.ChooseCards(
                            "target", 1, 1, false,
                            EffectCandidateQuery.FixedInstances(
                                new[] { "missing-target" }))
                    })).Accepted, Is.True);
            EffectSessionState activation = state.PendingEffectSession;

            RuleResult result = engine.ChooseOption(state,
                new PlayerId(0), activation.Id,
                activation.CandidateTokens.Single());

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.CompletedEffectSession, Is.Null,
                "A zero-target effect fizzles instead of reaching its rule " +
                "resolver with an impossible mandatory selection.");
        }

        [Test]
        public void LegacyHandLimitSessionAcceptsItsOwnerOnlyOpaqueToken()
        {
            MatchState state = CreateReadyState();
            for (int index = 0; index < 2; index++)
            {
                CardState card = state.Player(0).Deck[0];
                state.Player(0).Deck.RemoveAt(0);
                card.Zone = CardZone.Hand;
                state.Player(0).Hand.Add(card);
            }

            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            EffectSessionView view = engine.CreateView(
                state,
                new PlayerId(0));
            string token = view.Candidates[0].Token;
            string before = CanonicalStateWriter.Write(state);

            CommandResult raw = Process(
                state,
                "discard-raw-instance",
                new ResolveHandLimitCommand(
                    session.Id,
                    new[] { session.CandidateInstanceIds[0] }));

            Assert.That(raw.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(token, Is.Not.EqualTo(
                session.CandidateInstanceIds[0]));
            Assert.That(token, Does.Not.Contain(
                session.CandidateInstanceIds[0]));
            CommandResult result = Process(
                state,
                "discard-by-token",
                new ResolveHandLimitCommand(
                    session.Id,
                    new[] { token }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(8));
        }

        private MatchState CreateReadyState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Assert.That(UAPhaseEngine.DecideExtraDraw(
                state,
                new PlayerId(0),
                false).Accepted, Is.True);
            return state;
        }

        private static MatchState CreateAttackState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Assert.That(UAPhaseEngine.DecideExtraDraw(
                state,
                new PlayerId(0),
                false).Accepted, Is.True);
            foreach (PlayerMatchState player in state.Players)
            {
                player.Hand.Clear();
                player.FrontLine.Clear();
                player.EnergyLine.Clear();
                player.Outside.Clear();
                player.Removed.Clear();
                player.RevealedLife.Clear();
            }

            SetMatchProperty(state, nameof(MatchState.Phase), UAPhase.Attack);
            SetMatchProperty(
                state, nameof(MatchState.AttackStep), AttackStep.None);
            return state;
        }

        private static CardState AddProbeAttacker(
            MatchState state,
            int directDamage)
        {
            PlayerMatchState player = state.Player(0);
            var definition = new CardDefinition(
                WhenAttackingProbeRule.ProbeCardId,
                CardType.Character,
                3000,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty,
                null,
                "When Attacking Probe",
                null,
                0,
                directDamage);
            var attacker = new CardState(
                "when-attacking-attacker",
                definition,
                player.Id,
                CardZone.FrontLine)
            {
                Slot = 0,
                Orientation = CardOrientation.Active
            };
            player.FrontLine.Add(attacker);
            return attacker;
        }

        private static CardState AddProbeFrontCharacter(
            MatchState state,
            PlayerId playerId,
            string instanceId,
            string cardId)
        {
            PlayerMatchState player = state.Player(playerId);
            var definition = new CardDefinition(
                cardId,
                CardType.Character,
                1000,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty);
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

        private static CardState AddEffectPlayCard(
            PlayerMatchState player,
            string instanceId,
            CardZone zone)
        {
            var definition = new CardDefinition(
                "TEST/EFFECT-PLAY/" + instanceId,
                CardType.Character,
                1000,
                1,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty);
            var card = new CardState(
                instanceId,
                definition,
                player.Id,
                zone)
            {
                Slot = zone == CardZone.FrontLine
                    ? player.FrontLine.Count
                    : zone == CardZone.EnergyLine
                        ? player.EnergyLine.Count
                        : -1
            };
            if (zone == CardZone.Outside) player.Outside.Add(card);
            else if (zone == CardZone.FrontLine) player.FrontLine.Add(card);
            else if (zone == CardZone.EnergyLine) player.EnergyLine.Add(card);
            else throw new ArgumentOutOfRangeException(nameof(zone));
            return card;
        }

        private static void ReplaceLife(MatchState state, int count)
        {
            PlayerMatchState player = state.Player(1);
            player.Life.Clear();
            for (int index = 0; index < count; index++)
            {
                var definition = new CardDefinition(
                    "TEST/LIFE/" + index,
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
                    "when-attacking-life-" + index,
                    definition,
                    player.Id,
                    CardZone.Life));
            }
        }

        private static void SetMatchProperty<T>(
            MatchState state,
            string name,
            T value)
        {
            typeof(MatchState).GetProperty(
                    name,
                    BindingFlags.Instance | BindingFlags.Public)
                .SetValue(state, value);
        }

        private void OpenHandChoice(
            MatchState state,
            int minimum,
            int maximum,
            bool optional)
        {
            RuleResult result = engine.OpenChoice(
                state,
                new EffectChoiceRequest(
                    "test.hand",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseCards(
                        "choose",
                        minimum,
                        maximum,
                        optional,
                        EffectCandidateQuery.OwnerZone(CardZone.Hand))));
            Assert.That(result.Accepted, Is.True);
        }

        private CommandResult Process(
            MatchState state,
            string actionId,
            MatchCommand command)
        {
            return processor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }
    }

    internal sealed class WhenAttackingProbeRule : EvaRedCardRule
    {
        internal const string ProbeCardId = "TEST/WHEN-ATTACKING";
        internal const string ProbeRuleId = "test-when-attacking";
        private const string CompletedModifierId =
            "test-when-attacking-completed";

        private readonly bool removeAttacker;
        private readonly bool grantDamage;
        private readonly string sidelineCardId;

        internal WhenAttackingProbeRule(
            bool removeAttacker = false,
            bool grantDamage = false,
            string sidelineCardId = null)
            : base(ProbeCardId)
        {
            this.removeAttacker = removeAttacker;
            this.grantDamage = grantDamage;
            this.sidelineCardId = sidelineCardId;
        }

        internal override RuleResult OnWhenAttacking(
            MatchState state,
            CardState attacker)
        {
            if (removeAttacker)
            {
                UAAttackEngine.Sideline(state, attacker);
                return RuleResult.Accept();
            }

            if (attacker.Modifiers.Any(modifier =>
                modifier.Id == CompletedModifierId))
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(
                state,
                new EffectChoiceRequest(
                    ProbeRuleId,
                    attacker.TopInstanceId,
                    attacker.Controller,
                    EffectChoiceStepDefinition.ChooseOption(
                        "resolve",
                        false,
                        new[] { "continue" })));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == ProbeRuleId;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            CardState attacker = EvaRuleCards.FindAny(
                state, resolution.SourceInstanceId);
            if (attacker == null)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            if (!string.IsNullOrEmpty(sidelineCardId))
            {
                CardState target = state.Players
                    .SelectMany(player => player.FrontLine)
                    .FirstOrDefault(card => string.Equals(
                        card.TopDefinition.CardId,
                        sidelineCardId,
                        StringComparison.Ordinal));
                if (target == null)
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                SidelineWithOwningRegistry(state, target);
            }

            attacker.Modifiers.Add(new CardModifierState(
                CompletedModifierId,
                0,
                EnergyRequirement.None,
                grantDamage ? new[] { Keyword.Damage } : Array.Empty<Keyword>(),
                EffectExpiry.EndOfTurn));
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }

    internal sealed class DeferredSidelinedProbeRule : EvaRedCardRule
    {
        internal const string ProbeCardId = "TEST/DEFERRED-SIDELINED";
        internal const string ProbeRuleId = "test-deferred-sidelined";

        internal DeferredSidelinedProbeRule() : base(ProbeCardId)
        {
        }

        internal int InvocationCount { get; private set; }

        internal override bool DeferWhenNestedSidelined => true;

        internal override void OnSidelined(
            MatchState state,
            CardState source)
        {
            InvocationCount++;
            EvaRuleCards.OpenChoice(
                state,
                new EffectChoiceRequest(
                    ProbeRuleId,
                    source.TopInstanceId,
                    source.Controller,
                    EffectChoiceStepDefinition.ChooseOption(
                        "resolve",
                        false,
                        new[] { "continue" })));
        }
    }

    internal sealed class OwningRegistrySidelinedProbeRule : EvaRedCardRule
    {
        internal const string ProbeCardId = "TEST/OWNING-REGISTRY-SIDELINED";

        internal OwningRegistrySidelinedProbeRule() : base(ProbeCardId)
        {
        }

        internal int InvocationCount { get; private set; }

        internal override void OnSidelined(
            MatchState state,
            CardState source)
        {
            InvocationCount++;
        }
    }
}
