using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FYP.UA.MatchCore
{
    public static class UACardAbilityParser
    {
        private static readonly Regex RaidNamePattern = new Regex(
            @"\[レイド\]〈(?<value>[^〉]+)〉",
            RegexOptions.CultureInvariant);

        private static readonly Regex RaidTraitPattern = new Regex(
            @"\[レイド\]【(?<value>[^】]+)】",
            RegexOptions.CultureInvariant);

        private static readonly Regex ImpactPattern = new Regex(
            @"\[インパクト(?:（(?<value>\d+)）|\((?<value>\d+)\))\]",
            RegexOptions.CultureInvariant);

        private static readonly Regex DamagePattern = new Regex(
            @"\[(?:ダメージ|Damage)(?:（(?<value>\d+)）|\((?<value>\d+)\))\]",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static IReadOnlyList<Keyword> ParseKeywords(
            IEnumerable<string> effectTexts)
        {
            string text = JoinEffects(effectTexts);
            var keywords = new List<Keyword>();
            AddWhenPresent(text, "[起動メイン]", Keyword.ActivateMain, keywords);
            if (DamagePattern.IsMatch(text))
            {
                keywords.Add(Keyword.Damage);
            }
            AddWhenPresent(text, "[2回ブロック]", Keyword.DoubleBlock, keywords);
            AddWhenPresent(text, "[ダブルブロック]", Keyword.DoubleBlock, keywords);
            AddWhenPresent(text, "[インパクト（", Keyword.Impact, keywords);
            AddWhenPresent(text, "[インパクト無効]", Keyword.NullifyImpact,
                keywords);
            AddWhenPresent(text, "[ターン1]", Keyword.OncePerTurn, keywords);
            AddWhenPresent(text, "[レイド]", Keyword.Raid, keywords);
            AddWhenPresent(text, "[ステップ]", Keyword.Step, keywords);
            return keywords;
        }

        public static int ParseImpactDamage(IEnumerable<string> effectTexts)
        {
            return ParsePositiveAbilityValue(
                JoinEffects(effectTexts),
                ImpactPattern,
                "Impact");
        }

        public static int ParseDirectDamage(IEnumerable<string> effectTexts)
        {
            return ParsePositiveAbilityValue(
                JoinEffects(effectTexts),
                DamagePattern,
                "Damage");
        }

        public static RaidRequirement ParseRaidRequirement(
            IEnumerable<string> effectTexts)
        {
            string text = JoinEffects(effectTexts);
            Match name = RaidNamePattern.Match(text);
            if (name.Success)
            {
                return new RaidRequirement(
                    RaidRequirementKind.Name,
                    name.Groups["value"].Value);
            }

            Match trait = RaidTraitPattern.Match(text);
            return trait.Success
                ? new RaidRequirement(
                    RaidRequirementKind.Trait,
                    trait.Groups["value"].Value)
                : null;
        }

        private static string JoinEffects(IEnumerable<string> effectTexts)
        {
            if (effectTexts == null)
            {
                throw new ArgumentNullException(nameof(effectTexts));
            }

            return string.Join(
                "\n",
                effectTexts.Where(text => !string.IsNullOrWhiteSpace(text)));
        }

        private static void AddWhenPresent(
            string text,
            string marker,
            Keyword keyword,
            ICollection<Keyword> keywords)
        {
            if (text.IndexOf(marker, StringComparison.Ordinal) >= 0)
            {
                keywords.Add(keyword);
            }
        }

        private static int ParsePositiveAbilityValue(
            string text,
            Regex pattern,
            string name)
        {
            Match match = pattern.Match(text);
            if (!match.Success)
            {
                return 0;
            }

            if (!int.TryParse(match.Groups["value"].Value, out int value) ||
                value <= 0)
            {
                throw new FormatException($"Invalid {name} value.");
            }

            return value;
        }
    }
}
