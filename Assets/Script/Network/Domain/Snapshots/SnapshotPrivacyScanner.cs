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
                    state.Player(index),
                    viewer,
                    tokens,
                    violations);
            }

            ValidateSession(snapshot, state, viewer, violations);
            ValidatePresenterState(snapshot, state, violations);
            ValidateRevealTokens(
                snapshot, state, viewer, tokens, violations);
            return new ReadOnlyCollection<PrivacyViolation>(violations);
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
            ValidateZone(snapshot.Hand, state.Hand, root + ".Hand",
                state.Id == viewer, false, viewer, tokens, violations);
            ValidateZone(snapshot.Life, state.Life, root + ".Life",
                false, false, viewer, tokens, violations);
            ValidateZone(snapshot.RevealedLife, state.RevealedLife,
                root + ".RevealedLife", true, false, viewer, tokens,
                violations);
            ValidateZone(snapshot.FrontLine, state.FrontLine,
                root + ".FrontLine", true, true, viewer, tokens, violations);
            ValidateZone(snapshot.EnergyLine, state.EnergyLine,
                root + ".EnergyLine", true, true, viewer, tokens, violations);
            ValidateZone(snapshot.Outside, state.Outside, root + ".Outside",
                true, false, viewer, tokens, violations);
            ValidateZone(snapshot.Removed, state.Removed, root + ".Removed",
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
                        card, authoritative, cardPath, violations);
                }
                else
                {
                    ValidateHiddenIdentity(
                        card.InstanceId,
                        card.DefinitionId,
                        card.BackToken,
                        authoritative.TopInstanceId,
                        authoritative.DefinitionId,
                        cardPath,
                        tokens,
                        violations);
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
            CardState state,
            string path,
            ICollection<PrivacyViolation> violations)
        {
            if (!string.Equals(snapshot.InstanceId, state.TopInstanceId,
                    StringComparison.Ordinal) ||
                !string.Equals(snapshot.DefinitionId,
                    state.TopDefinition.CardId, StringComparison.Ordinal) ||
                snapshot.BackToken != null ||
                snapshot.Zone != state.Zone ||
                snapshot.Slot != state.Slot ||
                snapshot.Orientation != state.Orientation ||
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

            if (ContainsRawIdentity(token, hiddenInstanceId) ||
                ContainsRawIdentity(token, hiddenDefinitionId) ||
                !tokens.Add(token))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.OpaqueTokenInvalid,
                    path,
                    "A back token is reversible or reused."));
            }
        }

        private static void ValidateSession(
            PlayerSnapshot snapshot,
            MatchState state,
            PlayerId viewer,
            ICollection<PrivacyViolation> violations)
        {
            bool shouldExist = state.PendingEffectSession != null &&
                state.PendingEffectSession.Owner == viewer;
            if ((snapshot.PendingEffectSession != null) != shouldExist)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.PrivateSessionExposed,
                    "PendingEffectSession",
                    "The private effect session has the wrong audience."));
            }

            if (snapshot.PendingEffectSession == null)
            {
                return;
            }

            var rawIds = new HashSet<string>(
                state.PendingEffectSession.CandidateInstanceIds,
                StringComparer.Ordinal);
            if (snapshot.PendingEffectSession.Candidates.Any(candidate =>
                rawIds.Contains(candidate.Token)))
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    "PendingEffectSession.Candidates",
                    "A session candidate token exposed a raw instance id."));
            }

            string source = state.PendingEffectSession.SourceInstanceId;
            bool sourceVisible = !string.IsNullOrWhiteSpace(source) &&
                SnapshotVisibility.VisiblePhysicalIds(
                    state, viewer).Contains(source);
            if (sourceVisible && !string.Equals(
                    snapshot.PendingEffectSession.SourceInstanceId,
                    source,
                    StringComparison.Ordinal))
            {
                AddMismatch(violations,
                    "PendingEffectSession.SourceInstanceId",
                    "A visible session source differs.");
            }
            else if (!sourceVisible &&
                snapshot.PendingEffectSession.SourceInstanceId != null)
            {
                violations.Add(new PrivacyViolation(
                    PrivacyViolationCode.HiddenInstanceExposed,
                    "PendingEffectSession.SourceInstanceId",
                    "A private session source exposed a hidden instance id."));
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
                    state.PendingAttack.DamageAmount)))
            {
                AddMismatch(violations, "PendingAttack",
                    "Pending attack differs.");
            }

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

            int expectedForgetCount = state.PublicCardReveals
                .Where(reveal => reveal.Revision + 1 == state.Revision &&
                    reveal.Lifetime == RevealLifetime.CurrentRevision &&
                    (reveal.Audience == RevealAudience.AllPlayers ||
                     reveal.Owner == viewer))
                .Sum(reveal => reveal.IdentityTokens.Count);
            if (snapshot.Events.Count != expectedForgetCount)
            {
                AddMismatch(violations, "Events",
                    "Reveal revocation count differs.");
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
                (rawValue.Length >= 8 && token.Contains(rawValue));
        }
    }
}
