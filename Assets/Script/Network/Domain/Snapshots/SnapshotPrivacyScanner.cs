using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum PrivacyViolationCode
    {
        SnapshotStateMismatch,
        DeckOrderExposed,
        HiddenDefinitionExposed,
        HiddenInstanceExposed,
        MissingBackToken,
        OpaqueTokenInvalid,
        PrivateSessionExposed
    }

    public sealed class PrivacyViolation
    {
        internal PrivacyViolation(
            PrivacyViolationCode code,
            string path,
            string message)
        {
            Code = code;
            Path = path ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public PrivacyViolationCode Code { get; }

        public string Path { get; }

        public string Message { get; }
    }

    public static class SnapshotPrivacyScanner
    {
        public static IReadOnlyList<PrivacyViolation> Scan(
            PlayerSnapshot snapshot,
            MatchState state,
            PlayerId viewer)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var violations = new List<PrivacyViolation>();
            ValidateHeader(snapshot, state, violations);
            var tokens = new HashSet<string>(StringComparer.Ordinal);

            if (snapshot.Players.Count != state.Players.Count)
            {
                AddMismatch(violations, "Players", "Player count differs.");
            }

            int playerCount = Math.Min(
                snapshot.Players.Count, state.Players.Count);
            for (int index = 0; index < playerCount; index++)
            {
                ValidatePlayer(
                    snapshot.Players[index],
                    state,
                    state.Player(index),
                    viewer,
                    tokens,
                    violations);
            }

            ValidateSession(snapshot, state, viewer, violations);
            ValidatePresenterState(snapshot, state, violations);
            ValidateAttackEndQueue(snapshot, state, violations);
            ValidateRevealTokens(
                snapshot, state, viewer, tokens, violations);
            ValidateMainActionAvailability(
                snapshot, state, viewer, violations);
            return new ReadOnlyCollection<PrivacyViolation>(violations);
        }

        private static void ValidateMainActionAvailability(
            PlayerSnapshot snapshot,
            MatchState state,
            PlayerId viewer,
            ICollection<PrivacyViolation> violations)
        {
            MainActionAvailability expected =
                UAMainActionAvailability.Evaluate(state, viewer);
            ValidateAvailabilityList(
                snapshot.PlayableHandInstanceIds,
                expected.PlayableHandInstanceIds,
                "PlayableHandInstanceIds",
                violations);
            ValidateAvailabilityList(
                snapshot.ActivatableMainInstanceIds,
                expected.ActivatableMainInstanceIds,
                "ActivatableMainInstanceIds",
                violations);

            PlayerMatchState player = state.Player(viewer);
            ValidatePlayableSources(
                snapshot.PlayableHandInstanceIds,
                player,
                violations);
            ValidateActivatableSources(
                snapshot.ActivatableMainInstanceIds,
                player,
                violations);
        }

        private static void ValidateAvailabilityList(
            IReadOnlyList<string> actual,
            IReadOnlyList<string> expected,
            string path,
            ICollection<PrivacyViolation> violations)
        {
            if (actual == null || !actual.SequenceEqual(
                    expected ?? Array.Empty<string>(),
                    StringComparer.Ordinal))
            {
                AddMismatch(violations, path,
                    "Derived main action availability differs.");
            }

            if (actual == null)
            {
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < actual.Count; index++)
            {
                string id = actual[index];
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id))
                {
                    AddMismatch(violations, path + "[" + index + "]",
                        "Derived availability ids must be nonblank and unique.");
                }
            }
        }

        private static void ValidatePlayableSources(
            IReadOnlyList<string> ids,
            PlayerMatchState player,
            ICollection<PrivacyViolation> violations)
        {
            if (ids == null)
            {
                return;
            }

            for (int index = 0; index < ids.Count; index++)
            {
                string id = ids[index];
                CardState card = player.Hand.FirstOrDefault(item =>
                    string.Equals(item.TopInstanceId, id,
                        StringComparison.Ordinal));
                if (card == null || card.Owner != player.Id ||
                    card.Zone != CardZone.Hand ||
                    (card.TopDefinition.CardType != CardType.Character &&
                     card.TopDefinition.CardType != CardType.Field &&
                     card.TopDefinition.CardType != CardType.Event))
                {
                    AddMismatch(violations,
                        "PlayableHandInstanceIds[" + index + "]",
                        "Playable id must identify a viewer-owned visible hand Character, Field or Event.");
                }
            }
        }

        private static void ValidateActivatableSources(
            IReadOnlyList<string> ids,
            PlayerMatchState player,
            ICollection<PrivacyViolation> violations)
        {
            if (ids == null)
            {
                return;
            }

            for (int index = 0; index < ids.Count; index++)
            {
                string id = ids[index];
                CardState card = player.FrontLine.Concat(player.EnergyLine)
                    .Concat(player.Outside).FirstOrDefault(item =>
                        string.Equals(item.TopInstanceId, id,
                            StringComparison.Ordinal));
                if (card == null || card.Controller != player.Id ||
                    (card.Zone != CardZone.FrontLine &&
                     card.Zone != CardZone.EnergyLine &&
                     card.Zone != CardZone.Outside))
                {
                    AddMismatch(violations,
                        "ActivatableMainInstanceIds[" + index + "]",
                        "Activatable id must identify a viewer-controlled public card.");
                }
            }
        }

        private static void ValidateHeader(
            PlayerSnapshot snapshot,
            MatchState state,
            ICollection<PrivacyViolation> violations)
        {
            if (!string.Equals(snapshot.MatchId, state.MatchId,
                    StringComparison.Ordinal) ||
                snapshot.Revision != state.Revision ||
                snapshot.TurnNumber != state.TurnNumber ||
                snapshot.ActivePlayer != state.ActivePlayer ||
                snapshot.Phase != state.Phase ||
                snapshot.AttackStep != state.AttackStep ||
                snapshot.Outcome != state.Outcome ||
                snapshot.WinnerPlayer != state.WinnerPlayer)
            {
                AddMismatch(violations, "Match", "Match header differs.");
            }
        }

        private static void ValidatePlayer(
            PlayerStateSnapshot snapshot,
            MatchState match,
            PlayerMatchState state,
            PlayerId viewer,
            ISet<string> tokens,
            ICollection<PrivacyViolation> violations)
        {
            string root = "Players[" + state.Id.Value + "]";
            if (snapshot.Id != state.Id ||
                snapshot.MaximumActionPoints != state.MaximumActionPoints ||
                snapshot.AvailableActionPoints != state.AvailableActionPoints ||
                snapshot.TurnsStarted != state.TurnsStarted)
            {
                AddMismatch(violations, root, "Player summary differs.");
            }

            ValidateDeck(snapshot.Deck, state.Deck, root + ".Deck", violations);
            ValidateZone(snapshot.Hand, match, state.Hand, root + ".Hand",
                state.Id == viewer, false, viewer, tokens, violations);
            ValidateZone(snapshot.Life, match, state.Life, root + ".Life",
                false, false, viewer, tokens, violations);
            ValidateZone(snapshot.RevealedLife, match, state.RevealedLife,
                root + ".RevealedLife", true, false, viewer, tokens,
                violations);
            ValidateZone(snapshot.FrontLine, match, state.FrontLine,
                root + ".FrontLine", true, true, viewer, tokens, violations);
            ValidateZone(snapshot.EnergyLine, match, state.EnergyLine,
                root + ".EnergyLine", true, true, viewer, tokens, violations);
            ValidateZone(snapshot.Outside, match, state.Outside, root + ".Outside",
                true, false, viewer, tokens, violations);
            ValidateZone(snapshot.Removed, match, state.Removed, root + ".Removed",
                true, false, viewer, tokens, violations);
        }

        private static void ValidateDeck(
            ZoneSnapshot snapshot,
            IReadOnlyCollection<CardState> state,
            string path,
            ICollection<PrivacyViolation> violations)
        {
            if (snapshot.Count != state.Count)
            {
                AddMismatch(violations, path, "Deck count differs.");
            }

            if (snapshot.Cards.Count != 0)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.DeckOrderExposed,
                    path,
                    "Deck cards must not be serialized."));
            }
        }

        private static void ValidateZone(
            ZoneSnapshot snapshot,
            MatchState match,
            IReadOnlyList<CardState> state,
            string path,
            bool identityVisible,
            bool includeAttachments,
            PlayerId viewer,
            ISet<string> tokens,
            ICollection<PrivacyViolation> violations)
        {
            if (snapshot.Count != state.Count ||
                snapshot.Cards.Count != state.Count)
            {
                AddMismatch(violations, path, "Zone count differs.");
            }

            int count = Math.Min(snapshot.Cards.Count, state.Count);
            for (int index = 0; index < count; index++)
            {
                CardSnapshot card = snapshot.Cards[index];
                CardState authoritative = state[index];
                string cardPath = path + ".Cards[" + index + "]";
                if (identityVisible)
                {
                    ValidateVisibleCard(
                        card, match, authoritative, includeAttachments,
                        cardPath, violations);
                }
                else
                {
                    ValidateHiddenIdentity(
                        card.InstanceId,
                        card.DefinitionId,
                        card.BackToken,
                        authoritative.HiddenZoneToken,
                        authoritative.TopInstanceId,
                        authoritative.DefinitionId,
                        cardPath,
                        tokens,
                        violations);
                    ValidateNoHiddenNestedState(
                        card, cardPath, violations);
                }

                if (includeAttachments)
                {
                    ValidateAttachments(
                        card,
                        authoritative,
                        viewer,
                        cardPath,
                        tokens,
                        violations);
                }
            }
        }

        private static void ValidateVisibleCard(
            CardSnapshot snapshot,
            MatchState match,
            CardState state,
            bool fieldZone,
            string path,
            ICollection<PrivacyViolation> violations)
        {
            int? printedBP = fieldZone &&
                state.TopDefinition.CardType == CardType.Character
                ? state.TopDefinition.BP
                : (int?)null;
            int? currentBP = printedBP.HasValue
                ? EvaRedRuleRegistry.Shared.CurrentBp(match, state)
                : (int?)null;
            if (!string.Equals(snapshot.InstanceId, state.TopInstanceId,
                    StringComparison.Ordinal) ||
                !string.Equals(snapshot.DefinitionId,
                    state.TopDefinition.CardId, StringComparison.Ordinal) ||
                snapshot.BackToken != null ||
                snapshot.Zone != state.Zone ||
                snapshot.Slot != state.Slot ||
                snapshot.Orientation != state.Orientation ||
                snapshot.PrintedBP != printedBP ||
                snapshot.CurrentBP != currentBP ||
                snapshot.RaidLayers.Count != state.RaidStack.Count)
            {
                AddMismatch(violations, path, "Public card differs.");
            }

            int layerCount = Math.Min(
                snapshot.RaidLayers.Count, state.RaidStack.Count);
            for (int index = 0; index < layerCount; index++)
            {
                CardLayerSnapshot layer = snapshot.RaidLayers[index];
                CardLayerState expected = state.RaidStack[index];
                if (!string.Equals(layer.InstanceId, expected.InstanceId,
                        StringComparison.Ordinal) ||
                    !string.Equals(layer.DefinitionId,
                        expected.Definition.CardId,
                        StringComparison.Ordinal) ||
                    layer.BackToken != null)
                {
                    AddMismatch(violations,
                        path + ".RaidLayers[" + index + "]",
                        "Public Raid layer differs.");
                }
            }
        }

        private static void ValidateAttachments(
            CardSnapshot snapshot,
            CardState state,
            PlayerId viewer,
            string path,
            ISet<string> tokens,
            ICollection<PrivacyViolation> violations)
        {
            if (snapshot.FaceDownAttachments.Count !=
                state.FaceDownCards.Count)
            {
                AddMismatch(violations, path + ".FaceDownAttachments",
                    "Attachment count differs.");
            }

            int count = Math.Min(snapshot.FaceDownAttachments.Count,
                state.FaceDownCards.Count);
            for (int index = 0; index < count; index++)
            {
                CardLayerSnapshot layer =
                    snapshot.FaceDownAttachments[index];
                CardLayerState expected = state.FaceDownCards[index];
                string layerPath = path + ".FaceDownAttachments[" +
                    index + "]";
                if (state.Controller == viewer)
                {
                    if (!string.Equals(layer.InstanceId, expected.InstanceId,
                            StringComparison.Ordinal) ||
                        !string.Equals(layer.DefinitionId,
                            expected.Definition.CardId,
                            StringComparison.Ordinal) ||
                        layer.BackToken != null)
                    {
                        AddMismatch(violations, layerPath,
                            "Owner attachment view differs.");
                    }
                }
                else
                {
                    ValidateHiddenIdentity(
                        layer.InstanceId,
                        layer.DefinitionId,
                        layer.BackToken,
                        expected.HiddenZoneToken,
                        expected.InstanceId,
                        expected.Definition.CardId,
                        layerPath,
                        tokens,
                        violations);
                }
            }
        }

        private static void ValidateHiddenIdentity(
            string exposedInstanceId,
            string exposedDefinitionId,
            string token,
            string expectedToken,
            string hiddenInstanceId,
            string hiddenDefinitionId,
            string path,
            ISet<string> tokens,
            ICollection<PrivacyViolation> violations)
        {
            if (exposedInstanceId != null)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    path,
                    "A hidden instance id was exposed."));
            }

            if (exposedDefinitionId != null)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenDefinitionExposed,
                    path,
                    "A hidden definition id was exposed."));
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.MissingBackToken,
                    path,
                    "A hidden card has no back token."));
                return;
            }

            if (!string.Equals(token, expectedToken,
                    StringComparison.Ordinal) ||
                ContainsRawIdentity(token, hiddenInstanceId) ||
                ContainsRawIdentity(token, hiddenDefinitionId) ||
                !tokens.Add(token))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.OpaqueTokenInvalid,
                    path,
                    "A back token is reversible or reused."));
            }
        }

        private static void ValidateNoHiddenNestedState(
            CardSnapshot card,
            string path,
            ICollection<PrivacyViolation> violations)
        {
            foreach (CardLayerSnapshot layer in card.RaidLayers)
            {
                if (layer.InstanceId != null)
                {
                    violations.Add(new PrivacyViolation(
                        PrivacyViolationCode.HiddenInstanceExposed,
                        path + ".RaidLayers",
                        "A hidden Raid layer instance was exposed."));
                }
                if (layer.DefinitionId != null)
                {
                    violations.Add(new PrivacyViolation(
                        PrivacyViolationCode.HiddenDefinitionExposed,
                        path + ".RaidLayers",
                        "A hidden Raid layer definition was exposed."));
                }
            }
            if (card.RaidLayers.Count != 0)
            {
                AddMismatch(violations, path + ".RaidLayers",
                    "Hidden cards must not serialize Raid layers.");
            }

            foreach (CardLayerSnapshot layer in card.FaceDownAttachments)
            {
                if (layer.InstanceId != null)
                {
                    violations.Add(new PrivacyViolation(
                        PrivacyViolationCode.HiddenInstanceExposed,
                        path + ".FaceDownAttachments",
                        "A nested hidden attachment instance was exposed."));
                }
                if (layer.DefinitionId != null)
                {
                    violations.Add(new PrivacyViolation(
                        PrivacyViolationCode.HiddenDefinitionExposed,
                        path + ".FaceDownAttachments",
                        "A nested hidden attachment definition was exposed."));
                }
            }
            if (card.FaceDownAttachments.Count != 0)
            {
                AddMismatch(violations, path + ".FaceDownAttachments",
                    "Hidden cards must not serialize attachments.");
            }

            if (card.Modifiers.Count != 0)
            {
                AddMismatch(violations, path + ".Modifiers",
                    "Hidden cards must not serialize modifiers.");
            }
        }

        private static void ValidateSession(
            PlayerSnapshot snapshot,
            MatchState state,
            PlayerId viewer,
            ICollection<PrivacyViolation> violations)
        {
            EffectSessionState authoritativeSession =
                state.PendingEffectSession;
            EffectSessionSnapshot actual = snapshot.PendingEffectSession;
            bool shouldExist = authoritativeSession != null &&
                authoritativeSession.Owner == viewer;
            if ((actual != null) != shouldExist)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.PrivateSessionExposed,
                    "PendingEffectSession",
                    "The private effect session has the wrong audience."));
            }

            if (actual == null)
            {
                return;
            }

            if (!shouldExist)
            {
                ValidateUnexpectedSession(
                    actual, state, violations);
                return;
            }

            EffectSessionView expected = new EffectSessionEngine()
                .CreateView(state, viewer);
            if (expected == null ||
                !string.Equals(actual.Id, expected.Id,
                    StringComparison.Ordinal) ||
                !string.Equals(actual.RuleId, expected.RuleId,
                    StringComparison.Ordinal) ||
                actual.Owner != expected.Owner ||
                actual.Step != expected.Step ||
                !string.Equals(actual.StepId, expected.StepId,
                    StringComparison.Ordinal) ||
                actual.ChoiceKind != expected.ChoiceKind ||
                actual.MinimumSelections != expected.MinimumSelections ||
                actual.MaximumSelections != expected.MaximumSelections ||
                actual.IsOptional != expected.IsOptional ||
                actual.DeadlineUtcTicks != expected.DeadlineUtcTicks)
            {
                AddMismatch(violations, "PendingEffectSession",
                    "Effect session metadata differs.");
            }

            var rawIds = new HashSet<string>(
                authoritativeSession.CandidateInstanceIds,
                StringComparer.Ordinal);
            if (actual.Candidates.Any(candidate =>
                rawIds.Contains(candidate.Token)))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    "PendingEffectSession.Candidates",
                    "A session candidate token exposed a raw instance id."));
            }

            if (expected == null)
            {
                return;
            }

            if (actual.Candidates.Count != expected.Candidates.Count)
            {
                AddMismatch(violations, "PendingEffectSession.Candidates",
                    "Effect session candidate count differs.");
            }

            ISet<string> visibleIds =
                SnapshotVisibility.VisiblePhysicalIds(state, viewer);
            int candidateCount = Math.Min(
                actual.Candidates.Count, expected.Candidates.Count);
            for (int index = 0; index < candidateCount; index++)
            {
                EffectSessionCandidateSnapshot candidate =
                    actual.Candidates[index];
                EffectSessionCandidateView authoritative =
                    expected.Candidates[index];
                bool displayAuthorized =
                    authoritativeSession.Kind ==
                        EffectSessionKind.RaidTriggerChoice ||
                    authoritativeSession.IsDeclarative ||
                    authoritativeSession.ChoiceKind ==
                        EffectChoiceKind.Option ||
                    (index < authoritativeSession
                        .CandidateInstanceIds.Count &&
                     visibleIds.Contains(authoritativeSession
                        .CandidateInstanceIds[index]));
                string candidatePath = "PendingEffectSession.Candidates[" +
                    index + "]";
                if (!string.Equals(candidate.Token, authoritative.Token,
                        StringComparison.Ordinal))
                {
                    AddMismatch(violations, candidatePath,
                        "Effect candidate token differs.");
                }

                if (!displayAuthorized)
                {
                    if (candidate.DefinitionId != null)
                    {
                        violations.Add(new PrivacyViolation(
                            PrivacyViolationCode.HiddenDefinitionExposed,
                            candidatePath + ".DefinitionId",
                            "A private candidate definition was exposed."));
                    }
                    if (candidate.DisplayText != null)
                    {
                        violations.Add(new PrivacyViolation(
                            PrivacyViolationCode.HiddenDefinitionExposed,
                            candidatePath + ".DisplayText",
                            "A private candidate display was exposed."));
                    }
                }
                else if (!string.Equals(candidate.DefinitionId,
                            authoritative.DefinitionId,
                            StringComparison.Ordinal) ||
                         !string.Equals(candidate.DisplayText,
                            PlayerSnapshotBuilder.BuildCandidateDisplayText(
                                state, authoritativeSession, authoritative,
                                index),
                            StringComparison.Ordinal))
                {
                    AddMismatch(violations, candidatePath,
                        "Authorized candidate display differs.");
                }
            }

            string source = authoritativeSession.SourceInstanceId;
            bool sourceVisible = !string.IsNullOrWhiteSpace(source) &&
                SnapshotVisibility.VisiblePhysicalIds(
                    state, viewer).Contains(source);
            if (sourceVisible && !string.Equals(
                    actual.SourceInstanceId,
                    source,
                    StringComparison.Ordinal))
            {
                AddMismatch(violations,
                    "PendingEffectSession.SourceInstanceId",
                    "A visible session source differs.");
            }
            else if (!sourceVisible &&
                actual.SourceInstanceId != null)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    "PendingEffectSession.SourceInstanceId",
                    "A private session source exposed a hidden instance id."));
            }
        }

        private static void ValidateUnexpectedSession(
            EffectSessionSnapshot session,
            MatchState state,
            ICollection<PrivacyViolation> violations)
        {
            var physicalIds = new HashSet<string>(
                state.Players.SelectMany(player => player.Deck
                    .Concat(player.Hand)
                    .Concat(player.Life)
                    .Concat(player.RevealedLife)
                    .Concat(player.FrontLine)
                    .Concat(player.EnergyLine)
                    .Concat(player.Outside)
                    .Concat(player.Removed))
                    .SelectMany(card => card.RaidStack
                        .Concat(card.FaceDownCards))
                    .Select(layer => layer.InstanceId),
                StringComparer.Ordinal);
            if (physicalIds.Contains(session.SourceInstanceId))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    "PendingEffectSession.SourceInstanceId",
                    "An unexpected private session exposed a raw source id."));
            }

            if (session.Candidates.Any(candidate =>
                physicalIds.Contains(candidate.Token)))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    "PendingEffectSession.Candidates",
                    "An unexpected private session exposed a raw candidate id."));
            }
        }

        private static void ValidatePresenterState(
            PlayerSnapshot snapshot,
            MatchState state,
            ICollection<PrivacyViolation> violations)
        {
            if ((snapshot.PendingDecision == null) !=
                (state.PendingDecision == null) ||
                (snapshot.PendingDecision != null &&
                 (snapshot.PendingDecision.Kind != state.PendingDecision.Kind ||
                  snapshot.PendingDecision.Player !=
                    state.PendingDecision.Player)))
            {
                AddMismatch(violations, "PendingDecision",
                    "Pending decision differs.");
            }

            if ((snapshot.PendingAttack == null) !=
                (state.PendingAttack == null) ||
                (snapshot.PendingAttack != null &&
                 (snapshot.PendingAttack.AttackingPlayer !=
                    state.PendingAttack.AttackingPlayer ||
                  snapshot.PendingAttack.DefendingPlayer !=
                    state.PendingAttack.DefendingPlayer ||
                  !string.Equals(snapshot.PendingAttack.AttackerInstanceId,
                    state.PendingAttack.AttackerInstanceId,
                    StringComparison.Ordinal) ||
                  !string.Equals(snapshot.PendingAttack.BlockerInstanceId,
                    state.PendingAttack.BlockerInstanceId,
                    StringComparison.Ordinal) ||
                  snapshot.PendingAttack.DamageAmount !=
                    state.PendingAttack.DamageAmount ||
                  snapshot.PendingAttack.DirectHitTargetCount !=
                    state.PendingAttack.DirectHitTargetCount ||
                  snapshot.PendingAttack.EffectiveImpactTargetCount !=
                    state.PendingAttack.EffectiveImpactTargetCount ||
                  !ReservationTokensMatch(snapshot, state))))
            {
                AddMismatch(violations, "PendingAttack",
                    "Pending attack differs.");
            }

            ValidateReservationTokenPrivacy(snapshot, state, violations);

            TriggerCheckSnapshot trigger = snapshot.PendingTriggerCheck;
            TriggerCheckState expectedTrigger = state.PendingTriggerCheck;
            if ((trigger == null) != (expectedTrigger == null) ||
                (trigger != null &&
                 (trigger.DamageSourcePlayer !=
                    expectedTrigger.DamageSourcePlayer ||
                  trigger.DamagedPlayer != expectedTrigger.DamagedPlayer ||
                  !trigger.RevealedInstanceIds.SequenceEqual(
                    expectedTrigger.RevealedInstanceIds,
                    StringComparer.Ordinal) ||
                  !trigger.OrderedTriggerInstanceIds.SequenceEqual(
                    expectedTrigger.OrderedTriggerInstanceIds,
                    StringComparer.Ordinal) ||
                  trigger.NextTriggerIndex !=
                    expectedTrigger.NextTriggerIndex ||
                  !string.Equals(trigger.CurrentTriggerInstanceId,
                    expectedTrigger.CurrentTriggerInstanceId,
                    StringComparison.Ordinal))))
            {
                AddMismatch(violations, "PendingTriggerCheck",
                    "Pending Trigger Check differs.");
            }

            if (snapshot.TimedEffects.Count != state.TimedEffects.Count ||
                !snapshot.TimedEffects.Select(effect => new
                {
                    effect.Id,
                    effect.Owner,
                    effect.Expiry
                }).SequenceEqual(state.TimedEffects.Select(effect => new
                {
                    effect.Id,
                    effect.Owner,
                    effect.Expiry
                })))
            {
                AddMismatch(violations, "TimedEffects",
                    "Timed effects differ.");
            }
        }

        private static void ValidateAttackEndQueue(PlayerSnapshot snapshot,
            MatchState state,
            ICollection<PrivacyViolation> violations)
        {
            AttackEndQueueState queue = state.PendingAttackEndQueue;
            AttackEndQueueSnapshot actual = snapshot.PendingAttackEnd;
            if (queue == null)
            {
                if (actual != null)
                    AddMismatch(violations, "PendingAttackEnd",
                        "Attack End queue must not be projected.");
                return;
            }

            AttackEndSourceState[] sources = queue.CurrentOwnerSources()
                .ToArray();
            if (sources.Length == 0)
            {
                if (actual != null)
                    AddMismatch(violations, "PendingAttackEnd",
                        "Empty Attack End queue must not be projected.");
                return;
            }

            PlayerId ownerId = sources[0].Owner;
            PlayerMatchState owner = state.Player(ownerId);
            string[] expected = sources
                .Select(source => source.SourceInstanceId)
                .ToArray();
            bool sourcesArePublic = expected.All(instanceId =>
                owner.FrontLine.Concat(owner.EnergyLine).Any(card =>
                    string.Equals(card.TopInstanceId, instanceId,
                        StringComparison.Ordinal)));
            if (actual == null || actual.Owner != ownerId ||
                !actual.CandidateInstanceIds.SequenceEqual(expected,
                    StringComparer.Ordinal) || !string.Equals(
                    actual.CurrentSourceInstanceId,
                    queue.CurrentSourceInstanceId,
                    StringComparison.Ordinal) || !sourcesArePublic)
            {
                AddMismatch(violations, "PendingAttackEnd",
                    "Attack End queue differs or exposed a non-public source.");
            }
        }

        private static bool ReservationTokensMatch(
            PlayerSnapshot snapshot,
            MatchState state)
        {
            PendingAttackState attack = state.PendingAttack;
            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            ZoneSnapshot redactedLife = snapshot.Players[
                attack.DefendingPlayer.Value].Life;
            var expected = new List<string>();
            foreach (string instanceId in attack.ReservedLifeInstanceIds)
            {
                int index = defender.Life.FindIndex(card =>
                    string.Equals(card.TopInstanceId, instanceId,
                        StringComparison.Ordinal));
                if (index < 0 || index >= redactedLife.Cards.Count)
                {
                    return false;
                }

                expected.Add(redactedLife.Cards[index].BackToken);
            }

            return snapshot.PendingAttack.ReservedLifeBackTokens.SequenceEqual(
                expected, StringComparer.Ordinal);
        }

        private static void ValidateReservationTokenPrivacy(
            PlayerSnapshot snapshot,
            MatchState state,
            ICollection<PrivacyViolation> violations)
        {
            if (snapshot.PendingAttack == null || state.PendingAttack == null)
            {
                return;
            }

            PlayerMatchState defender = state.Player(
                state.PendingAttack.DefendingPlayer);
            bool exposesHiddenIdentity = snapshot.PendingAttack
                .ReservedLifeBackTokens.Any(token =>
                    string.IsNullOrWhiteSpace(token) ||
                    defender.Life.Any(card =>
                        ContainsRawIdentity(token, card.TopInstanceId) ||
                        ContainsRawIdentity(token, card.DefinitionId)));
            if (exposesHiddenIdentity)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.OpaqueTokenInvalid,
                    "PendingAttack.ReservedLifeBackTokens",
                    "A reserved Life marker exposed a hidden identity."));
            }
        }

        private static void ValidateRevealTokens(
            PlayerSnapshot snapshot,
            MatchState state,
            PlayerId viewer,
            ISet<string> hiddenTokens,
            ICollection<PrivacyViolation> violations)
        {
            PublicCardRevealState[] visibleCurrent = state.PublicCardReveals
                .Where(reveal => reveal.Revision == state.Revision &&
                    reveal.Lifetime == RevealLifetime.CurrentRevision &&
                    (reveal.Audience == RevealAudience.AllPlayers ||
                     reveal.Owner == viewer))
                .ToArray();
            int expectedRevealCount = visibleCurrent.Sum(reveal =>
                reveal.IdentityTokens.Count);
            if (snapshot.RevealedIdentities.Count != expectedRevealCount)
            {
                AddMismatch(violations, "RevealedIdentities",
                    "Visible reveal count differs.");
            }

            var expectedReveals = visibleCurrent.SelectMany(reveal =>
                reveal.IdentityTokens.Select((token, index) => new
                {
                    reveal.Owner,
                    Token = token,
                    DefinitionId = reveal.DefinitionIds[index],
                    reveal.Audience,
                    reveal.Lifetime,
                    reveal.Revision
                })).ToArray();
            int comparableRevealCount = Math.Min(
                snapshot.RevealedIdentities.Count,
                expectedReveals.Length);
            for (int index = 0; index < comparableRevealCount; index++)
            {
                RevealedIdentitySnapshot actual =
                    snapshot.RevealedIdentities[index];
                var expected = expectedReveals[index];
                if (actual.Owner != expected.Owner ||
                    !string.Equals(actual.IdentityToken, expected.Token,
                        StringComparison.Ordinal) ||
                    !string.Equals(actual.DefinitionId,
                        expected.DefinitionId, StringComparison.Ordinal) ||
                    actual.Audience != expected.Audience ||
                    actual.Lifetime != expected.Lifetime ||
                    actual.Revision != expected.Revision)
                {
                    AddMismatch(violations,
                        "RevealedIdentities[" + index + "]",
                        "Reveal data differs.");
                }
            }

            var expectedEvents = new List<ExpectedForgetEvent>();
            var eventIndices = new Dictionary<long, int>();
            foreach (PublicCardRevealState reveal in state.PublicCardReveals)
            {
                if (reveal.Lifetime != RevealLifetime.CurrentRevision ||
                    (reveal.Audience == RevealAudience.OwnerOnly &&
                     reveal.Owner != viewer))
                {
                    continue;
                }

                for (int index = 0;
                    index < reveal.IdentityTokens.Count;
                    index++)
                {
                    long? revoked = reveal.RevocationRevisions[index];
                    if (!revoked.HasValue ||
                        revoked.Value > state.Revision)
                    {
                        continue;
                    }

                    int eventIndex;
                    eventIndices.TryGetValue(revoked.Value, out eventIndex);
                    eventIndices[revoked.Value] = eventIndex + 1;
                    if (!IsIdentityCurrentlyHidden(
                        state, reveal.InstanceIds[index]))
                    {
                        continue;
                    }

                    expectedEvents.Add(new ExpectedForgetEvent(
                        revoked.Value,
                        eventIndex,
                        reveal.IdentityTokens[index],
                        reveal.Audience));
                }
            }

            if (snapshot.Events.Count != expectedEvents.Count)
            {
                AddMismatch(violations, "Events",
                    "Reveal revocation count differs.");
            }

            int comparableEventCount = Math.Min(
                snapshot.Events.Count, expectedEvents.Count);
            for (int index = 0; index < comparableEventCount; index++)
            {
                PlayerSnapshotEvent actual = snapshot.Events[index];
                ExpectedForgetEvent expected = expectedEvents[index];
                if (actual.Revision != expected.Revision ||
                    actual.EventIndex != expected.EventIndex ||
                    actual.Type != PlayerSnapshotEventType
                        .ForgetRevealedIdentity ||
                    !string.Equals(actual.IdentityToken,
                        expected.IdentityToken, StringComparison.Ordinal) ||
                    actual.Audience != expected.Audience)
                {
                    AddMismatch(violations, "Events[" + index + "]",
                        "Reveal revocation event differs.");
                }
            }

            var hiddenIds = new HashSet<string>(
                state.Players.SelectMany(player => player.Deck
                    .Concat(player.Hand)
                    .Concat(player.Life))
                    .Select(card => card.TopInstanceId),
                StringComparer.Ordinal);
            foreach (RevealedIdentitySnapshot reveal in
                snapshot.RevealedIdentities)
            {
                if (string.IsNullOrWhiteSpace(reveal.IdentityToken) ||
                    hiddenIds.Contains(reveal.IdentityToken))
                {
                    violations.Add(new PrivacyViolation(
                        PrivacyViolationCode.HiddenInstanceExposed,
                        "RevealedIdentities",
                        "A reveal exposed a raw hidden instance id."));
                }

                hiddenTokens.Add(reveal.IdentityToken);
            }

            foreach (PlayerSnapshotEvent item in snapshot.Events)
            {
                if (string.IsNullOrWhiteSpace(item.IdentityToken) ||
                    hiddenIds.Contains(item.IdentityToken))
                {
                    violations.Add(new PrivacyViolation(
                        PrivacyViolationCode.HiddenInstanceExposed,
                        "Events",
                        "A revocation exposed a raw hidden instance id."));
                }
            }
        }

        private static bool IsIdentityCurrentlyHidden(
            MatchState state,
            string instanceId)
        {
            foreach (PlayerMatchState player in state.Players)
            {
                foreach (CardState card in player.Deck
                    .Concat(player.Hand)
                    .Concat(player.Life))
                {
                    if (card.RaidStack.Concat(card.FaceDownCards).Any(layer =>
                        string.Equals(layer.InstanceId, instanceId,
                            StringComparison.Ordinal)))
                    {
                        return true;
                    }
                }

                if (player.RevealedLife
                    .Concat(player.FrontLine)
                    .Concat(player.EnergyLine)
                    .Concat(player.Outside)
                    .Concat(player.Removed)
                    .SelectMany(card => card.FaceDownCards)
                    .Any(layer => string.Equals(layer.InstanceId, instanceId,
                        StringComparison.Ordinal)))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class ExpectedForgetEvent
        {
            internal ExpectedForgetEvent(
                long revision,
                int eventIndex,
                string identityToken,
                RevealAudience audience)
            {
                Revision = revision;
                EventIndex = eventIndex;
                IdentityToken = identityToken;
                Audience = audience;
            }

            internal long Revision { get; }

            internal int EventIndex { get; }

            internal string IdentityToken { get; }

            internal RevealAudience Audience { get; }
        }


        private static void AddMismatch(
            ICollection<PrivacyViolation> violations,
            string path,
            string message)
        {
            violations.Add(new PrivacyViolation(
                PrivacyViolationCode.SnapshotStateMismatch,
                path,
                message));
        }

        private static bool ContainsRawIdentity(string token, string rawValue)
        {
            return string.Equals(token, rawValue, StringComparison.Ordinal) ||
                (!string.IsNullOrEmpty(rawValue) && rawValue.Length >= 8 &&
                 token.Contains(rawValue));
        }
    }
}
