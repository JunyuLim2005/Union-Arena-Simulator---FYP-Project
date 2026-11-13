using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum EvaRedTriggerMode
    {
        None,
        ActiveFriendlyCharacter,
        ColorEnemyFront,
        Draw,
        Raid
    }

    [Flags]
    internal enum EvaAbilityKind
    {
        None = 0,
        OnPlayed = 1 << 0,
        ActivateMain = 1 << 1,
        WhenAttacking = 1 << 2,
        AttackEnd = 1 << 3,
        OnSidelined = 1 << 4,
        Keyword = 1 << 5,
        Bp = 1 << 6,
        Impact = 1 << 7,
        TriggerProtection = 1 << 8,
        BeforeMainEnds = 1 << 9
    }

    public abstract class EvaRedCardRule
    {
        private EvaRedRuleRegistry owningRegistry;

        protected EvaRedCardRule(string cardId)
        {
            if (string.IsNullOrWhiteSpace(cardId))
            {
                throw new ArgumentException(
                    "A card rule requires an exact CardId.", nameof(cardId));
            }

            CardId = cardId;
        }

        public string CardId { get; }

        public virtual EvaRedTriggerMode TriggerMode =>
            EvaRedTriggerMode.None;

        internal virtual EvaAbilityKind RaidRequiredAbilities =>
            EvaAbilityKind.None;

        internal void BindTo(EvaRedRuleRegistry registry)
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            if (owningRegistry != null &&
                !ReferenceEquals(owningRegistry, registry))
            {
                throw new InvalidOperationException(
                    "A card rule cannot belong to multiple registries.");
            }

            owningRegistry = registry;
        }

        protected void SidelineWithOwningRegistry(
            MatchState state,
            CardState card)
        {
            if (owningRegistry == null)
            {
                throw new InvalidOperationException(
                    "The card rule is not bound to a registry.");
            }

            UAAttackEngine.Sideline(state, card, owningRegistry);
        }

        internal virtual bool GrantsKeyword(Keyword keyword)
        {
            return false;
        }

        internal virtual int AdjustCurrentBp(
            MatchState state,
            CardState card,
            int currentBp)
        {
            return currentBp;
        }

        internal virtual int CurrentImpactDamage(
            MatchState state,
            CardState card)
        {
            return card.TopDefinition.ImpactDamage;
        }

        internal virtual bool CanBeSelectedByOpponentTrigger(
            MatchState state,
            CardState card,
            PlayerId triggerOwner)
        {
            return true;
        }

        internal virtual bool CanTriggerAtAttackEnd(
            MatchState state,
            CardState source,
            PendingAttackState attack)
        {
            return false;
        }

        internal virtual RuleResult OnAttackEnd(
            MatchState state,
            CardState attacker)
        {
            return RuleResult.Accept();
        }

        internal virtual EnergyRequirement AdjustRequiredEnergy(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            EnergyRequirement printed)
        {
            return printed;
        }

        internal virtual RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            return RuleResult.Reject(RejectReason.InvalidCommand);
        }

        internal virtual RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState source)
        {
            return RuleResult.Accept();
        }

        internal virtual RuleResult OnWhenAttacking(
            MatchState state,
            CardState attacker)
        {
            return RuleResult.Accept();
        }

        internal virtual RuleResult ResolveCompletedEffect(
            MatchState state,
            EffectSessionResolutionState resolution,
            out bool handled)
        {
            handled = false;
            return RuleResult.Accept();
        }

        internal virtual void BeforeMainEnds(
            MatchState state,
            CardState source)
        {
        }

        internal virtual void OnSidelined(
            MatchState state,
            CardState source)
        {
        }

        internal virtual bool DeferWhenNestedSidelined => false;

        internal virtual IEnumerable<CardState> TriggerCandidates(
            MatchState state)
        {
            return Enumerable.Empty<CardState>();
        }

        internal virtual RuleResult ResolveTriggerTarget(
            MatchState state,
            CardState target,
            string modifierId)
        {
            return RuleResult.Reject(RejectReason.InvalidCommand);
        }
    }

    public sealed class EvaRedRuleRegistry
    {
        private readonly IReadOnlyDictionary<string, EvaRedCardRule> exactRules;
        private readonly IReadOnlyDictionary<string, EvaRedCardRule> canonicalRules;

        internal EvaRedRuleRegistry(IEnumerable<EvaRedCardRule> cardRules)
        {
            if (cardRules == null)
            {
                throw new ArgumentNullException(nameof(cardRules));
            }

            EvaRedCardRule[] copy = cardRules.ToArray();
            if (copy.Any(rule => rule == null))
            {
                throw new ArgumentException(
                    "A rule registry cannot contain null rules.",
                    nameof(cardRules));
            }

            if (copy.GroupBy(rule => rule.CardId, StringComparer.Ordinal)
                .Any(group => group.Count() > 1))
            {
                throw new ArgumentException(
                    "A rule registry cannot contain duplicate CardIds.",
                    nameof(cardRules));
            }

            var canonical = new Dictionary<string, EvaRedCardRule>(
                StringComparer.Ordinal);
            foreach (EvaRedCardRule rule in copy)
            {
                string key = UACardIdentity.CanonicalKey(rule.CardId);
                if (canonical.TryGetValue(key, out EvaRedCardRule existing))
                {
                    throw new ArgumentException(
                        "A rule registry cannot map canonical key " + key +
                        " to both " + existing.CardId + " and " +
                        rule.CardId + ".",
                        nameof(cardRules));
                }
                canonical.Add(key, rule);
            }

            foreach (EvaRedCardRule rule in copy)
            {
                rule.BindTo(this);
            }

            exactRules = new ReadOnlyDictionary<string, EvaRedCardRule>(
                copy.ToDictionary(rule => rule.CardId,
                    StringComparer.Ordinal));
            canonicalRules =
                new ReadOnlyDictionary<string, EvaRedCardRule>(canonical);
        }

        internal static EvaRedRuleRegistry Shared { get; } = Create();

        public IReadOnlyCollection<string> CardIds =>
            new ReadOnlyCollection<string>(exactRules.Keys.ToArray());

        public static EvaRedRuleRegistry Create()
        {
            return new EvaRedRuleRegistry(new EvaRedCardRule[]
            {
                new Eva069Rule(),
                new Eva071Rule(),
                new Eva074Rule(),
                new Eva075Rule(),
                new Eva080Rule(),
                new Eva084Rule(),
                new Eva085Rule(),
                new Eva093Rule(),
                new Eva094Rule(),
                new Eva100Rule(),
                new Eva102Rule(),
                new Eva105Rule(),
                new Eva070PromoRule(),
                new Eva079PromoRule()
            });
        }

        public bool TryGetRule(string exactCardId, out EvaRedCardRule rule)
        {
            rule = null;
            if (string.IsNullOrWhiteSpace(exactCardId))
            {
                return false;
            }

            if (exactRules.TryGetValue(exactCardId, out rule))
            {
                return true;
            }

            try
            {
                string canonicalKey =
                    UACardIdentity.CanonicalKey(exactCardId);
                return canonicalRules.TryGetValue(canonicalKey, out rule);
            }
            catch (FormatException)
            {
                rule = null;
                return false;
            }
        }

        public bool HasCoverage(string exactCardId)
        {
            return TryGetRule(exactCardId, out _);
        }

        internal RuleResult ActivateMain(
            MatchState state,
            PlayerId actor,
            string sourceInstanceId)
        {
            if (state.ActivePlayer != actor)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (state.Phase != UAPhase.Main)
            {
                return RuleResult.Reject(RejectReason.WrongPhase);
            }

            if (state.PendingDecision != null)
            {
                return RuleResult.Reject(RejectReason.PendingDecision);
            }

            if (state.PendingEffectSession != null)
            {
                return RuleResult.Reject(RejectReason.PendingEffectSession);
            }

            CardState source = EvaRuleCards.FindControlled(
                state.Player(actor), sourceInstanceId);
            if (source == null ||
                !TryGetRule(source.TopDefinition.CardId, out EvaRedCardRule rule) ||
                !AbilityEnabled(source, rule, EvaAbilityKind.ActivateMain))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            return rule.ActivateMain(state, actor, source);
        }

        internal UAPlayCost GetPlayCost(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            UAPlayKind playKind)
        {
            EnergyRequirement energy = card.TopDefinition.EnergyRequirement;
            if (TryGetRule(card.TopDefinition.CardId, out EvaRedCardRule rule))
            {
                energy = rule.AdjustRequiredEnergy(
                    state, player, card, energy);
            }

            int ap = card.TopDefinition.APConsumption;
            int discountCount = Eva080Rule.MatchesDiscount(
                    card.TopDefinition)
                ? Eva080DiscountCount(state, player.Id)
                : 0;
            if (discountCount > 0)
            {
                energy = ReduceRequiredEnergy(energy, discountCount);
                ap = Math.Max(0, ap - discountCount);
            }

            return UAPlayCostModifierRegistry.Apply(
                state, player, card, playKind, new UAPlayCost(energy, ap));
        }

        internal void ConsumePlayDiscount(
            MatchState state,
            PlayerId player,
            CardDefinition definition)
        {
            if (!Eva080Rule.MatchesDiscount(definition))
            {
                return;
            }

            state.TimedEffects.RemoveAll(item =>
                item.Owner == player &&
                item.Id.StartsWith(Eva080Rule.DiscountPrefix,
                    StringComparison.Ordinal));
        }

        internal RuleResult OnPlayed(
            MatchState state,
            PlayerId actor,
            CardState card)
        {
            return TryGetRule(card.TopDefinition.CardId,
                    out EvaRedCardRule rule) &&
                AbilityEnabled(card, rule, EvaAbilityKind.OnPlayed)
                ? rule.OnPlayed(state, actor, card)
                : RuleResult.Accept();
        }

        internal RuleResult OnWhenAttacking(
            MatchState state,
            CardState attacker)
        {
            return TryGetRule(attacker.TopDefinition.CardId,
                    out EvaRedCardRule rule) &&
                AbilityEnabled(attacker, rule, EvaAbilityKind.WhenAttacking)
                ? rule.OnWhenAttacking(state, attacker)
                : RuleResult.Accept();
        }

        internal IReadOnlyList<AttackEndSourceState> FindAttackEndSources(
            MatchState state,
            PendingAttackState attack)
        {
            return new[] { attack.AttackingPlayer, attack.DefendingPlayer }
                .SelectMany(owner => state.Player(owner).FrontLine
                    .Concat(state.Player(owner).EnergyLine)
                    .Where(card => TryGetRule(card.TopDefinition.CardId,
                        out EvaRedCardRule rule) &&
                        AbilityEnabled(card, rule, EvaAbilityKind.AttackEnd) &&
                        rule.CanTriggerAtAttackEnd(state, card, attack))
                    .Select(card => new AttackEndSourceState(
                        card.TopInstanceId,
                        owner,
                        card.FieldResidencyGeneration)))
                .ToArray();
        }

        internal RuleResult ActivateAttackEnd(
            MatchState state,
            string sourceInstanceId)
        {
            CardState source = string.IsNullOrWhiteSpace(sourceInstanceId)
                ? null
                : EvaRuleCards.FindAny(state, sourceInstanceId);
            if (source == null || !TryGetRule(
                    source.TopDefinition.CardId,
                    out EvaRedCardRule rule) ||
                !AbilityEnabled(source, rule, EvaAbilityKind.AttackEnd))
            {
                return RuleResult.Reject(RejectReason.InvalidTarget);
            }

            return rule.OnAttackEnd(state, source);
        }

        internal RuleResult ResolveCompletedEffect(MatchState state)
        {
            EffectSessionResolutionState resolution =
                state.CompletedEffectSession;
            if (resolution == null)
            {
                return RuleResult.Accept();
            }

            foreach (EvaRedCardRule rule in exactRules.Values)
            {
                RuleResult result = rule.ResolveCompletedEffect(
                    state, resolution, out bool handled);
                if (!handled)
                {
                    continue;
                }

                if (result.Accepted &&
                    state.CompletedEffectSession == null &&
                    state.PendingEffectSession == null &&
                    (state.PendingAttack == null ||
                     state.AttackStep == AttackStep.AttackEnd))
                {
                    ResolvePostAttackEffects(state);
                }
                return result;
            }

            return RuleResult.Accept();
        }

        internal void BeforeMainEnds(MatchState state)
        {
            CardState[] cards = state.Players.SelectMany(player =>
                    player.FrontLine.Concat(player.EnergyLine))
                .ToArray();
            foreach (CardState card in cards)
            {
                if (TryGetRule(card.TopDefinition.CardId,
                        out EvaRedCardRule rule) &&
                    AbilityEnabled(card, rule,
                        EvaAbilityKind.BeforeMainEnds))
                {
                    rule.BeforeMainEnds(state, card);
                }
            }

            foreach (PlayerMatchState player in state.Players)
            {
                foreach (CardState card in player.FrontLine.Concat(
                    player.EnergyLine))
                {
                    card.Modifiers.RemoveAll(modifier =>
                        modifier.Expiry == EffectExpiry.EndOfMain);
                }
            }
        }

        internal void OnSidelined(MatchState state, CardState source)
        {
            if (!TryGetRule(source.TopDefinition.CardId,
                    out EvaRedCardRule rule) ||
                !AbilityEnabled(source, rule, EvaAbilityKind.OnSidelined))
            {
                return;
            }

            if (rule.DeferWhenNestedSidelined &&
                (state.PendingEffectSession != null ||
                 state.CompletedEffectSession != null ||
                 (state.PendingAttack != null &&
                  state.AttackStep != AttackStep.AttackEnd)))
            {
                state.QueueSidelinedEffect(source.TopInstanceId);
                return;
            }

            rule.OnSidelined(state, source);
        }

        internal void ResolvePostAttackEffects(MatchState state)
        {
            if (state.PendingEffectSession != null ||
                state.CompletedEffectSession != null)
            {
                return;
            }

            while (state.TryDequeueSidelinedEffect(out string sourceId))
            {
                CardState source = EvaRuleCards.FindAny(state, sourceId);
                if (source != null && TryGetRule(
                        source.TopDefinition.CardId,
                        out EvaRedCardRule sidelinedRule))
                {
                    sidelinedRule.OnSidelined(state, source);
                }

                if (state.PendingEffectSession != null)
                {
                    return;
                }
            }
        }

        internal bool HasKeyword(CardState card, Keyword keyword)
        {
            if (card.Modifiers.Any(modifier =>
                    modifier.GrantedKeywords.Contains(keyword)))
            {
                return true;
            }

            if (!TryGetRule(card.TopDefinition.CardId,
                    out EvaRedCardRule rule))
            {
                return card.TopDefinition.HasKeyword(keyword);
            }

            bool enabled = AbilityEnabled(card, rule, EvaAbilityKind.Keyword);
            return (card.TopDefinition.HasKeyword(keyword) &&
                    (enabled || !rule.GrantsKeyword(keyword))) ||
                (enabled && rule.GrantsKeyword(keyword));
        }

        internal int CurrentBp(MatchState state, CardState card)
        {
            int printedAndModified = card.TopDefinition.BP +
                card.Modifiers.Sum(modifier => modifier.BPDelta);
            return TryGetRule(card.TopDefinition.CardId,
                    out EvaRedCardRule rule) &&
                AbilityEnabled(card, rule, EvaAbilityKind.Bp)
                ? rule.AdjustCurrentBp(state, card, printedAndModified)
                : printedAndModified;
        }

        internal int CurrentImpactDamage(MatchState state, CardState card)
        {
            if (!TryGetRule(card.TopDefinition.CardId,
                    out EvaRedCardRule rule))
            {
                return card.TopDefinition.ImpactDamage;
            }

            return AbilityEnabled(card, rule, EvaAbilityKind.Impact)
                ? rule.CurrentImpactDamage(state, card)
                : 0;
        }

        internal bool CanBeSelectedByOpponentTrigger(
            MatchState state,
            CardState card,
            PlayerId triggerOwner)
        {
            return !TryGetRule(card.TopDefinition.CardId,
                    out EvaRedCardRule rule) ||
                !AbilityEnabled(card, rule,
                    EvaAbilityKind.TriggerProtection) ||
                rule.CanBeSelectedByOpponentTrigger(
                    state, card, triggerOwner);
        }

        internal bool TryGetCurrentTriggerRule(
            MatchState state,
            out EvaRedCardRule rule)
        {
            rule = null;
            TriggerCheckState check = state.PendingTriggerCheck;
            if (check == null ||
                string.IsNullOrEmpty(check.CurrentTriggerInstanceId))
            {
                return false;
            }

            CardState card = state.Player(check.DamagedPlayer).RevealedLife
                .FirstOrDefault(candidate => candidate.TopInstanceId ==
                    check.CurrentTriggerInstanceId);
            return card != null && TryGetRule(
                card.TopDefinition.CardId, out rule);
        }

        private static int Eva080DiscountCount(
            MatchState state,
            PlayerId player)
        {
            return state.TimedEffects.Count(effect =>
                effect.Owner == player &&
                effect.Id.StartsWith(Eva080Rule.DiscountPrefix,
                    StringComparison.Ordinal));
        }

        private static bool AbilityEnabled(
            CardState card,
            EvaRedCardRule rule,
            EvaAbilityKind kind)
        {
            return (rule.RaidRequiredAbilities & kind) == 0 ||
                card.RaidAbilitiesEnabled;
        }

        private static EnergyRequirement ReduceRequiredEnergy(
            EnergyRequirement printed,
            int amount)
        {
            return new EnergyRequirement(
                Math.Max(0, printed.Total - amount),
                printed.Colors);
        }
    }
}
