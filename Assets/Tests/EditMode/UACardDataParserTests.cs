using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class UACardDataParserTests
    {
        [TestCase("-", TriggerKind.None)]
        [TestCase("[アクティブ]効果", TriggerKind.Active)]
        [TestCase("[カラー]効果", TriggerKind.Color)]
        [TestCase("[ドロー]効果", TriggerKind.Draw)]
        [TestCase("[ファイナル]効果", TriggerKind.Final)]
        [TestCase("[ゲット]効果", TriggerKind.Get)]
        [TestCase("[レイド]効果", TriggerKind.Raid)]
        [TestCase("[スペシャル]効果", TriggerKind.Special)]
        public void AcceptedTriggerLabelsMapToTypedKinds(
            string effect,
            TriggerKind expected)
        {
            Assert.That(
                UACardDataParser.ParseTrigger(effect),
                Is.EqualTo(expected));
        }

        [Test]
        public void UnknownTriggerLabelIsRejected()
        {
            Assert.Throws<FormatException>(
                () => UACardDataParser.ParseTrigger("[未知]効果"));
        }

        [Test]
        public void RequiredEnergyUsesAConsistentTotalForZeroBaseCost()
        {
            EnergyRequirement energy =
                UACardDataParser.ParseRequiredEnergy("0赤1");

            Assert.That(energy.Total, Is.EqualTo(1));
            Assert.That(energy.Colors[UAColor.Red], Is.EqualTo(1));
        }

        [Test]
        public void GeneratedEnergyParsesExactColorGrammar()
        {
            EnergyRequirement energy =
                UACardDataParser.ParseGeneratedEnergy("赤2");

            Assert.That(energy.Total, Is.EqualTo(2));
            Assert.That(energy.Colors[UAColor.Red], Is.EqualTo(2));
        }

        [TestCase("4赤1junk")]
        [TestCase("4赤1 青1")]
        [TestCase("4赤999999999999999999999999")]
        public void RequiredEnergyRejectsNonGrammarInput(string value)
        {
            Assert.Throws<FormatException>(
                () => UACardDataParser.ParseRequiredEnergy(value));
        }

        [TestCase("赤1junk")]
        [TestCase("赤1 青1")]
        [TestCase("赤999999999999999999999999")]
        public void GeneratedEnergyRejectsNonGrammarInput(string value)
        {
            Assert.Throws<FormatException>(
                () => UACardDataParser.ParseGeneratedEnergy(value));
        }

        [Test]
        public void EnergyRequirementRejectsNegativeColorMinimum()
        {
            var colors = new Dictionary<UAColor, int>
            {
                [UAColor.Red] = -1
            };

            Assert.Throws<ArgumentOutOfRangeException>(
                () => new EnergyRequirement(1, colors));
        }

        [Test]
        public void EnergyRequirementRejectsColorMinimumAboveTotal()
        {
            var colors = new Dictionary<UAColor, int>
            {
                [UAColor.Red] = 1,
                [UAColor.Blue] = 1
            };

            Assert.Throws<ArgumentException>(
                () => new EnergyRequirement(1, colors));
        }
    }
}
