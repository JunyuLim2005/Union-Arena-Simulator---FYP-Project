using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum MatchCommandType
    {
        AdvancePhase,
        DecideMulligan,
        DecideExtraDraw,
        ResolveHandLimit,
        PlayCharacter,
        PlayField,
        PlayEvent,
        Raid,
        MoveCards
    }

    public abstract class MatchCommand
    {
        protected MatchCommand(MatchCommandType commandType)
        {
            CommandType = commandType;
        }

        public MatchCommandType CommandType { get; }

        public virtual string EffectSessionId => null;

        public virtual DecisionKind? PendingDecisionKind => null;
    }

    public sealed class AdvancePhaseCommand : MatchCommand
    {
        public AdvancePhaseCommand()
            : base(MatchCommandType.AdvancePhase)
        {
        }
    }

    public sealed class DecideMulliganCommand : MatchCommand
    {
        public DecideMulliganCommand(bool redraw)
            : base(MatchCommandType.DecideMulligan)
        {
            Redraw = redraw;
        }

        public bool Redraw { get; }

        public override DecisionKind? PendingDecisionKind =>
            DecisionKind.Mulligan;
    }

    public sealed class DecideExtraDrawCommand : MatchCommand
    {
        public DecideExtraDrawCommand(bool draw)
            : base(MatchCommandType.DecideExtraDraw)
        {
            Draw = draw;
        }

        public bool Draw { get; }

        public override DecisionKind? PendingDecisionKind =>
            DecisionKind.ExtraDraw;
    }

    public sealed class ResolveHandLimitCommand : MatchCommand
    {
        public ResolveHandLimitCommand(
            string effectSessionId,
            IEnumerable<string> selectedInstanceIds)
            : base(MatchCommandType.ResolveHandLimit)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(effectSessionId));
            }

            if (selectedInstanceIds == null)
            {
                throw new ArgumentNullException(nameof(selectedInstanceIds));
            }

            EffectSessionId = effectSessionId;
            SelectedInstanceIds = new ReadOnlyCollection<string>(
                selectedInstanceIds.ToArray());
        }

        public override string EffectSessionId { get; }

        public IReadOnlyList<string> SelectedInstanceIds { get; }
    }

    public abstract class PlayFromHandCommand : MatchCommand
    {
        protected PlayFromHandCommand(
            MatchCommandType commandType,
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId)
            : base(commandType)
        {
            if (string.IsNullOrWhiteSpace(handInstanceId))
            {
                throw new ArgumentException(
                    "A hand card instance id is required.",
                    nameof(handInstanceId));
            }

            HandInstanceId = handInstanceId;
            TargetZone = targetZone;
            ReplacementInstanceId = replacementInstanceId;
        }

        public string HandInstanceId { get; }

        public CardZone TargetZone { get; }

        public string ReplacementInstanceId { get; }
    }

    public sealed class PlayCharacterCommand : PlayFromHandCommand
    {
        public PlayCharacterCommand(
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null)
            : base(
                MatchCommandType.PlayCharacter,
                handInstanceId,
                targetZone,
                replacementInstanceId)
        {
        }
    }

    public sealed class PlayFieldCommand : PlayFromHandCommand
    {
        public PlayFieldCommand(
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null)
            : base(
                MatchCommandType.PlayField,
                handInstanceId,
                targetZone,
                replacementInstanceId)
        {
        }
    }

    public sealed class PlayEventCommand : MatchCommand
    {
        public PlayEventCommand(string handInstanceId)
            : base(MatchCommandType.PlayEvent)
        {
            if (string.IsNullOrWhiteSpace(handInstanceId))
            {
                throw new ArgumentException(
                    "A hand card instance id is required.",
                    nameof(handInstanceId));
            }

            HandInstanceId = handInstanceId;
        }

        public string HandInstanceId { get; }
    }

    public sealed class RaidCommand : MatchCommand
    {
        public RaidCommand(
            string handInstanceId,
            string targetTopInstanceId,
            string replacementFrontInstanceId = null)
            : base(MatchCommandType.Raid)
        {
            if (string.IsNullOrWhiteSpace(handInstanceId))
            {
                throw new ArgumentException(
                    "A Raid card instance id is required.",
                    nameof(handInstanceId));
            }

            if (string.IsNullOrWhiteSpace(targetTopInstanceId))
            {
                throw new ArgumentException(
                    "A Raid target instance id is required.",
                    nameof(targetTopInstanceId));
            }

            HandInstanceId = handInstanceId;
            TargetTopInstanceId = targetTopInstanceId;
            ReplacementFrontInstanceId = replacementFrontInstanceId;
        }

        public string HandInstanceId { get; }

        public string TargetTopInstanceId { get; }

        public string ReplacementFrontInstanceId { get; }
    }

    public sealed class MoveSelection
    {
        public MoveSelection(string topInstanceId, CardZone targetZone)
        {
            if (string.IsNullOrWhiteSpace(topInstanceId))
            {
                throw new ArgumentException(
                    "A moving card instance id is required.",
                    nameof(topInstanceId));
            }

            TopInstanceId = topInstanceId;
            TargetZone = targetZone;
        }

        public string TopInstanceId { get; }

        public CardZone TargetZone { get; }
    }

    public sealed class MoveCardsCommand : MatchCommand
    {
        public MoveCardsCommand(
            IEnumerable<MoveSelection> moves,
            IEnumerable<string> replacementInstanceIds = null)
            : base(MatchCommandType.MoveCards)
        {
            if (moves == null)
            {
                throw new ArgumentNullException(nameof(moves));
            }

            Moves = new ReadOnlyCollection<MoveSelection>(moves.ToArray());
            ReplacementInstanceIds = new ReadOnlyCollection<string>(
                (replacementInstanceIds ?? Enumerable.Empty<string>())
                    .ToArray());
        }

        public IReadOnlyList<MoveSelection> Moves { get; }

        public IReadOnlyList<string> ReplacementInstanceIds { get; }
    }

    public sealed class MatchCommandEnvelope
    {
        public MatchCommandEnvelope(
            string matchId,
            string actionId,
            long expectedRevision,
            MatchCommand command)
        {
            if (string.IsNullOrWhiteSpace(matchId))
            {
                throw new ArgumentException(
                    "A match id is required.",
                    nameof(matchId));
            }

            if (string.IsNullOrWhiteSpace(actionId))
            {
                throw new ArgumentException(
                    "An action id is required.",
                    nameof(actionId));
            }

            MatchId = matchId;
            ActionId = actionId;
            ExpectedRevision = expectedRevision;
            Command = command ?? throw new ArgumentNullException(nameof(command));
        }

        public string MatchId { get; }

        public string ActionId { get; }

        public long ExpectedRevision { get; }

        public MatchCommand Command { get; }
    }
}
