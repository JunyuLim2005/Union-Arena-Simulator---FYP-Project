using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FYP.UA.MatchCore;

namespace FYP.UA.Network.Adapters
{
    public static class UACardCatalogAdapter
    {
        private static readonly Regex EnergyPartPattern = new Regex(
            @"([赤青緑紫黄])(\d*)",
            RegexOptions.CultureInvariant);

        public static IReadOnlyDictionary<string, CardDefinition> Adapt(
            UACardDatabase database,
            IEnumerable<string> cardIds)
        {
            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            if (cardIds == null)
            {
                throw new ArgumentNullException(nameof(cardIds));
            }

            var catalog = new Dictionary<string, CardDefinition>();

            foreach (string cardId in cardIds.Distinct())
            {
                UACardTemplate template = FindTemplate(database, cardId);
                if (template != null)
                {
                    catalog[cardId] = Adapt(template);
                }
            }

            return catalog;
        }

        public static CardDefinition Adapt(UACardTemplate template)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            return new CardDefinition(
                template.CardId,
                ParseCardType(template.CardType),
                template.BP,
                template.APConsumption,
                ParseEnergy(template.EnergyReq, true),
                ParseEnergy(template.GeneratedEnergy, false),
                template.Traits,
                template.Body,
                ParseTrigger(template.TriggerEffect),
                template.TriggerEffect);
        }

        private static UACardTemplate FindTemplate(
            UACardDatabase database,
            string cardId)
        {
            if (database.Templates.TryGetValue(
                cardId ?? string.Empty,
                out UACardTemplate exact))
            {
                return exact;
            }

            database.Templates.TryGetValue(
                CardNumber.Normalize(cardId),
                out UACardTemplate normalized);
            return normalized;
        }

        private static CardType ParseCardType(string value)
        {
            switch (value)
            {
                case "キャラクター":
                    return CardType.Character;
                case "フィールド":
                    return CardType.Field;
                case "イベント":
                    return CardType.Event;
                case "アクションポイント":
                    return CardType.ActionPoint;
                default:
                    return CardType.Unknown;
            }
        }

        private static EnergyRequirement ParseEnergy(
            string value,
            bool hasLeadingTotal)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() == "0")
            {
                return EnergyRequirement.None;
            }

            string normalized = value.Trim();
            var colors = new Dictionary<UAColor, int>();
            MatchCollection matches = EnergyPartPattern.Matches(normalized);

            foreach (Match match in matches)
            {
                UAColor color = ParseColor(match.Groups[1].Value[0]);
                int amount = string.IsNullOrEmpty(match.Groups[2].Value)
                    ? 1
                    : int.Parse(match.Groups[2].Value);
                colors[color] = colors.TryGetValue(color, out int current)
                    ? current + amount
                    : amount;
            }

            Match leadingNumber = Regex.Match(normalized, @"^(\d+)");
            int total = hasLeadingTotal && leadingNumber.Success
                ? int.Parse(leadingNumber.Groups[1].Value)
                : colors.Values.Sum();

            return new EnergyRequirement(total, colors);
        }

        private static UAColor ParseColor(char value)
        {
            switch (value)
            {
                case '赤':
                    return UAColor.Red;
                case '青':
                    return UAColor.Blue;
                case '緑':
                    return UAColor.Green;
                case '紫':
                    return UAColor.Purple;
                case '黄':
                    return UAColor.Yellow;
                default:
                    throw new ArgumentOutOfRangeException(nameof(value));
            }
        }

        private static TriggerKind ParseTrigger(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "-")
            {
                return TriggerKind.None;
            }

            if (value.StartsWith("[アクティブ]", StringComparison.Ordinal))
            {
                return TriggerKind.Active;
            }

            if (value.StartsWith("[カラー]", StringComparison.Ordinal))
            {
                return TriggerKind.Color;
            }

            if (value.StartsWith("[ドロー]", StringComparison.Ordinal))
            {
                return TriggerKind.Draw;
            }

            if (value.StartsWith("[ファイナル]", StringComparison.Ordinal))
            {
                return TriggerKind.Final;
            }

            if (value.StartsWith("[ゲット]", StringComparison.Ordinal))
            {
                return TriggerKind.Get;
            }

            if (value.StartsWith("[レイド]", StringComparison.Ordinal))
            {
                return TriggerKind.Raid;
            }

            if (value.StartsWith("[スペシャル]", StringComparison.Ordinal))
            {
                return TriggerKind.Special;
            }

            return TriggerKind.None;
        }
    }
}
