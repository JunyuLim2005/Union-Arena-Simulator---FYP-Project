using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

namespace FYP.UA.Network.Adapters
{
    public static class UACardCatalogAdapter
    {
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

            string[] effects =
            {
                template.EffectText1,
                template.EffectText2,
                template.EffectText3,
                template.EffectText4,
                template.EffectText5,
                template.EffectText6,
                template.EffectText7,
                template.EffectText8,
                template.EffectText9,
                template.EffectText10
            };

            return new CardDefinition(
                template.CardId,
                ParseCardType(template.CardType),
                template.BP,
                template.APConsumption,
                UACardDataParser.ParseRequiredEnergy(template.EnergyReq),
                UACardDataParser.ParseGeneratedEnergy(
                    template.GeneratedEnergy),
                template.Traits,
                template.Body,
                UACardDataParser.ParseTrigger(template.TriggerEffect),
                template.TriggerEffect,
                UACardAbilityParser.ParseKeywords(effects),
                template.Name,
                UACardAbilityParser.ParseRaidRequirement(effects),
                UACardAbilityParser.ParseImpactDamage(effects),
                UACardAbilityParser.ParseDirectDamage(effects));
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
    }
}
