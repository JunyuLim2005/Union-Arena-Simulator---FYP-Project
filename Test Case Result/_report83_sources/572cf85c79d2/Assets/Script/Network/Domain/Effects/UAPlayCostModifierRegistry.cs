using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal enum UAPlayKind { Normal, Raid }

    internal sealed class UAPlayCost
    {
        internal UAPlayCost(EnergyRequirement energy, int actionPoints)
        {
            Energy = energy ?? throw new ArgumentNullException(nameof(energy));
            ActionPoints = Math.Max(0, actionPoints);
        }

        internal EnergyRequirement Energy { get; }

        internal int ActionPoints { get; }
    }

    internal static class UAPlayCostModifierRegistry
    {
        private delegate UAPlayCost Modifier(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            UAPlayKind kind,
            UAPlayCost printed);

        private static readonly IReadOnlyDictionary<string, Modifier> Rules =
            new Dictionary<string, Modifier>(StringComparer.Ordinal)
            {
                ["UA44BT/EVA-1-031"] = ApplyEva031,
                ["UA38BT/WBK-1-024"] = ApplyWbk024
            };

        internal static UAPlayCost Apply(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            UAPlayKind kind,
            UAPlayCost printed)
        {
            return Rules.TryGetValue(CanonicalNumber(card.DefinitionId),
                    out Modifier modifier)
                ? modifier(state, player, card, kind, printed)
                : printed;
        }

        private static UAPlayCost ApplyEva031(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            UAPlayKind kind,
            UAPlayCost printed)
        {
            if (card.Zone != CardZone.Hand && card.Zone != CardZone.Outside)
            {
                return printed;
            }

            return new UAPlayCost(new EnergyRequirement(
                Math.Max(0, printed.Energy.Total - 2),
                printed.Energy.Colors), printed.ActionPoints);
        }

        private static UAPlayCost ApplyWbk024(
            MatchState state,
            PlayerMatchState player,
            CardState card,
            UAPlayKind kind,
            UAPlayCost printed)
        {
            if (kind != UAPlayKind.Raid || card.Zone != CardZone.Hand ||
                player.FreeHandPlayNamesThisTurn.Contains(
                    card.TopDefinition.Name))
            {
                return printed;
            }

            int distinctNames = player.FrontLine.Concat(player.EnergyLine)
                .Where(field => UARaidEligibility.HasExactTrait(
                    field.TopDefinition, "防風鈴"))
                .Select(field => field.TopDefinition.Name)
                .Distinct(StringComparer.Ordinal)
                .Count();
            return distinctNames < 5
                ? printed
                : new UAPlayCost(printed.Energy, printed.ActionPoints - 1);
        }

        private static string CanonicalNumber(string cardId)
        {
            if (string.IsNullOrEmpty(cardId))
            {
                return string.Empty;
            }

            int separator = cardId.LastIndexOf('-');
            if (separator < 0 || cardId.Length < separator + 4 ||
                !char.IsDigit(cardId[separator + 1]) ||
                !char.IsDigit(cardId[separator + 2]) ||
                !char.IsDigit(cardId[separator + 3]) ||
                (cardId.Length > separator + 4 &&
                 char.IsDigit(cardId[separator + 4])))
            {
                return string.Empty;
            }

            return cardId.Substring(0, separator + 4);
        }
    }
}
