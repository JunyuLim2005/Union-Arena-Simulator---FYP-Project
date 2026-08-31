using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal sealed class Eva093Rule : EvaRedCardRule
    {
        private const string SearchRule = "eva.093.on-play.search";
        private const string ActiveRule = "eva.093.activate-main";
        private const string OnceModifier = "eva.093.once-per-turn";
        private const string Unit00 = "\u96F6\u53F7\u6A5F";
        private const string Unit01 = "\u521D\u53F7\u6A5F";

        internal Eva093Rule() : base("UA44BT/EVA-1-093C")
        {
        }

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            CardState[] looked = state.Player(actor).Deck.Take(5).ToArray();
            if (looked.Length == 0)
            {
                return RuleResult.Accept();
            }

            string[] eligible = looked.Where(IsEligible)
                .Select(card => card.TopInstanceId)
                .ToArray();
            string[] all = looked.Select(card => card.TopInstanceId).ToArray();
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                SearchRule,
                source.TopInstanceId,
                actor,
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "add", 0, 1, true,
                        EffectCandidateQuery.FixedInstances(eligible),
                        EffectCandidateQuery.FixedInstances(all)),
                    EffectChoiceStepDefinition.OrderCards(
                        "bottom",
                        EffectCandidateQuery.FixedInstancesRemainingFromStep(
                            all, "add"))
                }));
        }

        internal override RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            if (source.Zone != CardZone.EnergyLine &&
                source.Zone != CardZone.FrontLine)
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            if (source.Modifiers.Any(modifier =>
                    modifier.Id == OnceModifier))
            {
                return RuleResult.Reject(RejectReason.OncePerTurnUsed);
            }

            source.Modifiers.Add(new CardModifierState(
                OnceModifier,
                0,
                EnergyRequirement.None,
                Array.Empty<Keyword>(),
                EffectExpiry.EndOfTurn));
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                ActiveRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "target", 1, 1, false,
                    EffectCandidateQuery.FixedInstances(
                        state.Player(actor).EnergyLine.Select(card =>
                            card.TopInstanceId)))));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == SearchRule ||
                resolution.RuleId == ActiveRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            if (resolution.RuleId == ActiveRule)
            {
                CardState target = state.Player(resolution.Owner).EnergyLine
                    .FirstOrDefault(card => card.TopInstanceId ==
                        EvaRuleCards.Selection(resolution, "target")
                            .SingleOrDefault());
                if (target == null)
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                target.Orientation = CardOrientation.Active;
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            string[] selected = EvaRuleCards.Selection(resolution, "add")
                .ToArray();
            string[] ordered = EvaRuleCards.Selection(resolution, "bottom")
                .ToArray();
            string[] lookedIds = selected.Concat(ordered).ToArray();
            CardState[] currentTop = player.Deck.Take(lookedIds.Length)
                .ToArray();
            if (lookedIds.Length == 0 || lookedIds.Length > 5 ||
                currentTop.Select(card => card.TopInstanceId)
                    .ToHashSet(StringComparer.Ordinal)
                    .SetEquals(lookedIds) == false ||
                selected.Length > 1 ||
                (selected.Length == 1 &&
                 !IsEligible(currentTop.Single(card =>
                    card.TopInstanceId == selected[0]))))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            if (selected.Length == 1)
            {
                CardState chosen = currentTop.Single(card =>
                    card.TopInstanceId == selected[0]);
                player.Deck.Remove(chosen);
                chosen.Zone = CardZone.Hand;
                chosen.Slot = -1;
                player.Hand.Add(chosen);
            }

            foreach (string id in ordered)
            {
                CardState card = player.Deck.First(candidate =>
                    candidate.TopInstanceId == id);
                player.Deck.Remove(card);
                player.Deck.Add(card);
            }

            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        private static bool IsEligible(CardState card)
        {
            return card.TopDefinition.CardType == CardType.Character &&
                (card.TopDefinition.Name.IndexOf(
                    Unit00, StringComparison.Ordinal) >= 0 ||
                 card.TopDefinition.Name.IndexOf(
                    Unit01, StringComparison.Ordinal) >= 0);
        }
    }

    internal sealed class Eva094Rule : EvaRedCardRule
    {
        private const string RetireRule = "eva.094.retire";
        private const string AttachRule = "eva.094.attach";
        private const string Rei = "\u7DBE\u6CE2 \u30EC\u30A4";
        private const string Shinji = "\u7887 \u30B7\u30F3\u30B8";
        private const string Unit01 = "\u521D\u53F7\u6A5F";

        internal Eva094Rule() : base("UA44BT/EVA-1-094C")
        {
        }

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            PlayerMatchState player = state.Player(actor);
            if (!FieldCharacters(player).Any(IsShinjiOrUnit01))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            string[] targets = state.Player(state.OpponentOf(actor)).FrontLine
                .Where(card => EvaRuleCards.CurrentBp(state, card) <= 5000)
                .Select(card => card.TopInstanceId)
                .ToArray();
            if (targets.Length == 0)
            {
                return OpenAttachmentChoice(state, actor, source.TopInstanceId);
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                RetireRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseCards(
                    "target", 1, 1, false,
                    EffectCandidateQuery.FixedInstances(targets))));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == RetireRule ||
                resolution.RuleId == AttachRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            if (resolution.RuleId == RetireRule)
            {
                string targetId = EvaRuleCards.Selection(
                    resolution, "target").SingleOrDefault();
                CardState target = state.Player(
                        state.OpponentOf(resolution.Owner)).FrontLine
                    .FirstOrDefault(card =>
                        card.TopInstanceId == targetId &&
                        EvaRuleCards.CurrentBp(state, card) <= 5000);
                if (target == null)
                {
                    return RuleResult.Reject(RejectReason.InvalidTarget);
                }

                SidelineWithOwningRegistry(state, target);
                return OpenAttachmentChoice(
                    state, resolution.Owner, resolution.SourceInstanceId);
            }

            string reiId = EvaRuleCards.Selection(resolution, "rei")
                .SingleOrDefault();
            string shinjiId = EvaRuleCards.Selection(resolution, "shinji")
                .SingleOrDefault();
            if (reiId == null && shinjiId == null)
            {
                state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            CardState rei = player.Outside.FirstOrDefault(card =>
                card.TopInstanceId == reiId && IsRei(card));
            CardState shinji = FieldCharacters(player).FirstOrDefault(card =>
                card.TopInstanceId == shinjiId && IsShinji(card) &&
                card.FaceDownCards.Count == 0);
            if (rei == null || shinji == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            player.Outside.Remove(rei);
            shinji.AttachFaceDown(rei);
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }

        private static RuleResult OpenAttachmentChoice(
            MatchState state,
            PlayerId actor,
            string sourceId)
        {
            state.CompletedEffectSession = null;
            PlayerMatchState player = state.Player(actor);
            string[] reiIds = player.Outside.Where(IsRei)
                .Select(card => card.TopInstanceId)
                .ToArray();
            string[] shinjiIds = FieldCharacters(player)
                .Where(card => IsShinji(card) &&
                    card.FaceDownCards.Count == 0)
                .Select(card => card.TopInstanceId)
                .ToArray();
            if (reiIds.Length == 0 || shinjiIds.Length == 0)
            {
                return RuleResult.Accept();
            }

            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                AttachRule,
                sourceId,
                actor,
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "rei", 0, 1, true,
                        EffectCandidateQuery.FixedInstances(reiIds)),
                    EffectChoiceStepDefinition.ChooseCards(
                        "shinji", 1, 1, false,
                        EffectCandidateQuery.FixedInstancesWhenStepSelected(
                            shinjiIds, "rei"))
                }));
        }

        private static IEnumerable<CardState> FieldCharacters(
            PlayerMatchState player)
        {
            return player.FrontLine.Concat(player.EnergyLine).Where(card =>
                card.TopDefinition.CardType == CardType.Character);
        }

        private static bool IsShinjiOrUnit01(CardState card)
        {
            return IsShinji(card) || card.TopDefinition.Name.IndexOf(
                Unit01, StringComparison.Ordinal) >= 0;
        }

        private static bool IsShinji(CardState card)
        {
            return string.Equals(card.TopDefinition.Name, Shinji,
                StringComparison.Ordinal);
        }

        private static bool IsRei(CardState card)
        {
            return card.TopDefinition.CardType == CardType.Character &&
                string.Equals(card.TopDefinition.Name, Rei,
                    StringComparison.Ordinal);
        }
    }

    internal sealed class Eva100Rule : EvaRedCardRule
    {
        private const string ActivateApRule = "eva.100.activate-ap";

        internal Eva100Rule() : base("UA44BT/EVA-1-100U")
        {
        }

        internal override RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            PlayerMatchState player = state.Player(actor);
            int maximum = Math.Min(
                2,
                player.MaximumActionPoints - player.AvailableActionPoints);
            string[] choices = Enumerable.Range(0, maximum + 1)
                .Select(value => value.ToString(CultureInfo.InvariantCulture))
                .ToArray();
            return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                ActivateApRule,
                source.TopInstanceId,
                actor,
                EffectChoiceStepDefinition.ChooseOption(
                    "count", false, choices)));
        }

        internal override RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = resolution.RuleId == ActivateApRule;
            if (!handled)
            {
                return RuleResult.Accept();
            }

            string value = EvaRuleCards.Selection(resolution, "count")
                .SingleOrDefault();
            if (!int.TryParse(value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out int amount) ||
                amount < 0 || amount > 2)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            PlayerMatchState player = state.Player(resolution.Owner);
            if (amount > player.MaximumActionPoints -
                    player.AvailableActionPoints)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            player.AvailableActionPoints += amount;
            state.CompletedEffectSession = null;
            return RuleResult.Accept();
        }
    }
}
