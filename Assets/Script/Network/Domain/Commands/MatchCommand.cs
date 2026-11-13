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
        MoveCards,
        DeclareAttack,
        DeclareBlock,
        PassBlock,
        SelectLifeCards,
        OrderLifeTriggers,
        ResolveTriggerTarget,
        ResolveRaidTrigger,
        ActivateMain,
        ChooseOption,
        ChooseCards,
        OrderCards,
        CancelOptionalChoice,
        BeginBlockSelection,
        SelectPhase,
        SubmitRpsChoice,
        ChooseTurnOrder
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

    public sealed class SelectPhaseCommand : MatchCommand
    {
        public SelectPhaseCommand(UAPhase targetPhase)
            : base(MatchCommandType.SelectPhase)
        {
            TargetPhase = targetPhase;
        }

        public UAPhase TargetPhase { get; }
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
            IEnumerable<string> candidateTokens)
            : base(MatchCommandType.ResolveHandLimit)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(effectSessionId));
            }

            if (candidateTokens == null)
            {
                throw new ArgumentNullException(nameof(candidateTokens));
            }

            EffectSessionId = effectSessionId;
            CandidateTokens = new ReadOnlyCollection<string>(
                candidateTokens.ToArray());
        }

        public override string EffectSessionId { get; }

        public IReadOnlyList<string> CandidateTokens { get; }
    }

    public abstract class PlayFromHandCommand : MatchCommand
    {
        protected PlayFromHandCommand(
            MatchCommandType commandType,
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId,
            int targetSlot)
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
            TargetSlot = targetSlot;
        }

        public string HandInstanceId { get; }

        public CardZone TargetZone { get; }

        public string ReplacementInstanceId { get; }

        public int TargetSlot { get; }
    }

    public sealed class PlayCharacterCommand : PlayFromHandCommand
    {
        public PlayCharacterCommand(
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null,
            int targetSlot = -1)
            : base(
                MatchCommandType.PlayCharacter,
                handInstanceId,
                targetZone,
                replacementInstanceId,
                targetSlot)
        {
        }
    }

    public sealed class PlayFieldCommand : PlayFromHandCommand
    {
        public PlayFieldCommand(
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null,
            int targetSlot = -1)
            : base(
                MatchCommandType.PlayField,
                handInstanceId,
                targetZone,
                replacementInstanceId,
                targetSlot)
        {
        }
    }

    public sealed class PlayEventCommand : MatchCommand
    {
        public PlayEventCommand(string handInstanceId, int targetSlot = -1)
            : base(MatchCommandType.PlayEvent)
        {
            if (string.IsNullOrWhiteSpace(handInstanceId))
            {
                throw new ArgumentException(
                    "A hand card instance id is required.",
                    nameof(handInstanceId));
            }

            HandInstanceId = handInstanceId;
            TargetSlot = targetSlot;
        }

        public string HandInstanceId { get; }

        public int TargetSlot { get; }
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
        public MoveSelection(string topInstanceId, CardZone targetZone,
            int targetSlot = -1)
        {
            if (string.IsNullOrWhiteSpace(topInstanceId))
            {
                throw new ArgumentException(
                    "A moving card instance id is required.",
                    nameof(topInstanceId));
            }

            TopInstanceId = topInstanceId;
            TargetZone = targetZone;
            TargetSlot = targetSlot;
        }

        public string TopInstanceId { get; }

        public CardZone TargetZone { get; }

        public int TargetSlot { get; }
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

    public sealed class DeclareAttackCommand : MatchCommand
    {
        public DeclareAttackCommand(string attackerInstanceId)
            : base(MatchCommandType.DeclareAttack)
        {
            if (string.IsNullOrWhiteSpace(attackerInstanceId))
            {
                throw new ArgumentException(
                    "An attacker instance id is required.",
                    nameof(attackerInstanceId));
            }

            AttackerInstanceId = attackerInstanceId;
        }

        public string AttackerInstanceId { get; }
    }

    public sealed class DeclareBlockCommand : MatchCommand
    {
        public DeclareBlockCommand(string blockerInstanceId)
            : base(MatchCommandType.DeclareBlock)
        {
            if (string.IsNullOrWhiteSpace(blockerInstanceId))
            {
                throw new ArgumentException(
                    "A blocker instance id is required.",
                    nameof(blockerInstanceId));
            }

            BlockerInstanceId = blockerInstanceId;
        }

        public string BlockerInstanceId { get; }
    }

    public sealed class PassBlockCommand : MatchCommand
    {
        public PassBlockCommand()
            : base(MatchCommandType.PassBlock)
        {
        }
    }

    public sealed class BeginBlockSelectionCommand : MatchCommand
    {
        public BeginBlockSelectionCommand()
            : base(MatchCommandType.BeginBlockSelection)
        {
        }
    }

    public sealed class SelectLifeCardsCommand : MatchCommand
    {
        public SelectLifeCardsCommand(
            string effectSessionId,
            IEnumerable<string> candidateTokens)
            : base(MatchCommandType.SelectLifeCards)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(effectSessionId));
            }

            if (candidateTokens == null)
            {
                throw new ArgumentNullException(nameof(candidateTokens));
            }

            EffectSessionId = effectSessionId;
            CandidateTokens = new ReadOnlyCollection<string>(
                candidateTokens.ToArray());
        }

        public override string EffectSessionId { get; }

        public IReadOnlyList<string> CandidateTokens { get; }
    }

    public sealed class OrderLifeTriggersCommand : MatchCommand
    {
        public OrderLifeTriggersCommand(
            string effectSessionId,
            IEnumerable<string> orderedCandidateTokens)
            : base(MatchCommandType.OrderLifeTriggers)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(effectSessionId));
            }

            if (orderedCandidateTokens == null)
            {
                throw new ArgumentNullException(
                    nameof(orderedCandidateTokens));
            }

            EffectSessionId = effectSessionId;
            OrderedCandidateTokens = new ReadOnlyCollection<string>(
                orderedCandidateTokens.ToArray());
        }

        public override string EffectSessionId { get; }

        public IReadOnlyList<string> OrderedCandidateTokens { get; }
    }

    public sealed class ResolveTriggerTargetCommand : MatchCommand
    {
        public ResolveTriggerTargetCommand(
            string effectSessionId,
            string targetToken)
            : base(MatchCommandType.ResolveTriggerTarget)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId) ||
                string.IsNullOrWhiteSpace(targetToken))
            {
                throw new ArgumentException(
                    "A session and trigger target are required.");
            }

            EffectSessionId = effectSessionId;
            TargetToken = targetToken;
        }

        public override string EffectSessionId { get; }

        public string TargetToken { get; }
    }

    public enum RaidTriggerChoice
    {
        AddToHand,
        SendToSideline,
        PerformRaidStay,
        PerformRaidMoveToFront
    }

    public sealed class ResolveRaidTriggerCommand : MatchCommand
    {
        public ResolveRaidTriggerCommand(
            string effectSessionId,
            string candidateToken)
            : base(MatchCommandType.ResolveRaidTrigger)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(effectSessionId));
            }

            if (string.IsNullOrWhiteSpace(candidateToken))
            {
                throw new ArgumentException(
                    "A Raid Trigger candidate token is required.",
                    nameof(candidateToken));
            }

            EffectSessionId = effectSessionId;
            CandidateToken = candidateToken;
        }

        public override string EffectSessionId { get; }

        public string CandidateToken { get; }
    }

    public sealed class ActivateMainCommand : MatchCommand
    {
        public ActivateMainCommand(string sourceInstanceId)
            : base(MatchCommandType.ActivateMain)
        {
            if (string.IsNullOrWhiteSpace(sourceInstanceId))
            {
                throw new ArgumentException(
                    "An activated ability source is required.",
                    nameof(sourceInstanceId));
            }

            SourceInstanceId = sourceInstanceId;
        }

        public string SourceInstanceId { get; }
    }

    public abstract class EffectChoiceCommand : MatchCommand
    {
        protected EffectChoiceCommand(
            MatchCommandType commandType,
            string effectSessionId)
            : base(commandType)
        {
            if (string.IsNullOrWhiteSpace(effectSessionId))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(effectSessionId));
            }

            EffectSessionId = effectSessionId;
        }

        public override string EffectSessionId { get; }
    }

    public sealed class ChooseOptionCommand : EffectChoiceCommand
    {
        public ChooseOptionCommand(
            string effectSessionId,
            string optionToken)
            : base(MatchCommandType.ChooseOption, effectSessionId)
        {
            if (string.IsNullOrWhiteSpace(optionToken))
            {
                throw new ArgumentException(
                    "An option token is required.",
                    nameof(optionToken));
            }

            OptionToken = optionToken;
        }

        public string OptionToken { get; }
    }

    public sealed class ChooseCardsCommand : EffectChoiceCommand
    {
        public ChooseCardsCommand(
            string effectSessionId,
            IEnumerable<string> candidateTokens)
            : base(MatchCommandType.ChooseCards, effectSessionId)
        {
            if (candidateTokens == null)
            {
                throw new ArgumentNullException(nameof(candidateTokens));
            }

            CandidateTokens = new ReadOnlyCollection<string>(
                candidateTokens.ToArray());
        }

        public IReadOnlyList<string> CandidateTokens { get; }
    }

    public sealed class OrderCardsCommand : EffectChoiceCommand
    {
        public OrderCardsCommand(
            string effectSessionId,
            IEnumerable<string> candidateTokens)
            : base(MatchCommandType.OrderCards, effectSessionId)
        {
            if (candidateTokens == null)
            {
                throw new ArgumentNullException(nameof(candidateTokens));
            }

            CandidateTokens = new ReadOnlyCollection<string>(
                candidateTokens.ToArray());
        }

        public IReadOnlyList<string> CandidateTokens { get; }
    }

    public sealed class CancelOptionalChoiceCommand : EffectChoiceCommand
    {
        public CancelOptionalChoiceCommand(string effectSessionId)
            : base(
                MatchCommandType.CancelOptionalChoice,
                effectSessionId)
        {
        }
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
