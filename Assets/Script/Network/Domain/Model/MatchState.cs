using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
        Start,
        Move,
        Main,
        Attack,
        End
    }

    public enum AttackStep
    {
        None,
        Declared,
        WhenAttacking,
        AwaitingBlock,
        WhenBlocking,
        ResolveBattleOrDamage,
        TriggerCheck,
        AttackEnd
    }

    public enum DecisionKind
    {
        Mulligan,
        ExtraDraw
    }

    public enum RejectReason
    {
        None,
        WrongPlayer,
        WrongPhase,
        PendingDecision,
        PendingEffectSession,
        NoPendingDecision,
        DecisionMismatch,
        EffectSessionMismatch,
        InvalidSelection,
        InsufficientActionPoints,
        EmptyDeck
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
        EndOfTurn,
        NextTurnStart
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

    public sealed class EffectSessionState
    {
        public EffectSessionState(
            string id,
            PlayerId owner,
            int requiredSelectionCount,
            IEnumerable<string> candidateInstanceIds)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(id));
            }

            if (requiredSelectionCount < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(requiredSelectionCount));
            }

            if (candidateInstanceIds == null)
            {
                throw new ArgumentNullException(nameof(candidateInstanceIds));
            }

            string[] candidates = candidateInstanceIds.ToArray();
            if (requiredSelectionCount > candidates.Length)
            {
                throw new ArgumentException(
                    "The required selection exceeds the candidates.",
                    nameof(requiredSelectionCount));
            }

            Id = id;
            Owner = owner;
            RequiredSelectionCount = requiredSelectionCount;
            CandidateInstanceIds = new ReadOnlyCollection<string>(candidates);
        }

        public string Id { get; }

        public PlayerId Owner { get; }

        public int RequiredSelectionCount { get; }

        public IReadOnlyList<string> CandidateInstanceIds { get; }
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

        public long Revision { get; internal set; }

        public int Seed { get; }

        public int TurnNumber { get; internal set; }

        public PlayerId ActivePlayer { get; internal set; }

        public UAPhase Phase { get; internal set; }

        public AttackStep AttackStep { get; internal set; }

        public MatchOutcome Outcome { get; internal set; }

        public PlayerId? WinnerPlayer { get; internal set; }

        public PendingDecisionState PendingDecision { get; internal set; }

        public EffectSessionState PendingEffectSession { get; internal set; }

        public List<TimedEffectState> TimedEffects { get; } =
            new List<TimedEffectState>();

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
    }
}
