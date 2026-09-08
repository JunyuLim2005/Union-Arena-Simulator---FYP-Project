using System;
using System.Collections.Generic;
using System.Linq;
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

        [TestCase("UA44BT/EVA-1-069C")]
        [TestCase("UA44BT/EVA-1-084C")]
        public void FixedDeckZeroCostCardsPreservePrintedRequiredTotal(
            string cardId)
        {
            EnergyRequirement energy =
                UACardDataParser.ParseRequiredEnergy("0赤1");

            Assert.That(energy.Total, Is.EqualTo(0), cardId);
            Assert.That(energy.Colors[UAColor.Red], Is.EqualTo(1));
        }

        [Test]
        public void GeneratedEnergyWithoutLeadingTotalDerivesColorSum()
        {
            EnergyRequirement energy =
                UACardDataParser.ParseGeneratedEnergy("赤1");

            Assert.That(energy.Total, Is.EqualTo(1));
            Assert.That(energy.Colors[UAColor.Red], Is.EqualTo(1));
        }

        [Test]
        public void GeneratedEnergyLegacyLeadingTotalIsAuthoritative()
        {
            EnergyRequirement energy =
                UACardDataParser.ParseGeneratedEnergy("2赤1");

            Assert.That(energy.Total, Is.EqualTo(2));
            Assert.That(energy.Colors[UAColor.Red], Is.EqualTo(1));
        }

        [Test]
        public void CardDefinitionDerivesStableColorsFromPrintedEnergy()
        {
            CardDefinition card = Definition(
                Required((UAColor.Blue, 1), (UAColor.Red, 1)),
                Required((UAColor.Green, 1), (UAColor.Red, 2)));

            Assert.That(card.Colors,
                Is.EqualTo(new[] { UAColor.Red, UAColor.Blue, UAColor.Green }));
        }

        [Test]
        public void ZeroCostCardCanDeriveColorFromGeneratedEnergy()
        {
            CardDefinition card = Definition(
                EnergyRequirement.None,
                Required((UAColor.Purple, 1)));

            Assert.That(card.Colors, Is.EqualTo(new[] { UAColor.Purple }));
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

        [TestCase("0赤0")]
        [TestCase("4赤0")]
        [TestCase("4赤1青0")]
        public void RequiredEnergyRejectsZeroColorComponents(string value)
        {
            Assert.Throws<FormatException>(
                () => UACardDataParser.ParseRequiredEnergy(value));
        }

        [TestCase("赤0")]
        [TestCase("赤1青0")]
        public void GeneratedEnergyRejectsZeroColorComponents(string value)
        {
            Assert.Throws<FormatException>(
                () => UACardDataParser.ParseGeneratedEnergy(value));
        }

        [TestCase(-1)]
        [TestCase(0)]
        public void EnergyRequirementRejectsNonPositiveColorMetadata(int count)
        {
            var colors = new Dictionary<UAColor, int>
            {
                [UAColor.Red] = count
            };

            Assert.Throws<ArgumentOutOfRangeException>(
                () => new EnergyRequirement(1, colors));
        }

        [Test]
        public void EnergyRequirementAllowsPositiveColorMetadataAboveTotal()
        {
            var colors = new Dictionary<UAColor, int>
            {
                [UAColor.Red] = 1,
                [UAColor.Blue] = 1
            };

            var energy = new EnergyRequirement(0, colors);

            Assert.That(energy.Total, Is.EqualTo(0));
            Assert.That(energy.Colors, Is.EqualTo(colors));
        }

        [Test]
        public void EnergyRequirementRejectsUndefinedColor()
        {
            var colors = new Dictionary<UAColor, int>
            {
                [(UAColor)999] = 1
            };

            Assert.Throws<ArgumentOutOfRangeException>(
                () => new EnergyRequirement(1, colors));
        }

        [Test]
        public void EnergyRequirementRejectsColorMetadataOverflow()
        {
            var colors = new Dictionary<UAColor, int>
            {
                [UAColor.Red] = int.MaxValue,
                [UAColor.Blue] = 1
            };

            Assert.Throws<ArgumentException>(
                () => new EnergyRequirement(int.MaxValue, colors));
        }

        [Test]
        public void AbilityParserProducesNamedRaidRequirementAndKeywords()
        {
            string[] effects =
            {
                "[レイド]〈綾波 レイ〉アクティブにし、フロントLに移動できる",
                "[起動メイン][ターン1]効果"
            };

            RaidRequirement requirement =
                UACardAbilityParser.ParseRaidRequirement(effects);
            IReadOnlyList<Keyword> keywords =
                UACardAbilityParser.ParseKeywords(effects);

            Assert.That(requirement.Kind,
                Is.EqualTo(RaidRequirementKind.Name));
            Assert.That(requirement.Value, Is.EqualTo("綾波 レイ"));
            Assert.That(keywords, Does.Contain(Keyword.Raid));
            Assert.That(keywords, Does.Contain(Keyword.ActivateMain));
            Assert.That(keywords, Does.Contain(Keyword.OncePerTurn));
        }

        [Test]
        public void AbilityParserProducesTraitRaidAndStepKeyword()
        {
            string[] effects = { "[レイド]【NERV】 [ステップ]" };

            RaidRequirement requirement =
                UACardAbilityParser.ParseRaidRequirement(effects);
            IReadOnlyList<Keyword> keywords =
                UACardAbilityParser.ParseKeywords(effects);

            Assert.That(requirement.Kind,
                Is.EqualTo(RaidRequirementKind.Trait));
            Assert.That(requirement.Value, Is.EqualTo("NERV"));
            Assert.That(keywords, Does.Contain(Keyword.Raid));
            Assert.That(keywords, Does.Contain(Keyword.Step));
        }

        [TestCase("[2回ブロック]（このキャラが初めてブロックした時、アクティブにする）")]
        [TestCase("[ダブルブロック]互換表記")]
        public void AbilityParserRecognizesDoubleBlockPrintings(string effect)
        {
            IReadOnlyList<Keyword> keywords =
                UACardAbilityParser.ParseKeywords(new[] { effect });

            Assert.That(keywords, Does.Contain(Keyword.DoubleBlock));
        }

        [Test]
        public void AbilityParserProducesTypedImpactAndDamageValues()
        {
            string[] effects =
            {
                "[インパクト（3）]（このキャラがバトルに勝利した時）",
                "[ダメージ（2）]（プレイヤーへのダメージを2にする）"
            };

            Assert.That(UACardAbilityParser.ParseImpactDamage(effects),
                Is.EqualTo(3));
            Assert.That(UACardAbilityParser.ParseDirectDamage(effects),
                Is.EqualTo(2));
            Assert.That(UACardAbilityParser.ParseKeywords(effects),
                Does.Contain(Keyword.Damage));
        }

        private static CardDefinition Definition(
            EnergyRequirement requiredEnergy,
            EnergyRequirement generatedEnergy)
        {
            return new CardDefinition(
                "TEST/CARD", CardType.Character, 1000, 1,
                requiredEnergy, generatedEnergy, "-", "-",
                TriggerKind.None, string.Empty);
        }

        private static EnergyRequirement Required(
            params (UAColor Color, int Count)[] colors)
        {
            return new EnergyRequirement(
                colors.Sum(color => color.Count),
                colors.ToDictionary(color => color.Color, color => color.Count));
        }
    }
}
