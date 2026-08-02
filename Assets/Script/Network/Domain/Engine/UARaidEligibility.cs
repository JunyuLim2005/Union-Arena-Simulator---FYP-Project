using System;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal static class UARaidEligibility
    {
        public static bool IsEligibleBase(
            CardState raidCard,
            CardState target)
        {
            if (raidCard == null || target == null ||
                raidCard.RaidStack.Count != 1 ||
                target.RaidStack.Count != 1 ||
                raidCard.TopDefinition.CardType != CardType.Character ||
                target.TopDefinition.CardType != CardType.Character)
            {
                return false;
            }

            CardDefinition raidDefinition = raidCard.TopDefinition;
            CardDefinition targetDefinition = target.TopDefinition;
            RaidRequirement requirement = raidDefinition.RaidRequirement;
            if (requirement == null ||
                !raidDefinition.HasKeyword(Keyword.Raid) ||
                targetDefinition.HasKeyword(Keyword.Raid) ||
                targetDefinition.RaidRequirement != null)
            {
                return false;
            }

            if (requirement.Kind == RaidRequirementKind.Name)
            {
                return string.Equals(
                    targetDefinition.Name,
                    requirement.Value,
                    StringComparison.Ordinal);
            }

            return targetDefinition.Traits
                .Split(new[] { '/', ',', '・', ';', '|' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Contains(requirement.Value, StringComparer.Ordinal);
        }
    }
}
