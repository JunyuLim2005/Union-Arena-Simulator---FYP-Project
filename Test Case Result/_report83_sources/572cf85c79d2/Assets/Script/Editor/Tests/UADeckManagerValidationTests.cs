using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.EditorTests
{
    public sealed class UADeckManagerValidationTests
    {
        private GameObject root;
        private UACardDatabase database, previousDatabase;
        private UADeckManager manager;
        private object previousFolder;
        private string folder;
        private static readonly FieldInfo FolderOverride = typeof(UADeckFileStore).GetField(
            "FolderOverrideForTests", BindingFlags.Static | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            previousDatabase = UACardDatabase.Instance;
            root = new GameObject("deck-validation-test");
            root.SetActive(false);
            database = root.AddComponent<UACardDatabase>();
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { database });
            manager = root.AddComponent<UADeckManager>();
            folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "tmp", "new-ui", "deck-validation-store", Guid.NewGuid().ToString("N"));
            previousFolder = FolderOverride.GetValue(null);
            FolderOverride.SetValue(null, folder);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { previousDatabase });
            FolderOverride.SetValue(null, previousFolder);
            string path = Path.Combine(folder, "General deck.json");
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(folder)) Directory.Delete(folder);
        }

        [TestCase("HUN")]
        [TestCase("SAO")]
        [TestCase("CGH")]
        public void LegalNonEvaDeckValidatesAndSavesUsingOfficialRestrictions(string workCode)
        {
            Populate(workCode);
            Assert.That(manager.ValidateDeck(out string validationError), Is.True, validationError);
            Assert.That(manager.SaveDeck("General deck", out string saveError), Is.True, saveError);
            Assert.That(UADeckFileStore.TryRead("General deck", out DeckSaveData saved, out _), Is.True);
            Assert.That(saved.CardIds, Is.EqualTo(manager.deckList));
        }

        [Test]
        public void StandaloneValidationAndSaveBothRejectOfficialLimitAcrossParallelPrintings()
        {
            Populate("CGH");
            ReplaceCard(0, "UA01BT/CGH-1-083R");
            ReplaceCard(1, "UA01BT/CGH-1-083R★");
            Assert.That(manager.ValidateDeck(out string validationError), Is.False);
            Assert.That(validationError, Does.Contain("UA01BT/CGH-1-083").And.Contain("cap is 1"));
            Assert.That(manager.SaveDeck("General deck", out string saveError), Is.False);
            Assert.That(saveError, Is.EqualTo(validationError));
            Assert.That(File.Exists(Path.Combine(folder, "General deck.json")), Is.False);
        }

        [Test]
        public void NonEvaDeckAtOfficialLimitIsAllowed()
        {
            Populate("CGH");
            ReplaceCard(0, "UA01BT/CGH-1-083R");
            Assert.That(manager.ValidateDeck(out string validationError), Is.True, validationError);
            Assert.That(manager.SaveDeck("General deck", out string saveError), Is.True, saveError);
        }

        [Test]
        public void StandaloneValidationRejectsMixedWorks()
        {
            Populate("HUN");
            ReplaceCard(0, "UA99BT/SAO-1-001C");
            Assert.That(manager.ValidateDeck(out _), Is.False);
        }

        private void Populate(string workCode)
        {
            manager.deckList = Enumerable.Range(1, 50).Select(index => $"UA99BT/{workCode}-1-{index:000}C").ToList();
            foreach (string id in manager.deckList) AddTemplate(id);
        }
        private void ReplaceCard(int index, string id) { manager.deckList[index] = id; AddTemplate(id); }
        private void AddTemplate(string id)
        {
            database.Templates[id] = new UACardTemplate { CardId = id, Name = "Validation test",
                CardType = "キャラクター", BP = 1000, APConsumption = 1, EnergyReq = "0",
                GeneratedEnergy = "0", Traits = "-", Body = "-", TriggerEffect = "-" };
        }
    }
}
