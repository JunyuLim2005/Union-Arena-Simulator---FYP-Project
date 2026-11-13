using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Property = NUnit.Framework.PropertyAttribute;

namespace FYP.UA.EditorTests
{
    // Report IDs are NUnit properties so the report runner can aggregate variations.
    public sealed class ReportApplicationCasesTests
    {
        private GameObject root, dataRoot;
        private UADeckBuilderUI ui;
        private UADeckManager manager;
        private UACardDatabase database, previousDatabase;
        private string folder;
        private object previousFolder;
        private static readonly FieldInfo FolderOverride = typeof(UADeckFileStore)
            .GetField("FolderOverrideForTests", BindingFlags.Static | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            previousDatabase = UACardDatabase.Instance;
            dataRoot = new GameObject("report-application-data");
            dataRoot.SetActive(false);
            database = dataRoot.AddComponent<UACardDatabase>();
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true)
                .Invoke(null, new object[] { database });
            manager = dataRoot.AddComponent<UADeckManager>();
            root = new GameObject("report-application-canvas", typeof(RectTransform), typeof(Canvas));
            ui = root.AddComponent<UADeckBuilderUI>();
            ui.deckManager = manager;
            ui.deckNameInput = Child<TMP_InputField>("Deck name");
            ui.savedDecksDropdown = Child<TMP_Dropdown>("Saved decks");
            folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "tmp",
                "report-application", Guid.NewGuid().ToString("N"));
            previousFolder = FolderOverride.GetValue(null);
            FolderOverride.SetValue(null, folder);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(dataRoot);
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true)
                .Invoke(null, new object[] { previousDatabase });
            FolderOverride.SetValue(null, previousFolder);
            if (Directory.Exists(folder))
            {
                foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }

        [TestCase("pilot", new[] { 1, 2 })]
        [TestCase("PILOT ALPHA", new[] { 1 })]
        [TestCase("absent-name-927493", new int[0])]
        [Property("ReportCaseId", "UA_FUNC_001")]
        public void NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty(string query, int[] matches)
        {
            AddCard(1).Name = "Pilot Alpha";
            AddCard(2).Name = "Pilot Beta";
            AddCard(3).Name = "Bridge";
            string[] actual = Filtered(query.ToLowerInvariant()).ToArray();
            Assert.That(actual, Is.EquivalentTo(matches.Select(Id)));
        }

        [Test, Property("ReportCaseId", "UA_FUNC_002")]
        public void CombinedFiltersRequireEveryConditionAndClearingRestoresList()
        {
            UACardTemplate match = AddCard(1);
            match.Name = "Pilot"; match.EnergyReq = "3赤1";
            match.APConsumption = 2; match.TriggerEffect = "[ドロー]";
            match.Traits = "Pilot";
            // One near-miss per condition prevents an OR implementation passing.
            for (int i = 2; i <= 9; i++)
            {
                var card = AddCard(i);
                card.Name = match.Name; card.EnergyReq = match.EnergyReq;
                card.APConsumption = 2; card.TriggerEffect = match.TriggerEffect;
                card.Traits = match.Traits;
                if (i == 2) card.Name = "Bridge";
                if (i == 3) card.CardType = "イベント";
                if (i == 4) card.EnergyReq = "3青1";
                if (i == 5) card.EnergyReq = "4赤1";
                if (i == 6) card.APConsumption = 1;
                if (i == 7) card.TriggerEffect = "-";
                if (i == 8) card.Series = "SAO";
                if (i == 9) card.Traits = "Crew";
            }
            ui.typeDropdown = Dropdown("Type", "Character");
            ui.colorDropdown = Dropdown("Color", "Red");
            ui.energyDropdown = Dropdown("Energy", "3");
            ui.apDropdown = Dropdown("AP", "2");
            ui.triggerDropdown = Dropdown("Trigger", "Draw");
            ui.seriesDropdown = Dropdown("Series", "HUN");
            ui.traitsDropdown = Dropdown("Trait", "Pilot");
            Set("seriesTokens", new List<string> { "All", "HUN" });
            Set("traitTokens", new List<string> { "All", "Pilot" });
            Assert.That(Filtered("pilot"), Is.EqualTo(new[] { Id(1) }));
            foreach (TMP_Dropdown dropdown in new[] { ui.typeDropdown, ui.colorDropdown,
                ui.energyDropdown, ui.apDropdown, ui.triggerDropdown, ui.seriesDropdown, ui.traitsDropdown })
                dropdown.SetValueWithoutNotify(0);
            Assert.That(Filtered(""), Is.EquivalentTo(database.Templates.Keys));
        }

        [Test, Property("ReportCaseId", "UA_FUNC_003")]
        public void AddRemoveSaveAndLoadPreservePrintingIdentitiesAndQuantities()
        {
            PopulateLegalDeck();
            manager.deckList.Clear();
            foreach (int i in Enumerable.Range(1, 49)) ui.AddCardToDeck(Id(i));
            ui.AddCardToDeck(Id(1));
            ui.RemoveCardFromDeck(Id(49));
            string alternate = Id(2) + "★";
            AddCard(2, alternate);
            ui.AddCardToDeck(alternate);
            Assert.That(manager.deckList, Has.Count.EqualTo(50));
            Assert.That(manager.deckList.Count(id => id == Id(1)), Is.EqualTo(2));
            string[] expected = manager.deckList.ToArray();
            ui.deckNameInput.text = "Report valid";
            Invoke("OnSaveDeck");
            Assert.That(File.Exists(Path.Combine(folder, "Report valid.json")), Is.True);
            manager.deckList.Clear();
            Invoke("OnLoadDeck");
            Assert.That(manager.deckList, Is.EqualTo(expected));
        }

        [TestCase("size-small", "50 cards")]
        [TestCase("size-large", "50 cards")]
        [TestCase("copies", "cap is 4")]
        [TestCase("work-code", "one series")]
        [TestCase("special", "4 Special")]
        [TestCase("color", "4 Color")]
        [TestCase("final", "4 Final")]
        [TestCase("configured", "cap is 1")]
        [Property("ReportCaseId", "UA_FUNC_004")]
        public void InvalidDeckSaveIsRejectedWithVisibleRuleAndNoFile(string variation, string message)
        {
            PopulateLegalDeck(variation == "configured" ? "CGH" : "HUN");
            if (variation == "size-small") manager.deckList.RemoveAt(49);
            if (variation == "size-large") manager.deckList.Add(manager.deckList[0]);
            if (variation == "copies")
                for (int i = 1; i <= 4; i++) manager.deckList[i] = manager.deckList[0];
            if (variation == "work-code")
            {
                string mixed = "UA99BT/SAO-1-001C";
                AddCard(1, mixed).Series = "SAO";
                manager.deckList[0] = mixed;
            }
            if (variation == "special" || variation == "color" || variation == "final")
            {
                string token = variation == "special" ? "スペシャル" : variation == "color" ? "カラー" : "ファイナル";
                foreach (string id in manager.deckList.Take(5)) database.Templates[id].TriggerEffect = "[" + token + "]";
            }
            if (variation == "configured")
            {
                string restricted = "UA01BT/CGH-1-083R";
                AddCard(1, restricted).Series = "CGH";
                manager.deckList[0] = restricted; manager.deckList[1] = restricted;
            }
            string[] before = manager.deckList.ToArray();
            ui.deckNameInput.text = "Rejected";
            Invoke("OnSaveDeck");
            Assert.That(manager.deckList, Is.EqualTo(before));
            Assert.That(File.Exists(Path.Combine(folder, "Rejected.json")), Is.False);
            var popup = root.GetComponentInChildren<UAYesNoConfirmationDialog>(true);
            Assert.That(popup, Is.Not.Null);
            Assert.That(popup.gameObject.activeInHierarchy, Is.True);
            Assert.That(popup.transform.Find("Panel/Title").GetComponent<TMP_Text>().text, Is.EqualTo("Deck not saved"));
            Assert.That(popup.transform.Find("Panel/Description").GetComponent<TMP_Text>().text, Does.Contain(message));
        }

        [Test, Property("ReportCaseId", "UA_FUNC_005")]
        public void EditingSavedDeckPersistsAndDeletingRemovesAvailableName()
        {
            PopulateLegalDeck();
            ui.deckNameInput.text = "Editable";
            Invoke("OnSaveDeck");
            ui.RemoveCardFromDeck(Id(50));
            ui.AddCardToDeck(Id(1));
            string[] edited = manager.deckList.ToArray();
            Invoke("OnSaveDeck");
            manager.deckList.Clear();
            Invoke("OnLoadDeck");
            Assert.That(manager.deckList, Is.EqualTo(edited));
            Invoke("OnDeleteDeck");
            Assert.That(manager.GetAllDeckNames(), Does.Not.Contain("Editable"));
            Assert.That(ui.savedDecksDropdown.options.Select(option => option.text), Does.Not.Contain("Editable"));
            Assert.That(File.Exists(Path.Combine(folder, "Editable.json")), Is.False);
        }

        private static string Id(int index) => $"UA99BT/HUN-1-{index:000}C";
        private UACardTemplate AddCard(int index, string id = null)
        {
            id = id ?? Id(index);
            var card = new UACardTemplate { CardId = id, Name = "Report card " + index,
                Series = "HUN", CardType = "キャラクター", BP = 1000, APConsumption = 1,
                EnergyReq = "0", GeneratedEnergy = "0", Traits = "-", Body = "-", TriggerEffect = "-" };
            database.Templates[id] = card;
            return card;
        }
        private void PopulateLegalDeck(string work = "HUN")
        {
            foreach (int i in Enumerable.Range(1, 50))
            {
                string id = $"UA99BT/{work}-1-{i:000}C";
                AddCard(i, id).Series = work;
                manager.deckList.Add(id);
            }
        }
        private IEnumerable<string> Filtered(string keyword) => database.Templates.Values
            .Where(card => (bool)typeof(UADeckBuilderUI).GetMethod("IsCardMatchFilters",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, new object[] { card, keyword }))
            .Select(card => card.CardId).ToArray();
        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(T));
            child.transform.SetParent(root.transform, false);
            return child.GetComponent<T>();
        }
        private TMP_Dropdown Dropdown(string name, string selected)
        {
            var result = Child<TMP_Dropdown>(name);
            result.AddOptions(new List<string> { "All", selected });
            result.SetValueWithoutNotify(1);
            return result;
        }
        private void Invoke(string name) => typeof(UADeckBuilderUI).GetMethod(name,
            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
        private void Set(string name, List<string> value)
        {
            // These production collections are readonly; update their contents.
            var target = (List<string>)typeof(UADeckBuilderUI).GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            target.Clear(); target.AddRange(value);
        }
    }
}
