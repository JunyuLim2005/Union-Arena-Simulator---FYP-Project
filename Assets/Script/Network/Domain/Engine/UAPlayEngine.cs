using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class RuleResult
    {
        private RuleResult(bool accepted, RejectReason reason)
        {
            Accepted = accepted;
            Reason = reason;
        }

        public bool Accepted { get; }

        public RejectReason Reason { get; }

        internal static RuleResult Accept()
        {
            return new RuleResult(true, RejectReason.None);
        }

        internal static RuleResult Reject(RejectReason reason)
        {
            return new RuleResult(false, reason);
        }
    }

    public sealed class UAPlayEngine
    {
        private const int LineCapacity = 4;

        public RuleResult TryPlayCharacter(
            MatchState state,
            PlayerId actor,
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null)
        {
            RuleResult common = ValidateMainAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            if (targetZone != CardZone.FrontLine &&
                targetZone != CardZone.EnergyLine)
            {
                return RuleResult.Reject(RejectReason.InvalidZone);
            }

            PlayerMatchState player = state.Player(actor);
            CardState card = FindByTopId(player.Hand, handInstanceId);
            if (card == null ||
                card.TopDefinition.CardType != CardType.Character)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            RuleResult payment = ValidatePayment(player, card.TopDefinition);
            if (!payment.Accepted)
            {
                return payment;
            }

            CapacityPlan capacity = ValidateEntryCapacity(
                player,
                targetZone,
                replacementInstanceId);
            if (!capacity.Result.Accepted)
            {
                return capacity.Result;
            }

            PayValidatedAp(player, card.TopDefinition.APConsumption);
            ApplyReplacement(player, capacity);
            player.Hand.Remove(card);
            AddToLine(player, card, targetZone, CardOrientation.Rested);
            return RuleResult.Accept();
        }

        public RuleResult TryPlayField(
            MatchState state,
            PlayerId actor,
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null)
        {
            RuleResult common = ValidateMainAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            if (targetZone != CardZone.EnergyLine)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            PlayerMatchState player = state.Player(actor);
            CardState card = FindByTopId(player.Hand, handInstanceId);
            if (card == null || card.TopDefinition.CardType != CardType.Field)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            RuleResult payment = ValidatePayment(player, card.TopDefinition);
            if (!payment.Accepted)
            {
                return payment;
            }

            CapacityPlan capacity = ValidateEntryCapacity(
                player,
                targetZone,
                replacementInstanceId);
            if (!capacity.Result.Accepted)
            {
                return capacity.Result;
            }

            PayValidatedAp(player, card.TopDefinition.APConsumption);
            ApplyReplacement(player, capacity);
            player.Hand.Remove(card);
            AddToLine(player, card, CardZone.EnergyLine, CardOrientation.Rested);
            return RuleResult.Accept();
        }

        public RuleResult TryPlayEvent(
            MatchState state,
            PlayerId actor,
            string handInstanceId)
        {
            RuleResult common = ValidateMainAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            PlayerMatchState player = state.Player(actor);
            CardState card = FindByTopId(player.Hand, handInstanceId);
            if (card == null || card.TopDefinition.CardType != CardType.Event)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            RuleResult payment = ValidatePayment(player, card.TopDefinition);
            if (!payment.Accepted)
            {
                return payment;
            }

            PayValidatedAp(player, card.TopDefinition.APConsumption);
            player.Hand.Remove(card);
            MoveStandaloneCard(card, CardZone.Outside);
            player.Outside.Add(card);
            return RuleResult.Accept();
        }

        public RuleResult TryRaid(
            MatchState state,
            PlayerId actor,
            string handInstanceId,
            string targetTopInstanceId,
            string replacementFrontInstanceId = null)
        {
            RuleResult common = ValidateMainAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            PlayerMatchState player = state.Player(actor);
            CardState raidCard = FindByTopId(player.Hand, handInstanceId);
            CardState target = FindByTopId(player.FrontLine, targetTopInstanceId)
                ?? FindByTopId(player.EnergyLine, targetTopInstanceId);
            if (!IsEligibleRaid(raidCard, target))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            RuleResult payment = ValidatePayment(
                player,
                raidCard.TopDefinition);
            if (!payment.Accepted)
            {
                return payment;
            }

            CapacityPlan capacity;
            if (target.Zone == CardZone.EnergyLine)
            {
                capacity = ValidateEntryCapacityAfterExit(
                    player,
                    CardZone.FrontLine,
                    replacementFrontInstanceId,
                    outgoingFromTarget: false);
            }
            else
            {
                capacity = string.IsNullOrEmpty(replacementFrontInstanceId)
                    ? CapacityPlan.Accept(CardZone.FrontLine, null)
                    : CapacityPlan.Reject(RejectReason.InvalidTarget);
            }

            if (!capacity.Result.Accepted)
            {
                return capacity.Result;
            }

            PayValidatedAp(player, raidCard.TopDefinition.APConsumption);
            ApplyReplacement(player, capacity);
            player.Hand.Remove(raidCard);
            target.Modifiers.Clear();
            target.AddRaidLayer(raidCard);
            target.Orientation = CardOrientation.Active;
            if (target.Zone == CardZone.EnergyLine)
            {
                player.EnergyLine.Remove(target);
                target.Zone = CardZone.FrontLine;
                player.FrontLine.Add(target);
            }

            NormalizeLine(player.FrontLine, CardZone.FrontLine);
            NormalizeLine(player.EnergyLine, CardZone.EnergyLine);
            return RuleResult.Accept();
        }

        public RuleResult TryMove(
            MatchState state,
            PlayerId actor,
            IReadOnlyList<MoveSelection> selections,
            IReadOnlyList<string> replacementInstanceIds)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.ActivePlayer != actor)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (state.PendingDecision != null)
            {
                return RuleResult.Reject(RejectReason.PendingDecision);
            }

            if (state.PendingEffectSession != null)
            {
                return RuleResult.Reject(RejectReason.PendingEffectSession);
            }

            if (state.Phase != UAPhase.Move)
            {
                return RuleResult.Reject(RejectReason.WrongPhase);
            }

            if (selections == null || selections.Count == 0 ||
                selections.Any(item => item == null) ||
                selections.Select(item => item.TopInstanceId)
                    .Distinct(StringComparer.Ordinal).Count() != selections.Count)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            PlayerMatchState player = state.Player(actor);
            var moves = new List<ResolvedMove>();
            foreach (MoveSelection selection in selections)
            {
                CardState source = FindByTopId(
                    player.EnergyLine,
                    selection.TopInstanceId);
                CardZone sourceZone = CardZone.EnergyLine;
                if (source == null)
                {
                    source = FindByTopId(
                        player.FrontLine,
                        selection.TopInstanceId);
                    sourceZone = CardZone.FrontLine;
                }

                if (source == null ||
                    source.TopDefinition.CardType != CardType.Character ||
                    !IsLegalMove(source, sourceZone, selection.TargetZone))
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                moves.Add(new ResolvedMove(source, sourceZone,
                    selection.TargetZone));
            }

            IReadOnlyList<string> replacements = replacementInstanceIds ??
                Array.Empty<string>();
            if (replacements.Any(string.IsNullOrWhiteSpace) ||
                replacements.Distinct(StringComparer.Ordinal).Count() !=
                replacements.Count)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            int frontFinal = player.FrontLine.Count -
                moves.Count(item => item.SourceZone == CardZone.FrontLine) +
                moves.Count(item => item.TargetZone == CardZone.FrontLine);
            int energyFinal = player.EnergyLine.Count -
                moves.Count(item => item.SourceZone == CardZone.EnergyLine) +
                moves.Count(item => item.TargetZone == CardZone.EnergyLine);
            int requiredFrontRemoval = Math.Max(0, frontFinal - LineCapacity);
            int requiredEnergyRemoval = Math.Max(0, energyFinal - LineCapacity);

            var replacementCards = new List<CardState>();
            foreach (string replacementId in replacements)
            {
                CardState card = FindByTopId(player.FrontLine, replacementId) ??
                    FindByTopId(player.EnergyLine, replacementId);
                if (card == null || moves.Any(item =>
                        ReferenceEquals(item.Card, card)))
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                replacementCards.Add(card);
            }

            if (replacementCards.Count(card =>
                    card.Zone == CardZone.FrontLine) != requiredFrontRemoval ||
                replacementCards.Count(card =>
                    card.Zone == CardZone.EnergyLine) != requiredEnergyRemoval)
            {
                return RuleResult.Reject(RejectReason.LineCapacityExceeded);
            }

            foreach (CardState replacement in replacementCards)
            {
                RemoveLineCardToRemoval(player, replacement);
            }

            foreach (ResolvedMove move in moves)
            {
                Line(player, move.SourceZone).Remove(move.Card);
            }

            foreach (ResolvedMove move in moves)
            {
                move.Card.Zone = move.TargetZone;
                Line(player, move.TargetZone).Add(move.Card);
            }

            NormalizeLine(player.FrontLine, CardZone.FrontLine);
            NormalizeLine(player.EnergyLine, CardZone.EnergyLine);
            return RuleResult.Accept();
        }

        private static RuleResult ValidateMainAction(
            MatchState state,
            PlayerId actor)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.ActivePlayer != actor)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (state.PendingDecision != null)
            {
                return RuleResult.Reject(RejectReason.PendingDecision);
            }

            if (state.PendingEffectSession != null)
            {
                return RuleResult.Reject(RejectReason.PendingEffectSession);
            }

            return state.Phase == UAPhase.Main
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.WrongPhase);
        }

        private static RuleResult ValidatePayment(
            PlayerMatchState player,
            CardDefinition definition)
        {
            if (!UAEnergyCalculator.CanMeetEnergy(
                    player,
                    definition.EnergyRequirement))
            {
                return RuleResult.Reject(RejectReason.InsufficientEnergy);
            }

            return UAPaymentValidator.CanPayAp(
                    player,
                    definition.APConsumption)
                ? RuleResult.Accept()
                : RuleResult.Reject(RejectReason.InsufficientActionPoints);
        }

        private static void PayValidatedAp(
            PlayerMatchState player,
            int amount)
        {
            if (!UAPaymentValidator.TryRestAp(player, amount))
            {
                throw new InvalidOperationException(
                    "AP payment was not validated before mutation.");
            }
        }

        private static bool IsEligibleRaid(CardState raidCard, CardState target)
        {
            if (raidCard == null || target == null ||
                raidCard.TopDefinition.CardType != CardType.Character ||
                target.TopDefinition.CardType != CardType.Character ||
                target.RaidStack.Count != 1)
            {
                return false;
            }

            CardDefinition raidDefinition = raidCard.TopDefinition;
            RaidRequirement requirement = raidDefinition.RaidRequirement;
            if (requirement == null ||
                !raidDefinition.HasKeyword(Keyword.Raid) ||
                target.TopDefinition.RaidRequirement != null ||
                target.TopDefinition.HasKeyword(Keyword.Raid))
            {
                return false;
            }

            if (requirement.Kind == RaidRequirementKind.Name)
            {
                return string.Equals(
                    target.TopDefinition.Name,
                    requirement.Value,
                    StringComparison.Ordinal);
            }

            return target.TopDefinition.Traits
                .Split(new[] { '/', ',', '・', ';', '|' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Contains(requirement.Value, StringComparer.Ordinal);
        }

        private static bool IsLegalMove(
            CardState card,
            CardZone source,
            CardZone target)
        {
            if (source == CardZone.EnergyLine &&
                target == CardZone.FrontLine)
            {
                return true;
            }

            return source == CardZone.FrontLine &&
                target == CardZone.EnergyLine &&
                HasKeyword(card, Keyword.Step);
        }

        private static bool HasKeyword(CardState card, Keyword keyword)
        {
            return card.TopDefinition.HasKeyword(keyword) ||
                card.Modifiers.Any(modifier =>
                    modifier.GrantedKeywords.Contains(keyword));
        }

        private static CapacityPlan ValidateEntryCapacity(
            PlayerMatchState player,
            CardZone targetZone,
            string replacementInstanceId)
        {
            return ValidateEntryCapacityAfterExit(
                player,
                targetZone,
                replacementInstanceId,
                outgoingFromTarget: false);
        }

        private static CapacityPlan ValidateEntryCapacityAfterExit(
            PlayerMatchState player,
            CardZone targetZone,
            string replacementInstanceId,
            bool outgoingFromTarget)
        {
            List<CardState> line = Line(player, targetZone);
            int projectedCount = line.Count - (outgoingFromTarget ? 1 : 0) + 1;
            if (projectedCount <= LineCapacity)
            {
                return string.IsNullOrEmpty(replacementInstanceId)
                    ? CapacityPlan.Accept(targetZone, null)
                    : CapacityPlan.Reject(RejectReason.InvalidTarget);
            }

            CardState replacement = FindByTopId(line, replacementInstanceId);
            return replacement == null
                ? CapacityPlan.Reject(RejectReason.LineCapacityExceeded)
                : CapacityPlan.Accept(targetZone, replacement);
        }

        private static void ApplyReplacement(
            PlayerMatchState player,
            CapacityPlan plan)
        {
            if (plan.Replacement != null)
            {
                RemoveLineCardToRemoval(player, plan.Replacement);
            }
        }

        private static void RemoveLineCardToRemoval(
            PlayerMatchState player,
            CardState card)
        {
            Line(player, card.Zone).Remove(card);
            foreach (CardState physicalCard in card.SplitRaidStack(
                CardZone.Removed))
            {
                if (physicalCard.Zone == CardZone.Removed)
                {
                    player.Removed.Add(physicalCard);
                }
                else
                {
                    player.Outside.Add(physicalCard);
                }
            }
        }

        private static void AddToLine(
            PlayerMatchState player,
            CardState card,
            CardZone zone,
            CardOrientation orientation)
        {
            card.Zone = zone;
            card.Orientation = orientation;
            card.RaidAbilitiesEnabled = false;
            Line(player, zone).Add(card);
            NormalizeLine(Line(player, zone), zone);
        }

        private static void MoveStandaloneCard(CardState card, CardZone zone)
        {
            card.Zone = zone;
            card.Slot = -1;
            card.Orientation = CardOrientation.Active;
            card.RaidAbilitiesEnabled = false;
            card.Modifiers.Clear();
        }

        private static CardState FindByTopId(
            IEnumerable<CardState> cards,
            string topInstanceId)
        {
            return cards.FirstOrDefault(card => string.Equals(
                card.TopInstanceId,
                topInstanceId,
                StringComparison.Ordinal));
        }

        private static List<CardState> Line(
            PlayerMatchState player,
            CardZone zone)
        {
            if (zone == CardZone.FrontLine)
            {
                return player.FrontLine;
            }

            if (zone == CardZone.EnergyLine)
            {
                return player.EnergyLine;
            }

            throw new ArgumentOutOfRangeException(nameof(zone));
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

        private sealed class CapacityPlan
        {
            private CapacityPlan(
                RuleResult result,
                CardZone zone,
                CardState replacement)
            {
                Result = result;
                Zone = zone;
                Replacement = replacement;
            }

            public RuleResult Result { get; }

            public CardZone Zone { get; }

            public CardState Replacement { get; }

            public static CapacityPlan Accept(
                CardZone zone,
                CardState replacement)
            {
                return new CapacityPlan(RuleResult.Accept(), zone, replacement);
            }

            public static CapacityPlan Reject(RejectReason reason)
            {
                return new CapacityPlan(
                    RuleResult.Reject(reason),
                    CardZone.FrontLine,
                    null);
            }
        }

        private sealed class ResolvedMove
        {
            public ResolvedMove(
                CardState card,
                CardZone sourceZone,
                CardZone targetZone)
            {
                Card = card;
                SourceZone = sourceZone;
                TargetZone = targetZone;
            }

            public CardState Card { get; }

            public CardZone SourceZone { get; }

            public CardZone TargetZone { get; }
        }
    }
}
