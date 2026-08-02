using System;

namespace FYP.UA.MatchCore
{
    public static class UAPaymentValidator
    {
        public static bool CanPayAp(PlayerMatchState player, int amount)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            return amount >= 0 && player.AvailableActionPoints >= amount;
        }

        public static bool TryRestAp(PlayerMatchState player, int amount)
        {
            if (!CanPayAp(player, amount))
            {
                return false;
            }

            player.AvailableActionPoints -= amount;
            return true;
        }
    }
}
