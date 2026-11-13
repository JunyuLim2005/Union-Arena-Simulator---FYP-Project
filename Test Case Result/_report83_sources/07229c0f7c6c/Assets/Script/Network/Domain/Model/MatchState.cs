using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public readonly struct PlayerId : IEquatable<PlayerId>
    {
        public PlayerId(int value)
        {
            if (value < 0 || value > 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "UA matches have exactly players 0 and 1.");
            }

            Value = value;
        }

        public int Value { get; }

        public bool Equals(PlayerId other)
        {
            return Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return obj is PlayerId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Value;
        }

        public override string ToString()
        {
            return $"Player {Value}";
        }

        public static bool operator ==(PlayerId left, PlayerId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PlayerId left, PlayerId right)
        {
            return !left.Equals(right);
        }
    }

    public enum UAPhase
    {
        Start = 0,
        Move = 1,
        Main = 2,
        Attack = 3,
        End = 4,
        Draw = 5
    }

    public enum AttackStep
    {
        None = 0,
        Declared = 1,
        WhenAttacking = 2,
        AwaitingBlock = 3,
        WhenBlocking = 4,
        ResolveBattleOrDamage = 5,
        TriggerCheck = 6,
        AttackEnd = 7,
        SelectingInitialLife = 8,
        AwaitingBlockDecision = 9,
        SelectingBlocker = 10,
        AdjustingImpactLife = 11
    }

    public enum DecisionKind
    {
        Mulligan,
        ExtraDraw
    }

    public enum EffectSessionKind
    {
        Generic,
        HandLimit,
        LifeDamageSelection,
        LifeTriggerOrder,
        ActiveTriggerTarget,
        ColorTriggerTarget,
        SpecialTriggerTarget,
        RaidTriggerChoice
    }

    public enum RejectReason
    {
        None,
        MatchMismatch,
        DuplicateAction,
        StaleRevision,
        FutureRevision,
        WrongPlayer,
        WrongPhase,
        PendingDecision,
        PendingEffectSession,
        NoPendingDecision,
        DecisionMismatch,
        EffectSessionMismatch,
        InvalidSelection,
        IncompleteOrdering,
        InsufficientActionPoints,
        InsufficientEnergy,
        EmptyDeck,
        InvalidZone,
        InvalidTarget,
        LineCapacityExceeded,
        InvalidCommand,
        InvalidState,
        RuleError,
        OncePerTurnUsed
    }

    public enum MatchOutcome
    {
        InProgress,
        PlayerZeroWon,
        PlayerOneWon,
        Draw
    }

    public enum EffectExpiry
    {
        EndOfMain,
        EndOfTurn,
        NextTurnStart,
        NextActivation
    }

    public enum RevealAudience
    {
        AllPlayers,
        OwnerOnly
    }

    public enum RevealLifetime
    {
        CurrentRevision
    }

    public sealed class PendingDecisionState
    {
        public PendingDecisionState(DecisionKind kind, PlayerId player)
        {
            Kind = kind;
            Player = player;
        }

        public DecisionKind Kind { get; }

        public PlayerId Player { get; }
    }

    public sealed class PendingAttackState
    {
        private readonly List<string> reservedLifeInstanceIds = new();

        public PendingAttackState(
            PlayerId attackingPlayer,
            PlayerId defendingPlayer,
            string attackerInstanceId)
        {
            if (string.IsNullOrWhiteSpace(attackerInstanceId))
            {
                throw new ArgumentException(
                    "An attacker instance id is required.",
                    nameof(attackerInstanceId));
            }

            AttackingPlayer = attackingPlayer;
            DefendingPlayer = defendingPlayer;
            AttackerInstanceId = attackerInstanceId;
        }

        public PlayerId AttackingPlayer { get; }

        public PlayerId DefendingPlayer { get; }

        public string AttackerInstanceId { get; }

        public string BlockerInstanceId { get; internal set; }

        public int DamageAmount { get; internal set; }

        public int DirectHitTargetCount { get; internal set; }

        public int EffectiveImpactTargetCount { get; internal set; }

        internal IReadOnlyList<string> ReservedLifeInstanceIds =>
            reservedLifeInstanceIds;

        internal void SetReservedLife(IEnumerable<string> instanceIds)
        {
            string[] ids = (instanceIds ?? throw new ArgumentNullException(
                nameof(instanceIds))).ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) ||
                ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
                throw new ArgumentException("Reserved Life ids must be unique.");
            reservedLifeInstanceIds.Clear();
            reservedLifeInstanceIds.AddRange(ids);
        }

        internal void ClearReservedLife() => reservedLifeInstanceIds.Clear();

        internal PendingAttackState DeepClone()
        {
            var clone = new PendingAttackState(
                AttackingPlayer,
                DefendingPlayer,
                AttackerInstanceId)
            {
                BlockerInstanceId = BlockerInstanceId,
                DamageAmount = DamageAmount,
                DirectHitTargetCount = DirectHitTargetCount,
                EffectiveImpactTargetCount = EffectiveImpactTargetCount
            };
            clone.SetReservedLife(reservedLifeInstanceIds);
            return clone;
        }
    }

    public sealed class AttackEndSourceState
    {
        internal AttackEndSourceState(string sourceInstanceId, PlayerId owner)
            : this(sourceInstanceId, owner, 0)
        {
        }

        internal AttackEndSourceState(
            string sourceInstanceId,
            PlayerId owner,
            long fieldResidencyGeneration)
        {
            SourceInstanceId = sourceInstanceId ?? throw new ArgumentNullException(
                nameof(sourceInstanceId));
            Owner = owner;
            FieldResidencyGeneration = fieldResidencyGeneration;
        }

        public string SourceInstanceId { get; }

        public PlayerId Owner { get; }

        internal long FieldResidencyGeneration { get; }
    }

    public sealed class AttackEndQueueState
    {
        private readonly List<AttackEndSourceState> remainingSources;

        internal AttackEndQueueState(
            PlayerId attackingPlayer,
            PlayerId defendingPlayer,
            IEnumerable<AttackEndSourceState> sources)
        {
            AttackingPlayer = attackingPlayer;
            DefendingPlayer = defendingPlayer;
            remainingSources = sources.ToList();
        }

        public PlayerId AttackingPlayer { get; }

        public PlayerId DefendingPlayer { get; }

        public IReadOnlyList<AttackEndSourceState> RemainingSources =>
            remainingSources;

        public string CurrentSourceInstanceId { get; internal set; }

        internal IReadOnlyList<AttackEndSourceState> CurrentOwnerSources()
        {
            AttackEndSourceState[] attacking = remainingSources
                .Where(item => item.Owner == AttackingPlayer)
                .ToArray();
            return attacking.Length > 0
                ? attacking
                : remainingSources.Where(item => item.Owner == DefendingPlayer)
                    .ToArray();
        }

        internal bool RemoveSource(string sourceInstanceId)
        {
            int index = remainingSources.FindIndex(item => string.Equals(
                item.SourceInstanceId,
                sourceInstanceId,
                StringComparison.Ordinal));
            if (index < 0)
            {
                return false;
            }

            remainingSources.RemoveAt(index);
            if (string.Equals(
                CurrentSourceInstanceId,
                sourceInstanceId,
                StringComparison.Ordinal))
            {
                CurrentSourceInstanceId = null;
            }
            return true;
        }

        internal bool IsValidFor(MatchState state)
        {
            PendingAttackState attack = state?.PendingAttack;
            return attack != null &&
                state.AttackStep == AttackStep.AttackEnd &&
                AttackingPlayer == attack.AttackingPlayer &&
                DefendingPlayer == attack.DefendingPlayer &&
                remainingSources.All(item => item != null &&
                    !string.IsNullOrWhiteSpace(item.SourceInstanceId) &&
                    item.FieldResidencyGeneration >= 0 &&
                    (item.Owner == AttackingPlayer ||
                     item.Owner == DefendingPlayer) &&
                    ContainsPhysicalInstance(state, item.SourceInstanceId)) &&
                remainingSources.Select(item => item.SourceInstanceId)
                    .Distinct(StringComparer.Ordinal).Count() ==
                    remainingSources.Count &&
                (remainingSources.Count > 0 ||
                 state.PendingEffectSession != null ||
                 state.CompletedEffectSession != null) &&
                (CurrentSourceInstanceId == null ||
                 remainingSources.Any(item => string.Equals(
                    item.SourceInstanceId,
                    CurrentSourceInstanceId,
                    StringComparison.Ordinal)));
        }

        internal AttackEndQueueState DeepClone() => new(
            AttackingPlayer,
            DefendingPlayer,
            remainingSources.Select(item => new AttackEndSourceState(
                item.SourceInstanceId,
                item.Owner,
                item.FieldResidencyGeneration)))
        {
            CurrentSourceInstanceId = CurrentSourceInstanceId
        };

        private static bool ContainsPhysicalInstance(
            MatchState state,
            string sourceInstanceId)
        {
            return state.Players.SelectMany(player => player.Deck
                    .Concat(player.Hand)
                    .Concat(player.Life)
                    .Concat(player.RevealedLife)
                    .Concat(player.FrontLine)
                    .Concat(player.EnergyLine)
                    .Concat(player.Outside)
                    .Concat(player.Removed))
                .Any(card => card.RaidStack.Concat(card.FaceDownCards).Any(
                    layer => string.Equals(
                        layer.InstanceId,
                        sourceInstanceId,
                        StringComparison.Ordinal)));
        }
    }

    public sealed class TriggerCheckState
    {
        private readonly List<string> revealedInstanceIds;
        private readonly List<string> orderedTriggerInstanceIds;

        public TriggerCheckState(
            PlayerId damageSourcePlayer,
            PlayerId damagedPlayer,
            IEnumerable<string> revealedIds)
        {
            if (revealedIds == null)
            {
                throw new ArgumentNullException(nameof(revealedIds));
            }

            string[] ids = revealedIds.ToArray();
            if (ids.Length == 0 ||
                ids.Any(string.IsNullOrWhiteSpace) ||
                ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            {
                throw new ArgumentException(
                    "A Trigger Check requires unique revealed card ids.",
                    nameof(revealedIds));
            }

            DamageSourcePlayer = damageSourcePlayer;
            DamagedPlayer = damagedPlayer;
            revealedInstanceIds = new List<string>(ids);
            orderedTriggerInstanceIds = new List<string>();
        }

        public PlayerId DamageSourcePlayer { get; }

        public PlayerId DamagedPlayer { get; }

        public IReadOnlyList<string> RevealedInstanceIds =>
            revealedInstanceIds;

        public IReadOnlyList<string> OrderedTriggerInstanceIds =>
            orderedTriggerInstanceIds;

        public int NextTriggerIndex { get; internal set; }

        public string CurrentTriggerInstanceId { get; internal set; }

        internal void SetOrder(IEnumerable<string> orderedIds)
        {
            orderedTriggerInstanceIds.Clear();
            orderedTriggerInstanceIds.AddRange(orderedIds);
            NextTriggerIndex = 0;
            CurrentTriggerInstanceId = null;
        }

        internal TriggerCheckState DeepClone()
        {
            var clone = new TriggerCheckState(
                DamageSourcePlayer,
                DamagedPlayer,
                revealedInstanceIds);
            clone.orderedTriggerInstanceIds.AddRange(
                orderedTriggerInstanceIds);
            clone.NextTriggerIndex = NextTriggerIndex;
            clone.CurrentTriggerInstanceId = CurrentTriggerInstanceId;
            return clone;
        }
    }

    public sealed class TimedEffectState
    {
        public TimedEffectState(
            string id,
            PlayerId owner,
            EffectExpiry expiry)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "A timed effect id is required.",
                    nameof(id));
            }

            Id = id;
            Owner = owner;
            Expiry = expiry;
        }

        public string Id { get; }

        public PlayerId Owner { get; }

        public EffectExpiry Expiry { get; }
    }

    public sealed class PublicCardRevealState
    {
        private readonly IReadOnlyList<string> instanceIds;
        private readonly IReadOnlyList<string> definitionIds;
        private readonly IReadOnlyList<string> identityTokens;
        private readonly long?[] revocationRevisions;

        internal PublicCardRevealState(
            PlayerId owner,
            IEnumerable<string> revealedInstanceIds,
            IEnumerable<string> revealedDefinitionIds,
            IEnumerable<string> revealedIdentityTokens,
            RevealAudience audience,
            RevealLifetime lifetime,
            long revision,
            IEnumerable<long?> revealedRevocationRevisions = null)
        {
            if (revealedInstanceIds == null)
            {
                throw new ArgumentNullException(
                    nameof(revealedInstanceIds));
            }

            if (revealedDefinitionIds == null)
            {
                throw new ArgumentNullException(
                    nameof(revealedDefinitionIds));
            }

            if (revealedIdentityTokens == null)
            {
                throw new ArgumentNullException(
                    nameof(revealedIdentityTokens));
            }

            string[] ids = revealedDefinitionIds.ToArray();
            string[] physicalIds = revealedInstanceIds.ToArray();
            string[] tokens = revealedIdentityTokens.ToArray();
            long?[] revocations = revealedRevocationRevisions == null
                ? new long?[ids.Length]
                : revealedRevocationRevisions.ToArray();
            if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace))
            {
                throw new ArgumentException(
                    "A public reveal requires printed card ids.",
                    nameof(revealedDefinitionIds));
            }

            if ((physicalIds.Length != 0 &&
                 (physicalIds.Length != ids.Length ||
                  tokens.Length != ids.Length)) ||
                (physicalIds.Length == 0 && tokens.Length != 0) ||
                revocations.Length != ids.Length ||
                revocations.Any(value => value.HasValue &&
                    value.Value <= revision) ||
                physicalIds.Any(string.IsNullOrWhiteSpace) ||
                tokens.Any(string.IsNullOrWhiteSpace) ||
                tokens.Distinct(StringComparer.Ordinal).Count() !=
                    tokens.Length ||
                physicalIds.Distinct(StringComparer.Ordinal).Count() !=
                    physicalIds.Length ||
                !Enum.IsDefined(typeof(RevealAudience), audience) ||
                !Enum.IsDefined(typeof(RevealLifetime), lifetime) ||
                revision < 0)
            {
                throw new ArgumentException(
                    "A public reveal requires valid scope and physical links.");
            }

            Owner = owner;
            instanceIds = Array.AsReadOnly(physicalIds);
            definitionIds = Array.AsReadOnly(ids);
            identityTokens = Array.AsReadOnly(tokens);
            revocationRevisions = revocations;
            Audience = audience;
            Lifetime = lifetime;
            Revision = revision;
        }

        public PlayerId Owner { get; }

        public IReadOnlyList<string> DefinitionIds => definitionIds;

        public RevealAudience Audience { get; }

        public RevealLifetime Lifetime { get; }

        public long Revision { get; private set; }

        internal IReadOnlyList<string> InstanceIds => instanceIds;

        internal IReadOnlyList<string> IdentityTokens => identityTokens;

        internal IReadOnlyList<long?> RevocationRevisions =>
            Array.AsReadOnly(revocationRevisions);

        internal void RevokeIdentity(int index, long revision)
        {
            if (index < 0 || index >= revocationRevisions.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            if (revision <= Revision)
            {
                throw new ArgumentOutOfRangeException(nameof(revision));
            }

            if (!revocationRevisions[index].HasValue)
            {
                revocationRevisions[index] = revision;
            }
        }

        internal void StampRevision(long revision)
        {
            if (revision < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(revision));
            }

            Revision = revision;
        }
    }

    public sealed class SetupResult
    {
        private SetupResult(bool accepted, RejectReason reason)
        {
            Accepted = accepted;
            Reason = reason;
        }

        public bool Accepted { get; }

        public RejectReason Reason { get; }

        internal static SetupResult Accept()
        {
            return new SetupResult(true, RejectReason.None);
        }

        internal static SetupResult Reject(RejectReason reason)
        {
            return new SetupResult(false, reason);
        }
    }

    public sealed class PhaseAdvanceResult
    {
        private PhaseAdvanceResult(bool accepted, RejectReason reason)
        {
            Accepted = accepted;
            Reason = reason;
        }

        public bool Accepted { get; }

        public RejectReason Reason { get; }

        internal static PhaseAdvanceResult Accept()
        {
            return new PhaseAdvanceResult(true, RejectReason.None);
        }

        internal static PhaseAdvanceResult Reject(RejectReason reason)
        {
            return new PhaseAdvanceResult(false, reason);
        }
    }

    public sealed class MatchState
    {
        private readonly PlayerMatchState[] players;
        private readonly List<int> randomBounds = new List<int>();
        private readonly List<string> processedActionIds =
            new List<string>();
        private readonly List<string> doubleBlockUsedInstanceIds =
            new List<string>();
        private readonly List<string> pendingSidelinedEffectInstanceIds =
            new List<string>();
        private readonly List<PublicCardRevealState> publicCardReveals =
            new List<PublicCardRevealState>();

        internal MatchState(
            string matchId,
            int seed,
            PlayerMatchState playerZero,
            PlayerMatchState playerOne)
        {
            MatchId = matchId ?? throw new ArgumentNullException(nameof(matchId));
            Seed = seed;
            players = new[]
            {
                playerZero ?? throw new ArgumentNullException(nameof(playerZero)),
                playerOne ?? throw new ArgumentNullException(nameof(playerOne))
            };
            ActivePlayer = new PlayerId(0);
            Phase = UAPhase.Start;
            AttackStep = AttackStep.None;
            Outcome = MatchOutcome.InProgress;
            TurnNumber = 1;
        }

        public string MatchId { get; }

        private long revision;

        public long Revision
        {
            get => revision;
            internal set
            {
                if (value < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                revision = value;
                RevokeExpiredRevealsForHiddenCards();
            }
        }

        public long SessionSequence { get; internal set; }

        public int Seed { get; }

        public int TurnNumber { get; internal set; }

        public PlayerId ActivePlayer { get; internal set; }

        public PlayerId FirstPlayer { get; internal set; } = new PlayerId(0);
        public OpeningDuelState OpeningDuel { get; internal set; }

        public UAPhase Phase { get; internal set; }

        public AttackStep AttackStep { get; internal set; }

        public MatchOutcome Outcome { get; internal set; }

        public PlayerId? WinnerPlayer { get; internal set; }

        public PendingDecisionState PendingDecision { get; internal set; }

        public EffectSessionState PendingEffectSession { get; internal set; }

        internal EffectSessionResolutionState CompletedEffectSession
        {
            get;
            set;
        }

        public PendingAttackState PendingAttack { get; internal set; }

        public AttackEndQueueState PendingAttackEndQueue { get; internal set; }

        public TriggerCheckState PendingTriggerCheck { get; internal set; }

        public List<TimedEffectState> TimedEffects { get; } =
            new List<TimedEffectState>();

        public IReadOnlyList<int> RandomDrawBounds => randomBounds;

        public IReadOnlyList<string> ProcessedActionIds => processedActionIds;

        public IReadOnlyList<string> DoubleBlockUsedInstanceIds =>
            doubleBlockUsedInstanceIds;

        public IReadOnlyList<string> PendingSidelinedEffectInstanceIds =>
            pendingSidelinedEffectInstanceIds;

        public IReadOnlyList<PublicCardRevealState> PublicCardReveals =>
            publicCardReveals;

        public IReadOnlyList<PlayerMatchState> Players => players;

        public PlayerMatchState Player(int index)
        {
            if (index < 0 || index >= players.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return players[index];
        }

        public PlayerMatchState Player(PlayerId player)
        {
            return players[player.Value];
        }

        public PlayerId OpponentOf(PlayerId player)
        {
            return new PlayerId(1 - player.Value);
        }

        internal int NextRandom(int maximumExclusive)
        {
            if (maximumExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumExclusive));
            }

            var random = new Random(Seed);
            foreach (int bound in randomBounds)
            {
                random.Next(bound);
            }

            int value = random.Next(maximumExclusive);
            randomBounds.Add(maximumExclusive);
            return value;
        }

        internal MatchState DeepClone()
        {
            var clone = new MatchState(
                MatchId,
                Seed,
                ClonePlayer(players[0]),
                ClonePlayer(players[1]))
            {
                Revision = Revision,
                SessionSequence = SessionSequence,
                TurnNumber = TurnNumber,
                ActivePlayer = ActivePlayer,
                FirstPlayer = FirstPlayer,
                OpeningDuel = OpeningDuel?.DeepClone(),
                Phase = Phase,
                AttackStep = AttackStep,
                Outcome = Outcome,
                WinnerPlayer = WinnerPlayer,
                PendingDecision = CloneDecision(PendingDecision),
                PendingEffectSession = CloneSession(PendingEffectSession),
                CompletedEffectSession =
                    CompletedEffectSession?.DeepClone(),
                PendingAttack = PendingAttack?.DeepClone(),
                PendingAttackEndQueue = PendingAttackEndQueue?.DeepClone(),
                PendingTriggerCheck = PendingTriggerCheck?.DeepClone()
            };

            clone.randomBounds.AddRange(randomBounds);
            clone.processedActionIds.AddRange(processedActionIds);
            clone.doubleBlockUsedInstanceIds.AddRange(
                doubleBlockUsedInstanceIds);
            clone.pendingSidelinedEffectInstanceIds.AddRange(
                pendingSidelinedEffectInstanceIds);
            foreach (PublicCardRevealState reveal in publicCardReveals)
            {
                clone.publicCardReveals.Add(new PublicCardRevealState(
                    reveal.Owner,
                    reveal.InstanceIds,
                    reveal.DefinitionIds,
                    reveal.IdentityTokens,
                    reveal.Audience,
                    reveal.Lifetime,
                    reveal.Revision,
                    reveal.RevocationRevisions));
            }
            foreach (TimedEffectState effect in TimedEffects)
            {
                clone.TimedEffects.Add(new TimedEffectState(
                    effect.Id,
                    effect.Owner,
                    effect.Expiry));
            }

            return clone;
        }

        internal void CommitFrom(MatchState source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (!string.Equals(MatchId, source.MatchId, StringComparison.Ordinal) ||
                Seed != source.Seed)
            {
                throw new InvalidOperationException(
                    "Cannot commit a different match into this state.");
            }

            Revision = source.Revision;
            SessionSequence = source.SessionSequence;
            TurnNumber = source.TurnNumber;
            ActivePlayer = source.ActivePlayer;
            FirstPlayer = source.FirstPlayer;
            OpeningDuel = source.OpeningDuel?.DeepClone();
            Phase = source.Phase;
            AttackStep = source.AttackStep;
            Outcome = source.Outcome;
            WinnerPlayer = source.WinnerPlayer;
            PendingDecision = CloneDecision(source.PendingDecision);
            PendingEffectSession = CloneSession(source.PendingEffectSession);
            CompletedEffectSession =
                source.CompletedEffectSession?.DeepClone();
            PendingAttack = source.PendingAttack?.DeepClone();
            PendingAttackEndQueue = source.PendingAttackEndQueue?.DeepClone();
            PendingTriggerCheck = source.PendingTriggerCheck?.DeepClone();

            CopyPlayer(players[0], source.players[0]);
            CopyPlayer(players[1], source.players[1]);

            randomBounds.Clear();
            randomBounds.AddRange(source.randomBounds);
            processedActionIds.Clear();
            processedActionIds.AddRange(source.processedActionIds);
            doubleBlockUsedInstanceIds.Clear();
            doubleBlockUsedInstanceIds.AddRange(
                source.doubleBlockUsedInstanceIds);
            pendingSidelinedEffectInstanceIds.Clear();
            pendingSidelinedEffectInstanceIds.AddRange(
                source.pendingSidelinedEffectInstanceIds);
            publicCardReveals.Clear();
            foreach (PublicCardRevealState reveal in source.publicCardReveals)
            {
                publicCardReveals.Add(new PublicCardRevealState(
                    reveal.Owner,
                    reveal.InstanceIds,
                    reveal.DefinitionIds,
                    reveal.IdentityTokens,
                    reveal.Audience,
                    reveal.Lifetime,
                    reveal.Revision,
                    reveal.RevocationRevisions));
            }
            TimedEffects.Clear();
            foreach (TimedEffectState effect in source.TimedEffects)
            {
                TimedEffects.Add(new TimedEffectState(
                    effect.Id,
                    effect.Owner,
                    effect.Expiry));
            }
        }

        internal void RecordProcessedAction(string actionId)
        {
            processedActionIds.Add(actionId);
        }

        internal string NextSessionId(string purpose)
        {
            if (string.IsNullOrWhiteSpace(purpose))
            {
                throw new ArgumentException(
                    "A session purpose is required.",
                    nameof(purpose));
            }

            SessionSequence = checked(SessionSequence + 1);
            return $"{MatchId}:{purpose}:s" +
                SessionSequence.ToString(CultureInfo.InvariantCulture);
        }

        internal bool RecordFirstDoubleBlock(string instanceId)
        {
            if (doubleBlockUsedInstanceIds.Contains(
                    instanceId,
                    StringComparer.Ordinal))
            {
                return false;
            }

            doubleBlockUsedInstanceIds.Add(instanceId);
            return true;
        }

        internal void ClearDoubleBlockUsage()
        {
            doubleBlockUsedInstanceIds.Clear();
        }

        internal void QueueSidelinedEffect(string instanceId)
        {
            if (string.IsNullOrWhiteSpace(instanceId) ||
                pendingSidelinedEffectInstanceIds.Contains(
                    instanceId, StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    "A queued sidelined effect requires a unique instance.");
            }

            pendingSidelinedEffectInstanceIds.Add(instanceId);
        }

        internal bool TryDequeueSidelinedEffect(out string instanceId)
        {
            if (pendingSidelinedEffectInstanceIds.Count == 0)
            {
                instanceId = null;
                return false;
            }

            instanceId = pendingSidelinedEffectInstanceIds[0];
            pendingSidelinedEffectInstanceIds.RemoveAt(0);
            return true;
        }

        internal void ClearPendingSidelinedEffects()
        {
            pendingSidelinedEffectInstanceIds.Clear();
        }

        internal void RecordPublicCardReveal(
            PlayerId owner,
            IEnumerable<CardState> cards,
            RevealAudience audience,
            RevealLifetime lifetime)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            CardState[] revealed = cards.ToArray();
            publicCardReveals.Add(new PublicCardRevealState(
                owner,
                revealed.Select(card => card?.TopInstanceId),
                revealed.Select(card => card?.DefinitionId),
                revealed.Select(card => card?.HiddenZoneToken),
                audience,
                lifetime,
                Revision));
        }

        internal void StampPublicRevealsFrom(
            int firstRevealIndex,
            long revision)
        {
            if (firstRevealIndex < 0 ||
                firstRevealIndex > publicCardReveals.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(firstRevealIndex));
            }

            for (int index = firstRevealIndex;
                index < publicCardReveals.Count;
                index++)
            {
                publicCardReveals[index].StampRevision(revision);
            }
        }

        private void RevokeExpiredRevealsForHiddenCards()
        {
            foreach (PublicCardRevealState reveal in publicCardReveals)
            {
                if (reveal.Lifetime != RevealLifetime.CurrentRevision ||
                    reveal.Revision >= revision)
                {
                    continue;
                }

                for (int index = 0;
                    index < reveal.InstanceIds.Count;
                    index++)
                {
                    if (!reveal.RevocationRevisions[index].HasValue &&
                        IsIdentityCurrentlyHidden(
                            reveal.InstanceIds[index]))
                    {
                        reveal.RevokeIdentity(index, revision);
                    }
                }
            }
        }

        internal bool IsIdentityCurrentlyHidden(string instanceId)
        {
            if (string.IsNullOrWhiteSpace(instanceId))
            {
                return false;
            }

            foreach (PlayerMatchState player in players)
            {
                foreach (CardState card in player.Deck
                    .Concat(player.Hand)
                    .Concat(player.Life))
                {
                    if (ContainsIdentity(card, instanceId))
                    {
                        return true;
                    }
                }

                foreach (CardState card in player.RevealedLife
                    .Concat(player.FrontLine)
                    .Concat(player.EnergyLine)
                    .Concat(player.Outside)
                    .Concat(player.Removed))
                {
                    if (card.FaceDownCards.Any(layer => string.Equals(
                            layer.InstanceId,
                            instanceId,
                            StringComparison.Ordinal)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool ContainsIdentity(
            CardState card,
            string instanceId)
        {
            return card.RaidStack.Concat(card.FaceDownCards).Any(layer =>
                string.Equals(
                    layer.InstanceId,
                    instanceId,
                    StringComparison.Ordinal));
        }

        private static PendingDecisionState CloneDecision(
            PendingDecisionState source)
        {
            return source == null
                ? null
                : new PendingDecisionState(source.Kind, source.Player);
        }

        private static EffectSessionState CloneSession(
            EffectSessionState source)
        {
            return source?.DeepClone();
        }

        private static PlayerMatchState ClonePlayer(PlayerMatchState source)
        {
            var clone = new PlayerMatchState(source.Id);
            CopyPlayer(clone, source);
            return clone;
        }

        private static void CopyPlayer(
            PlayerMatchState destination,
            PlayerMatchState source)
        {
            if (destination.Id != source.Id)
            {
                throw new InvalidOperationException(
                    "Cannot commit a different player into this seat.");
            }

            destination.MaximumActionPoints = source.MaximumActionPoints;
            destination.AvailableActionPoints = source.AvailableActionPoints;
            destination.TurnsStarted = source.TurnsStarted;
            destination.ClearFreeHandPlayNames();
            foreach (string name in source.FreeHandPlayNamesThisTurn)
            {
                destination.RecordFreeHandPlay(name);
            }
            CopyCards(destination.Deck, source.Deck);
            CopyCards(destination.Hand, source.Hand);
            CopyCards(destination.Life, source.Life);
            CopyCards(destination.RevealedLife, source.RevealedLife);
            CopyCards(destination.FrontLine, source.FrontLine);
            CopyCards(destination.EnergyLine, source.EnergyLine);
            CopyCards(destination.Outside, source.Outside);
            CopyCards(destination.Removed, source.Removed);
        }

        private static void CopyCards(
            List<CardState> destination,
            IEnumerable<CardState> source)
        {
            destination.Clear();
            foreach (CardState card in source)
            {
                destination.Add(card.DeepClone());
            }
        }
    }
}
