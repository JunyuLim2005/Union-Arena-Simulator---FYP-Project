using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal sealed class UAAttackEndEngine
    {
        internal const string SourceSelectionRuleId =
            "system.attack-end.source";
        internal const string ActivationRuleId =
            "system.attack-end.activation";

        private readonly EvaRedRuleRegistry rules;

        internal UAAttackEndEngine(EvaRedRuleRegistry rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(
                nameof(rules));
        }

        internal RuleResult Begin(MatchState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PendingAttackState attack = state.PendingAttack;
            if (attack == null)
            {
                return RuleResult.Reject(RejectReason.InvalidState);
            }

            state.AttackStep = AttackStep.AttackEnd;
            state.PendingAttackEndQueue = new AttackEndQueueState(
                attack.AttackingPlayer,
                attack.DefendingPlayer,
                rules.FindAttackEndSources(state, attack));
            return Resume(state);
        }

        internal RuleResult Resume(MatchState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            while (state.PendingAttackEndQueue != null &&
                state.PendingEffectSession == null &&
                state.CompletedEffectSession == null)
            {
                SkipInvalidFrozenSources(state);
                AttackEndQueueState queue = state.PendingAttackEndQueue;
                IReadOnlyList<AttackEndSourceState> currentOwner =
                    CurrentOwnerSources(queue);
                if (currentOwner.Count == 0)
                {
                    CompleteAttack(state);
                    return RuleResult.Accept();
                }

                if (currentOwner.Count > 1)
                {
                    return OpenSourceSelection(state, currentOwner);
                }

                queue.CurrentSourceInstanceId =
                    currentOwner[0].SourceInstanceId;
                return OpenActivationConfirmation(state, currentOwner[0]);
            }

            return RuleResult.Accept();
        }

        internal bool TryResolveSystemSession(
            MatchState state,
            out RuleResult result)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionResolutionState resolution =
                state.CompletedEffectSession;
            if (resolution == null ||
                (resolution.RuleId != SourceSelectionRuleId &&
                 resolution.RuleId != ActivationRuleId))
            {
                result = RuleResult.Accept();
                return false;
            }

            result = resolution.RuleId == SourceSelectionRuleId
                ? ResolveSourceSelection(state, resolution)
                : ResolveActivation(state, resolution);
            return true;
        }

        private RuleResult ResolveSourceSelection(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            AttackEndQueueState queue = state.PendingAttackEndQueue;
            if (queue == null || resolution.Cancelled ||
                !resolution.Selections.TryGetValue(
                    "source", out IReadOnlyList<string> selected) ||
                selected.Count != 1)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            AttackEndSourceState source = queue.RemainingSources
                .FirstOrDefault(item => string.Equals(
                    item.SourceInstanceId,
                    selected[0],
                    StringComparison.Ordinal) &&
                    item.Owner == resolution.Owner);
            if (source == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            state.CompletedEffectSession = null;
            queue.CurrentSourceInstanceId = source.SourceInstanceId;
            if (!IsFrozenSourceValid(state, source))
            {
                queue.RemoveSource(source.SourceInstanceId);
                return Resume(state);
            }

            return OpenActivationConfirmation(state, source);
        }

        private RuleResult ResolveActivation(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            AttackEndQueueState queue = state.PendingAttackEndQueue;
            string sourceId = queue?.CurrentSourceInstanceId;
            AttackEndSourceState source = queue?.RemainingSources
                .FirstOrDefault(item => string.Equals(
                    item.SourceInstanceId,
                    sourceId,
                    StringComparison.Ordinal) &&
                    item.Owner == resolution.Owner);
            if (source == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            bool activate = !resolution.Cancelled &&
                resolution.Selections.TryGetValue(
                    "activate", out IReadOnlyList<string> selected) &&
                selected.Count == 1 &&
                string.Equals(selected[0], "yes", StringComparison.Ordinal);
            state.CompletedEffectSession = null;
            queue.RemoveSource(source.SourceInstanceId);

            if (activate && IsFrozenSourceValid(state, source))
            {
                RuleResult activated = rules.ActivateAttackEnd(
                    state, source.SourceInstanceId);
                if (!activated.Accepted ||
                    state.PendingEffectSession != null ||
                    state.CompletedEffectSession != null)
                {
                    return activated;
                }
            }

            return Resume(state);
        }

        private static IReadOnlyList<AttackEndSourceState>
            CurrentOwnerSources(AttackEndQueueState queue)
        {
            AttackEndSourceState[] attacking = queue.RemainingSources
                .Where(item => item.Owner == queue.AttackingPlayer)
                .ToArray();
            return attacking.Length > 0
                ? attacking
                : queue.RemainingSources
                    .Where(item => item.Owner == queue.DefendingPlayer)
                    .ToArray();
        }

        private void SkipInvalidFrozenSources(MatchState state)
        {
            AttackEndQueueState queue = state.PendingAttackEndQueue;
            foreach (AttackEndSourceState source in queue.RemainingSources
                .Where(item => !IsFrozenSourceValid(state, item))
                .ToArray())
            {
                queue.RemoveSource(source.SourceInstanceId);
            }
        }

        private bool IsFrozenSourceValid(
            MatchState state,
            AttackEndSourceState source)
        {
            PlayerMatchState player = state.Player(source.Owner);
            bool stillResident = player.FrontLine.Concat(player.EnergyLine)
                .Any(card =>
                string.Equals(
                    card.TopInstanceId,
                    source.SourceInstanceId,
                    StringComparison.Ordinal) &&
                card.FieldResidencyGeneration ==
                    source.FieldResidencyGeneration);
            return stillResident && state.PendingAttack != null &&
                rules.FindAttackEndSources(state, state.PendingAttack).Any(
                    item => string.Equals(
                        item.SourceInstanceId,
                        source.SourceInstanceId,
                        StringComparison.Ordinal) &&
                    item.Owner == source.Owner &&
                    item.FieldResidencyGeneration ==
                        source.FieldResidencyGeneration);
        }

        private static RuleResult OpenSourceSelection(
            MatchState state,
            IReadOnlyList<AttackEndSourceState> sources)
        {
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                SourceSelectionRuleId,
                sources[0].SourceInstanceId,
                sources[0].Owner,
                EffectChoiceStepDefinition.ChooseCards(
                    "source",
                    1,
                    1,
                    false,
                    EffectCandidateQuery.FixedInstances(sources.Select(
                        item => item.SourceInstanceId)))));
        }

        private static RuleResult OpenActivationConfirmation(
            MatchState state,
            AttackEndSourceState source)
        {
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                ActivationRuleId,
                source.SourceInstanceId,
                source.Owner,
                EffectChoiceStepDefinition.ChooseOption(
                    "activate", true, new[] { "yes" })));
        }

        private static void CompleteAttack(MatchState state)
        {
            state.PendingAttackEndQueue = null;
            state.PendingAttack = null;
            state.PendingTriggerCheck = null;
            state.AttackStep = AttackStep.None;
        }
    }
}
