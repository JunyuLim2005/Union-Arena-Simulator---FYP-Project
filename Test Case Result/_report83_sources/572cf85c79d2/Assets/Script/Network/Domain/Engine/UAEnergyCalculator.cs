using System;
using System.Collections.Generic;

namespace FYP.UA.MatchCore
{
    public sealed class EnergySupply
    {
        internal EnergySupply(
            int total,
            IReadOnlyDictionary<UAColor, int> colors)
        {
            Total = total;
            Colors = colors;
        }

        public int Total { get; }

        public IReadOnlyDictionary<UAColor, int> Colors { get; }
    }

    public static class UAEnergyCalculator
    {
        public static bool CanMeetEnergy(
            PlayerMatchState player,
            EnergyRequirement requirement)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (requirement == null)
            {
                throw new ArgumentNullException(nameof(requirement));
            }

            if (requirement.Total == 0)
            {
                return true;
            }

            EnergySupply supply = Calculate(player);
            if (supply.Total < requirement.Total)
            {
                return false;
            }

            foreach (KeyValuePair<UAColor, int> color in requirement.Colors)
            {
                if (!supply.Colors.TryGetValue(
                        color.Key,
                        out int generated) ||
                    generated < color.Value)
                {
                    return false;
                }
            }

            return true;
        }

        public static EnergySupply Calculate(PlayerMatchState player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            int total = 0;
            var colors = new Dictionary<UAColor, int>();
            foreach (CardState card in player.EnergyLine)
            {
                AddEnergy(card.TopDefinition.GeneratedEnergy, ref total, colors);
                foreach (CardModifierState modifier in card.Modifiers)
                {
                    AddEnergy(
                        modifier.GeneratedEnergyBonus,
                        ref total,
                        colors);
                }
            }

            return new EnergySupply(total, colors);
        }

        private static void AddEnergy(
            EnergyRequirement energy,
            ref int total,
            IDictionary<UAColor, int> colors)
        {
            total = checked(total + energy.Total);
            foreach (KeyValuePair<UAColor, int> color in energy.Colors)
            {
                colors[color.Key] = colors.TryGetValue(
                    color.Key,
                    out int current)
                    ? checked(current + color.Value)
                    : color.Value;
            }
        }
    }
}
