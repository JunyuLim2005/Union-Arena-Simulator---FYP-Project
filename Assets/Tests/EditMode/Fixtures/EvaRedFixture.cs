using System.Collections.Generic;

namespace FYP.UA.MatchCore.Tests.Fixtures
{
    public static class EvaRedFixture
    {
        public static MatchState CreateUnstartedMatch(int seed = 4401)
        {
            EvaRedDeckDefinition deck = CreateDeck();
            return MatchSetupEngine.Create("eva-red-test", deck, deck, seed);
        }

        public static MatchState CreateStartedMatch(int seed = 4401)
        {
            MatchState state = CreateUnstartedMatch(seed);
            MatchSetupEngine.DecideMulligan(
                state,
                new PlayerId(0),
                false);
            MatchSetupEngine.DecideMulligan(
                state,
                new PlayerId(1),
                false);
            return state;
        }

        public static EvaRedDeckDefinition CreateDeck()
        {
            var cardIds = new[]
            {
                "UA44BT/EVA-1-069C", "UA44BT/EVA-1-069C",
                "UA44BT/EVA-1-069C", "UA44BT/EVA-1-069C",
                "UA44BT/EVA-1-071R", "UA44BT/EVA-1-071R",
                "UA44BT/EVA-1-071R", "UA44BT/EVA-1-071R",
                "UA44BT/EVA-1-080SR★", "UA44BT/EVA-1-080SR★",
                "UA44BT/EVA-1-080SR★", "UA44BT/EVA-1-080SR★",
                "UA44BT/EVA-1-074U", "UA44BT/EVA-1-074U",
                "UA44BT/EVA-1-074U", "UA44BT/EVA-1-075R",
                "UA44BT/EVA-1-075R", "UA44BT/EVA-1-075R",
                "UA44BT/EVA-1-075R", "UA44BT/EVA-1-085R",
                "UA44BT/EVA-1-085R", "UA44BT/EVA-1-085R",
                "UA44BT/EVA-1-094C", "UA44BT/EVA-1-094C",
                "UA44BT/EVA-1-094C", "UA44BT/EVA-1-094C",
                "UA44BT/EVA-1-093C", "UA44BT/EVA-1-100U",
                "UA44BT/EVA-1-100U", "UA44BT/EVA-1-100U",
                "UA44BT/EVA-1-100U", "UA44ST/EVA-1-105SR",
                "UA44ST/EVA-1-105SR", "UA44ST/EVA-1-105SR",
                "UA44ST/EVA-1-105SR", "UAPR/EVA-1-079UR",
                "UAPR/EVA-1-079UR", "UAPR/EVA-1-079UR",
                "UAPR/EVA-1-079UR", "UAPR/EVA-1-070U",
                "UAPR/EVA-1-070U", "UAPR/EVA-1-070U",
                "UAPR/EVA-1-070U", "UA44ST/EVA-1-102R",
                "UA44ST/EVA-1-102R", "UA44ST/EVA-1-102R",
                "UA44ST/EVA-1-102R", "UA44BT/EVA-1-084C",
                "UA44BT/EVA-1-084C", "UA44BT/EVA-1-084C"
            };

            var catalog = new Dictionary<string, CardDefinition>
            {
                ["UA44BT/EVA-1-069C"] = Character("UA44BT/EVA-1-069C"),
                ["UA44BT/EVA-1-071R"] = Character("UA44BT/EVA-1-071R"),
                ["UA44BT/EVA-1-080SR★"] = Character(
                    "UA44BT/EVA-1-080SR★", TriggerKind.Raid),
                ["UA44BT/EVA-1-074U"] = Character(
                    "UA44BT/EVA-1-074U", TriggerKind.Active),
                ["UA44BT/EVA-1-075R"] = Character(
                    "UA44BT/EVA-1-075R", TriggerKind.Color),
                ["UA44BT/EVA-1-085R"] = Character(
                    "UA44BT/EVA-1-085R", TriggerKind.Draw),
                ["UA44BT/EVA-1-094C"] = Definition(
                    "UA44BT/EVA-1-094C", CardType.Event,
                    TriggerKind.Special),
                ["UA44BT/EVA-1-093C"] = Definition(
                    "UA44BT/EVA-1-093C", CardType.Field, TriggerKind.Get),
                ["UA44BT/EVA-1-100U"] = Definition(
                    "UA44BT/EVA-1-100U", CardType.Event,
                    TriggerKind.Final),
                ["UA44ST/EVA-1-105SR"] = Character(
                    "UA44ST/EVA-1-105SR", TriggerKind.Raid),
                ["UAPR/EVA-1-079UR"] = Character(
                    "UAPR/EVA-1-079UR", TriggerKind.Raid),
                ["UAPR/EVA-1-070U"] = Character(
                    "UAPR/EVA-1-070U", TriggerKind.Draw),
                ["UA44ST/EVA-1-102R"] = Character(
                    "UA44ST/EVA-1-102R", TriggerKind.Active),
                ["UA44BT/EVA-1-084C"] = Character(
                    "UA44BT/EVA-1-084C", TriggerKind.Draw)
            };

            return new EvaRedDeckDefinition(
                cardIds,
                catalog,
                "f513f00ea3d31eabcabfdc97ff857b70dc80ab85832a5032c263b1980f206cb1");
        }

        private static CardDefinition Character(
            string cardId,
            TriggerKind trigger = TriggerKind.None)
        {
            return Definition(cardId, CardType.Character, trigger);
        }

        private static CardDefinition Definition(
            string cardId,
            CardType cardType,
            TriggerKind trigger)
        {
            return new CardDefinition(
                cardId,
                cardType,
                0,
                1,
                EnergyRequirement.None,
                EnergyRequirement.None,
                "-",
                "-",
                trigger,
                string.Empty);
        }
    }
}
