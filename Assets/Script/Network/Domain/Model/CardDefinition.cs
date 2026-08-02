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
            IEnumerable<Keyword> keywords = null)
        {
            CardId = cardId ?? throw new ArgumentNullException(nameof(cardId));
            CardType = cardType;
            BP = bp;
            APConsumption = apConsumption;
            EnergyRequirement = energyRequirement ??
                throw new ArgumentNullException(nameof(energyRequirement));
            GeneratedEnergy = generatedEnergy ??
                throw new ArgumentNullException(nameof(generatedEnergy));
            Traits = traits ?? string.Empty;
            Body = body ?? string.Empty;
            Trigger = trigger;
            TriggerEffect = triggerEffect ?? string.Empty;
            Keywords = new ReadOnlyCollection<Keyword>(
                (keywords ?? Enumerable.Empty<Keyword>()).Distinct().ToArray());
        }

        public string CardId { get; }

        public CardType CardType { get; }

        public int BP { get; }

        public int APConsumption { get; }

        public EnergyRequirement EnergyRequirement { get; }

        public EnergyRequirement GeneratedEnergy { get; }

        public string Traits { get; }

        public string Body { get; }

        public TriggerKind Trigger { get; }

        public string TriggerEffect { get; }

        public IReadOnlyList<Keyword> Keywords { get; }
    }
}
