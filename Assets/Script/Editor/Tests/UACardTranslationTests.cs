using System;
using System.Text.RegularExpressions;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using FYP.UA.Presentation;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FYP.UA.EditorTests
{
    public sealed class UACardTranslationTests
    {
        private UACardTemplate card;

        [SetUp]
        public void SetUp()
        {
            UASettings.ResetForTests();
            card = new UACardTemplate { CardId = "UA44BT/EVA-1-003U", Name = "綾波 レイ",
                EffectText1 = "[登場時] １枚引く。", TriggerEffect = "[ドロー]カードを1枚引く。",
                CardType = "キャラクター", EnergyReq = "0", GeneratedEnergy = "赤", BP = 1000 };
        }

        [TearDown]
        public void TearDown()
        {
            UACardTranslationCatalog.Activate(UACardTranslationCatalog.Empty);
            UASettings.ResetForTests();
        }

        private static JObject Record() => new JObject {
            ["CanonicalKey"] = "EVA-1-003", ["Name"] = "Rei Ayanami",
            ["EffectText"] = new JArray("[On Play] Draw a card.", "Second effect."),
            ["TriggerEffect"] = "[Draw] Draw a card." };

        private static JObject Catalog(params JObject[] records) => new JObject {
            ["SchemaVersion"] = 1, ["Source"] = "https://exburst.dev/ua/series/EVA",
            ["Translations"] = new JArray(records) };

        [Test]
        public void LanguageDefaultsPersistsAndRejectsUnknownPreference()
        {
            Assert.That(UASettings.CardLanguage, Is.EqualTo(UACardLanguage.Japanese));
            UASettings.CardLanguage = UACardLanguage.English;
            Assert.That(PlayerPrefs.GetInt("ua.settings.cardLanguage"), Is.EqualTo(1));
            PlayerPrefs.SetInt("ua.settings.cardLanguage", 99);
            Assert.That(UASettings.CardLanguage, Is.EqualTo(UACardLanguage.Japanese));
            Assert.Throws<ArgumentOutOfRangeException>(() => UASettings.CardLanguage = (UACardLanguage)99);
        }

        [Test]
        public void EnglishViewPreservesAllEffectsAndJapaneseRules()
        {
            var catalog = UACardTranslationCatalog.Parse(Catalog(Record()).ToString(), new[] { card });
            UACardTextView view = UACardDisplayText.Resolve(card, UACardLanguage.English, catalog);
            Assert.That(view.Name, Is.EqualTo("Rei Ayanami"));
            Assert.That(view.Effects, Is.EqualTo(new[] { "[On Play] Draw a card.", "Second effect." }));
            Assert.That(view.TriggerEffect, Is.EqualTo("[Draw] Draw a card."));
            Assert.That(card.Name, Is.EqualTo("綾波 レイ"));
            Assert.That(UACardCatalogAdapter.Adapt(card).Name, Is.EqualTo("綾波 レイ"));
            Assert.That(UACardCatalogAdapter.Adapt(card).Trigger, Is.EqualTo(TriggerKind.Draw));
            Assert.That(UACardDisplayText.Resolve(card, UACardLanguage.Japanese, catalog).Name, Is.EqualTo(card.Name));
        }

        [Test]
        public void MissingAndInvalidRecordsFallbackForWholeCard()
        {
            JObject invalid = Record();
            invalid["TriggerEffect"] = " ";
            LogAssert.Expect(LogType.Warning, new Regex("English card text.*EVA-1-003"));
            var catalog = UACardTranslationCatalog.Parse(Catalog(invalid).ToString(), new[] { card });
            UACardTextView view = UACardDisplayText.Resolve(card, UACardLanguage.English, catalog);
            Assert.That(view.Name, Is.EqualTo(card.Name));
            Assert.That(view.Effects, Is.EqualTo(new[] { card.EffectText1 }));
            Assert.That(view.TriggerEffect, Is.EqualTo(card.TriggerEffect));
        }

        [TestCase("schema")]
        [TestCase("source")]
        [TestCase("duplicate-key")]
        [TestCase("duplicate-property")]
        [TestCase("trailing-json")]
        [TestCase("large-schema")]
        public void CorruptCatalogIsIgnored(string corruption)
        {
            JObject root = Catalog(Record());
            if (corruption == "schema") root["SchemaVersion"] = 2;
            if (corruption == "large-schema") root["SchemaVersion"] = long.MaxValue;
            if (corruption == "source") root["Source"] = "other";
            if (corruption == "duplicate-key") ((JArray)root["Translations"]).Add(Record());
            string json = root.ToString();
            if (corruption == "duplicate-property") json = json.Replace("\"Name\":", "\"Name\":\"Duplicate\",\"Name\":");
            if (corruption == "trailing-json") json += "{}";
            LogAssert.Expect(LogType.Error, new Regex("English card text catalog ignored"));
            var catalog = UACardTranslationCatalog.Parse(json, new[] { card });
            Assert.That(UACardDisplayText.Resolve(card, UACardLanguage.English, catalog).Name, Is.EqualTo(card.Name));
        }

        [Test]
        public void EnglishSearchAndTriggerFormattingUseDisplayText()
        {
            UACardTranslationCatalog.Activate(UACardTranslationCatalog.Parse(Catalog(Record()).ToString(), new[] { card }));
            UASettings.CardLanguage = UACardLanguage.English;
            Assert.That(UACardDisplayText.MatchesName(card, "REI"), Is.True);
            Assert.That(UACardDisplayText.MatchesName(card, "綾波"), Is.True);
            Assert.That(UACardDisplayText.FormatDetails(card), Does.Contain("Second effect."));
            Assert.That(UACardDisplayText.FormatDetails(card), Does.Not.Contain("[Trigger] [Draw]"));
            card.CardId = "UA44BT/EVA-1-003U★★";
            Assert.That(UACardDisplayText.Resolve(card).Name, Is.EqualTo("Rei Ayanami"));
        }

        [Test]
        public void DeckEntryDeckDetailAndBattleDetailUseSameEnglishText()
        {
            UACardTranslationCatalog.Activate(UACardTranslationCatalog.Parse(Catalog(Record()).ToString(), new[] { card }));
            UASettings.CardLanguage = UACardLanguage.English;
            var root = new GameObject("Translation UI test");
            try
            {
                var deck = root.AddComponent<UADeckBuilderUI>();
                var battle = root.AddComponent<UABattleDetailPanel>();
                var entry = root.AddComponent<UADeckEntryUI>();
                TMPro.TextMeshProUGUI NewText(string name)
                {
                    var child = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                    child.transform.SetParent(root.transform, false);
                    return child.GetComponent<TMPro.TextMeshProUGUI>();
                }
                deck.cardNameText = NewText("Deck name");
                deck.cardEffectText = NewText("Deck effect");
                battle.effectText = NewText("Battle effect");
                entry.cardNameText = NewText("Entry name");
                deck.ShowCardDetail(card);
                battle.ShowDetail(card);
                entry.Setup(card, 1, deck);
                Assert.That(deck.cardNameText.text, Is.EqualTo("Rei Ayanami"));
                Assert.That(entry.cardNameText.text, Is.EqualTo("Rei Ayanami"));
                Assert.That(deck.cardEffectText.text, Is.EqualTo(battle.effectText.text));
                Assert.That(battle.effectText.text, Does.Contain("Second effect."));
                Assert.That(battle.effectText.text, Does.Not.Contain("[Trigger] [Draw]"));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
