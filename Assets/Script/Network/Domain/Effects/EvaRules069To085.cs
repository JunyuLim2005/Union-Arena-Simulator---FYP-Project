using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal static class EvaRuleCards
    {
        internal static CardState FindControlled(
            PlayerMatchState player,
            string topInstanceId)
        {
            return player.FrontLine.Concat(player.EnergyLine)
                .Concat(player.Outside)
                .FirstOrDefault(card => string.Equals(
                    card.TopInstanceId, topInstanceId,
                    StringComparison.Ordinal));
        }

        internal static CardState FindField(
            PlayerMatchState player,
            string topInstanceId)
        {
            return player.FrontLine.Concat(player.EnergyLine)
                .FirstOrDefault(card => string.Equals(
                    card.TopInstanceId, topInstanceId,
                    StringComparison.Ordinal));
        }

        internal static CardState FindAny(
            MatchState state,
            string topInstanceId)
        {
            foreach (PlayerMatchState player in state.Players)
            {
                CardState found = player.Deck.Concat(player.Hand)
                    .Concat(player.Life)
                    .Concat(player.RevealedLife)
                    .Concat(player.FrontLine)
                    .Concat(player.EnergyLine)
                    .Concat(player.Outside)
                    .Concat(player.Removed)
                    .FirstOrDefault(card => string.Equals(
                        card.TopInstanceId, topInstanceId,
                        StringComparison.Ordinal));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        internal static RuleResult OpenChoice(
            MatchState state,
            EffectChoiceRequest request)
        {
            state.CompletedEffectSession = null;
            return new EffectSessionEngine().OpenChoice(state, request);
        }

        internal static void MoveStandaloneOutside(
            PlayerMatchState player,
            CardState card)
        {
            RemoveFromCurrentZone(player, card);
            card.Zone = CardZone.Outside;
            card.Slot = -1;
            card.Orientation = CardOrientation.Active;
            card.RaidAbilitiesEnabled = false;
            card.Modifiers.Clear();
            player.Outside.Add(card);
            NormalizeLines(player);
        }

        internal static void MoveBetweenLines(
            PlayerMatchState player,
            CardState card)
        {
            List<CardState> source = card.Zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            List<CardState> destination = card.Zone == CardZone.FrontLine
                ? player.EnergyLine
                : player.FrontLine;
            CardZone destinationZone = card.Zone == CardZone.FrontLine
                ? CardZone.EnergyLine
                : CardZone.FrontLine;
            source.Remove(card);
            card.Zone = destinationZone;
            destination.Add(card);
            NormalizeLines(player);
        }

        internal static void SwapLines(
            PlayerMatchState player,
            CardState first,
            CardState second)
        {
            if (first.Zone == second.Zone ||
                (first.Zone != CardZone.FrontLine &&
                 first.Zone != CardZone.EnergyLine) ||
                (second.Zone != CardZone.FrontLine &&
                 second.Zone != CardZone.EnergyLine))
            {
                throw new InvalidOperationException(
                    "A line swap requires cards in different field lines.");
            }

            int firstSlot = first.Slot;
            int secondSlot = second.Slot;
            List<CardState> firstLine = first.Zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            List<CardState> secondLine = second.Zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            CardZone firstZone = first.Zone;
            CardZone secondZone = second.Zone;
            firstLine.Remove(first);
            secondLine.Remove(second);
            first.Zone = secondZone;
            second.Zone = firstZone;
            secondLine.Insert(Math.Min(firstSlot, secondLine.Count), first);
            firstLine.Insert(Math.Min(secondSlot, firstLine.Count), second);
            NormalizeLines(player);
        }

        internal static void RemoveLineCardToRemoval(
            MatchState state,
            CardState card)
        {
            PlayerMatchState controller = state.Player(card.Controller);
            if (card.Zone == CardZone.FrontLine)
            {
                controller.FrontLine.Remove(card);
            }
            else if (card.Zone == CardZone.EnergyLine)
            {
                controller.EnergyLine.Remove(card);
            }
            else
            {
                throw new InvalidOperationException(
                    "Only a field card can be removed for line capacity.");
            }

            foreach (CardState physical in card.SplitRaidStack(
                CardZone.Removed))
            {
                PlayerMatchState owner = state.Player(physical.Owner);
                if (physical.Zone == CardZone.Removed)
                {
                    owner.Removed.Add(physical);
                }
                else
                {
                    owner.Outside.Add(physical);
                }
            }

            NormalizeLines(controller);
        }

        internal static int CurrentBp(MatchState state, CardState card)
        {
            return EvaRedRuleRegistry.Shared.CurrentBp(state, card);
        }

        internal static IReadOnlyList<string> Selection(
            EffectSessionResolutionState resolution,
            string stepId)
        {
            return resolution.Selections.TryGetValue(
                stepId, out IReadOnlyList<string> values)
                ? values
                : Array.Empty<string>();
        }

        internal static EnergyRequirement RedEnergy(int amount)
        {
            return new EnergyRequirement(
                amount,
                new Dictionary<UAColor, int> { [UAColor.Red] = 1 });
        }

        private static void RemoveFromCurrentZone(
            PlayerMatchState player,
            CardState card)
        {
            switch (card.Zone)
            {
                case CardZone.Deck:
                    player.Deck.Remove(card);
                    break;
                case CardZone.Hand:
                    player.Hand.Remove(card);
                    break;
                case CardZone.FrontLine:
                    player.FrontLine.Remove(card);
                    break;
                case CardZone.EnergyLine:
                    player.EnergyLine.Remove(card);
                    break;
                case CardZone.Outside:
                    player.Outside.Remove(card);
                    break;
                default:
                    throw new InvalidOperationException(
                        "The rule cannot move a card from this zone.");
            }
        }

        internal static void NormalizeLines(PlayerMatchState player)
        {
            Normalize(player.FrontLine, CardZone.FrontLine);
            Normalize(player.EnergyLine, CardZone.EnergyLine);
        }

        private static void Normalize(
            IList<CardState> line,
            CardZone zone)
        {
            for (int index = 0; index < line.Count; index++)
            {
                line[index].Zone = zone;
                line[index].Slot = index;
            }
        }
    }

    internal sealed class Eva069Rule : EvaRedCardRule
    {
        private const string ActiveModifier = "eva.069.active";

        internal Eva069Rule() : base("UA44BT/EVA-1-069C")
        {
        }

        internal override RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            if (source.Modifiers.Any(modifier =>
                    modifier.Id == ActiveModifier))
            {
                return RuleResult.Reject(RejectReason.OncePerTurnUsed);
            }

            if ((source.Zone != CardZone.FrontLine &&
                 source.Zone != CardZone.EnergyLine) ||
                source.Orientation != CardOrientation.Active)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            source.Orientation = CardOrientation.Rested;
            source.Modifiers.Add(new CardModifierState(
                ActiveModifier,
                0,
                EvaRuleCards.RedEnergy(1),
                Array.Empty<Keyword>(),
                EffectExpiry.EndOfMain));
            return RuleResult.Accept();
        }

        internal override void BeforeMainEnds(
            MatchState state,
            CardState source)
        {
            if (source.Modifiers.Any(modifier =>
                    modifier.Id == ActiveModifier))
            {
                SidelineWithOwningRegistry(state, source);
            }
        }
    }

    internal sealed class Eva071Rule : EvaRedCardRule
    {
        private const string EnergyModifier = "eva.071.energy";
        private const string ReiName = "綾波 レイ";

        internal Eva071Rule() : base("UA44BT/EVA-1-071R")
        {
        }

        internal override bool GrantsKeyword(Keyword keyword)
        {
            return keyword == Keyword.NullifyImpact;
        }

        internal override RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            if (source.Zone != CardZone.FrontLine &&
                source.Zone != CardZone.EnergyLine)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            if (source.Modifiers.Any(modifier =>
                    modifier.Id == EnergyModifier))
            {
                return RuleResult.Reject(RejectReason.OncePerTurnUsed);
            }

            int distinctCosts = state.Player(actor).Outside
                .Where(IsRedRei)
                .Select(card => card.TopDefinition.EnergyRequirement.Total)
                .Distinct()
                .Count();
            if (distinctCosts < 2)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            source.Modifiers.Add(new CardModifierState(
                EnergyModifier,
                0,
                EvaRuleCards.RedEnergy(1),
                Array.Empty<Keyword>(),
                EffectExpiry.NextTurnStart));
            return RuleResult.Accept();
        }

        private static bool IsRedRei(CardState card)
        {
            CardDefinition definition = card.TopDefinition;
            return string.Equals(definition.Name, ReiName,
                       StringComparison.Ordinal) &&
                (definition.EnergyRequirement.Colors.ContainsKey(UAColor.Red) ||
                 definition.GeneratedEnergy.Colors.ContainsKey(UAColor.Red));
        }
    }

    internal sealed class Eva074Rule : EvaRedCardRule
    {
        private const string TopRule = "eva.074.on-play.top";

        internal Eva074Rule() : base("UA44BT/EVA-1-074U")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.ActiveFriendlyCharacter;

        internal override EnergyRequirement AdjustRequiredEnergy(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            EnergyRequirement printed)
        {
            return player.FrontLine.Count == 0 &&
                player.EnergyLine.Count == 0
                ? EnergyRequirement.None
                : printed;
        }

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            PlayerMatchState player = state.Player(actor);
            if (player.Deck.Count == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                TopRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "outside",
                    0,
                    1,
                    true,
                    EffectCandidateQuery.OwnerDeckTop(1))));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == TopRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "outside");
            if (!resolution.Cancelled && selected.Count == 1)
            {
                PlayerMatchState player = state.Player(resolution.Owner);
                CardState top = player.Deck.FirstOrDefault();
                if (top == null || top.TopInstanceId != selected[0])
                {
                    return RuleResult.Reject(RejectReason.InvalidSelection);
                }

                EvaRuleCards.MoveStandaloneOutside(player, top);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        internal override IEnumerable<CardState> TriggerCandidates(
            MatchState state)
        {
            PlayerMatchState player = state.Player(
                state.PendingTriggerCheck.DamagedPlayer);
            return player.FrontLine.Concat(player.EnergyLine)
                .Where(card => card.TopDefinition.CardType ==
                    CardType.Character);
        }

        internal override RuleResult ResolveTriggerTarget(
            MatchState state,
            CardState target,
            string modifierId)
        {
            UAActivationEngine.TryActivate(target);
            target.Modifiers.Add(new CardModifierState(
                modifierId,
                3000,
                EnergyRequirement.None,
                Array.Empty<Keyword>(),
                EffectExpiry.EndOfTurn));
            return RuleResult.Accept();
        }
    }

    internal sealed class Eva075Rule : EvaRedCardRule
    {
        private const string OutsideRule = "eva.075.outside";
        private const string SwapRule = "eva.075.on-play.swap";

        internal Eva075Rule() : base("UA44BT/EVA-1-075R")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.ColorEnemyFront;

        internal override RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            PlayerMatchState player = state.Player(actor);
            if (source.Zone != CardZone.Outside ||
                player.Hand.Count < 2)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            if (!UAEnergyCalculator.CanMeetEnergy(
                    player, source.TopDefinition.EnergyRequirement))
            {
                return RuleResult.Reject(RejectReason.InsufficientEnergy);
            }

            if (!UAPaymentValidator.CanPayAp(player, 1))
            {
                return RuleResult.Reject(
                    RejectReason.InsufficientActionPoints);
            }

            var lines = new List<string>();
            if (player.FrontLine.Count < 4)
            {
                lines.Add("front");
            }

            if (player.EnergyLine.Count < 4)
            {
                lines.Add("energy");
            }

            if (lines.Count == 0)
            {
                return RuleResult.Reject(RejectReason.LineCapacityExceeded);
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                OutsideRule,
                source.TopInstanceId,
                actor,
                new[]
                {
                    EffectChoiceStepDefinition.ChooseOption(
                        "line", false, lines),
                    EffectChoiceStepDefinition.ChooseCards(
                        "discard", 2, 2, false,
                        EffectCandidateQuery.OwnerZone(CardZone.Hand))
                }));
        }

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            PlayerMatchState player = state.Player(actor);
            IEnumerable<CardState> candidates = source.Zone ==
                CardZone.FrontLine
                ? player.EnergyLine
                : player.FrontLine;
            string[] ids = candidates
                .Where(card => card.TopDefinition.CardType ==
                    CardType.Character)
                .Select(card => card.TopInstanceId)
                .ToArray();
            if (ids.Length == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                SwapRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "target", 0, 1, true,
                    EffectCandidateQuery.FixedInstances(ids))));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == OutsideRule ||
                resolution.RuleId == SwapRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            return resolution.RuleId == OutsideRule
                ? ResolveOutside(state, resolution)
                : ResolveSwap(state, resolution);
        }

        internal override IEnumerable<CardState> TriggerCandidates(
            MatchState state)
        {
            return state.Player(state.PendingTriggerCheck.DamageSourcePlayer)
                .FrontLine.Where(card =>
                    EvaRuleCards.CurrentBp(state, card) <= 2500);
        }

        internal override RuleResult ResolveTriggerTarget(
            MatchState state,
            CardState target,
            string modifierId)
        {
            SidelineWithOwningRegistry(state, target);
            return RuleResult.Accept();
        }

        private RuleResult ResolveOutside(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = player.Outside.FirstOrDefault(card =>
                card.TopInstanceId == resolution.SourceInstanceId &&
                card.TopDefinition.CardId == CardId);
            IReadOnlyList<string> lines = EvaRuleCards.Selection(
                resolution, "line");
            IReadOnlyList<string> discards = EvaRuleCards.Selection(
                resolution, "discard");
            if (source == null || lines.Count != 1 || discards.Count != 2 ||
                discards.Distinct(StringComparer.Ordinal).Count() != 2 ||
                !UAEnergyCalculator.CanMeetEnergy(
                    player, source.TopDefinition.EnergyRequirement) ||
                !UAPaymentValidator.CanPayAp(player, 1))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            CardZone zone = lines[0] == "front"
                ? CardZone.FrontLine
                : lines[0] == "energy"
                    ? CardZone.EnergyLine
                    : (CardZone)(-1);
            List<CardState> line = zone == CardZone.FrontLine
                ? player.FrontLine
                : zone == CardZone.EnergyLine
                    ? player.EnergyLine
                    : null;
            CardState[] cards = discards.Select(id => player.Hand
                    .FirstOrDefault(card => card.TopInstanceId == id))
                .ToArray();
            if (line == null || line.Count >= 4 ||
                cards.Any(card => card == null))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            UAPaymentValidator.TryRestAp(player, 1);
            foreach (CardState card in cards)
            {
                EvaRuleCards.MoveStandaloneOutside(player, card);
            }

            player.Outside.Remove(source);
            source.Zone = zone;
            source.Orientation = CardOrientation.Rested;
            source.Slot = line.Count;
            line.Add(source);
            EvaRuleCards.NormalizeLines(player);
            state.CompletedEffectSession = null;
            return OnPlayed(state, resolution.Owner, source);
        }

        private static RuleResult ResolveSwap(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = EvaRuleCards.FindField(
                player, resolution.SourceInstanceId);
            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "target");
            if (resolution.Cancelled || selected.Count == 0)
            {
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            CardState target = EvaRuleCards.FindField(player, selected[0]);
            if (source == null || target == null || source.Zone == target.Zone)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            EvaRuleCards.SwapLines(player, source, target);
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }

    internal sealed class Eva080Rule : EvaRedCardRule
    {
        internal const string DiscountPrefix = "eva.080.next-use:";
        private const string TargetRule = "eva.080.activate.target";
        private const string ShinjiName = "碇 シンジ";
        private const string UnitOneNameFragment = "初号機";

        internal Eva080Rule() : base("UA44BT/EVA-1-080SR★")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.Raid;

        internal override EvaAbilityKind RaidRequiredAbilities =>
            EvaAbilityKind.ActivateMain | EvaAbilityKind.OnSidelined;

        internal override RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            if (source.Zone != CardZone.FrontLine)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            SidelineWithOwningRegistry(state, source);
            state.TimedEffects.Add(new TimedEffectState(
                DiscountPrefix + source.TopInstanceId + ":" +
                    state.TurnNumber + ":" + state.Revision,
                actor,
                EffectExpiry.EndOfTurn));

            string[] targets = state.Player(state.OpponentOf(actor))
                .FrontLine.Select(card => card.TopInstanceId).ToArray();
            if (targets.Length == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                TargetRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "target", 0, 1, true,
                    EffectCandidateQuery.FixedInstances(targets))));
        }

        internal override void OnSidelined(
            MatchState state,
            CardState source)
        {
            PlayerMatchState player = state.Player(source.Controller);
            MatchSetupEngine.DrawTop(player);
            MatchSetupEngine.DrawTop(player);
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == TargetRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "target");
            if (!resolution.Cancelled && selected.Count == 1)
            {
                PlayerMatchState opponent = state.Player(
                    state.OpponentOf(resolution.Owner));
                CardState target = opponent.FrontLine.FirstOrDefault(card =>
                    card.TopInstanceId == selected[0]);
                if (target == null)
                {
                    return RuleResult.Reject(RejectReason.InvalidSelection);
                }

                SidelineWithOwningRegistry(state, target);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        internal static bool MatchesDiscount(CardDefinition definition)
        {
            return definition.CardType == CardType.Character &&
                (string.Equals(definition.Name, ShinjiName,
                     StringComparison.Ordinal) ||
                 definition.Name.IndexOf(UnitOneNameFragment,
                     StringComparison.Ordinal) >= 0);
        }
    }

    internal sealed class Eva084Rule : EvaRedCardRule
    {
        private const string DiscardRule = "eva.084.on-play.discard";

        internal Eva084Rule() : base("UA44BT/EVA-1-084C")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.Draw;

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            PlayerMatchState player = state.Player(actor);
            MatchSetupEngine.DrawTop(player);
            if (player.Hand.Count == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                DiscardRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "discard", 1, 1, false,
                    EffectCandidateQuery.OwnerZone(CardZone.Hand))));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == DiscardRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "discard");
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState card = selected.Count == 1
                ? player.Hand.FirstOrDefault(candidate =>
                    candidate.TopInstanceId == selected[0])
                : null;
            if (card == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            EvaRuleCards.MoveStandaloneOutside(player, card);
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }

    internal sealed class Eva085Rule : EvaRedCardRule
    {
        private const string OptionRule = "eva.085.on-play.option";
        private const string BuffRule = "eva.085.on-play.buff";
        private const string MoveRule = "eva.085.on-play.move";
        private const string ReplaceRule = "eva.085.on-play.replace";

        internal Eva085Rule() : base("UA44BT/EVA-1-085R")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.Draw;

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                OptionRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseOption(
                    "option", false, new[] { "buff", "move" })));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == OptionRule ||
                resolution.RuleId == BuffRule ||
                resolution.RuleId == MoveRule ||
                resolution.RuleId == ReplaceRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            switch (resolution.RuleId)
            {
                case OptionRule:
                    return ResolveOption(state, resolution);
                case BuffRule:
                    return ResolveBuff(state, resolution);
                case MoveRule:
                    return ResolveMove(state, resolution);
                default:
                    return ResolveReplacement(state, resolution);
            }
        }

        private static RuleResult ResolveOption(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = EvaRuleCards.FindField(
                player, resolution.SourceInstanceId);
            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "option");
            if (source == null || selected.Count != 1)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            bool buff = selected[0] == "buff";
            if (!buff && selected[0] != "move")
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            string[] ids = player.FrontLine.Concat(player.EnergyLine)
                .Where(card => card.TopDefinition.CardType ==
                        CardType.Character &&
                    (!buff || card.TopInstanceId != source.TopInstanceId))
                .Select(card => card.TopInstanceId)
                .ToArray();
            state.CompletedEffectSession = null;
            if (ids.Length == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                buff ? BuffRule : MoveRule,
                source.TopInstanceId,
                resolution.Owner,
                EffectChoiceStepDefinition.ChooseCards(
                    "target", 0, 1, true,
                    EffectCandidateQuery.FixedInstances(ids))));
        }

        private static RuleResult ResolveBuff(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "target");
            if (resolution.Cancelled || selected.Count == 0)
            {
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = EvaRuleCards.FindField(
                player, resolution.SourceInstanceId);
            CardState target = EvaRuleCards.FindField(player, selected[0]);
            if (source == null || target == null ||
                source.TopInstanceId == target.TopInstanceId)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            target.Modifiers.Add(new CardModifierState(
                resolution.SessionId + ":bp",
                1000,
                EnergyRequirement.None,
                Array.Empty<Keyword>(),
                EffectExpiry.EndOfTurn));
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        private static RuleResult ResolveMove(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "target");
            if (resolution.Cancelled || selected.Count == 0)
            {
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            CardState moving = EvaRuleCards.FindField(player, selected[0]);
            if (moving == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            List<CardState> destination = moving.Zone == CardZone.FrontLine
                ? player.EnergyLine
                : player.FrontLine;
            if (destination.Count < 4)
            {
                EvaRuleCards.MoveBetweenLines(player, moving);
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            string[] replacements = destination
                .Select(card => card.TopInstanceId).ToArray();
            state.CompletedEffectSession = null;
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                ReplaceRule,
                moving.TopInstanceId,
                resolution.Owner,
                EffectChoiceStepDefinition.ChooseCards(
                    "replacement", 1, 1, false,
                    EffectCandidateQuery.FixedInstances(replacements))));
        }

        private static RuleResult ResolveReplacement(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState moving = EvaRuleCards.FindField(
                player, resolution.SourceInstanceId);
            IReadOnlyList<string> selected = EvaRuleCards.Selection(
                resolution, "replacement");
            CardState replacement = selected.Count == 1
                ? EvaRuleCards.FindField(player, selected[0])
                : null;
            if (moving == null || replacement == null ||
                moving.Zone == replacement.Zone)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            EvaRuleCards.RemoveLineCardToRemoval(state, replacement);
            EvaRuleCards.MoveBetweenLines(player, moving);
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }
}
