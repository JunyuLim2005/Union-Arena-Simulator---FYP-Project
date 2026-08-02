using System;

namespace FYP.UA.MatchCore
{
    public enum CardZone
    {
        Deck,
        Hand,
        Life,
        FrontLine,
        EnergyLine,
        Outside,
        Removed
    }

    public enum CardOrientation
    {
        Active,
        Rested
    }

    public sealed class CardState
    {
        public CardState(
            string instanceId,
            CardDefinition definition,
            PlayerId owner,
            CardZone zone)
        {
            if (string.IsNullOrWhiteSpace(instanceId))
            {
                throw new ArgumentException(
                    "A card instance id is required.",
                    nameof(instanceId));
            }

            InstanceId = instanceId;
            Definition = definition ??
                throw new ArgumentNullException(nameof(definition));
            Owner = owner;
            Controller = owner;
            Zone = zone;
            Orientation = CardOrientation.Active;
        }

        public string InstanceId { get; }

        public CardDefinition Definition { get; }

        public string DefinitionId => Definition.CardId;

        public PlayerId Owner { get; }

        public PlayerId Controller { get; set; }

        public CardZone Zone { get; set; }

        public int Slot { get; set; } = -1;

        public CardOrientation Orientation { get; set; }
    }
}
