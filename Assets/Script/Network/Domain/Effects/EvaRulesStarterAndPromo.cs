using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal sealed class Eva102Rule : EvaRedCardRule
    {
        private const string TopTwoRule = "eva.102.on-play.top-two";

        internal Eva102Rule() : base("UA44ST/EVA-1-102R")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.ActiveFriendlyCharacter;

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            CardState[] looked = state.Player(actor).Deck.Take(2).ToArray();
            if (looked.Length == 0)
            {
                return RuleResult.Accept();
            }

            string[] ids = looked.Select(card => card.TopInstanceId).ToArray();
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                TopTwoRule,
                source.TopInstanceId,
                actor,
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "keep", 0, looked.Length, true,
                        EffectCandidateQuery.FixedInstances(ids)),
                    EffectChoiceStepDefinition.OrderCards(
                        "top",
                        EffectCandidateQuery.SelectedFromStep("keep"))
                }));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == TopTwoRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            string[] kept = EvaRuleCards.Selection(resolution, "keep")
                .ToArray();
            string[] ordered = EvaRuleCards.Selection(resolution, "top")
                .ToArray();
            CardState[] looked = player.Deck.Take(
                Math.Min(2, player.Deck.Count)).ToArray();
            var lookedIds = new HashSet<string>(looked.Select(card =>
                card.TopInstanceId), StringComparer.Ordinal);
            if (kept.Length > looked.Length ||
                kept.Any(id => !lookedIds.Contains(id)) ||
                !new HashSet<string>(kept, StringComparer.Ordinal)
                    .SetEquals(ordered))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            foreach (CardState card in looked)
            {
                player.Deck.Remove(card);
            }

            var keepSet = new HashSet<string>(kept, StringComparer.Ordinal);
            foreach (CardState card in looked.Where(card =>
                !keepSet.Contains(card.TopInstanceId)))
            {
                card.Zone = CardZone.Outside;
                card.Slot = -1;
                player.Outside.Add(card);
            }

            for (int index = ordered.Length - 1; index >= 0; index--)
            {
                CardState card = looked.Single(item =>
                    item.TopInstanceId == ordered[index]);
                card.Zone = CardZone.Deck;
                player.Deck.Insert(0, card);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }

    internal sealed class Eva070PromoRule : EvaRedCardRule
    {
        private const string TopThreeRule = "eva.070promo.on-play.top-three";

        internal Eva070PromoRule() : base("UAPR/EVA-1-070U")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.Draw;

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            CardState[] looked = state.Player(actor).Deck.Take(3).ToArray();
            if (looked.Length == 0)
            {
                return RuleResult.Accept();
            }

            string[] ids = looked.Select(card => card.TopInstanceId).ToArray();
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                TopThreeRule,
                source.TopInstanceId,
                actor,
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "outside", 0, 1, true,
                        EffectCandidateQuery.FixedInstances(ids)),
                    EffectChoiceStepDefinition.OrderCards(
                        "top",
                        EffectCandidateQuery.RemainingFromStep("outside"))
                }));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == TopThreeRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            string[] outside = EvaRuleCards.Selection(resolution, "outside")
                .ToArray();
            string[] ordered = EvaRuleCards.Selection(resolution, "top")
                .ToArray();
            int lookedCount = outside.Length + ordered.Length;
            CardState[] looked = player.Deck.Take(lookedCount).ToArray();
            var submitted = new HashSet<string>(
                outside.Concat(ordered), StringComparer.Ordinal);
            if (lookedCount == 0 || lookedCount > 3 || outside.Length > 1 ||
                !submitted.SetEquals(looked.Select(card =>
                    card.TopInstanceId)))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            foreach (CardState card in looked)
            {
                player.Deck.Remove(card);
            }

            if (outside.Length == 1)
            {
                CardState removed = looked.Single(card =>
                    card.TopInstanceId == outside[0]);
                removed.Zone = CardZone.Outside;
                removed.Slot = -1;
                player.Outside.Add(removed);
            }

            for (int index = ordered.Length - 1; index >= 0; index--)
            {
                CardState card = looked.Single(item =>
                    item.TopInstanceId == ordered[index]);
                card.Zone = CardZone.Deck;
                player.Deck.Insert(0, card);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }

    internal sealed class Eva105Rule : EvaRedCardRule
    {
        private const string DiscardRule =
            "eva.105.when-sidelined.discard";
        private const string DeployRule =
            "eva.105.when-sidelined.deploy";
        private const string LineRule =
            "eva.105.when-sidelined.line";
        private const string Rei = "\u7DBE\u6CE2 \u30EC\u30A4";

        internal Eva105Rule() : base("UA44ST/EVA-1-105SR")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.Raid;

        internal override EvaAbilityKind RaidRequiredAbilities =>
            EvaAbilityKind.Keyword | EvaAbilityKind.OnSidelined;

        internal override bool DeferWhenNestedSidelined => true;

        internal override bool GrantsKeyword(Keyword keyword)
        {
            return keyword == Keyword.DoubleBlock;
        }

        internal override void OnSidelined(
            MatchState state,
            CardState source)
        {
            PlayerMatchState player = state.Player(source.Controller);
            MatchSetupEngine.DrawTop(player);
            MatchSetupEngine.DrawTop(player);
            if (player.Hand.Count == 0)
            {
                return;
            }

            EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                DiscardRule,
                source.TopInstanceId,
                player.Id,
                EffectChoiceStepDefinition.ChooseCards(
                    "discard", 0, 1, true,
                    EffectCandidateQuery.OwnerZone(CardZone.Hand))));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == DiscardRule ||
                resolution.RuleId == DeployRule ||
                resolution.RuleId == LineRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            switch (resolution.RuleId)
            {
                case DiscardRule:
                    return ResolveDiscard(state, resolution);
                case DeployRule:
                    return ResolveDeploy(state, resolution);
                default:
                    return ResolveLine(state, resolution);
            }
        }

        private static RuleResult ResolveDiscard(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            string discardId = EvaRuleCards.Selection(
                resolution, "discard").SingleOrDefault();
            if (discardId == null)
            {
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            CardState discard = player.Hand.FirstOrDefault(card =>
                card.TopInstanceId == discardId);
            if (discard == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            EvaRuleCards.MoveStandaloneOutside(player, discard);
            string[] eligible = player.Outside.Where(IsLowCostRedRei)
                .Where(card => player.FrontLine.Count < 4 ||
                    player.EnergyLine.Count < 4)
                .Select(card => card.TopInstanceId)
                .ToArray();
            state.CompletedEffectSession = null;
            if (eligible.Length == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                DeployRule,
                resolution.SourceInstanceId,
                resolution.Owner,
                EffectChoiceStepDefinition.ChooseCards(
                    "rei", 0, 1, true,
                    EffectCandidateQuery.FixedInstances(eligible))));
        }

        private static RuleResult ResolveDeploy(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            string reiId = EvaRuleCards.Selection(
                resolution, "rei").SingleOrDefault();
            if (reiId == null)
            {
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            CardState rei = player.Outside.FirstOrDefault(card =>
                card.TopInstanceId == reiId && IsLowCostRedRei(card));
            if (rei == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            string[] lines = new[]
            {
                player.FrontLine.Count < 4 ? "front" : null,
                player.EnergyLine.Count < 4 ? "energy" : null
            }.Where(item => item != null).ToArray();
            if (lines.Length == 0)
            {
                return RuleResult.Reject(RejectReason.LineCapacityExceeded);
            }

            state.CompletedEffectSession = null;
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                LineRule,
                rei.TopInstanceId,
                resolution.Owner,
                EffectChoiceStepDefinition.ChooseOption(
                    "line", false, lines)));
        }

        private static RuleResult ResolveLine(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState rei = player.Outside.FirstOrDefault(card =>
                card.TopInstanceId == resolution.SourceInstanceId &&
                IsLowCostRedRei(card));
            string line = EvaRuleCards.Selection(
                resolution, "line").SingleOrDefault();
            List<CardState> destination = line == "front"
                ? player.FrontLine
                : line == "energy"
                    ? player.EnergyLine
                    : null;
            CardZone zone = line == "front"
                ? CardZone.FrontLine
                : CardZone.EnergyLine;
            if (rei == null || destination == null || destination.Count >= 4)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            player.Outside.Remove(rei);
            rei.Zone = zone;
            rei.Orientation = CardOrientation.Rested;
            rei.Slot = destination.Count;
            destination.Add(rei);
            state.CompletedEffectSession = null;
            return EvaRedRuleRegistry.Shared.OnPlayed(
                state, resolution.Owner, rei);
        }

        private static bool IsLowCostRedRei(CardState card)
        {
            return card.TopDefinition.CardType == CardType.Character &&
                string.Equals(card.TopDefinition.Name, Rei,
                    StringComparison.Ordinal) &&
                card.TopDefinition.EnergyRequirement.Total <= 1 &&
                card.TopDefinition.EnergyRequirement.Colors.TryGetValue(
                    UAColor.Red, out int red) && red > 0;
        }
    }

    internal sealed class Eva079PromoRule : EvaRedCardRule
    {
        private const string AttachRule = "eva.079.on-play.attach";
        private const string ReturnRule = "eva.079.attack-end.return";
        private const string Rei = "\u7DBE\u6CE2 \u30EC\u30A4";

        internal Eva079PromoRule() : base("UAPR/EVA-1-079UR")
        {
        }

        public override EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.Raid;

        internal override EvaAbilityKind RaidRequiredAbilities =>
            EvaAbilityKind.OnPlayed | EvaAbilityKind.Keyword |
            EvaAbilityKind.Bp | EvaAbilityKind.Impact |
            EvaAbilityKind.TriggerProtection | EvaAbilityKind.AttackEnd;

        internal override bool GrantsKeyword(Keyword keyword)
        {
            return keyword == Keyword.Impact;
        }

        internal override int AdjustCurrentBp(
            MatchState state,
            CardState card,
            int currentBp)
        {
            return card.FaceDownCards.Count == 0 &&
                state.ActivePlayer == card.Controller
                ? currentBp + 5000
                : currentBp;
        }

        internal override int CurrentImpactDamage(
            MatchState state,
            CardState card)
        {
            return card.FaceDownCards.Count == 0 &&
                state.ActivePlayer == card.Controller
                ? 3
                : 0;
        }

        internal override bool CanBeSelectedByOpponentTrigger(
            MatchState state,
            CardState card,
            PlayerId triggerOwner)
        {
            return triggerOwner == card.Controller ||
                card.FaceDownCards.Count < 4;
        }

        internal override bool CanTriggerAtAttackEnd(
            MatchState state,
            CardState source,
            PendingAttackState attack)
        {
            return attack != null &&
                string.Equals(attack.AttackerInstanceId, source.TopInstanceId,
                    StringComparison.Ordinal) &&
                source.FaceDownCards.Count > 0;
        }

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            CardState[] eligible = state.Player(actor).Outside
                .Where(IsRedRei).ToArray();
            int maximum = eligible.Select(card =>
                    card.TopDefinition.EnergyRequirement.Total)
                .Distinct().Count();
            if (maximum == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                AttachRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "rei", 0, maximum, true,
                    EffectCandidateQuery.FixedInstances(eligible.Select(
                        card => card.TopInstanceId)))));
        }

        internal override RuleResult OnAttackEnd(
            MatchState state,
            CardState attacker)
        {
            if (attacker.FaceDownCards.Count == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                ReturnRule,
                attacker.TopInstanceId,
                attacker.Controller,
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "cards", 0,
                        Math.Min(2, attacker.FaceDownCards.Count), true,
                        EffectCandidateQuery.OwnerFaceDownUnderSource()),
                    EffectChoiceStepDefinition.OrderCards(
                        "remaining",
                        EffectCandidateQuery
                            .OwnerFaceDownRemainingFromStep("cards"))
                }));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == AttachRule ||
                resolution.RuleId == ReturnRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            return resolution.RuleId == AttachRule
                ? ResolveAttach(state, resolution)
                : ResolveReturn(state, resolution);
        }

        private static RuleResult ResolveAttach(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = EvaRuleCards.FindField(
                player, resolution.SourceInstanceId);
            string[] selected = EvaRuleCards.Selection(resolution, "rei")
                .ToArray();
            CardState[] cards = selected.Select(id =>
                    player.Outside.FirstOrDefault(card =>
                        card.TopInstanceId == id && IsRedRei(card)))
                .ToArray();
            if (source == null || cards.Any(card => card == null) ||
                cards.Select(card =>
                        card.TopDefinition.EnergyRequirement.Total)
                    .Distinct().Count() != cards.Length)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            foreach (CardState card in cards)
            {
                player.Outside.Remove(card);
                source.AttachFaceDown(card);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        private static RuleResult ResolveReturn(
            MatchState state,
            EffectSessionResolutionState resolution)
        {
            PlayerMatchState player = state.Player(resolution.Owner);
            CardState source = EvaRuleCards.FindField(
                player, resolution.SourceInstanceId);
            string[] selected = EvaRuleCards.Selection(resolution, "cards")
                .ToArray();
            string[] ordered = EvaRuleCards.Selection(
                resolution, "remaining").ToArray();
            var allSubmitted = new HashSet<string>(
                selected.Concat(ordered), StringComparer.Ordinal);
            if (source == null || selected.Length > 2 ||
                selected.Distinct(StringComparer.Ordinal).Count() !=
                    selected.Length ||
                ordered.Distinct(StringComparer.Ordinal).Count() !=
                    ordered.Length ||
                !allSubmitted.SetEquals(source.FaceDownCards.Select(
                    layer => layer.InstanceId)) ||
                allSubmitted.Count != selected.Length + ordered.Length)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            CardState[] detachedCards = source.DetachFaceDown(
                selected, CardZone.Hand).ToArray();
            source.ReorderFaceDown(ordered);
            foreach (CardState detached in detachedCards)
            {
                state.Player(detached.Owner).Hand.Add(detached);
            }

            if (detachedCards.Length > 0)
            {
                state.RecordPublicCardReveal(
                    resolution.Owner,
                    detachedCards,
                    RevealAudience.AllPlayers,
                    RevealLifetime.CurrentRevision);
            }

            if (selected.Length == 2)
            {
                UAActivationEngine.TryActivate(source);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        private static bool IsRedRei(CardState card)
        {
            return card.TopDefinition.CardType == CardType.Character &&
                string.Equals(card.TopDefinition.Name, Rei,
                    StringComparison.Ordinal) &&
                card.TopDefinition.EnergyRequirement.Colors.TryGetValue(
                    UAColor.Red, out int red) && red > 0;
        }
    }
}
