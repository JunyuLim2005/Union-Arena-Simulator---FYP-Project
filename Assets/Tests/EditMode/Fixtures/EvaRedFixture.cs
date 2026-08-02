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
                ["UA44BT/EVA-1-069C"] = Definition(
                    "UA44BT/EVA-1-069C", "綾波 レイ", CardType.Character,
                    1000, 1, "0赤1", "赤1"),
                ["UA44BT/EVA-1-071R"] = Definition(
                    "UA44BT/EVA-1-071R", "綾波 レイ", CardType.Character,
                    3000, 1, "2赤1", "赤1"),
                ["UA44BT/EVA-1-080SR★"] = Definition(
                    "UA44BT/EVA-1-080SR★", "エヴァンゲリオン零号機",
                    CardType.Character, 4000, 1, "6赤1", "赤1",
                    TriggerKind.Raid, "綾波 レイ"),
                ["UA44BT/EVA-1-074U"] = Definition(
                    "UA44BT/EVA-1-074U", "碇 シンジ", CardType.Character,
                    2000, 1, "2赤1", "赤1", TriggerKind.Active),
                ["UA44BT/EVA-1-075R"] = Definition(
                    "UA44BT/EVA-1-075R", "碇 シンジ", CardType.Character,
                    3500, 2, "4赤1", "赤2", TriggerKind.Color),
                ["UA44BT/EVA-1-085R"] = Definition(
                    "UA44BT/EVA-1-085R", "葛󠄀城 ミサト",
                    CardType.Character, 2500, 1, "3赤1", "赤2",
                    TriggerKind.Draw),
                ["UA44BT/EVA-1-094C"] = Definition(
                    "UA44BT/EVA-1-094C", "綾波！手を・・・　来い！！",
                    CardType.Event, 0, 1, "6赤1", "0",
                    TriggerKind.Special),
                ["UA44BT/EVA-1-093C"] = Definition(
                    "UA44BT/EVA-1-093C", "作戦室（ヤシマ作戦）",
                    CardType.Field, 0, 1, "4赤1", "赤2",
                    TriggerKind.Get),
                ["UA44BT/EVA-1-100U"] = Definition(
                    "UA44BT/EVA-1-100U", "笑えばいいと思うよ",
                    CardType.Event, 0, 1, "3赤1", "0",
                    TriggerKind.Final),
                ["UA44ST/EVA-1-105SR"] = Definition(
                    "UA44ST/EVA-1-105SR", "エヴァンゲリオン零号機",
                    CardType.Character, 4000, 1, "4赤1", "赤1",
                    TriggerKind.Raid, "綾波 レイ"),
                ["UAPR/EVA-1-079UR"] = Definition(
                    "UAPR/EVA-1-079UR", "エヴァンゲリオン初号機 疑似シン化",
                    CardType.Character, 5000, 1, "7赤1", "赤1",
                    TriggerKind.Raid, "碇 シンジ"),
                ["UAPR/EVA-1-070U"] = Definition(
                    "UAPR/EVA-1-070U", "綾波 レイ", CardType.Character,
                    1500, 1, "1赤1", "赤1", TriggerKind.Draw),
                ["UA44ST/EVA-1-102R"] = Definition(
                    "UA44ST/EVA-1-102R", "綾波 レイ", CardType.Character,
                    3000, 1, "3赤1", "赤2", TriggerKind.Active),
                ["UA44BT/EVA-1-084C"] = Definition(
                    "UA44BT/EVA-1-084C", "葛󠄀城 ミサト",
                    CardType.Character, 1500, 1, "0赤1", "赤1",
                    TriggerKind.Draw)
            };

            return new EvaRedDeckDefinition(
                cardIds,
                catalog,
                "f513f00ea3d31eabcabfdc97ff857b70dc80ab85832a5032c263b1980f206cb1");
        }

        private static CardDefinition Definition(
            string cardId,
            string name,
            CardType cardType,
            int bp,
            int ap,
            string requiredEnergy,
            string generatedEnergy,
            TriggerKind trigger = TriggerKind.None,
            string raidName = null)
        {
            return new CardDefinition(
                cardId,
                cardType,
                bp,
                ap,
                UACardDataParser.ParseRequiredEnergy(requiredEnergy),
                UACardDataParser.ParseGeneratedEnergy(generatedEnergy),
                "-",
                "-",
                trigger,
                string.Empty,
                raidName == null ? null : new[] { Keyword.Raid },
                name,
                raidName == null
                    ? null
                    : new RaidRequirement(RaidRequirementKind.Name, raidName));
        }
    }
}
