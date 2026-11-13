using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum PlayerSnapshotEventType
    {
        ForgetRevealedIdentity
    }

    public sealed class PlayerSnapshot
    {
        internal PlayerSnapshot(
            string matchId,
            long revision,
            int turnNumber,
            PlayerId activePlayer,
            UAPhase phase,
            AttackStep attackStep,
            MatchOutcome outcome,
            PlayerId? winnerPlayer,
            IEnumerable<PlayerStateSnapshot> players,
            PendingDecisionSnapshot pendingDecision,
            PendingAttackSnapshot pendingAttack,
            TriggerCheckSnapshot pendingTriggerCheck,
            EffectSessionSnapshot pendingEffectSession,
            IEnumerable<TimedEffectSnapshot> timedEffects,
            IEnumerable<RevealedIdentitySnapshot> revealedIdentities,
            IEnumerable<PlayerSnapshotEvent> events,
            AttackEndQueueSnapshot pendingAttackEnd = null,
            IEnumerable<string> playableHandInstanceIds = null,
            IEnumerable<string> activatableMainInstanceIds = null,
            PlayerId? firstPlayer = null,
            OpeningDuelSnapshot openingDuel = null)
        {
            MatchId = matchId ?? throw new ArgumentNullException(nameof(matchId));
            Revision = revision;
            TurnNumber = turnNumber;
            ActivePlayer = activePlayer;
            FirstPlayer = firstPlayer ?? new PlayerId(0);
            OpeningDuel = openingDuel;
            Phase = phase;
            AttackStep = attackStep;
            Outcome = outcome;
            WinnerPlayer = winnerPlayer;
            Players = ReadOnly(players);
            PendingDecision = pendingDecision;
            PendingAttack = pendingAttack;
            PendingTriggerCheck = pendingTriggerCheck;
            PendingEffectSession = pendingEffectSession;
            TimedEffects = ReadOnly(timedEffects);
            RevealedIdentities = ReadOnly(revealedIdentities);
            Events = ReadOnly(events);
            PendingAttackEnd = pendingAttackEnd;
            PlayableHandInstanceIds = ReadOnlyInstanceIds(
                playableHandInstanceIds, nameof(playableHandInstanceIds));
            ActivatableMainInstanceIds = ReadOnlyInstanceIds(
                activatableMainInstanceIds,
                nameof(activatableMainInstanceIds));
        }

        public string MatchId { get; }

        public long Revision { get; }

        public int TurnNumber { get; }

        public PlayerId ActivePlayer { get; }

        public PlayerId FirstPlayer { get; }
        public OpeningDuelSnapshot OpeningDuel { get; }

        public UAPhase Phase { get; }

        public AttackStep AttackStep { get; }

        public MatchOutcome Outcome { get; }

        public PlayerId? WinnerPlayer { get; }

        public IReadOnlyList<PlayerStateSnapshot> Players { get; }

        public PendingDecisionSnapshot PendingDecision { get; }

        public PendingAttackSnapshot PendingAttack { get; }

        public TriggerCheckSnapshot PendingTriggerCheck { get; }

        public EffectSessionSnapshot PendingEffectSession { get; }

        public IReadOnlyList<TimedEffectSnapshot> TimedEffects { get; }

        public IReadOnlyList<RevealedIdentitySnapshot> RevealedIdentities
        {
            get;
        }

        public IReadOnlyList<PlayerSnapshotEvent> Events { get; }

        public AttackEndQueueSnapshot PendingAttackEnd { get; }

        public IReadOnlyList<string> PlayableHandInstanceIds { get; }

        public IReadOnlyList<string> ActivatableMainInstanceIds { get; }

        private static IReadOnlyList<T> ReadOnly<T>(IEnumerable<T> values)
        {
            return new ReadOnlyCollection<T>(
                (values ?? Enumerable.Empty<T>()).ToArray());
        }

        private static IReadOnlyList<string> ReadOnlyInstanceIds(
            IEnumerable<string> values,
            string parameterName)
        {
            string[] ids = (values ?? Enumerable.Empty<string>()).ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(
                    StringComparer.Ordinal).Count() != ids.Length)
            {
                throw new ArgumentException(
                    "Availability instance ids must be nonblank and unique.",
                    parameterName);
            }

            return new ReadOnlyCollection<string>(ids);
        }
    }

    public sealed class PlayerStateSnapshot
    {
        internal PlayerStateSnapshot(
            PlayerId id,
            int maximumActionPoints,
            int availableActionPoints,
            int generatedEnergyTotal,
            int turnsStarted,
            ZoneSnapshot deck,
            ZoneSnapshot hand,
            ZoneSnapshot life,
            ZoneSnapshot revealedLife,
            ZoneSnapshot frontLine,
            ZoneSnapshot energyLine,
            ZoneSnapshot outside,
            ZoneSnapshot removed)
        {
            Id = id;
            MaximumActionPoints = maximumActionPoints;
            AvailableActionPoints = availableActionPoints;
            GeneratedEnergyTotal = generatedEnergyTotal;
            TurnsStarted = turnsStarted;
            Deck = deck ?? throw new ArgumentNullException(nameof(deck));
            Hand = hand ?? throw new ArgumentNullException(nameof(hand));
            Life = life ?? throw new ArgumentNullException(nameof(life));
            RevealedLife = revealedLife ??
                throw new ArgumentNullException(nameof(revealedLife));
            FrontLine = frontLine ??
                throw new ArgumentNullException(nameof(frontLine));
            EnergyLine = energyLine ??
                throw new ArgumentNullException(nameof(energyLine));
            Outside = outside ?? throw new ArgumentNullException(nameof(outside));
            Removed = removed ?? throw new ArgumentNullException(nameof(removed));
        }

        public PlayerId Id { get; }

        public int MaximumActionPoints { get; }

        public int AvailableActionPoints { get; }

        public int GeneratedEnergyTotal { get; }

        public int TurnsStarted { get; }

        public ZoneSnapshot Deck { get; }

        public ZoneSnapshot Hand { get; }

        public ZoneSnapshot Life { get; }

        public ZoneSnapshot RevealedLife { get; }

        public ZoneSnapshot FrontLine { get; }

        public ZoneSnapshot EnergyLine { get; }

        public ZoneSnapshot Outside { get; }

        public ZoneSnapshot Removed { get; }
    }

    public sealed class ZoneSnapshot
    {
        internal ZoneSnapshot(int count, IEnumerable<CardSnapshot> cards)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            Count = count;
            Cards = new ReadOnlyCollection<CardSnapshot>(
                (cards ?? Enumerable.Empty<CardSnapshot>()).ToArray());
        }

        public int Count { get; }

        public IReadOnlyList<CardSnapshot> Cards { get; }
    }

    public sealed class CardSnapshot
    {
        internal CardSnapshot(
            string instanceId,
            string definitionId,
            string backToken,
            PlayerId owner,
            PlayerId controller,
            CardZone zone,
            int slot,
            CardOrientation orientation,
            bool raidAbilitiesEnabled,
            IEnumerable<CardLayerSnapshot> raidLayers,
            IEnumerable<CardLayerSnapshot> faceDownAttachments,
            IEnumerable<CardModifierSnapshot> modifiers,
            int? printedBP = null,
            int? currentBP = null)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId;
            BackToken = backToken;
            Owner = owner;
            Controller = controller;
            Zone = zone;
            Slot = slot;
            Orientation = orientation;
            RaidAbilitiesEnabled = raidAbilitiesEnabled;
            RaidLayers = new ReadOnlyCollection<CardLayerSnapshot>(
                (raidLayers ?? Enumerable.Empty<CardLayerSnapshot>()).ToArray());
            FaceDownAttachments = new ReadOnlyCollection<CardLayerSnapshot>(
                (faceDownAttachments ??
                    Enumerable.Empty<CardLayerSnapshot>()).ToArray());
            Modifiers = new ReadOnlyCollection<CardModifierSnapshot>(
                (modifiers ?? Enumerable.Empty<CardModifierSnapshot>()).ToArray());
            PrintedBP = printedBP;
            CurrentBP = currentBP;
        }

        public string InstanceId { get; }

        public string DefinitionId { get; }

        public string BackToken { get; }

        public PlayerId Owner { get; }

        public PlayerId Controller { get; }

        public CardZone Zone { get; }

        public int Slot { get; }

        public CardOrientation Orientation { get; }

        public bool RaidAbilitiesEnabled { get; }

        public IReadOnlyList<CardLayerSnapshot> RaidLayers { get; }

        public IReadOnlyList<CardLayerSnapshot> FaceDownAttachments { get; }

        public IReadOnlyList<CardModifierSnapshot> Modifiers { get; }

        public int? PrintedBP { get; }

        public int? CurrentBP { get; }
    }

    public sealed class CardLayerSnapshot
    {
        internal CardLayerSnapshot(
            string instanceId,
            string definitionId,
            string backToken,
            PlayerId owner,
            PlayerId controller)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId;
            BackToken = backToken;
            Owner = owner;
            Controller = controller;
        }

        public string InstanceId { get; }

        public string DefinitionId { get; }

        public string BackToken { get; }

        public PlayerId Owner { get; }

        public PlayerId Controller { get; }
    }

    public sealed class CardModifierSnapshot
    {
        internal CardModifierSnapshot(
            string id,
            int bpDelta,
            int generatedEnergyTotal,
            IEnumerable<EnergyColorSnapshot> generatedEnergyColors,
            IEnumerable<Keyword> grantedKeywords,
            EffectExpiry expiry)
        {
            Id = id;
            BPDelta = bpDelta;
            GeneratedEnergyTotal = generatedEnergyTotal;
            GeneratedEnergyColors = new ReadOnlyCollection<EnergyColorSnapshot>(
                generatedEnergyColors.ToArray());
            GrantedKeywords = new ReadOnlyCollection<Keyword>(
                grantedKeywords.ToArray());
            Expiry = expiry;
        }

        public string Id { get; }

        public int BPDelta { get; }

        public int GeneratedEnergyTotal { get; }

        public IReadOnlyList<EnergyColorSnapshot> GeneratedEnergyColors
        {
            get;
        }

        public IReadOnlyList<Keyword> GrantedKeywords { get; }

        public EffectExpiry Expiry { get; }
    }

    public sealed class EnergyColorSnapshot
    {
        internal EnergyColorSnapshot(UAColor color, int amount)
        {
            Color = color;
            Amount = amount;
        }

        public UAColor Color { get; }

        public int Amount { get; }
    }

    public sealed class PendingDecisionSnapshot
    {
        internal PendingDecisionSnapshot(DecisionKind kind, PlayerId player)
        {
            Kind = kind;
            Player = player;
        }

        public DecisionKind Kind { get; }

        public PlayerId Player { get; }
    }

    public sealed class AttackEndQueueSnapshot
    {
        internal AttackEndQueueSnapshot(
            PlayerId owner,
            IEnumerable<string> candidateInstanceIds,
            string currentSourceInstanceId)
        {
            string[] candidates = (candidateInstanceIds ??
                Enumerable.Empty<string>()).ToArray();
            if (candidates.Length == 0 || candidates.Any(
                    string.IsNullOrWhiteSpace) || candidates.Distinct(
                    StringComparer.Ordinal).Count() != candidates.Length ||
                (currentSourceInstanceId != null &&
                 (string.IsNullOrWhiteSpace(currentSourceInstanceId) ||
                  !candidates.Contains(currentSourceInstanceId,
                    StringComparer.Ordinal))))
            {
                throw new ArgumentException(
                    "Attack End candidates must be unique public instances.",
                    nameof(candidateInstanceIds));
            }

            Owner = owner;
            CandidateInstanceIds = new ReadOnlyCollection<string>(candidates);
            CurrentSourceInstanceId = currentSourceInstanceId;
        }

        public PlayerId Owner { get; }

        public IReadOnlyList<string> CandidateInstanceIds { get; }

        public string CurrentSourceInstanceId { get; }
    }

    public sealed class EffectSessionSnapshot
    {
        internal EffectSessionSnapshot(
            EffectSessionView view,
            string visibleSourceInstanceId,
            IEnumerable<EffectSessionCandidateSnapshot> candidates)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            Id = view.Id;
            RuleId = view.RuleId;
            SourceInstanceId = visibleSourceInstanceId;
            Owner = view.Owner;
            Step = view.Step;
            StepId = view.StepId;
            ChoiceKind = view.ChoiceKind;
            MinimumSelections = view.MinimumSelections;
            MaximumSelections = view.MaximumSelections;
            IsOptional = view.IsOptional;
            DeadlineUtcTicks = view.DeadlineUtcTicks;
            Candidates = new ReadOnlyCollection<EffectSessionCandidateSnapshot>(
                candidates.ToArray());
        }

        internal EffectSessionSnapshot(
            string id,
            string ruleId,
            string visibleSourceInstanceId,
            PlayerId owner,
            int step,
            string stepId,
            EffectChoiceKind choiceKind,
            int minimumSelections,
            int maximumSelections,
            bool isOptional,
            long? deadlineUtcTicks,
            IEnumerable<EffectSessionCandidateSnapshot> candidates)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            RuleId = ruleId ?? throw new ArgumentNullException(nameof(ruleId));
            SourceInstanceId = visibleSourceInstanceId;
            Owner = owner;
            Step = step;
            StepId = stepId ?? throw new ArgumentNullException(nameof(stepId));
            ChoiceKind = choiceKind;
            MinimumSelections = minimumSelections;
            MaximumSelections = maximumSelections;
            IsOptional = isOptional;
            DeadlineUtcTicks = deadlineUtcTicks;
            Candidates = new ReadOnlyCollection<EffectSessionCandidateSnapshot>(
                (candidates ?? Enumerable.Empty<
                    EffectSessionCandidateSnapshot>()).ToArray());
        }

        public string Id { get; }

        public string RuleId { get; }

        public string SourceInstanceId { get; }

        public PlayerId Owner { get; }

        public int Step { get; }

        public string StepId { get; }

        public EffectChoiceKind ChoiceKind { get; }

        public int MinimumSelections { get; }

        public int MaximumSelections { get; }

        public bool IsOptional { get; }

        public long? DeadlineUtcTicks { get; }

        public IReadOnlyList<EffectSessionCandidateSnapshot> Candidates
        {
            get;
        }
    }

    public sealed class EffectSessionCandidateSnapshot
    {
        internal EffectSessionCandidateSnapshot(
            string token,
            string definitionId,
            string displayText)
        {
            Token = token ?? string.Empty;
            DefinitionId = definitionId;
            DisplayText = displayText;
        }

        public string Token { get; }

        public string DefinitionId { get; }

        public string DisplayText { get; }
    }

    public sealed class PendingAttackSnapshot
    {
        internal PendingAttackSnapshot(
            PlayerId attackingPlayer,
            PlayerId defendingPlayer,
            string attackerInstanceId,
            string blockerInstanceId,
            int damageAmount,
            IEnumerable<string> reservedLifeBackTokens = null,
            int directHitTargetCount = 0,
            int effectiveImpactTargetCount = 0)
        {
            if (directHitTargetCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(directHitTargetCount));
            }
            if (effectiveImpactTargetCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(effectiveImpactTargetCount));
            }

            AttackingPlayer = attackingPlayer;
            DefendingPlayer = defendingPlayer;
            AttackerInstanceId = attackerInstanceId;
            BlockerInstanceId = blockerInstanceId;
            DamageAmount = damageAmount;
            DirectHitTargetCount = directHitTargetCount;
            EffectiveImpactTargetCount = effectiveImpactTargetCount;
            ReservedLifeBackTokens = new ReadOnlyCollection<string>(
                (reservedLifeBackTokens ?? Enumerable.Empty<string>())
                    .ToArray());
        }

        public PlayerId AttackingPlayer { get; }

        public PlayerId DefendingPlayer { get; }

        public string AttackerInstanceId { get; }

        public string BlockerInstanceId { get; }

        public int DamageAmount { get; }

        public int DirectHitTargetCount { get; }

        public int EffectiveImpactTargetCount { get; }

        public IReadOnlyList<string> ReservedLifeBackTokens { get; }
    }

    public sealed class TriggerCheckSnapshot
    {
        internal TriggerCheckSnapshot(
            PlayerId damageSourcePlayer,
            PlayerId damagedPlayer,
            IEnumerable<string> revealedInstanceIds,
            IEnumerable<string> orderedTriggerInstanceIds,
            int nextTriggerIndex,
            string currentTriggerInstanceId)
        {
            DamageSourcePlayer = damageSourcePlayer;
            DamagedPlayer = damagedPlayer;
            RevealedInstanceIds = new ReadOnlyCollection<string>(
                revealedInstanceIds.ToArray());
            OrderedTriggerInstanceIds = new ReadOnlyCollection<string>(
                orderedTriggerInstanceIds.ToArray());
            NextTriggerIndex = nextTriggerIndex;
            CurrentTriggerInstanceId = currentTriggerInstanceId;
        }

        public PlayerId DamageSourcePlayer { get; }

        public PlayerId DamagedPlayer { get; }

        public IReadOnlyList<string> RevealedInstanceIds { get; }

        public IReadOnlyList<string> OrderedTriggerInstanceIds { get; }

        public int NextTriggerIndex { get; }

        public string CurrentTriggerInstanceId { get; }
    }

    public sealed class TimedEffectSnapshot
    {
        internal TimedEffectSnapshot(
            string id,
            PlayerId owner,
            EffectExpiry expiry)
        {
            Id = id;
            Owner = owner;
            Expiry = expiry;
        }

        public string Id { get; }

        public PlayerId Owner { get; }

        public EffectExpiry Expiry { get; }
    }

    public sealed class RevealedIdentitySnapshot
    {
        internal RevealedIdentitySnapshot(
            PlayerId owner,
            string identityToken,
            string definitionId,
            RevealAudience audience,
            RevealLifetime lifetime,
            long revision)
        {
            Owner = owner;
            IdentityToken = identityToken;
            DefinitionId = definitionId;
            Audience = audience;
            Lifetime = lifetime;
            Revision = revision;
        }

        public PlayerId Owner { get; }

        public string IdentityToken { get; }

        public string DefinitionId { get; }

        public RevealAudience Audience { get; }

        public RevealLifetime Lifetime { get; }

        public long Revision { get; }
    }

    public sealed class PlayerSnapshotEvent
    {
        internal PlayerSnapshotEvent(
            long revision,
            int eventIndex,
            PlayerSnapshotEventType type,
            string identityToken,
            RevealAudience audience)
        {
            Revision = revision;
            EventIndex = eventIndex;
            Type = type;
            IdentityToken = identityToken;
            Audience = audience;
        }

        public long Revision { get; }

        public int EventIndex { get; }

        public PlayerSnapshotEventType Type { get; }

        public string IdentityToken { get; }

        public RevealAudience Audience { get; }
    }
}
