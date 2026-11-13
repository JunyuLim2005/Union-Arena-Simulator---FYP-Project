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

        [TestCase(UACardLanguage.Japanese, "6赤1")]
        [TestCase(UACardLanguage.English, "6 Red")]
        public void DetailStatsUseSeparateLinesAndKeepJapaneseRules(UACardLanguage language, string expectedEnergy)
        {
            card.BP = 4000;
            card.EnergyReq = "6赤1";
            card.APConsumption = 1;
            UASettings.CardLanguage = language;
            UACardTranslationCatalog.Activate(UACardTranslationCatalog.Parse(Catalog(Record()).ToString(), new[] { card }));
            string text = UACardDisplayText.FormatDetails(card);
            Assert.That(text, Does.Contain("\nBP: 4000\nEnergy Requirement: " + expectedEnergy + "\nAP Cost: 1\n\n[Effect]\n"));
            Assert.That(card.EnergyReq, Is.EqualTo("6赤1"));
            Assert.That(UACardCatalogAdapter.Adapt(card).EnergyRequirement.Total, Is.EqualTo(6));
            Assert.That(UACardCatalogAdapter.Adapt(card).EnergyRequirement.Colors[UAColor.Red], Is.EqualTo(1));
        }

        [TestCase("6赤1", "6 Red")]
        [TestCase("5黄1", "5 Yellow")]
        [TestCase("3青2", "3 Blue")]
        [TestCase("2緑1", "2 Green")]
        [TestCase("4紫1", "4 Purple")]
        [TestCase("4赤1青1", "4 Red / Blue")]
        [TestCase("4赤1青1緑1紫1黄1", "4 Rainbow")]
        [TestCase("0", "0")]
        [TestCase("-", "-")]
        public void EnglishEnergyRequirementUsesTotalAndColorNames(string raw, string expected)
        {
            UASettings.CardLanguage = UACardLanguage.English;
            card.EnergyReq = raw;
            Assert.That(UACardDisplayText.FormatDetails(card), Does.Contain("\nEnergy Requirement: " + expected + "\n"));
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

        [Test]
        public void LocalWindowsBundleCarriesCurrentEnglishCatalogAndJapaneseRules()
        {
            string root = Environment.GetEnvironmentVariable("FYP_EVA_LOCAL_PAYLOAD");
            if (string.IsNullOrWhiteSpace(root))
                Assert.Ignore("Set FYP_EVA_LOCAL_PAYLOAD after a two-platform Card Content build.");
            string[] paths = System.IO.Directory.GetFiles(root, "windows-cards-data_*.bundle");
            Assert.That(paths, Has.Length.EqualTo(1));
            AssetBundle bundle = AssetBundle.LoadFromFile(paths[0]);
            Assert.That(bundle, Is.Not.Null);
            try
            {
                JObject manifest = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "content-manifest-windows.json")));
                string catalogName = System.IO.Path.GetFileName(new Uri((string)manifest["CatalogUrl"]).AbsolutePath);
                var published = JsonUtility.FromJson<UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogData>(
                    System.IO.File.ReadAllText(System.IO.Path.Combine(root, catalogName))).CreateLocator();
                Assert.That(published.Locate("data/ua_card_text_en", typeof(TextAsset), out var englishLocations), Is.True);
                Assert.That(published.Locate("data/ua_cards_unity", typeof(TextAsset), out var mainLocations), Is.True);
                TestContext.WriteLine("Bundle asset names: " + string.Join(", ", bundle.GetAllAssetNames()));
                TextAsset english = bundle.LoadAsset<TextAsset>(englishLocations[0].InternalId);
                TextAsset main = bundle.LoadAsset<TextAsset>(mainLocations[0].InternalId);
                Assert.That(english, Is.Not.Null);
                Assert.That(main, Is.Not.Null);
                Assert.That(english.text, Is.EqualTo(System.IO.File.ReadAllText("Assets/Resources/UA-Cards/ua_card_text_en.json")));
                var official = Newtonsoft.Json.JsonConvert.DeserializeObject<System.Collections.Generic.List<UACardTemplate>>(main.text);
                var catalog = UACardTranslationCatalog.Parse(english.text, official);
                JArray records = (JArray)JObject.Parse(english.text)["Translations"];
                foreach (JObject record in records)
                    Assert.That(catalog.TryGet((string)record["CanonicalKey"], out _), Is.True, (string)record["CanonicalKey"]);
                UACardTemplate sample = official.Find(value => value.CardId == "UA44BT/EVA-1-003U");
                string japaneseName = sample.Name;
                Assert.That(UACardDisplayText.Resolve(sample, UACardLanguage.English, catalog).Name, Is.EqualTo("Rei Ayanami"));
                Assert.That(UACardCatalogAdapter.Adapt(sample).Name, Is.EqualTo(japaneseName));
                Assert.That(UACardCatalogAdapter.Adapt(sample).Name, Is.Not.EqualTo("Rei Ayanami"));
                Assert.That(UACardCatalogAdapter.Adapt(sample).Trigger, Is.EqualTo(TriggerKind.Draw));
                TestContext.WriteLine("Loaded English translations from Windows bundle: " + records.Count);
            }
            finally { bundle.Unload(true); }
        }
    }
}
