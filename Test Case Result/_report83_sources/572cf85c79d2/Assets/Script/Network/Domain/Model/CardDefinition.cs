using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class CardDefinition
    {
        public CardDefinition(
            string cardId,
            CardType cardType,
            int bp,
            int apConsumption,
            EnergyRequirement energyRequirement,
            EnergyRequirement generatedEnergy,
            string traits,
            string body,
            TriggerKind trigger,
            string triggerEffect,
            IEnumerable<Keyword> keywords = null,
            string name = "",
            RaidRequirement raidRequirement = null,
            int impactDamage = 0,
            int directDamage = 0)
        {
            if (impactDamage < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(impactDamage));
            }

            if (directDamage < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(directDamage));
            }

            CardId = cardId ?? throw new ArgumentNullException(nameof(cardId));
            CardType = cardType;
            BP = bp;
            APConsumption = apConsumption;
            EnergyRequirement = energyRequirement ??
                throw new ArgumentNullException(nameof(energyRequirement));
            GeneratedEnergy = generatedEnergy ??
                throw new ArgumentNullException(nameof(generatedEnergy));
            Colors = new ReadOnlyCollection<UAColor>(
                EnergyRequirement.Colors.Keys
                    .Concat(GeneratedEnergy.Colors.Keys)
                    .Distinct()
                    .OrderBy(color => (int)color)
                    .ToArray());
            Traits = traits ?? string.Empty;
            Body = body ?? string.Empty;
            Trigger = trigger;
            TriggerEffect = triggerEffect ?? string.Empty;
            Keywords = new ReadOnlyCollection<Keyword>(
                (keywords ?? Enumerable.Empty<Keyword>()).Distinct().ToArray());
            Name = name ?? string.Empty;
            RaidRequirement = raidRequirement;
            ImpactDamage = impactDamage;
            DirectDamage = directDamage;
        }

        public string CardId { get; }

        public CardType CardType { get; }

        public int BP { get; }

        public int APConsumption { get; }

        public EnergyRequirement EnergyRequirement { get; }

        public EnergyRequirement GeneratedEnergy { get; }

        public IReadOnlyList<UAColor> Colors { get; }

        public string Traits { get; }

        public string Body { get; }

        public TriggerKind Trigger { get; }

        public string TriggerEffect { get; }

        public IReadOnlyList<Keyword> Keywords { get; }

        public string Name { get; }

        public RaidRequirement RaidRequirement { get; }

        public int ImpactDamage { get; }

        public int DirectDamage { get; }

        public bool HasKeyword(Keyword keyword)
        {
            return Keywords.Contains(keyword);
        }
    }
}
