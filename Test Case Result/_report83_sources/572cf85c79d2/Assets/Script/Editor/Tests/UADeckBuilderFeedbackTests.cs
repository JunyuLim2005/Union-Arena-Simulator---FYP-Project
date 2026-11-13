using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UADeckBuilderFeedbackTests
    {
        private GameObject root, dataRoot;
        private UADeckBuilderUI ui;
        private UADeckManager manager;
        private UACardDatabase database, previousDatabase;
        private string folder;
        private object previousFolder;
        private const string Card = "UA99BT/EVA-1-001C";
        private static readonly FieldInfo FolderOverride = typeof(UADeckFileStore).GetField(
            "FolderOverrideForTests", BindingFlags.Static | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            previousDatabase = UACardDatabase.Instance;
            dataRoot = new GameObject("feedback-data");
            dataRoot.SetActive(false);
            database = dataRoot.AddComponent<UACardDatabase>();
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { database });
            database.Templates[Card] = new UACardTemplate { CardId = Card, Series = "EVA", Name = "Test card" };
            database.Templates[Card + "★"] = new UACardTemplate { CardId = Card + "★", Series = "EVA" };
            manager = dataRoot.AddComponent<UADeckManager>();
            root = new GameObject("feedback-canvas", typeof(RectTransform), typeof(Canvas));
            ui = root.AddComponent<UADeckBuilderUI>();
            ui.deckManager = manager;
            ui.deckNameInput = Child("deck-name", typeof(TMP_InputField)).GetComponent<TMP_InputField>();
            ui.savedDecksDropdown = Child("saved-decks", typeof(TMP_Dropdown)).GetComponent<TMP_Dropdown>();
            folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "tmp/new-ui/deck-feedback-store", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            previousFolder = FolderOverride.GetValue(null);
            FolderOverride.SetValue(null, folder);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(dataRoot);
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { previousDatabase });
            FolderOverride.SetValue(null, previousFolder);
            foreach (string file in Directory.GetFiles(folder))
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            Directory.Delete(folder);
        }

        [TestCase("full", "50")]
        [TestCase("copies", "4 copies")]
        [TestCase("series", "series")]
        [TestCase("missing", "not available")]
        public void RejectedAddExplainsReasonAndPreservesDeck(string reason, string expected)
        {
            string candidate = Card;
            if (reason == "full") manager.deckList.AddRange(Enumerable.Repeat(Card, 50));
            if (reason == "copies") { manager.deckList.AddRange(Enumerable.Repeat(Card, 4)); candidate += "★"; }
            if (reason == "series")
            {
                manager.deckList.Add(Card);
                candidate = "UA99BT/SAO-1-001C";
                database.Templates[candidate] = new UACardTemplate { CardId = candidate, Series = "SAO" };
            }
            if (reason == "missing") candidate = "unknown";
            string[] before = manager.deckList.ToArray();
            ui.AddCardToDeck(candidate);
            AssertPopup("Card not added", expected);
            Assert.That(manager.deckList, Is.EqualTo(before));
        }

        [Test]
        public void BlankSaveNameHasVisibleFeedback()
        {
            ui.deckNameInput.text = "   ";
            Invoke("OnSaveDeck");
            AssertPopup("Deck not saved", "name");
        }

        [Test]
        public void UnchangedSaveHasInformationalFeedback()
        {
            Select("Working");
            ui.deckNameInput.text = "Working";
            Invoke("OnSaveDeck");
            AssertPopup("Deck already saved", "changes");
        }

        [Test]
        public void FailedAutomaticLoadMustNotMarkTheWorkingDeckAsAlreadySaved()
        {
            File.WriteAllText(Path.Combine(folder, "Broken.json"), "{\"GameType\":\"Other\",\"CardIds\":[]}");
            manager.deckList.Add(Card);
            ui.deckNameInput.text = "Broken";
            Invoke("RefreshSavedDecksList");
            AssertPopup("Deck not loaded", "different game");
            Invoke("OnSaveDeck");
            AssertPopup("Deck not saved", "50 cards");
        }

        [Test]
        public void DeckValidationExplainsTheRuleWithoutInternalEnumNames()
        {
            Assert.That(manager.ValidateDeck(out string reason), Is.False);
            Assert.That(reason, Does.Contain("50 cards"));
            Assert.That(reason, Does.Not.Contain("NotFiftyCards"));
        }

        [Test]
        public void FailedDropdownLoadPreservesWorkingNameAndDirtyState()
        {
            Assert.That(UADeckFileStore.TryWrite("Working", new DeckSaveData("Working", "UA", new List<string>()), out _), Is.True);
            Invoke("OnInit");
            ui.savedDecksDropdown.AddOptions(new List<string> { "Missing" });
            manager.deckList.Add(Card);
            ui.deckNameInput.text = "Unsaved working name";
            Set("isDeckModified", true);
            ui.savedDecksDropdown.value = 1;
            AssertPopup("Deck not loaded", "not found");
            Assert.That(manager.deckList, Is.EqualTo(new[] { Card }));
            Assert.That(ui.deckNameInput.text, Is.EqualTo("Unsaved working name"));
            Assert.That(Get<bool>("isDeckModified"), Is.True);
            Assert.That(ui.savedDecksDropdown.value, Is.Zero, "Failed selection must return to the previously loaded deck.");
        }

        [TestCase("{\"GameType\":\"UA\",\"CardIds\":null}")]
        [TestCase("{\"GameType\":\"Other\",\"CardIds\":[]}")]
        [TestCase("{\"GameType\":\"UA\",\"CardIds\":[null]}")]
        public void MalformedOrIncompatibleSaveDoesNotReplaceWorkingDeck(string json)
        {
            manager.deckList.Add(Card);
            File.WriteAllText(Path.Combine(folder, "Broken.json"), json);
            Assert.That(manager.LoadDeck("Broken", out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(manager.deckList, Is.EqualTo(new[] { Card }));
        }

        [Test]
        public void DeleteFileFailureKeepsWorkingDeckAndShowsReason()
        {
            string path = Path.Combine(folder, "Working.json");
            File.WriteAllText(path, "{}");
            File.SetAttributes(path, FileAttributes.ReadOnly);
            Select("Working");
            manager.deckList.Add(Card);
            ui.deckNameInput.text = "Working";
            Set("isDeckModified", true);
            Invoke("OnDeleteDeck");
            AssertPopup("Deck not deleted", "could not be deleted");
            Assert.That(manager.deckList, Is.EqualTo(new[] { Card }));
            Assert.That(Get<bool>("isDeckModified"), Is.True);
            Assert.That(File.Exists(path), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UnavailableSavedDeckFolderExplainsFailureAndResetsInitialization(bool blockedAncestor)
        {
            string obstruction = Path.Combine(folder, "blocked-folder");
            File.WriteAllText(obstruction, "not a directory");
            FolderOverride.SetValue(null, blockedAncestor ? Path.Combine(obstruction, "nested") : obstruction);
            manager.deckList.Add(Card);
            ui.deckNameInput.text = "Unsaved name";
            Set("isDeckModified", true);
            Invoke("RefreshSavedDecksList");
            AssertPopup("Saved decks unavailable", "folder");
            Assert.That(manager.deckList, Is.EqualTo(new[] { Card }));
            Assert.That(ui.deckNameInput.text, Is.EqualTo("Unsaved name"));
            Assert.That(Get<bool>("isDeckModified"), Is.True);
            Assert.That(Get<bool>("isInitializingDropdown"), Is.False);
        }

        [Test]
        public void EmptySavedDeckFolderDoesNotShowAnErrorOnStartup()
        {
            Invoke("RefreshSavedDecksList");
            Assert.That(Popup(), Is.Null);
            Assert.That(ui.savedDecksDropdown.options.Single().text, Is.EqualTo("No saved decks"));
        }

        [Test]
        public void SuccessfulSaveSelectsSavedNameWithoutLoadingAnotherDeck()
        {
            FillLegalDeck();
            string[] before = manager.deckList.ToArray();
            Assert.That(UADeckFileStore.TryWrite("A other", new DeckSaveData("A other", "UA", new List<string>()), out _), Is.True);
            File.SetLastWriteTime(Path.Combine(folder, "A other.json"), DateTime.Now.AddDays(1));
            Select("A other");
            ui.deckNameInput.text = "Z new";
            Set("isDeckModified", true);
            Invoke("OnSaveDeck");
            Assert.That(manager.deckList, Is.EqualTo(before));
            Assert.That(ui.savedDecksDropdown.options[ui.savedDecksDropdown.value].text, Is.EqualTo("Z new"));
            Assert.That(ui.deckNameInput.text, Is.EqualTo("Z new"));
            Assert.That(Get<bool>("isDeckModified"), Is.False);
        }

        [Test]
        public void FailedFileWriteKeepsWorkingDeckAndDirtyState()
        {
            FillLegalDeck();
            string[] before = manager.deckList.ToArray();
            string obstruction = Path.Combine(folder, "blocked-folder");
            File.WriteAllText(obstruction, "not a directory");
            FolderOverride.SetValue(null, obstruction);
            ui.deckNameInput.text = "Working";
            Set("isDeckModified", true);
            Invoke("OnSaveDeck");
            AssertPopup("Deck not saved", "could not be saved");
            Assert.That(manager.deckList, Is.EqualTo(before));
            Assert.That(Get<bool>("isDeckModified"), Is.True);
            Assert.That(ui.deckNameInput.text, Is.EqualTo("Working"));
        }

        private void FillLegalDeck()
        {
            foreach (int index in Enumerable.Range(1, 50))
            {
                string id = $"UA99BT/HUN-1-{index:000}C";
                database.Templates[id] = new UACardTemplate { CardId = id, Name = "Test card", Series = "HUN",
                    CardType = "キャラクター", BP = 1000, APConsumption = 1, EnergyReq = "0",
                    GeneratedEnergy = "0", Traits = "-", Body = "-", TriggerEffect = "-" };
                manager.deckList.Add(id);
            }
        }

        [Test]
        public void NoDeckSelectionGetsFeedbackAndPopupIsReusedAndCloseable()
        {
            Invoke("OnDeleteDeck");
            AssertPopup("No saved deck selected", "deck");
            UAYesNoConfirmationDialog first = Popup();
            Invoke("OnSaveDeck");
            Assert.That(Popup(), Is.SameAs(first));
            AssertPopup("Deck not saved", "name");
            Assert.That(root.GetComponentsInChildren<UAYesNoConfirmationDialog>(true).Length, Is.EqualTo(1));
            first.transform.Find("Panel/Yes Button").GetComponent<Button>().onClick.Invoke();
            Assert.That(first.gameObject.activeSelf, Is.False);
        }

        private GameObject Child(string name, params Type[] components)
        {
            var child = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray());
            child.transform.SetParent(root.transform, false);
            return child;
        }
        private void Select(string name)
        {
            ui.savedDecksDropdown.ClearOptions();
            ui.savedDecksDropdown.AddOptions(new List<string> { name });
            Set("hasSavedDecks", true);
            Set("loadedDeckName", name);
        }
        private UAYesNoConfirmationDialog Popup() => root.GetComponentInChildren<UAYesNoConfirmationDialog>(true);
        private void AssertPopup(string title, string reason)
        {
            UAYesNoConfirmationDialog popup = Popup();
            Assert.That(popup, Is.Not.Null, "Player needs a visible popup, not only Console output.");
            Assert.That(popup.gameObject.activeInHierarchy, Is.True);
            Assert.That(popup.transform.Find("Panel/Title").GetComponent<TMP_Text>().text, Is.EqualTo(title));
            Assert.That(popup.transform.Find("Panel/Description").GetComponent<TMP_Text>().text.ToLowerInvariant(), Does.Contain(reason.ToLowerInvariant()));
        }
        private void Invoke(string name) => typeof(UADeckBuilderUI).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
        private void Set(string name, object value) => typeof(UADeckBuilderUI).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, value);
        private T Get<T>(string name) => (T)typeof(UADeckBuilderUI).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
    }
}
