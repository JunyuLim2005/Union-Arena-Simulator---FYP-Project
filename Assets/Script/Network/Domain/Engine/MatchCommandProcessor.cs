using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class MatchCommandProcessor
    {
        private static readonly UAPlayEngine PlayEngine = new UAPlayEngine();
        private static readonly EffectSessionEngine EffectEngine =
            new EffectSessionEngine();
        private readonly UAAttackEngine attackEngine;
        private readonly UAAttackEndEngine attackEndEngine;
        private readonly EvaRedRuleRegistry rules;

        public MatchCommandProcessor()
            : this(EvaRedRuleRegistry.Shared)
        {
        }

        internal MatchCommandProcessor(EvaRedRuleRegistry rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(
                nameof(rules));
            attackEngine = new UAAttackEngine(rules);
            attackEndEngine = new UAAttackEndEngine(rules);
        }

        public CommandResult Process(
            MatchState state,
            PlayerId authenticatedPlayer,
            MatchCommandEnvelope command)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (command == null)
            {
                return CommandResult.Reject(RejectReason.InvalidCommand);
            }

            if (!string.Equals(
                    state.MatchId,
                    command.MatchId,
                    StringComparison.Ordinal))
            {
                return CommandResult.Reject(RejectReason.MatchMismatch);
            }

            if (state.ProcessedActionIds.Contains(
                    command.ActionId,
                    StringComparer.Ordinal))
            {
                return CommandResult.Reject(RejectReason.DuplicateAction);
            }

            // Both seats may submit against the same snapshot. Only an unlocked
            // choice in the current RPS round may bypass a stale revision.
            bool concurrentOpeningChoice = command.Command is SubmitRpsChoiceCommand rps &&
                state.OpeningDuel?.Phase == OpeningDuelPhase.Choosing &&
                rps.Round == state.OpeningDuel.Round &&
                !state.OpeningDuel.Choice(authenticatedPlayer).HasValue;
            if (command.ExpectedRevision < state.Revision && !concurrentOpeningChoice)
            {
                return CommandResult.Reject(RejectReason.StaleRevision);
            }

            if (command.ExpectedRevision > state.Revision)
            {
                return CommandResult.Reject(RejectReason.FutureRevision);
            }

            bool openingCommand = command.Command is SubmitRpsChoiceCommand || command.Command is ChooseTurnOrderCommand;
            if (!openingCommand && state.OpeningDuel?.IsActive == true)
                return CommandResult.Reject(RejectReason.WrongPhase);
            if (!openingCommand && authenticatedPlayer != ExpectedPlayer(state))
            {
                return CommandResult.Reject(RejectReason.WrongPlayer);
            }

            if (!SessionMatches(state, command.Command))
            {
                return CommandResult.Reject(
                    RejectReason.EffectSessionMismatch);
            }

            if (!DecisionMatches(state, command.Command))
            {
                return CommandResult.Reject(RejectReason.DecisionMismatch);
            }

            MatchState working = state.DeepClone();
            DispatchResult dispatch;
            try
            {
                dispatch = Dispatch(
                    working,
                    authenticatedPlayer,
                    command.Command);
                if (dispatch.Accepted)
                {
                    attackEngine.ResolvePostAttackEffectsIfReady(working);
                }
            }
            catch (Exception)
            {
                return CommandResult.Reject(RejectReason.RuleError);
            }

            if (!dispatch.Accepted)
            {
                return CommandResult.Reject(dispatch.Reason);
            }

            IReadOnlyList<MatchEvent> events;
            try
            {
                working.RecordProcessedAction(command.ActionId);
                long nextRevision = checked(state.Revision + 1);
                working.StampPublicRevealsFrom(
                    state.PublicCardReveals.Count,
                    nextRevision);
                working.Revision = nextRevision;
                MatchStateInvariantValidator.AssertValid(working);
                events = CreateEvents(
                    state,
                    working,
                    command.Command);
            }
            catch (Exception)
            {
                return CommandResult.Reject(RejectReason.InvalidState);
            }

            state.CommitFrom(working);
            return CommandResult.Accept(events);
        }

        private static PlayerId ExpectedPlayer(MatchState state)
        {
            if (state.PendingEffectSession != null)
            {
                return state.PendingEffectSession.Owner;
            }

            if (state.PendingDecision != null)
            {
                return state.PendingDecision.Player;
            }

            if (state.PendingAttack != null &&
                (state.AttackStep == AttackStep.AwaitingBlock ||
                 state.AttackStep == AttackStep.AwaitingBlockDecision ||
                 state.AttackStep == AttackStep.SelectingBlocker))
            {
                return state.PendingAttack.DefendingPlayer;
            }

            return state.ActivePlayer;
        }

        private static bool SessionMatches(
            MatchState state,
            MatchCommand command)
        {
            string expected = state.PendingEffectSession?.Id;
            return string.Equals(
                expected,
                command.EffectSessionId,
                StringComparison.Ordinal);
        }

        private static bool DecisionMatches(
            MatchState state,
            MatchCommand command)
        {
            DecisionKind? expected = command.PendingDecisionKind;
            if (!expected.HasValue)
            {
                return true;
            }

            return state.PendingDecision != null &&
                state.PendingDecision.Kind == expected.Value;
        }

        private DispatchResult Dispatch(
            MatchState state,
            PlayerId actor,
            MatchCommand command)
        {
            if (command is SubmitRpsChoiceCommand rps)
            {
                SetupResult result = OpeningDuelEngine.Submit(state, actor, rps.Round, rps.Choice);
                return DispatchResult.From(result.Accepted, result.Reason);
            }
            if (command is ChooseTurnOrderCommand order)
            {
                SetupResult result = OpeningDuelEngine.ChooseTurnOrder(state, actor, order.GoFirst);
                return DispatchResult.From(result.Accepted, result.Reason);
            }
            if (command is AdvancePhaseCommand)
            {
                PhaseAdvanceResult result = UAPhaseEngine.Advance(
                    state,
                    actor);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is SelectPhaseCommand selectPhase)
            {
                PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
                    state, actor, selectPhase.TargetPhase);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is DecideMulliganCommand mulligan)
            {
                SetupResult result = MatchSetupEngine.DecideMulligan(
                    state,
                    actor,
                    mulligan.Redraw);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is DecideExtraDrawCommand extraDraw)
            {
                PhaseAdvanceResult result = UAPhaseEngine.DecideExtraDraw(
                    state,
                    actor,
                    extraDraw.Draw);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ResolveHandLimitCommand handLimit)
            {
                if (!TryResolveCandidateTokens(
                        state,
                        handLimit.CandidateTokens,
                        out string[] selectedInstanceIds))
                {
                    return DispatchResult.Reject(
                        RejectReason.InvalidSelection);
                }

                PhaseAdvanceResult result = UAPhaseEngine.ResolveHandLimit(
                    state,
                    actor,
                    handLimit.EffectSessionId,
                    selectedInstanceIds);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is PlayCharacterCommand character)
            {
                RuleResult result = PlayEngine.TryPlayCharacter(
                    state,
                    actor,
                    character.HandInstanceId,
                    character.TargetZone,
                    character.ReplacementInstanceId,
                    character.TargetSlot);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is PlayFieldCommand field)
            {
                RuleResult result = PlayEngine.TryPlayField(
                    state,
                    actor,
                    field.HandInstanceId,
                    field.TargetZone,
                    field.ReplacementInstanceId,
                    field.TargetSlot);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is PlayEventCommand playEvent)
            {
                RuleResult result = PlayEngine.TryPlayEvent(
                    state,
                    actor,
                    playEvent.HandInstanceId,
                    playEvent.TargetSlot);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is RaidCommand raid)
            {
                RuleResult result = PlayEngine.TryRaid(
                    state,
                    actor,
                    raid.HandInstanceId,
                    raid.TargetTopInstanceId,
                    raid.ReplacementFrontInstanceId);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is MoveCardsCommand move)
            {
                RuleResult result = PlayEngine.TryMove(
                    state,
                    actor,
                    move.Moves,
                    move.ReplacementInstanceIds);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is DeclareAttackCommand attack)
            {
                RuleResult result = attackEngine.DeclareAttack(
                    state,
                    actor,
                    attack.AttackerInstanceId);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is DeclareBlockCommand block)
            {
                RuleResult result = attackEngine.DeclareBlock(
                    state,
                    actor,
                    block.BlockerInstanceId);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is PassBlockCommand)
            {
                RuleResult result = attackEngine.PassBlock(state, actor);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is BeginBlockSelectionCommand)
            {
                RuleResult result = attackEngine.BeginBlockSelection(
                    state, actor);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is SelectLifeCardsCommand selectLife)
            {
                if (!TryResolveCandidateTokens(
                        state,
                        selectLife.CandidateTokens,
                        out string[] selectedInstanceIds))
                {
                    return DispatchResult.Reject(
                        RejectReason.InvalidSelection);
                }

                RuleResult result = attackEngine.SelectLifeCards(
                    state,
                    actor,
                    selectLife.EffectSessionId,
                    selectedInstanceIds);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is OrderLifeTriggersCommand orderTriggers)
            {
                if (!TryResolveCandidateTokens(
                        state,
                        orderTriggers.OrderedCandidateTokens,
                        out string[] orderedInstanceIds))
                {
                    return DispatchResult.Reject(
                        RejectReason.InvalidSelection);
                }

                RuleResult result = UATriggerEngine.OrderLifeTriggers(
                    state,
                    actor,
                    orderTriggers.EffectSessionId,
                    orderedInstanceIds);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ResolveTriggerTargetCommand triggerTarget)
            {
                if (!TryResolveCandidateTokens(
                        state,
                        new[] { triggerTarget.TargetToken },
                        out string[] targetInstanceIds))
                {
                    return DispatchResult.Reject(
                        RejectReason.InvalidSelection);
                }

                RuleResult result = UATriggerEngine.ResolveTriggerTarget(
                    state,
                    actor,
                    triggerTarget.EffectSessionId,
                    targetInstanceIds[0]);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ResolveRaidTriggerCommand raidTrigger)
            {
                if (!TryResolveCandidateTokens(
                        state,
                        new[] { raidTrigger.CandidateToken },
                        out string[] choiceTokens))
                {
                    return DispatchResult.Reject(
                        RejectReason.InvalidSelection);
                }

                RuleResult result = UATriggerEngine.ResolveRaidTrigger(
                    state,
                    actor,
                    raidTrigger.EffectSessionId,
                    choiceTokens[0]);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ActivateMainCommand activateMain)
            {
                RuleResult result = rules.ActivateMain(
                    state, actor, activateMain.SourceInstanceId);
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ChooseOptionCommand chooseOption)
            {
                RuleResult result = EffectEngine.ChooseOption(
                    state,
                    actor,
                    chooseOption.EffectSessionId,
                    chooseOption.OptionToken);
                if (result.Accepted)
                {
                    result = ResolveCompletedEffect(state);
                }
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is ChooseCardsCommand chooseCards)
            {
                RuleResult result = EffectEngine.ChooseCards(
                    state,
                    actor,
                    chooseCards.EffectSessionId,
                    chooseCards.CandidateTokens);
                if (result.Accepted)
                {
                    result = ResolveCompletedEffect(state);
                }
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is OrderCardsCommand orderCards)
            {
                RuleResult result = EffectEngine.OrderCards(
                    state,
                    actor,
                    orderCards.EffectSessionId,
                    orderCards.CandidateTokens);
                if (result.Accepted)
                {
                    result = ResolveCompletedEffect(state);
                }
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            if (command is CancelOptionalChoiceCommand cancelChoice)
            {
                RuleResult result = EffectEngine.CancelOptionalChoice(
                    state,
                    actor,
                    cancelChoice.EffectSessionId);
                if (result.Accepted)
                {
                    result = ResolveCompletedEffect(state);
                }
                return DispatchResult.From(result.Accepted, result.Reason);
            }

            return DispatchResult.Reject(RejectReason.InvalidCommand);
        }

        private RuleResult ResolveCompletedEffect(MatchState state)
        {
            if (PlayEngine.TryResolveRaidPosition(state, out RuleResult raidPosition))
            {
                return raidPosition;
            }
            if (attackEndEngine.TryResolveSystemSession(
                state, out RuleResult system))
            {
                return system;
            }

            if (UATriggerEngine.TryResolveCompletedSession(
                state, out RuleResult triggerResult))
            {
                return triggerResult;
            }

            RuleResult result = rules.ResolveCompletedEffect(state);
            if (!result.Accepted || state.CompletedEffectSession != null ||
                state.PendingEffectSession != null)
            {
                return result;
            }

            if (state.PendingAttackEndQueue != null)
            {
                return attackEndEngine.Resume(state);
            }
            if (state.PendingTriggerCheck != null)
            {
                return UATriggerEngine.ResumeAfterNestedEffect(state);
            }
            return attackEngine.AdvancePendingAttack(state);
        }

        private static bool TryResolveCandidateTokens(
            MatchState state,
            IEnumerable<string> candidateTokens,
            out string[] candidateValues)
        {
            candidateValues = Array.Empty<string>();
            EffectSessionState session = state.PendingEffectSession;
            return session != null && candidateTokens != null &&
                session.TryResolveTokens(candidateTokens, out candidateValues);
        }

        private static IReadOnlyList<MatchEvent> CreateEvents(
            MatchState before,
            MatchState after,
            MatchCommand command)
        {
            var events = new List<MatchEvent>
            {
                new MatchEvent(
                    after.Revision,
                    0,
                    MatchEventType.CommandApplied,
                    command.CommandType.ToString())
            };

            MatchEventType eventType = MatchEventType.CommandApplied;
            string payload = string.Empty;
            bool hasSpecificEvent = true;
            if (command is AdvancePhaseCommand || command is SelectPhaseCommand)
            {
                eventType = MatchEventType.PhaseAdvanced;
                payload = $"{before.Phase}>{after.Phase}";
            }
            else if (command is DecideMulliganCommand mulligan)
            {
                eventType = MatchEventType.MulliganDecided;
                payload = mulligan.Redraw ? "redraw=1" : "redraw=0";
            }
            else if (command is DecideExtraDrawCommand extraDraw)
            {
                eventType = MatchEventType.ExtraDrawDecided;
                payload = extraDraw.Draw ? "draw=1" : "draw=0";
            }
            else if (command is ResolveHandLimitCommand handLimit)
            {
                eventType = MatchEventType.HandLimitResolved;
                payload = handLimit.EffectSessionId + ":count=" +
                    handLimit.CandidateTokens.Count.ToString(
                        CultureInfo.InvariantCulture);
            }
            else if (command is PlayCharacterCommand)
            {
                eventType = MatchEventType.CardPlayed;
                payload = "character";
            }
            else if (command is PlayFieldCommand)
            {
                eventType = MatchEventType.CardPlayed;
                payload = "field";
            }
            else if (command is PlayEventCommand playedEvent)
            {
                eventType = MatchEventType.CardPlayed;
                CardState source = before.Players.SelectMany(player => player.Hand)
                    .Single(card => card.TopInstanceId == playedEvent.HandInstanceId);
                payload = PublicCardPresentationPayload.Encode(source.Controller.Value,
                    source.TopDefinition.CardId);
            }
            else if (command is RaidCommand)
            {
                eventType = MatchEventType.RaidPerformed;
                payload = "raid";
            }
            else if (command is MoveCardsCommand move)
            {
                eventType = MatchEventType.CardsMoved;
                payload = "count=" + move.Moves.Count.ToString(
                    CultureInfo.InvariantCulture);
            }
            else if (command is DeclareAttackCommand)
            {
                eventType = MatchEventType.AttackDeclared;
                payload = "attack";
            }
            else if (command is DeclareBlockCommand block)
            {
                eventType = MatchEventType.BlockDeclared;
                payload = block.BlockerInstanceId;
            }
            else if (command is PassBlockCommand)
            {
                eventType = MatchEventType.BlockPassed;
                payload = string.Empty;
            }
            else if (command is BeginBlockSelectionCommand ||
                command is SubmitRpsChoiceCommand || command is ChooseTurnOrderCommand)
            {
                hasSpecificEvent = false;
            }
            else if (command is SelectLifeCardsCommand selectLife)
            {
                eventType = MatchEventType.LifeCardsSelected;
                payload = selectLife.EffectSessionId + ":count=" +
                    selectLife.CandidateTokens.Count.ToString(
                        CultureInfo.InvariantCulture);
            }
            else if (command is OrderLifeTriggersCommand orderTriggers)
            {
                eventType = MatchEventType.LifeTriggersOrdered;
                payload = orderTriggers.EffectSessionId + ":count=" +
                    orderTriggers.OrderedCandidateTokens.Count.ToString(
                        CultureInfo.InvariantCulture);
            }
            else if (command is ResolveTriggerTargetCommand triggerTarget)
            {
                eventType = MatchEventType.TriggerChoiceResolved;
                payload = triggerTarget.EffectSessionId;
            }
            else if (command is ResolveRaidTriggerCommand raidTrigger)
            {
                eventType = MatchEventType.TriggerChoiceResolved;
                payload = raidTrigger.EffectSessionId;
            }
            else if (command is ActivateMainCommand)
            {
                eventType = MatchEventType.AbilityActivated;
                payload = "activate-main";
            }
            else if (command is ChooseOptionCommand chooseOption)
            {
                eventType = MatchEventType.EffectChoiceResolved;
                payload = chooseOption.EffectSessionId;
            }
            else if (command is ChooseCardsCommand chooseCards)
            {
                eventType = MatchEventType.EffectChoiceResolved;
                payload = chooseCards.EffectSessionId;
            }
            else if (command is OrderCardsCommand orderCards)
            {
                eventType = MatchEventType.EffectChoiceResolved;
                payload = orderCards.EffectSessionId;
            }
            else if (command is CancelOptionalChoiceCommand cancelChoice)
            {
                eventType = MatchEventType.EffectChoiceResolved;
                payload = cancelChoice.EffectSessionId;
            }
            else
            {
                throw new InvalidOperationException(
                    "An accepted command must have a known event type.");
            }

            if (hasSpecificEvent)
            {
                events.Add(new MatchEvent(
                    after.Revision,
                    1,
                    eventType,
                    payload));
            }
            EffectSessionState triggerSession = before.PendingEffectSession;
            string activatedInstanceId = null;
            if (command is ChooseOptionCommand &&
                triggerSession?.RuleId == UATriggerEngine.LifeTriggerActivationRuleId)
                activatedInstanceId = triggerSession.SourceInstanceId;
            else if (command is OrderLifeTriggersCommand legacyTrigger &&
                triggerSession?.Kind == EffectSessionKind.LifeTriggerOrder &&
                triggerSession.TryResolveTokens(legacyTrigger.OrderedCandidateTokens, out string[] activatedIds) &&
                activatedIds.Length == 1)
                activatedInstanceId = activatedIds[0];
            if (activatedInstanceId != null)
            {
                CardState activated = before.Player(triggerSession.Owner).RevealedLife.Single(card =>
                    card.TopInstanceId == activatedInstanceId);
                if (activated.TopDefinition.Trigger != TriggerKind.None)
                    events.Add(new MatchEvent(after.Revision, events.Count, MatchEventType.TriggerActivated,
                        PublicCardPresentationPayload.Encode(triggerSession.Owner.Value, activated.TopDefinition.CardId)));
            }
            foreach (PublicCardRevealState reveal in after.PublicCardReveals
                .Skip(before.PublicCardReveals.Count))
            {
                events.Add(new MatchEvent(
                    after.Revision,
                    events.Count,
                    MatchEventType.CardsRevealed,
                    "owner=" + reveal.Owner.Value.ToString(
                        CultureInfo.InvariantCulture) + ";audience=" +
                    reveal.Audience + ";lifetime=" + reveal.Lifetime +
                    ";cards=" +
                    string.Join(",", reveal.DefinitionIds)));
            }

            foreach (IGrouping<int, UAReturnToDeckEventItem> ownerItems in
                BuildReturnToDeckItems(before, after, command)
                    .GroupBy(item => item.OwnerSeat)
                    .OrderBy(group => group.Key))
            {
                events.Add(new MatchEvent(
                    after.Revision,
                    events.Count,
                    MatchEventType.CardsReturnedToDeck,
                    UAReturnToDeckEventCodec.Encode(ownerItems)));
            }

            if (before.Outcome == MatchOutcome.InProgress &&
                after.Outcome != MatchOutcome.InProgress)
            {
                events.Add(new MatchEvent(
                    after.Revision,
                    events.Count,
                    MatchEventType.MatchEnded,
                    after.WinnerPlayer.HasValue
                        ? $"winner={after.WinnerPlayer.Value.Value}"
                        : "winner=draw"));
            }

            return events;
        }

        private static IReadOnlyList<UAReturnToDeckEventItem>
            BuildReturnToDeckItems(
                MatchState before,
                MatchState after,
                MatchCommand command)
        {
            var items = new List<UAReturnToDeckEventItem>();
            AddOrderedSelectionItems(before, command, items);
            return items;
        }

        private static void AddOrderedSelectionItems(
            MatchState before,
            MatchCommand command,
            ICollection<UAReturnToDeckEventItem> items)
        {
            if (!(command is OrderCardsCommand order) ||
                before.PendingEffectSession == null ||
                !string.Equals(before.PendingEffectSession.Id,
                    order.EffectSessionId, StringComparison.Ordinal))
            {
                return;
            }

            EffectSessionState session = before.PendingEffectSession;
            UAReturnToDeckDestination destination;
            if (string.Equals(session.StepId, "top", StringComparison.Ordinal))
            {
                destination = UAReturnToDeckDestination.Top;
            }
            else if (string.Equals(session.StepId, "bottom", StringComparison.Ordinal))
            {
                destination = UAReturnToDeckDestination.Bottom;
            }
            else
            {
                return;
            }

            if (session.CandidateTokens.Count !=
                session.CandidateInstanceIds.Count)
            {
                return;
            }

            var candidates = session.CandidateTokens
                .Select((token, index) => new
                {
                    token,
                    index,
                    instanceId = session.CandidateInstanceIds[index]
                })
                .ToDictionary(pair => pair.token, StringComparer.Ordinal);
            var describedInstances = new HashSet<string>(StringComparer.Ordinal);
            var orderedItems = new List<UAReturnToDeckEventItem>();
            for (int finalOrder = 0;
                 finalOrder < order.CandidateTokens.Count;
                 finalOrder++)
            {
                if (!candidates.TryGetValue(
                        order.CandidateTokens[finalOrder], out var candidate) ||
                    !describedInstances.Add(candidate.instanceId))
                {
                    return;
                }
                orderedItems.Add(new UAReturnToDeckEventItem(
                    session.Owner.Value,
                    UAReturnToDeckSourceKind.EffectSelection,
                    candidate.index,
                    destination,
                    finalOrder));
            }

            foreach (UAReturnToDeckEventItem item in orderedItems)
            {
                items.Add(item);
            }
        }

        private sealed class DispatchResult
        {
            private DispatchResult(bool accepted, RejectReason reason)
            {
                Accepted = accepted;
                Reason = reason;
            }

            public bool Accepted { get; }

            public RejectReason Reason { get; }

            public static DispatchResult From(
                bool accepted,
                RejectReason reason)
            {
                return accepted
                    ? new DispatchResult(true, RejectReason.None)
                    : Reject(reason);
            }

            public static DispatchResult Reject(RejectReason reason)
            {
                return new DispatchResult(false, reason);
            }
        }
    }

    internal static class MatchStateInvariantValidator
    {
        public static void AssertValid(MatchState state)
        {
            if (state.OpeningDuel?.IsActive == true &&
                (state.PendingDecision != null || state.PendingEffectSession != null ||
                 state.PendingAttack != null || state.Phase != UAPhase.Start ||
                 state.Players.Any(player => player.Hand.Count != 0 || player.Life.Count != 0 || player.TurnsStarted != 0)))
                throw new InvalidOperationException("Opening duel must precede dealing and gameplay.");
            if (state.Revision < 0 || state.SessionSequence < 0 ||
                state.TurnNumber < 1)
            {
                throw new InvalidOperationException(
                    "Match counters cannot be negative or zero.");
            }

            if (!Enum.IsDefined(typeof(UAPhase), state.Phase) ||
                !Enum.IsDefined(typeof(AttackStep), state.AttackStep) ||
                !Enum.IsDefined(typeof(MatchOutcome), state.Outcome))
            {
                throw new InvalidOperationException(
                    "Match state contains an undefined enum value.");
            }

            if (state.PendingDecision != null &&
                state.PendingEffectSession != null)
            {
                throw new InvalidOperationException(
                    "Only one player input gate may be pending.");
            }

            if (state.PendingEffectSession != null &&
                (!Enum.IsDefined(
                    typeof(EffectSessionKind),
                    state.PendingEffectSession.Kind) ||
                 !Enum.IsDefined(
                    typeof(EffectChoiceKind),
                    state.PendingEffectSession.ChoiceKind) ||
                 state.SessionSequence <= 0 ||
                 !state.PendingEffectSession.Id.EndsWith(
                     ":s" + state.SessionSequence.ToString(
                         CultureInfo.InvariantCulture),
                     StringComparison.Ordinal) ||
                 state.PendingEffectSession.CandidateInstanceIds.Any(
                     string.IsNullOrWhiteSpace) ||
                 state.PendingEffectSession.CandidateInstanceIds
                     .Distinct(StringComparer.Ordinal).Count() !=
                 state.PendingEffectSession.CandidateInstanceIds.Count ||
                 state.PendingEffectSession.DisplayInstanceIds.Any(
                     string.IsNullOrWhiteSpace) ||
                 state.PendingEffectSession.DisplayInstanceIds
                     .Distinct(StringComparer.Ordinal).Count() !=
                    state.PendingEffectSession.DisplayInstanceIds.Count ||
                 state.PendingEffectSession.CandidateInstanceIds.Any(id =>
                     !state.PendingEffectSession.DisplayInstanceIds.Contains(
                         id, StringComparer.Ordinal)) ||
                 state.PendingEffectSession.CandidateTokens.Any(
                     string.IsNullOrWhiteSpace) ||
                 state.PendingEffectSession.CandidateTokens
                     .Distinct(StringComparer.Ordinal).Count() !=
                 state.PendingEffectSession.CandidateTokens.Count ||
                 state.PendingEffectSession.MinimumSelections < 0 ||
                 state.PendingEffectSession.MaximumSelections <
                    state.PendingEffectSession.MinimumSelections ||
                 string.IsNullOrWhiteSpace(
                    state.PendingEffectSession.RuleId) ||
                 state.PendingEffectSession.Step < 0 ||
                 string.IsNullOrWhiteSpace(
                    state.PendingEffectSession.StepId) ||
                 (state.PendingEffectSession.DeadlineUtcTicks.HasValue &&
                    state.PendingEffectSession.DeadlineUtcTicks.Value <= 0) ||
                 (state.PendingEffectSession.ChoiceKind !=
                    EffectChoiceKind.Option &&
                    state.PendingEffectSession.CandidateTokens.Count !=
                    state.PendingEffectSession.CandidateInstanceIds.Count) ||
                 (state.PendingEffectSession.ChoiceKind ==
                    EffectChoiceKind.Option &&
                    (state.PendingEffectSession.CandidateInstanceIds.Count !=
                        0 ||
                     state.PendingEffectSession.DisplayInstanceIds.Count !=
                        0))))
            {
                throw new InvalidOperationException(
                    "Effect sessions must be canonical.");
            }

            if (state.CompletedEffectSession != null &&
                (string.IsNullOrWhiteSpace(
                    state.CompletedEffectSession.SessionId) ||
                 string.IsNullOrWhiteSpace(
                    state.CompletedEffectSession.RuleId) ||
                 state.CompletedEffectSession.Selections.Any(pair =>
                    string.IsNullOrWhiteSpace(pair.Key) ||
                    pair.Value == null ||
                    pair.Value.Any(string.IsNullOrWhiteSpace) ||
                    pair.Value.Distinct(StringComparer.Ordinal).Count() !=
                        pair.Value.Count)))
            {
                throw new InvalidOperationException(
                    "Completed effect sessions must be canonical.");
            }

            if (state.DoubleBlockUsedInstanceIds.Any(
                    string.IsNullOrWhiteSpace) ||
                state.DoubleBlockUsedInstanceIds
                    .Distinct(StringComparer.Ordinal).Count() !=
                state.DoubleBlockUsedInstanceIds.Count)
            {
                throw new InvalidOperationException(
                    "Double Block usage ids must be unique.");
            }

            if (state.PendingSidelinedEffectInstanceIds.Any(
                    string.IsNullOrWhiteSpace) ||
                state.PendingSidelinedEffectInstanceIds
                    .Distinct(StringComparer.Ordinal).Count() !=
                state.PendingSidelinedEffectInstanceIds.Count)
            {
                throw new InvalidOperationException(
                    "Queued sidelined effect ids must be unique.");
            }
            AttackEndQueueState attackEndQueue =
                state.PendingAttackEndQueue;
            if (attackEndQueue != null && !attackEndQueue.IsValidFor(state))
            {
                throw new InvalidOperationException(
                    "The attack-end queue must bind to its ended attack.");
            }

            bool pendingSystemAttackEnd =
                state.PendingEffectSession != null &&
                IsAttackEndSystemRule(state.PendingEffectSession.RuleId);
            bool completedSystemAttackEnd =
                state.CompletedEffectSession != null &&
                IsAttackEndSystemRule(state.CompletedEffectSession.RuleId);
            if ((pendingSystemAttackEnd || completedSystemAttackEnd) &&
                attackEndQueue == null)
            {
                throw new InvalidOperationException(
                    "Attack-end system sessions require their queue.");
            }

            if (state.PublicCardReveals.Any(reveal =>
                    reveal == null ||
                    reveal.InstanceIds.Count == 0 ||
                    reveal.InstanceIds.Count != reveal.DefinitionIds.Count ||
                    reveal.IdentityTokens.Count != reveal.DefinitionIds.Count ||
                    reveal.RevocationRevisions.Count !=
                        reveal.DefinitionIds.Count ||
                    reveal.InstanceIds.Any(string.IsNullOrWhiteSpace) ||
                    reveal.IdentityTokens.Any(string.IsNullOrWhiteSpace) ||
                    reveal.InstanceIds.Distinct(StringComparer.Ordinal).Count() !=
                        reveal.InstanceIds.Count ||
                    reveal.IdentityTokens.Distinct(StringComparer.Ordinal).Count() !=
                        reveal.IdentityTokens.Count ||
                    reveal.DefinitionIds.Count == 0 ||
                    reveal.DefinitionIds.Any(string.IsNullOrWhiteSpace) ||
                    !Enum.IsDefined(typeof(RevealAudience), reveal.Audience) ||
                    !Enum.IsDefined(typeof(RevealLifetime), reveal.Lifetime) ||
                    reveal.Revision < 0 ||
                    reveal.Revision > state.Revision ||
                    reveal.RevocationRevisions.Any(value =>
                        value.HasValue &&
                        (value.Value <= reveal.Revision ||
                         value.Value > state.Revision)) ||
                    reveal.IdentityTokens.Select((token, index) => new
                    {
                        Token = token,
                        InstanceId = reveal.InstanceIds[index],
                        DefinitionId = reveal.DefinitionIds[index]
                    }).Any(item =>
                        ContainsRawIdentity(
                            item.Token, item.InstanceId) ||
                        ContainsRawIdentity(
                            item.Token, item.DefinitionId))))
            {
                throw new InvalidOperationException(
                    "Public card reveals must be scoped and opaque.");
            }

            if (state.TimedEffects.Any(effect =>
                    effect == null ||
                    string.IsNullOrWhiteSpace(effect.Id) ||
                    !Enum.IsDefined(typeof(EffectExpiry), effect.Expiry)) ||
                state.TimedEffects.Select(effect => effect.Id)
                    .Distinct(StringComparer.Ordinal).Count() !=
                state.TimedEffects.Count)
            {
                throw new InvalidOperationException(
                    "Timed rule effects must be defined and uniquely identified.");
            }

            if (state.RandomDrawBounds.Any(bound => bound <= 0))
            {
                throw new InvalidOperationException(
                    "Random draw bounds must be positive.");
            }

            if (state.ProcessedActionIds.Any(string.IsNullOrWhiteSpace) ||
                state.ProcessedActionIds.Distinct(
                    StringComparer.Ordinal).Count() !=
                state.ProcessedActionIds.Count)
            {
                throw new InvalidOperationException(
                    "Processed action ids must be non-empty and unique.");
            }

            if (state.Players.Count != 2 ||
                state.Player(0).Id != new PlayerId(0) ||
                state.Player(1).Id != new PlayerId(1))
            {
                throw new InvalidOperationException(
                    "A match must contain seats zero and one.");
            }

            var instanceIds = new HashSet<string>(StringComparer.Ordinal);
            AssertPlayer(state.Player(0), instanceIds);
            AssertPlayer(state.Player(1), instanceIds);
            if (state.PendingSidelinedEffectInstanceIds.Any(id =>
                    !instanceIds.Contains(id)) ||
                (attackEndQueue != null &&
                 attackEndQueue.RemainingSources.Any(item =>
                    !instanceIds.Contains(item.SourceInstanceId))))
            {
                throw new InvalidOperationException(
                    "Queued card effects must reference physical cards.");
            }
            AssertCombat(state);
        }

        private static void AssertPlayer(
            PlayerMatchState player,
            ISet<string> instanceIds)
        {
            if (player.MaximumActionPoints < 0 ||
                player.AvailableActionPoints < 0 ||
                player.AvailableActionPoints > player.MaximumActionPoints ||
                player.TurnsStarted < 0)
            {
                throw new InvalidOperationException(
                    "Player counters are outside their valid range.");
            }

            AssertZone(player.Deck, CardZone.Deck, player.Id, instanceIds);
            AssertZone(player.Hand, CardZone.Hand, player.Id, instanceIds);
            AssertZone(player.Life, CardZone.Life, player.Id, instanceIds);
            AssertZone(
                player.RevealedLife,
                CardZone.RevealedLife,
                player.Id,
                instanceIds);
            AssertZone(player.FrontLine, CardZone.FrontLine,
                player.Id, instanceIds);
            AssertZone(player.EnergyLine, CardZone.EnergyLine,
                player.Id, instanceIds);
            AssertZone(player.Outside, CardZone.Outside,
                player.Id, instanceIds);
            AssertZone(player.Removed, CardZone.Removed,
                player.Id, instanceIds);

            AssertLine(player.FrontLine, CardZone.FrontLine);
            AssertLine(player.EnergyLine, CardZone.EnergyLine);
        }

        private static void AssertCombat(MatchState state)
        {
            PendingAttackState attack = state.PendingAttack;
            TriggerCheckState trigger = state.PendingTriggerCheck;
            if (attack == null)
            {
                if (state.AttackStep != AttackStep.None || trigger != null ||
                    state.PendingAttackEndQueue != null)
                {
                    throw new InvalidOperationException(
                        "Attack substeps require pending attack state.");
                }

                return;
            }

            if (state.Phase != UAPhase.Attack ||
                attack.AttackingPlayer == attack.DefendingPlayer ||
                state.OpponentOf(attack.AttackingPlayer) !=
                    attack.DefendingPlayer ||
                string.IsNullOrWhiteSpace(attack.AttackerInstanceId) ||
                attack.DamageAmount < 0 ||
                attack.DirectHitTargetCount < 0 ||
                attack.EffectiveImpactTargetCount < 0 ||
                attack.ReservedLifeInstanceIds.Any(
                    string.IsNullOrWhiteSpace) ||
                attack.ReservedLifeInstanceIds
                    .Distinct(StringComparer.Ordinal).Count() !=
                    attack.ReservedLifeInstanceIds.Count ||
                attack.ReservedLifeInstanceIds.Any(id =>
                    !state.Player(attack.DefendingPlayer).Life.Any(card =>
                        string.Equals(card.TopInstanceId, id,
                            StringComparison.Ordinal))) ||
                state.AttackStep == AttackStep.None)
            {
                throw new InvalidOperationException(
                    "Pending attack state is not canonical.");
            }
            if (trigger == null)
            {
                return;
            }

            PlayerMatchState damaged = state.Player(trigger.DamagedPlayer);
            bool currentTriggerIsRevealed =
                string.IsNullOrEmpty(trigger.CurrentTriggerInstanceId) ||
                damaged.RevealedLife.Any(card => string.Equals(
                    card.TopInstanceId,
                    trigger.CurrentTriggerInstanceId,
                    StringComparison.Ordinal));
            if (trigger.DamageSourcePlayer != attack.AttackingPlayer ||
                trigger.DamagedPlayer != attack.DefendingPlayer ||
                trigger.RevealedInstanceIds.Count == 0 ||
                trigger.RevealedInstanceIds.Any(string.IsNullOrWhiteSpace) ||
                trigger.RevealedInstanceIds
                    .Distinct(StringComparer.Ordinal).Count() !=
                    trigger.RevealedInstanceIds.Count ||
                trigger.OrderedTriggerInstanceIds.Any(id =>
                    !trigger.RevealedInstanceIds.Contains(
                        id,
                        StringComparer.Ordinal)) ||
                (!currentTriggerIsRevealed &&
                    !IsSuspendedRaidWhenPlayed(
                        state, damaged, trigger)) ||
                trigger.NextTriggerIndex < 0 ||
                trigger.NextTriggerIndex >
                    trigger.OrderedTriggerInstanceIds.Count)
            {
                throw new InvalidOperationException(
                    "Trigger Check state is not canonical.");
            }
        }

        private static bool IsSuspendedRaidWhenPlayed(
            MatchState state,
            PlayerMatchState damaged,
            TriggerCheckState trigger)
        {
            EffectSessionState session = state.PendingEffectSession;
            string currentId = trigger.CurrentTriggerInstanceId;
            return session != null && session.Kind == EffectSessionKind.Generic &&
                session.IsDeclarative && session.Owner == trigger.DamagedPlayer &&
                string.Equals(session.SourceInstanceId, currentId,
                    StringComparison.Ordinal) &&
                trigger.NextTriggerIndex <
                    trigger.OrderedTriggerInstanceIds.Count &&
                string.Equals(
                    trigger.OrderedTriggerInstanceIds[
                        trigger.NextTriggerIndex],
                    currentId,
                    StringComparison.Ordinal) &&
                damaged.FrontLine.Concat(damaged.EnergyLine).Any(card =>
                    card.RaidStack.Count == 2 &&
                    string.Equals(card.TopInstanceId, currentId,
                        StringComparison.Ordinal));
        }

        private static bool IsAttackEndSystemRule(string ruleId)
        {
            return string.Equals(
                    ruleId,
                    UAAttackEndEngine.SourceSelectionRuleId,
                    StringComparison.Ordinal) ||
                string.Equals(
                    ruleId,
                    UAAttackEndEngine.ActivationRuleId,
                    StringComparison.Ordinal);
        }

        private static void AssertZone(
            IEnumerable<CardState> cards,
            CardZone expectedZone,
            PlayerId containerPlayer,
            ISet<string> instanceIds)
        {
            foreach (CardState card in cards)
            {
                bool fieldZone = expectedZone == CardZone.FrontLine ||
                    expectedZone == CardZone.EnergyLine;
                bool hiddenZone = expectedZone == CardZone.Deck ||
                    expectedZone == CardZone.Hand ||
                    expectedZone == CardZone.Life;
                if (card == null || card.Zone != expectedZone ||
                    (fieldZone
                        ? card.Controller != containerPlayer
                        : card.Owner != containerPlayer) ||
                    card.RaidStack.Count < 1 ||
                    (hiddenZone
                        ? string.IsNullOrWhiteSpace(card.HiddenZoneToken)
                        : card.HiddenZoneToken != null))
                {
                    throw new InvalidOperationException(
                        "Card zones must agree with unique instances.");
                }

                foreach (CardLayerState layer in card.RaidStack)
                {
                    if (!instanceIds.Add(layer.InstanceId))
                    {
                        throw new InvalidOperationException(
                            "Card zones must agree with unique instances.");
                    }
                }

                foreach (CardLayerState layer in card.FaceDownCards)
                {
                    if (layer == null || layer.Definition == null ||
                        layer.Controller != card.Controller ||
                        string.IsNullOrWhiteSpace(layer.HiddenZoneToken) ||
                        !instanceIds.Add(layer.InstanceId))
                    {
                        throw new InvalidOperationException(
                            "Face-down attachments must be canonical and unique.");
                    }
                }

                if (card.RaidAbilitiesEnabled !=
                    (card.RaidStack.Count > 1) ||
                    card.RaidStack.Count > 2 ||
                    (card.FaceDownCards.Count > 0 &&
                     expectedZone != CardZone.FrontLine &&
                     expectedZone != CardZone.EnergyLine) ||
                    !Enum.IsDefined(typeof(CardOrientation), card.Orientation) ||
                    (expectedZone != CardZone.FrontLine &&
                     expectedZone != CardZone.EnergyLine &&
                        (card.Slot != -1 ||
                         card.RaidStack.Count != 1 ||
                         card.Modifiers.Count != 0)) ||
                    !ReferenceEquals(card.Definition,
                        card.RaidStack[0].Definition) ||
                    card.Owner != card.RaidStack[0].Owner ||
                    card.RaidStack.Any(layer =>
                        layer.Controller != card.Controller) ||
                    (card.RaidStack.Count > 1 &&
                        (card.RaidStack[0].Definition.CardType !=
                            CardType.Character ||
                         card.RaidStack[0].Definition.HasKeyword(Keyword.Raid) ||
                         card.RaidStack[0].Definition.RaidRequirement != null ||
                         card.TopDefinition.CardType != CardType.Character ||
                         card.TopDefinition.RaidRequirement == null ||
                         !card.TopDefinition.HasKeyword(Keyword.Raid))) ||
                    card.Modifiers.Any(modifier =>
                        string.IsNullOrWhiteSpace(modifier.Id) ||
                        !Enum.IsDefined(typeof(EffectExpiry), modifier.Expiry) ||
                        modifier.GrantedKeywords.Any(keyword =>
                            !Enum.IsDefined(typeof(Keyword), keyword))) ||
                    card.Modifiers.Select(modifier => modifier.Id)
                        .Distinct(StringComparer.Ordinal).Count() !=
                    card.Modifiers.Count)
                {
                    throw new InvalidOperationException(
                        "Raid stacks and modifiers must be canonical.");
                }
            }
        }

        private static bool ContainsRawIdentity(string token, string rawValue)
        {
            return string.Equals(token, rawValue, StringComparison.Ordinal) ||
                (rawValue.Length >= 8 &&
                 token.Contains(rawValue));
        }

        private static void AssertLine(
            IReadOnlyList<CardState> line,
            CardZone expectedZone)
        {
            if (line.Count > 4)
            {
                throw new InvalidOperationException(
                    "A UA line cannot contain more than four cards.");
            }

            var slots = new HashSet<int>();
            for (int index = 0; index < line.Count; index++)
            {
                if (line[index].Zone != expectedZone ||
                    line[index].Slot < 0 || line[index].Slot >= 4 ||
                    !slots.Add(line[index].Slot) ||
                    (index > 0 && line[index - 1].Slot >= line[index].Slot))
                {
                    throw new InvalidOperationException(
                        "Line slots must be unique, ordered, and match their zone.");
                }
            }
        }
    }
}
