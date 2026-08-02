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
        ResolveHandLimit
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
