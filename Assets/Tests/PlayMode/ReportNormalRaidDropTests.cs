using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;
using Property = NUnit.Framework.PropertyAttribute;

namespace FYP.UA.Networking.Tests
{
    public sealed class ReportNormalRaidDropTests
    {
        [Test, Property("ReportCaseId", "UA_EFFECT_080_01")]
        public void Rei080RaidHonoursEnergyLineDropWithoutForcedFrontMove() =>
            AssertEnergyLineDrop("UA44BT/EVA-1-080SR★", "綾波 レイ", 6);

        [Test, Property("ReportCaseId", "UA_EFFECT_105_01")]
        public void Rei105RaidHonoursEnergyLineDropWithoutForcedFrontMove() =>
            AssertEnergyLineDrop("UA44ST/EVA-1-105SR", "綾波 レイ", 4);

        [Test, Property("ReportCaseId", "UA_EFFECT_079_01")]
        public void Shinji079RaidHonoursEnergyLineDropWithoutForcedFrontMove() =>
            AssertEnergyLineDrop("UAPR/EVA-1-079UR", "碇 シンジ", 7);

        private static void AssertEnergyLineDrop(string cardId, string baseName, int required)
        {
            var player = new PlayerMatchState(new PlayerId(0)) { MaximumActionPoints = 3, AvailableActionPoints = 3 };
            var state = new MatchState("report-raid-drop", 17, player, new PlayerMatchState(new PlayerId(1)))
                { ActivePlayer = player.Id, Phase = UAPhase.Main, TurnNumber = 2 };
            var supply = new EnergyRequirement(7, new Dictionary<UAColor, int> { [UAColor.Red] = 7 });
            var basisDefinition = new CardDefinition("REPORT/BASE", CardType.Character, 1000, 1,
                EnergyRequirement.None, supply, "-", "-", TriggerKind.None, "", name: baseName);
            var definition = new CardDefinition(cardId, CardType.Character, 4000, 1,
                new EnergyRequirement(required, new Dictionary<UAColor, int> { [UAColor.Red] = 1 }),
                new EnergyRequirement(1, new Dictionary<UAColor, int> { [UAColor.Red] = 1 }),
                "-", "-", TriggerKind.Raid, "", new[] { Keyword.Raid }, "Raid character",
                new RaidRequirement(RaidRequirementKind.Name, baseName));
            var basis = new CardState("raid-base", basisDefinition, player.Id, CardZone.EnergyLine) { Slot = 0 };
            var raid = new CardState("raid-hand", definition, player.Id, CardZone.Hand);
            player.EnergyLine.Add(basis); player.Hand.Add(raid);
            var go = new GameObject("Report normal Raid input");
            try
            {
                UAInputCommandAdapter input = go.AddComponent<UAInputCommandAdapter>();
                typeof(UAInputCommandAdapter).GetField("localCardTypeResolver", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(input, new CharacterResolver());
                CommandResult observed = null;
                input.Configure(command => observed = new MatchCommandProcessor().Process(state, player.Id,
                    new MatchCommandEnvelope(state.MatchId, "energy-line-drop", state.Revision, command)), 0);
                input.ApplySnapshot(PlayerSnapshotBuilder.Build(state, player.Id));
                input.ReportDropIntent("instance:raid-hand", CardZone.EnergyLine, "instance:raid-base", 0);
                Assert.That(observed, Is.Not.Null, "The production input adapter must submit the drop intent.");
                Assert.That(observed.Accepted, Is.True);
                Assert.That(player.EnergyLine.Any(card => card.TopInstanceId == raid.TopInstanceId), Is.True,
                    "A Raid dropped onto the Energy-Line base must support staying there; moving to Front is optional. " +
                    "The current command discards the requested destination and forces a Front-Line move.");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private sealed class CharacterResolver : IUALocalCardTypeResolver
        {
            public CardType ResolveCardType(string definitionId) => CardType.Character;
        }
    }
}
