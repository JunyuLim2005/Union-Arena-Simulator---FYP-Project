using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public static class UATriggerEngine
    {
        internal const string LifeCardChoiceRuleId = "system.life-card.choose";
        internal const string LifeCardSidelineRuleId =
            "system.life-card.confirm-sideline";
        internal const string LifeTriggerActivationRuleId =
            "system.life-trigger.confirm-activation";

        private const string PurplePlayRule =
            "system.trigger.color.purple";
        private const string GreenPlayRule =
            "system.trigger.color.green";
        private const string ReplaceFrontRule =
            "system.trigger.color.replace.front";
        private const string ReplaceEnergyRule =
            "system.trigger.color.replace.energy";

        public static void BeginTriggerCheck(MatchState state)
        {
            TriggerCheckState check = state?.PendingTriggerCheck ??
                throw new InvalidOperationException(
                    "A Trigger Check must exist before it begins.");
            PlayerMatchState defender = state.Player(check.DamagedPlayer);
            if (defender.RevealedLife.Count == 0)
            {
                CompleteTriggerCheck(state);
                return;
            }

            RuleResult opened = EvaRuleCards.OpenChoice(state,
                new EffectChoiceRequest(
                    LifeCardChoiceRuleId,
                    defender.RevealedLife[0].TopInstanceId,
                    check.DamagedPlayer,
                    EffectChoiceStepDefinition.ChooseCards(
                        "card", 1, 1, false,
                        EffectCandidateQuery.OwnerZone(CardZone.RevealedLife))));
            if (!opened.Accepted)
            {
                throw new InvalidOperationException(
                    "The next life card choice could not be opened.");
            }
        }

        internal static RuleResult OrderLifeTriggers(
            MatchState state,
            PlayerId actor,
            string sessionId,
            IReadOnlyList<string> orderedTriggerIds)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            TriggerCheckState check = state.PendingTriggerCheck;
            if (session == null ||
                session.Kind != EffectSessionKind.LifeTriggerOrder ||
                !string.Equals(session.Id, sessionId, StringComparison.Ordinal) ||
                check == null)
            {
                return RuleResult.Reject(RejectReason.EffectSessionMismatch);
            }

            if (actor != session.Owner || actor != check.DamagedPlayer)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (orderedTriggerIds == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            string[] ordered = orderedTriggerIds.ToArray();
            var candidates = new HashSet<string>(
                session.CandidateInstanceIds,
                StringComparer.Ordinal);
            if (ordered.Length > 1 ||
                ordered.Distinct(StringComparer.Ordinal).Count() !=
                    ordered.Length ||
                ordered.Any(id => !candidates.Contains(id)))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            state.PendingEffectSession = null;
            if (ordered.Length == 0)
            {
                CompleteTriggerCheck(state);
            }
            else
            {
                check.SetOrder(ordered);
                ResolveUntilInput(state);
            }

            return RuleResult.Accept();
        }

        internal static RuleResult ResolveTriggerTarget(
            MatchState state,
            PlayerId actor,
            string sessionId,
            string targetInstanceId)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            TriggerCheckState check = state.PendingTriggerCheck;
            if (session == null || check == null ||
                !string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            {
                return RuleResult.Reject(RejectReason.EffectSessionMismatch);
            }

            if (actor != session.Owner || actor != check.DamagedPlayer)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (!session.CandidateInstanceIds.Contains(
                    targetInstanceId,
                    StringComparer.Ordinal))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            CardState target;
            if (EvaRedRuleRegistry.Shared.TryGetCurrentTriggerRule(
                    state, out EvaRedCardRule evaRule) &&
                (evaRule.TriggerMode ==
                    EvaRedTriggerMode.ActiveFriendlyCharacter ||
                 evaRule.TriggerMode == EvaRedTriggerMode.ColorEnemyFront))
            {
                target = evaRule.TriggerCandidates(state)
                    .Where(card => EvaRedRuleRegistry.Shared
                        .CanBeSelectedByOpponentTrigger(
                            state, card, check.DamagedPlayer))
                    .FirstOrDefault(card => string.Equals(
                        card.TopInstanceId,
                        targetInstanceId,
                        StringComparison.Ordinal));
                if (target == null)
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                RuleResult evaResult = evaRule.ResolveTriggerTarget(
                    state, target, session.Id + ":eva");
                if (!evaResult.Accepted)
                {
                    return evaResult;
                }

                FinishCurrentTriggerCard(state);
                ResolveUntilInput(state);
                return RuleResult.Accept();
            }

            switch (session.Kind)
            {
                case EffectSessionKind.ActiveTriggerTarget:
                    target = FindFieldCard(
                        state.Player(check.DamagedPlayer),
                        targetInstanceId);
                    if (target == null)
                    {
                        return RuleResult.Reject(RejectReason.InvalidTarget);
                    }

                    UAActivationEngine.TryActivate(target);
                    target.Modifiers.Add(new CardModifierState(
                        session.Id + ":bp",
                        3000,
                        EnergyRequirement.None,
                        Array.Empty<Keyword>(),
                        EffectExpiry.EndOfTurn));
                    break;
                case EffectSessionKind.ColorTriggerTarget:
                case EffectSessionKind.SpecialTriggerTarget:
                    target = (session.Kind == EffectSessionKind.ColorTriggerTarget
                            ? ColorTargets(state)
                            : EnemyFront(state))
                        .FirstOrDefault(card => string.Equals(
                            card.TopInstanceId,
                            targetInstanceId,
                            StringComparison.Ordinal) &&
                            EvaRedRuleRegistry.Shared
                                .CanBeSelectedByOpponentTrigger(
                                    state, card, check.DamagedPlayer));
                    if (target == null)
                    {
                        return RuleResult.Reject(RejectReason.InvalidTarget);
                    }

                    if (session.Kind == EffectSessionKind.SpecialTriggerTarget)
                    {
                        UAAttackEngine.Sideline(state, target);
                        break;
                    }

                    if (!TryCurrentColor(state, out UAColor color))
                    {
                        return RuleResult.Reject(RejectReason.InvalidState);
                    }

                    switch (color)
                    {
                        case UAColor.Red:
                            UAAttackEngine.Sideline(state, target);
                            break;
                        case UAColor.Blue:
                            ReturnFieldCardToOwnerHand(state, target);
                            break;
                        case UAColor.Yellow:
                            target.Orientation = CardOrientation.Rested;
                            UAActivationEngine.PreventNextActivation(
                                target, session.Id + ":prevent-active");
                            break;
                        default:
                            return RuleResult.Reject(RejectReason.InvalidState);
                    }
                    break;
                default:
                    return RuleResult.Reject(RejectReason.InvalidCommand);
            }

            FinishCurrentTriggerCard(state);
            ResolveUntilInput(state);
            return RuleResult.Accept();
        }

        internal static RuleResult ResolveRaidTrigger(
            MatchState state,
            PlayerId actor,
            string sessionId,
            string choiceToken)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            TriggerCheckState check = state.PendingTriggerCheck;
            if (session == null || check == null ||
                session.Kind != EffectSessionKind.RaidTriggerChoice ||
                !string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            {
                return RuleResult.Reject(RejectReason.EffectSessionMismatch);
            }

            if (actor != session.Owner || actor != check.DamagedPlayer)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (!RaidTriggerChoiceTokenCodec.TryDecode(
                    choiceToken,
                    out RaidTriggerChoiceToken decoded))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            RaidTriggerChoice choice = decoded.Choice;
            string targetInstanceId = decoded.TargetInstanceId;
            string replacementInstanceId = decoded.ReplacementInstanceId;

            PlayerMatchState player = state.Player(check.DamagedPlayer);
            CardState triggerCard = CurrentTriggerCard(state);
            if (triggerCard == null)
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            if (!session.CandidateInstanceIds.Contains(
                    choiceToken,
                    StringComparer.Ordinal))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            if (choice == RaidTriggerChoice.AddToHand)
            {
                player.RevealedLife.Remove(triggerCard);
                MoveStandalone(triggerCard, CardZone.Hand);
                player.Hand.Add(triggerCard);
            }
            else if (choice == RaidTriggerChoice.SendToSideline)
            {
                player.RevealedLife.Remove(triggerCard);
                MoveStandalone(triggerCard, CardZone.Outside);
                player.Outside.Add(triggerCard);
            }
            else if (choice == RaidTriggerChoice.PerformRaidStay ||
                choice == RaidTriggerChoice.PerformRaidMoveToFront)
            {
                CardState target = FindFieldCard(player, targetInstanceId);
                if (!CanTriggerRaid(player, triggerCard, target))
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                bool moveToFront =
                    choice == RaidTriggerChoice.PerformRaidMoveToFront;
                CardState replacement = null;
                if (moveToFront)
                {
                    if (target.Zone != CardZone.EnergyLine)
                    {
                        return RuleResult.Reject(RejectReason.InvalidTarget);
                    }

                    if (player.FrontLine.Count >= 4)
                    {
                        replacement = player.FrontLine.FirstOrDefault(card =>
                            string.Equals(
                                card.TopInstanceId,
                                replacementInstanceId,
                                StringComparison.Ordinal));
                        if (replacement == null)
                        {
                            return RuleResult.Reject(
                                RejectReason.InvalidTarget);
                        }
                    }
                    else if (!string.IsNullOrEmpty(replacementInstanceId))
                    {
                        return RuleResult.Reject(RejectReason.InvalidTarget);
                    }
                }
                else if (!string.IsNullOrEmpty(replacementInstanceId))
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                if (replacement != null)
                {
                    RemoveLineCardToRemoval(state, player, replacement);
                }

                player.RevealedLife.Remove(triggerCard);
                target.Modifiers.Clear();
                target.AddRaidLayer(triggerCard);
                UAActivationEngine.TryActivate(target);
                if (moveToFront)
                {
                    player.EnergyLine.Remove(target);
                    target.Zone = CardZone.FrontLine;
                    player.FrontLine.Add(target);
                    NormalizeLine(player.EnergyLine, CardZone.EnergyLine);
                    NormalizeLine(player.FrontLine, CardZone.FrontLine);
                }

                state.PendingEffectSession = null;
                RuleResult played = EvaRedRuleRegistry.Shared.OnPlayed(
                    state, check.DamagedPlayer, target);
                if (!played.Accepted || state.PendingEffectSession != null)
                {
                    return played;
                }
            }
            else
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            state.PendingEffectSession = null;
            check.CurrentTriggerInstanceId = null;
            check.NextTriggerIndex++;
            ResolveUntilInput(state);
            return RuleResult.Accept();
        }

        internal static RuleResult ValidateCardSelection(
            MatchState state,
            IReadOnlyList<string> selectedInstanceIds)
        {
            EffectSessionState session = state.PendingEffectSession;
            if (session.RuleId != GreenPlayRule || session.StepId != "card")
            {
                return RuleResult.Accept();
            }

            // Green commits its card choice before the separate line choice.
            PlayerMatchState player = state.Player(session.Owner);
            CardState selected = selectedInstanceIds.Count == 1
                ? FindStandalone(player, CardZone.Hand, selectedInstanceIds[0])
                : null;
            return IsEligibleColorPlayCard(
                    state, player, selected, UAColor.Green)
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.InvalidTarget);
        }

        internal static bool TryResolveCompletedSession(
            MatchState state,
            out RuleResult result)
        {
            EffectSessionResolutionState resolution =
                state?.CompletedEffectSession;
            if (resolution != null &&
                (resolution.RuleId == LifeCardChoiceRuleId ||
                 resolution.RuleId == LifeCardSidelineRuleId ||
                 resolution.RuleId == LifeTriggerActivationRuleId))
            {
                result = ResolveLifeCardSession(state, resolution);
                return true;
            }

            if (resolution == null || !IsColorPlayRule(resolution.RuleId))
            {
                result = RuleResult.Accept();
                return false;
            }

            TriggerCheckState check = state.PendingTriggerCheck;
            CardState trigger = CurrentTriggerCard(state);
            if (check == null || trigger == null || resolution.Cancelled ||
                trigger.TopDefinition.Trigger != TriggerKind.Color ||
                resolution.Owner != check.DamagedPlayer ||
                !string.Equals(
                    resolution.SourceInstanceId,
                    trigger.TopInstanceId,
                    StringComparison.Ordinal) &&
                (resolution.RuleId == PurplePlayRule ||
                 resolution.RuleId == GreenPlayRule))
            {
                result = RuleResult.Reject(RejectReason.InvalidState);
                return true;
            }

            if (resolution.RuleId == PurplePlayRule ||
                resolution.RuleId == GreenPlayRule)
            {
                result = ResolveColorPlay(state, resolution, trigger);
                return true;
            }

            result = ResolveColorReplacement(state, resolution, trigger);
            return true;
        }

        private static RuleResult ResolveLifeCardSession(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            if (check == null || resolution.Owner != check.DamagedPlayer)
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            if (resolution.RuleId == LifeCardChoiceRuleId)
            {
                IReadOnlyList<string> selected =
                    EvaRuleCards.Selection(resolution, "card");
                CardState card = selected.Count == 1
                    ? state.Player(check.DamagedPlayer).RevealedLife
                        .FirstOrDefault(candidate => candidate.TopInstanceId ==
                            selected[0])
                    : null;
                if (card == null || resolution.Cancelled)
                {
                    return RuleResult.Reject(RejectReason.InvalidSelection);
                }

                state.CompletedEffectSession = null;
                check.SetOrder(new[] { card.TopInstanceId });
                check.CurrentTriggerInstanceId = card.TopInstanceId;
                return OpenLifeCardConfirmation(state, card);
            }

            CardState current = CurrentTriggerCard(state);
            if (current == null || resolution.SourceInstanceId !=
                current.TopInstanceId)
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            if (resolution.RuleId == LifeCardSidelineRuleId)
            {
                if (resolution.Cancelled ||
                    current.TopDefinition.Trigger != TriggerKind.None)
                {
                    return RuleResult.Reject(RejectReason.InvalidSelection);
                }

                state.CompletedEffectSession = null;
                FinishCurrentTriggerCard(state);
                BeginTriggerCheck(state);
                return RuleResult.Accept();
            }

            if (current.TopDefinition.Trigger == TriggerKind.None)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            state.CompletedEffectSession = null;
            if (resolution.Cancelled)
            {
                FinishCurrentTriggerCard(state);
                BeginTriggerCheck(state);
                return RuleResult.Accept();
            }

            ResolveUntilInput(state);
            return RuleResult.Accept();
        }

        private static RuleResult OpenLifeCardConfirmation(
            MatchState state,
            CardState card)
        {
            bool hasTrigger = card.TopDefinition.Trigger != TriggerKind.None;
            string ruleId = hasTrigger
                ? LifeTriggerActivationRuleId
                : LifeCardSidelineRuleId;
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                ruleId,
                card.TopInstanceId,
                state.PendingTriggerCheck.DamagedPlayer,
                EffectChoiceStepDefinition.ChooseOption(
                    "confirm", hasTrigger,
                    new[] { hasTrigger ? "activate" : "confirm" })));
        }

        internal static RuleResult ResumeAfterNestedEffect(MatchState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            TriggerCheckState check = state.PendingTriggerCheck;
            if (check == null ||
                string.IsNullOrEmpty(check.CurrentTriggerInstanceId) ||
                (CurrentTriggerCard(state) == null &&
                 !CurrentTriggerIsRaidTop(state, check)))
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            FinishCurrentTriggerCard(state);
            ResolveUntilInput(state);
            return RuleResult.Accept();
        }

        private static RuleResult ResolveColorPlay(
            MatchState state,
            EffectSessionResolutionState resolution,
            CardState trigger)
        {
            UAColor expectedColor = resolution.RuleId == PurplePlayRule
                ? UAColor.Purple
                : UAColor.Green;
            CardZone sourceZone = expectedColor == UAColor.Purple
                ? CardZone.Outside
                : CardZone.Hand;
            IReadOnlyList<string> cards = EvaRuleCards.Selection(
                resolution, "card");
            IReadOnlyList<string> lines = EvaRuleCards.Selection(
                resolution, "line");
            if (!HasSingleColor(trigger, expectedColor) || cards.Count != 1 ||
                (expectedColor == UAColor.Purple && lines.Count != 0) ||
                (expectedColor == UAColor.Green && lines.Count != 1))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            CardZone targetZone;
            if (expectedColor == UAColor.Purple)
            {
                targetZone = CardZone.FrontLine;
            }
            else if (lines[0] == "front")
            {
                targetZone = CardZone.FrontLine;
            }
            else if (lines[0] == "energy")
            {
                targetZone = CardZone.EnergyLine;
            }
            else
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            CardState selected = FindStandalone(
                player, sourceZone, cards[0]);
            if (!IsEligibleColorPlayCard(
                    state, player, selected, expectedColor))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            List<CardState> line = targetZone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            if (line.Count >= 4)
            {
                return EvaRuleCards.OpenChoice(
                    state,
                    new EffectChoiceRequest(
                        targetZone == CardZone.FrontLine
                            ? ReplaceFrontRule
                            : ReplaceEnergyRule,
                        selected.TopInstanceId,
                        resolution.Owner,
                        EffectChoiceStepDefinition.ChooseCards(
                            "replacement",
                            1,
                            1,
                            false,
                            EffectCandidateQuery.FixedInstances(line.Select(
                                card => card.TopInstanceId)))));
            }

            RuleResult played = new UAPlayEngine().PlayCharacterFromEffect(
                state,
                resolution.Owner,
                selected.TopInstanceId,
                sourceZone,
                targetZone,
                null,
                CardOrientation.Active);
            return ContinueAfterColorPlay(state, played);
        }

        private static RuleResult ResolveColorReplacement(
            MatchState state,
            EffectSessionResolutionState resolution,
            CardState trigger)
        {
            if (!TryCurrentColor(state, out UAColor color) ||
                (color != UAColor.Purple && color != UAColor.Green) ||
                (color == UAColor.Purple &&
                 resolution.RuleId != ReplaceFrontRule))
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            CardZone sourceZone = color == UAColor.Purple
                ? CardZone.Outside
                : CardZone.Hand;
            CardZone targetZone = resolution.RuleId == ReplaceFrontRule
                ? CardZone.FrontLine
                : CardZone.EnergyLine;
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState selected = FindStandalone(
                player, sourceZone, resolution.SourceInstanceId);
            IReadOnlyList<string> replacements = EvaRuleCards.Selection(
                resolution, "replacement");
            List<CardState> line = targetZone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            CardState replacement = replacements.Count == 1
                ? line.FirstOrDefault(card => string.Equals(
                    card.TopInstanceId,
                    replacements[0],
                    StringComparison.Ordinal))
                : null;
            if (!HasSingleColor(trigger, color) ||
                !IsEligibleColorPlayCard(state, player, selected, color) ||
                replacement == null)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            RuleResult played = new UAPlayEngine().PlayCharacterFromEffect(
                state,
                resolution.Owner,
                selected.TopInstanceId,
                sourceZone,
                targetZone,
                replacement.TopInstanceId,
                CardOrientation.Active);
            return ContinueAfterColorPlay(state, played);
        }

        private static RuleResult ContinueAfterColorPlay(
            MatchState state,
            RuleResult played)
        {
            if (!played.Accepted || state.PendingEffectSession != null)
            {
                return played;
            }

            state.CompletedEffectSession = null;
            return ResumeAfterNestedEffect(state);
        }

        private static bool IsColorPlayRule(string ruleId)
        {
            return ruleId == PurplePlayRule || ruleId == GreenPlayRule ||
                ruleId == ReplaceFrontRule || ruleId == ReplaceEnergyRule;
        }

        private static void ResolveUntilInput(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            while (check != null &&
                check.NextTriggerIndex < check.OrderedTriggerInstanceIds.Count)
            {
                string id = check.OrderedTriggerInstanceIds[
                    check.NextTriggerIndex];
                CardState card = state.Player(check.DamagedPlayer)
                    .RevealedLife.FirstOrDefault(candidate => string.Equals(
                        candidate.TopInstanceId,
                        id,
                        StringComparison.Ordinal));
                if (card == null)
                {
                    throw new InvalidOperationException(
                        "An ordered trigger card is no longer revealed.");
                }

                check.CurrentTriggerInstanceId = id;
                if (EvaRedRuleRegistry.Shared.TryGetRule(
                        card.TopDefinition.CardId,
                        out EvaRedCardRule evaRule) &&
                    evaRule.TriggerMode != EvaRedTriggerMode.None)
                {
                    switch (evaRule.TriggerMode)
                    {
                        case EvaRedTriggerMode.Draw:
                            MatchSetupEngine.DrawTop(
                                state.Player(check.DamagedPlayer));
                            FinishCurrentTriggerCard(state);
                            break;
                        case EvaRedTriggerMode.ActiveFriendlyCharacter:
                            if (OpenTargetSession(
                                    state,
                                    EffectSessionKind.ActiveTriggerTarget,
                                    evaRule.TriggerCandidates(state)))
                            {
                                return;
                            }

                            FinishCurrentTriggerCard(state);
                            break;
                        case EvaRedTriggerMode.ColorEnemyFront:
                            if (OpenTargetSession(
                                    state,
                                    EffectSessionKind.ColorTriggerTarget,
                                    evaRule.TriggerCandidates(state)))
                            {
                                return;
                            }

                            FinishCurrentTriggerCard(state);
                            break;
                        case EvaRedTriggerMode.Raid:
                            OpenRaidSession(state);
                            return;
                        default:
                            FinishCurrentTriggerCard(state);
                            break;
                    }

                    check = state.PendingTriggerCheck;
                    continue;
                }

                switch (card.TopDefinition.Trigger)
                {
                    case TriggerKind.Get:
                        MoveCurrentTriggerToHand(state);
                        break;
                    case TriggerKind.Draw:
                        MatchSetupEngine.DrawTop(
                            state.Player(check.DamagedPlayer));
                        FinishCurrentTriggerCard(state);
                        break;
                    case TriggerKind.Final:
                        ResolveFinal(state);
                        FinishCurrentTriggerCard(state);
                        break;
                    case TriggerKind.Active:
                        if (OpenTargetSession(
                                state,
                                EffectSessionKind.ActiveTriggerTarget,
                                FriendlyCharacters(state)))
                        {
                            return;
                        }

                        FinishCurrentTriggerCard(state);
                        break;
                    case TriggerKind.Color:
                        if (TryCurrentColor(state, out UAColor color) &&
                            (color == UAColor.Purple ||
                             color == UAColor.Green))
                        {
                            if (OpenColorPlaySession(state, color))
                            {
                                return;
                            }

                            FinishCurrentTriggerCard(state);
                            break;
                        }

                        if (OpenTargetSession(
                                state,
                                EffectSessionKind.ColorTriggerTarget,
                                ColorTargets(state)))
                        {
                            return;
                        }

                        FinishCurrentTriggerCard(state);
                        break;
                    case TriggerKind.Special:
                        if (OpenTargetSession(
                                state,
                                EffectSessionKind.SpecialTriggerTarget,
                                EnemyFront(state)))
                        {
                            return;
                        }

                        FinishCurrentTriggerCard(state);
                        break;
                    case TriggerKind.Raid:
                        OpenRaidSession(state);
                        return;
                    default:
                        FinishCurrentTriggerCard(state);
                        break;
                }

                check = state.PendingTriggerCheck;
            }

            if (check != null)
            {
                BeginTriggerCheck(state);
            }
        }

        private static bool OpenTargetSession(
            MatchState state,
            EffectSessionKind kind,
            IEnumerable<CardState> candidates)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            CardState[] cards = candidates.Where(card =>
                    EvaRedRuleRegistry.Shared
                        .CanBeSelectedByOpponentTrigger(
                            state, card, check.DamagedPlayer))
                .ToArray();
            if (cards.Length == 0)
            {
                return false;
            }

            state.PendingEffectSession = new EffectSessionState(
                state.NextSessionId("trigger-target"),
                check.DamagedPlayer,
                1,
                cards.Select(card => card.TopInstanceId),
                kind);
            return true;
        }

        private static void OpenRaidSession(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            PlayerMatchState player = state.Player(check.DamagedPlayer);
            CardState triggerCard = CurrentTriggerCard(state);
            var candidates = new List<string>
            {
                RaidTriggerChoiceTokenCodec.Encode(
                    RaidTriggerChoice.AddToHand,
                    null,
                    null),
                RaidTriggerChoiceTokenCodec.Encode(
                    RaidTriggerChoice.SendToSideline,
                    null,
                    null)
            };
            var definitionIds = new List<string>
            {
                string.Empty,
                string.Empty
            };
            var displayTexts = new List<string>
            {
                "Add to Hand",
                "Send to Sideline"
            };
            CardState[] eligibleTargets = player.FrontLine
                .Concat(player.EnergyLine)
                .Where(target => CanTriggerRaid(player, triggerCard, target))
                .ToArray();
            foreach (CardState target in eligibleTargets)
            {
                candidates.Add(RaidTriggerChoiceTokenCodec.Encode(
                    RaidTriggerChoice.PerformRaidStay,
                    target.TopInstanceId,
                    null));
                definitionIds.Add(target.TopDefinition.CardId);
                displayTexts.Add(RaidDisplayText(
                    RaidTriggerChoice.PerformRaidStay,
                    target,
                    null));
                if (target.Zone != CardZone.EnergyLine)
                {
                    continue;
                }

                if (player.FrontLine.Count < 4)
                {
                    candidates.Add(RaidTriggerChoiceTokenCodec.Encode(
                        RaidTriggerChoice.PerformRaidMoveToFront,
                        target.TopInstanceId,
                        null));
                    definitionIds.Add(target.TopDefinition.CardId);
                    displayTexts.Add(RaidDisplayText(
                        RaidTriggerChoice.PerformRaidMoveToFront,
                        target,
                        null));
                    continue;
                }

                foreach (CardState replacement in player.FrontLine)
                {
                    candidates.Add(RaidTriggerChoiceTokenCodec.Encode(
                        RaidTriggerChoice.PerformRaidMoveToFront,
                        target.TopInstanceId,
                        replacement.TopInstanceId));
                    definitionIds.Add(target.TopDefinition.CardId);
                    displayTexts.Add(RaidDisplayText(
                        RaidTriggerChoice.PerformRaidMoveToFront,
                        target,
                        replacement.TopInstanceId));
                }
            }
            var session = new EffectSessionState(
                state.NextSessionId("raid-trigger"),
                check.DamagedPlayer,
                1,
                candidates,
                EffectSessionKind.RaidTriggerChoice);
            session.SetCandidates(
                candidates,
                definitionIds,
                displayTexts: displayTexts);
            state.PendingEffectSession = session;
        }

        private static string RaidDisplayText(
            RaidTriggerChoice choice,
            CardState target,
            string replacementInstanceId)
        {
            string targetName = string.IsNullOrWhiteSpace(
                    target.TopDefinition.Name)
                ? target.TopDefinition.CardId
                : target.TopDefinition.Name;
            if (choice == RaidTriggerChoice.PerformRaidStay)
            {
                string line = target.Zone == CardZone.FrontLine
                    ? "Front Line"
                    : "Energy Line";
                return $"Raid: {targetName} (Stay in {line})";
            }

            return string.IsNullOrEmpty(replacementInstanceId)
                ? $"Raid: {targetName} (Move to Front Line)"
                : $"Raid: {targetName} (Move to Front Line, replace " +
                    replacementInstanceId + ")";
        }

        private static void ResolveFinal(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            PlayerMatchState player = state.Player(check.DamagedPlayer);
            if (player.Life.Count != 0 || player.Deck.Count == 0)
            {
                return;
            }

            CardState card = player.Deck[0];
            player.Deck.RemoveAt(0);
            MoveStandalone(card, CardZone.Life);
            player.Life.Add(card);
        }

        private static void MoveCurrentTriggerToHand(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            PlayerMatchState player = state.Player(check.DamagedPlayer);
            CardState card = CurrentTriggerCard(state);
            player.RevealedLife.Remove(card);
            MoveStandalone(card, CardZone.Hand);
            player.Hand.Add(card);
            check.CurrentTriggerInstanceId = null;
            check.NextTriggerIndex++;
        }

        private static void FinishCurrentTriggerCard(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            PlayerMatchState player = state.Player(check.DamagedPlayer);
            CardState card = CurrentTriggerCard(state);
            if (card != null)
            {
                MoveRevealedOutside(player, card);
            }

            state.PendingEffectSession = null;
            check.CurrentTriggerInstanceId = null;
            check.NextTriggerIndex++;
        }

        private static void CompleteTriggerCheck(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            PlayerMatchState player = state.Player(check.DamagedPlayer);
            if (player.RevealedLife.Count > 0)
            {
                BeginTriggerCheck(state);
                return;
            }

            if (player.Life.Count == 0)
            {
                UAAttackEngine.SetWinner(state, check.DamageSourcePlayer);
            }

            UAAttackEngine.FinishAttack(state);
        }

        private static CardState CurrentTriggerCard(MatchState state)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            return check == null ||
                string.IsNullOrEmpty(check.CurrentTriggerInstanceId)
                ? null
                : state.Player(check.DamagedPlayer).RevealedLife
                    .FirstOrDefault(card => string.Equals(
                        card.TopInstanceId,
                        check.CurrentTriggerInstanceId,
                        StringComparison.Ordinal));
        }

        private static bool CurrentTriggerIsRaidTop(
            MatchState state,
            TriggerCheckState check)
        {
            return state.Player(check.DamagedPlayer).FrontLine.Concat(
                    state.Player(check.DamagedPlayer).EnergyLine)
                .Any(card => card.RaidStack.Count == 2 && string.Equals(
                    card.TopInstanceId,
                    check.CurrentTriggerInstanceId,
                    StringComparison.Ordinal));
        }

        private static IEnumerable<CardState> FriendlyCharacters(
            MatchState state)
        {
            PlayerMatchState player = state.Player(
                state.PendingTriggerCheck.DamagedPlayer);
            return player.FrontLine.Concat(player.EnergyLine)
                .Where(card =>
                    card.TopDefinition.CardType == CardType.Character);
        }

        private static IEnumerable<CardState> EnemyFront(MatchState state)
        {
            return state.Player(state.PendingTriggerCheck.DamageSourcePlayer)
                .FrontLine.Where(card =>
                    card.TopDefinition.CardType == CardType.Character);
        }

        private static bool TryCurrentColor(MatchState state, out UAColor color)
        {
            CardState source = CurrentTriggerCard(state);
            if (source != null && source.TopDefinition.Colors.Count == 1)
            {
                color = source.TopDefinition.Colors[0];
                return true;
            }

            color = default;
            return false;
        }

        private static IEnumerable<CardState> ColorTargets(MatchState state)
        {
            if (!TryCurrentColor(state, out UAColor color))
            {
                return Enumerable.Empty<CardState>();
            }

            switch (color)
            {
                case UAColor.Red:
                    return EnemyFront(state).Where(card => CurrentBp(state, card) <= 2500);
                case UAColor.Blue:
                    return EnemyFront(state).Where(card => CurrentBp(state, card) <= 3500);
                case UAColor.Yellow:
                    return EnemyFront(state);
                default:
                    return Enumerable.Empty<CardState>();
            }
        }

        private static bool OpenColorPlaySession(
            MatchState state,
            UAColor color)
        {
            TriggerCheckState check = state.PendingTriggerCheck;
            PlayerMatchState player = state.Player(check.DamagedPlayer);
            CardZone sourceZone = color == UAColor.Purple
                ? CardZone.Outside
                : CardZone.Hand;
            IEnumerable<CardState> source = sourceZone == CardZone.Outside
                ? player.Outside
                : player.Hand;
            string[] candidates = source
                .Where(card => IsEligibleColorPlayCard(
                    state, player, card, color))
                .Select(card => card.TopInstanceId)
                .ToArray();
            if (candidates.Length == 0)
            {
                return false;
            }

            var steps = new List<EffectChoiceStepDefinition>
            {
                EffectChoiceStepDefinition.ChooseCards(
                    "card",
                    1,
                    1,
                    false,
                    EffectCandidateQuery.FixedInstances(candidates))
            };
            if (color == UAColor.Green)
            {
                steps.Add(EffectChoiceStepDefinition.ChooseOption(
                    "line", false, new[] { "front", "energy" }));
            }

            RuleResult opened = EvaRuleCards.OpenChoice(
                state,
                new EffectChoiceRequest(
                    color == UAColor.Purple
                        ? PurplePlayRule
                        : GreenPlayRule,
                    CurrentTriggerCard(state).TopInstanceId,
                    check.DamagedPlayer,
                    steps));
            return opened.Accepted;
        }

        private static bool IsEligibleColorPlayCard(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            UAColor color)
        {
            return card != null && card.RaidStack.Count == 1 &&
                card.FaceDownCards.Count == 0 &&
                card.TopDefinition.CardType == CardType.Character &&
                card.TopDefinition.APConsumption == 1 &&
                card.TopDefinition.Colors.Contains(color) &&
                EvaRedRuleRegistry.Shared.GetPlayCost(
                    state, player, card, UAPlayKind.Normal).Energy.Total <= 2;
        }

        private static bool HasSingleColor(CardState card, UAColor color)
        {
            return card != null && card.TopDefinition.Colors.Count == 1 &&
                card.TopDefinition.Colors[0] == color;
        }

        private static CardState FindStandalone(
            PlayerMatchState player,
            CardZone zone,
            string instanceId)
        {
            IEnumerable<CardState> cards = zone == CardZone.Hand
                ? player.Hand
                : zone == CardZone.Outside
                    ? player.Outside
                    : Enumerable.Empty<CardState>();
            return cards.FirstOrDefault(card =>
                card.RaidStack.Count == 1 && card.FaceDownCards.Count == 0 &&
                string.Equals(card.TopInstanceId, instanceId,
                    StringComparison.Ordinal));
        }

        private static int CurrentBp(MatchState state, CardState card)
        {
            return EvaRedRuleRegistry.Shared.CurrentBp(state, card);
        }

        private static CardState FindFieldCard(
            PlayerMatchState player,
            string instanceId)
        {
            return player.FrontLine.Concat(player.EnergyLine)
                .FirstOrDefault(card => string.Equals(
                    card.TopInstanceId,
                    instanceId,
                    StringComparison.Ordinal));
        }

        private static bool CanTriggerRaid(
            PlayerMatchState player,
            CardState raidCard,
            CardState target)
        {
            if (!UARaidEligibility.IsEligibleBase(raidCard, target) ||
                !UAEnergyCalculator.CanMeetEnergy(
                    player,
                    raidCard.TopDefinition.EnergyRequirement))
            {
                return false;
            }

            return true;
        }

        internal static void ReturnFieldCardToOwnerHand(MatchState state, CardState card)
        {
            PlayerMatchState controller = state.Player(card.Controller);
            controller.FrontLine.Remove(card);
            controller.EnergyLine.Remove(card);
            foreach (CardState physical in card.SplitRaidStack(CardZone.Hand))
            {
                PlayerMatchState owner = state.Player(physical.Owner);
                if (physical.Zone == CardZone.Hand)
                {
                    owner.Hand.Add(physical);
                }
                else
                {
                    owner.Outside.Add(physical);
                }
            }

            NormalizeLine(controller.FrontLine, CardZone.FrontLine);
            NormalizeLine(controller.EnergyLine, CardZone.EnergyLine);
        }

        private static void RemoveLineCardToRemoval(
            MatchState state,
            PlayerMatchState controller,
            CardState card)
        {
            controller.FrontLine.Remove(card);
            foreach (CardState physical in card.SplitRaidStack(
                CardZone.Removed))
            {
                PlayerMatchState owner = state.Player(physical.Owner);
                if (physical.Zone == CardZone.Removed)
                {
                    owner.Removed.Add(physical);
                }
                else
                {
                    owner.Outside.Add(physical);
                }
            }

            NormalizeLine(controller.FrontLine, CardZone.FrontLine);
        }

        private static void MoveRevealedOutside(
            PlayerMatchState player,
            CardState card)
        {
            player.RevealedLife.Remove(card);
            MoveStandalone(card, CardZone.Outside);
            player.Outside.Add(card);
        }

        private static void MoveStandalone(CardState card, CardZone zone)
        {
            card.Zone = zone;
            card.Slot = -1;
            card.Orientation = CardOrientation.Active;
            card.Modifiers.Clear();
        }

        private static void NormalizeLine(
            IList<CardState> line,
            CardZone zone)
        {
            for (int index = 0; index < line.Count; index++)
            {
                line[index].Zone = zone;
                line[index].Slot = index;
            }
        }
    }
}
