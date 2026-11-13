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
        public const string RaidPositionRuleId = "system.raid.position";
        public const string RaidReplacementRuleId = "system.raid.replacement";
        private const int LineCapacity = 4;
        private readonly EvaRedRuleRegistry rules;

        public UAPlayEngine()
            : this(EvaRedRuleRegistry.Shared)
        {
        }

        internal UAPlayEngine(EvaRedRuleRegistry rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public RuleResult TryPlayCharacter(
            MatchState state,
            PlayerId actor,
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null,
            int targetSlot = -1)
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

            UAPlayCost cost = rules.GetPlayCost(
                state, player, card, UAPlayKind.Normal);
            RuleResult payment = ValidatePayment(player, cost);
            if (!payment.Accepted)
            {
                return payment;
            }

            CapacityPlan capacity = ValidateEntryCapacity(player, targetZone,
                replacementInstanceId, targetSlot);
            if (!capacity.Result.Accepted)
            {
                return capacity.Result;
            }

            PayValidatedAp(player, cost.ActionPoints);
            ApplyReplacement(state, player, capacity);
            player.Hand.Remove(card);
            AddToLine(player, card, targetZone, CardOrientation.Rested,
                targetSlot);
            rules.ConsumePlayDiscount(state, actor, card.TopDefinition);
            RuleResult played = rules.OnPlayed(state, actor, card);
            if (played.Accepted)
            {
                RecordFreeHandPlay(player, card.TopDefinition, cost);
            }
            return played;
        }

        internal RuleResult PlayCharacterFromEffect(
            MatchState state,
            PlayerId actor,
            string instanceId,
            CardZone sourceZone,
            CardZone targetZone,
            string replacementInstanceId,
            CardOrientation orientation)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if ((sourceZone != CardZone.Hand &&
                 sourceZone != CardZone.Outside) ||
                (targetZone != CardZone.FrontLine &&
                 targetZone != CardZone.EnergyLine) ||
                !Enum.IsDefined(typeof(CardOrientation), orientation))
            {
                return RuleResult.Reject(RejectReason.InvalidZone);
            }

            PlayerMatchState player = state.Player(actor);
            List<CardState> source = sourceZone == CardZone.Hand
                ? player.Hand
                : player.Outside;
            CardState card = FindByTopId(source, instanceId);
            if (card == null || card.Zone != sourceZone ||
                card.TopDefinition.CardType != CardType.Character ||
                card.RaidStack.Count != 1 || card.FaceDownCards.Count != 0)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            CapacityPlan capacity = ValidateEntryCapacity(
                player, targetZone, replacementInstanceId, -1);
            if (!capacity.Result.Accepted)
            {
                return capacity.Result;
            }

            ApplyReplacement(state, player, capacity);
            source.Remove(card);
            AddToLine(player, card, targetZone, orientation, -1);
            NormalizeLine(player.FrontLine, CardZone.FrontLine);
            NormalizeLine(player.EnergyLine, CardZone.EnergyLine);
            return rules.OnPlayed(state, actor, card);
        }

        public RuleResult TryPlayField(
            MatchState state,
            PlayerId actor,
            string handInstanceId,
            CardZone targetZone,
            string replacementInstanceId = null,
            int targetSlot = -1)
        {
            RuleResult common = ValidateMainAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            if (targetZone != CardZone.EnergyLine)
            {
                return RuleResult.Reject(RejectReason.InvalidZone);
            }

            PlayerMatchState player = state.Player(actor);
            CardState card = FindByTopId(player.Hand, handInstanceId);
            if (card == null || card.TopDefinition.CardType != CardType.Field)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            UAPlayCost cost = rules.GetPlayCost(
                state, player, card, UAPlayKind.Normal);
            RuleResult payment = ValidatePayment(player, cost);
            if (!payment.Accepted)
            {
                return payment;
            }

            CapacityPlan capacity = ValidateEntryCapacity(player, targetZone,
                replacementInstanceId, targetSlot);
            if (!capacity.Result.Accepted)
            {
                return capacity.Result;
            }

            PayValidatedAp(player, cost.ActionPoints);
            ApplyReplacement(state, player, capacity);
            player.Hand.Remove(card);
            AddToLine(player, card, CardZone.EnergyLine,
                CardOrientation.Rested, targetSlot);
            RuleResult played = rules.OnPlayed(state, actor, card);
            if (played.Accepted)
            {
                RecordFreeHandPlay(player, card.TopDefinition, cost);
            }
            return played;
        }

        public RuleResult TryPlayEvent(
            MatchState state,
            PlayerId actor,
            string handInstanceId,
            int targetSlot = -1)
        {
            RuleResult common = ValidateMainAction(state, actor);
            if (!common.Accepted)
            {
                return common;
            }

            if (targetSlot != -1)
                return RuleResult.Reject(RejectReason.InvalidTarget);

            PlayerMatchState player = state.Player(actor);
            CardState card = FindByTopId(player.Hand, handInstanceId);
            if (card == null || card.TopDefinition.CardType != CardType.Event)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            UAPlayCost cost = rules.GetPlayCost(
                state, player, card, UAPlayKind.Normal);
            RuleResult payment = ValidatePayment(player, cost);
            if (!payment.Accepted)
            {
                return payment;
            }

            PayValidatedAp(player, cost.ActionPoints);
            player.Hand.Remove(card);
            MoveStandaloneCard(card, CardZone.Outside);
            player.Outside.Add(card);
            RuleResult played = rules.OnPlayed(state, actor, card);
            if (played.Accepted)
            {
                RecordFreeHandPlay(player, card.TopDefinition, cost);
            }
            return played;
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
            if (!UARaidEligibility.IsEligibleBase(raidCard, target))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            CardDefinition handDefinition = raidCard.TopDefinition;
            UAPlayCost cost = rules.GetPlayCost(
                state, player, raidCard, UAPlayKind.Raid);
            RuleResult payment = ValidatePayment(player, cost);
            if (!payment.Accepted)
            {
                return payment;
            }

            bool choosePosition = target.Zone == CardZone.EnergyLine &&
                string.IsNullOrEmpty(replacementFrontInstanceId);
            CapacityPlan capacity;
            if (choosePosition)
            {
                capacity = CapacityPlan.Accept(CardZone.EnergyLine, null);
            }
            else if (target.Zone == CardZone.EnergyLine)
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

            PayValidatedAp(player, cost.ActionPoints);
            ApplyReplacement(state, player, capacity);
            player.Hand.Remove(raidCard);
            target.Modifiers.Clear();
            target.AddRaidLayer(raidCard);
            target.Orientation = CardOrientation.Active;
            if (target.Zone == CardZone.EnergyLine && !choosePosition)
            {
                player.EnergyLine.Remove(target);
                target.Zone = CardZone.FrontLine;
                player.FrontLine.Add(target);
            }

            NormalizeLine(player.FrontLine, CardZone.FrontLine);
            NormalizeLine(player.EnergyLine, CardZone.EnergyLine);
            rules.ConsumePlayDiscount(state, actor, handDefinition);
            if (choosePosition)
            {
                RecordFreeHandPlay(player, handDefinition, cost);
                return new EffectSessionEngine().OpenChoice(state,
                    new EffectChoiceRequest(RaidPositionRuleId,
                        target.TopInstanceId, actor,
                        EffectChoiceStepDefinition.ChooseOption("position",
                            false, new[] { "stay", "move" })));
            }
            RuleResult played = rules.OnPlayed(state, actor, target);
            if (played.Accepted)
            {
                RecordFreeHandPlay(player, handDefinition, cost);
            }
            return played;
        }

        internal bool TryResolveRaidPosition(MatchState state,
            out RuleResult result)
        {
            EffectSessionResolutionState resolution = state.CompletedEffectSession;
            result = RuleResult.Accept();
            if (resolution == null ||
                (resolution.RuleId != RaidPositionRuleId &&
                 resolution.RuleId != RaidReplacementRuleId))
                return false;

            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = FindByTopId(player.EnergyLine,
                resolution.SourceInstanceId);
            if (source == null || !source.RaidAbilitiesEnabled || resolution.Cancelled)
            {
                result = RuleResult.Reject(RejectReason.InvalidTarget);
                return true;
            }

            bool replacement = resolution.RuleId == RaidReplacementRuleId;
            IReadOnlyList<string> selected = EvaRuleCards.Selection(resolution,
                replacement ? "replacement" : "position");
            if (selected.Count != 1 || !replacement &&
                selected[0] != "stay" && selected[0] != "move")
            {
                result = RuleResult.Reject(RejectReason.InvalidSelection);
                return true;
            }

            if (!replacement && selected[0] == "move" &&
                player.FrontLine.Count >= LineCapacity)
            {
                state.CompletedEffectSession = null;
                result = new EffectSessionEngine().OpenChoice(state,
                    new EffectChoiceRequest(RaidReplacementRuleId,
                        source.TopInstanceId, resolution.Owner,
                        EffectChoiceStepDefinition.ChooseCards("replacement",
                            1, 1, false, EffectCandidateQuery.FixedInstances(
                                player.FrontLine.Select(card => card.TopInstanceId)))));
                return true;
            }

            if (replacement || selected[0] == "move")
            {
                CapacityPlan capacity = ValidateEntryCapacityAfterExit(player,
                    CardZone.FrontLine, replacement ? selected[0] : null, false);
                if (!capacity.Result.Accepted)
                {
                    result = capacity.Result;
                    return true;
                }
                ApplyReplacement(state, player, capacity);
                player.EnergyLine.Remove(source);
                source.Zone = CardZone.FrontLine;
                player.FrontLine.Add(source);
                NormalizeLine(player.FrontLine, CardZone.FrontLine);
                NormalizeLine(player.EnergyLine, CardZone.EnergyLine);
            }
            state.CompletedEffectSession = null;
            result = rules.OnPlayed(state, resolution.Owner, source);
            return true;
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
                    !IsLegalMove(source, sourceZone, selection.TargetZone) ||
                    selection.TargetSlot < -1 ||
                    selection.TargetSlot >= LineCapacity)
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                moves.Add(new ResolvedMove(source, sourceZone,
                    selection.TargetZone, selection.TargetSlot));
            }

            if (moves.Where(move => move.TargetSlot >= 0)
                .GroupBy(move => (move.TargetZone, move.TargetSlot))
                .Any(group => group.Count() > 1))
                return RuleResult.Reject(RejectReason.InvalidSelection);
            foreach (ResolvedMove move in moves.Where(move =>
                move.TargetSlot >= 0))
            {
                CardState occupant = Line(player, move.TargetZone)
                    .FirstOrDefault(card => card.Slot == move.TargetSlot);
                if (occupant != null && !moves.Any(other =>
                    ReferenceEquals(other.Card, occupant)))
                    return RuleResult.Reject(RejectReason.InvalidTarget);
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
                RemoveLineCardToRemoval(state, player, replacement);
            }

            foreach (ResolvedMove move in moves)
            {
                Line(player, move.SourceZone).Remove(move.Card);
            }

            foreach (ResolvedMove move in moves)
            {
                move.Card.Zone = move.TargetZone;
                move.Card.Slot = move.TargetSlot;
                Line(player, move.TargetZone).Add(move.Card);
            }

            AssignAutomaticSlots(player.FrontLine, CardZone.FrontLine);
            AssignAutomaticSlots(player.EnergyLine, CardZone.EnergyLine);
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
            UAPlayCost cost)
        {
            if (!UAEnergyCalculator.CanMeetEnergy(
                    player,
                    cost.Energy))
            {
                return RuleResult.Reject(RejectReason.InsufficientEnergy);
            }

            return UAPaymentValidator.CanPayAp(
                    player,
                    cost.ActionPoints)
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

        private static void RecordFreeHandPlay(
            PlayerMatchState player,
            CardDefinition definition,
            UAPlayCost cost)
        {
            if (cost.ActionPoints == 0)
            {
                player.RecordFreeHandPlay(definition.Name);
            }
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
            string replacementInstanceId,
            int targetSlot)
        {
            if (targetSlot < -1 || targetSlot >= LineCapacity)
                return CapacityPlan.Reject(RejectReason.InvalidTarget);
            if (targetSlot >= 0)
            {
                List<CardState> line = Line(player, targetZone);
                CardState occupant = line.FirstOrDefault(card =>
                    card.Slot == targetSlot);
                if (occupant == null)
                {
                    return string.IsNullOrEmpty(replacementInstanceId)
                        ? CapacityPlan.Accept(targetZone, null)
                        : CapacityPlan.Reject(RejectReason.InvalidTarget);
                }
                return string.Equals(occupant.TopInstanceId,
                        replacementInstanceId, StringComparison.Ordinal)
                    ? CapacityPlan.Accept(targetZone, occupant)
                    : CapacityPlan.Reject(RejectReason.InvalidTarget);
            }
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
            MatchState state,
            PlayerMatchState player,
            CapacityPlan plan)
        {
            if (plan.Replacement != null)
            {
                RemoveLineCardToRemoval(state, player, plan.Replacement);
            }
        }

        private static void RemoveLineCardToRemoval(
            MatchState state,
            PlayerMatchState player,
            CardState card)
        {
            Line(player, card.Zone).Remove(card);
            foreach (CardState physicalCard in card.SplitRaidStack(
                CardZone.Removed))
            {
                if (physicalCard.Zone == CardZone.Removed)
                {
                    state.Player(physicalCard.Owner).Removed.Add(physicalCard);
                }
                else
                {
                    state.Player(physicalCard.Owner).Outside.Add(physicalCard);
                }
            }
        }

        private static void AddToLine(
            PlayerMatchState player,
            CardState card,
            CardZone zone,
            CardOrientation orientation,
            int targetSlot)
        {
            card.Zone = zone;
            card.Orientation = orientation;
            card.RaidAbilitiesEnabled = false;
            card.Slot = targetSlot >= 0
                ? targetSlot
                : FirstEmptySlot(Line(player, zone));
            Line(player, zone).Add(card);
            SortLine(Line(player, zone), zone);
        }

        private static int FirstEmptySlot(IEnumerable<CardState> line)
        {
            var used = new HashSet<int>(line.Select(card => card.Slot));
            for (int slot = 0; slot < LineCapacity; slot++)
                if (!used.Contains(slot))
                    return slot;
            return -1;
        }

        private static void SortLine(List<CardState> line, CardZone zone)
        {
            line.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            foreach (CardState card in line)
                card.Zone = zone;
        }

        private static void AssignAutomaticSlots(
            List<CardState> line,
            CardZone zone)
        {
            var used = new HashSet<int>(line
                .Where(card => card.Slot >= 0)
                .Select(card => card.Slot));
            foreach (CardState card in line.Where(card => card.Slot < 0))
            {
                for (int slot = 0; slot < LineCapacity; slot++)
                {
                    if (!used.Add(slot))
                        continue;
                    card.Slot = slot;
                    break;
                }
            }
            SortLine(line, zone);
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
                CardZone targetZone,
                int targetSlot)
            {
                Card = card;
                SourceZone = sourceZone;
                TargetZone = targetZone;
                TargetSlot = targetSlot;
            }

            public CardState Card { get; }

            public CardZone SourceZone { get; }

            public CardZone TargetZone { get; }

            public int TargetSlot { get; }
        }
    }
}
