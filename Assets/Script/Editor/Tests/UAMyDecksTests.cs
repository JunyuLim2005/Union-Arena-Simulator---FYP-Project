using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UAMyDecksTests
    {
        private string folder;
        private object previousFolder;
        private static readonly FieldInfo FolderOverride = typeof(UADeckFileStore).GetField(
            "FolderOverrideForTests", BindingFlags.Static | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Application.temporaryCachePath, "my-decks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            previousFolder = FolderOverride.GetValue(null);
            FolderOverride.SetValue(null, folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (SceneManager.GetActiveScene().name == "UA My Decks")
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            FolderOverride.SetValue(null, previousFolder);
            foreach (string path in Directory.GetFiles(folder))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
            Directory.Delete(folder);
        }

        [Test]
        public void RenameUpdatesOneDeckAndPreservesTheNewCardList()
        {
            Write("Original", "old-card");
            Assert.That(SaveEdit("Original", "Renamed", "new-card"), Is.True);
            Assert.That(UADeckFileStore.GetAllDeckNames(), Is.EqualTo(new[] { "Renamed" }));
            Assert.That(UADeckFileStore.TryRead("Renamed", out DeckSaveData saved, out _), Is.True);
            Assert.That(saved.CardIds, Is.EqualTo(new[] { "new-card" }));
            Assert.That(saved.DeckName, Is.EqualTo("Renamed"));
        }

        [TestCase("Original")]
        [TestCase("original")]
        public void CreatingAnExistingNameCannotOverwriteIt(string name)
        {
            Write("Original", "old-card");
            Assert.That(SaveEdit(null, name, "new-card"), Is.False);
            Assert.That(UADeckFileStore.TryRead("Original", out DeckSaveData saved, out _), Is.True);
            Assert.That(saved.CardIds.Single(), Is.EqualTo("old-card"));
        }

        [Test]
        public void RenameCollisionPreservesBothOriginalDecks()
        {
            Write("Original", "old-card");
            Write("Existing", "existing-card");
            Assert.That(SaveEdit("Original", "Existing", "new-card"), Is.False);
            Assert.That(UADeckFileStore.TryRead("Original", out DeckSaveData original, out _), Is.True);
            Assert.That(original.CardIds.Single(), Is.EqualTo("old-card"));
            Assert.That(UADeckFileStore.TryRead("Existing", out DeckSaveData existing, out _), Is.True);
            Assert.That(existing.CardIds.Single(), Is.EqualTo("existing-card"));
        }

        [Test]
        public void FailedRenameLeavesTheOriginalAndNoDuplicate()
        {
            Write("Original", "old-card");
            File.SetAttributes(Path.Combine(folder, "Original.json"), FileAttributes.ReadOnly);
            Assert.That(SaveEdit("Original", "Renamed", "new-card"), Is.False);
            Assert.That(UADeckFileStore.GetAllDeckNames(), Is.EqualTo(new[] { "Original" }));
            Assert.That(UADeckFileStore.TryRead("Original", out DeckSaveData saved, out _), Is.True);
            Assert.That(saved.CardIds.Single(), Is.EqualTo("old-card"));
        }

        [Test]
        public void EditingDeletedSourceDoesNotSilentlyCreateAnotherDeck()
        {
            Assert.That(SaveEdit("Missing", "Renamed", "new-card"), Is.False);
            Assert.That(UADeckFileStore.GetAllDeckNames(), Is.Empty);
        }

        [Test]
        public void ExistingSavesWithoutCoverMetadataRemainReadable()
        {
            File.WriteAllText(Path.Combine(folder, "Legacy.json"), "{\"DeckName\":\"Legacy\",\"GameType\":\"UA\",\"CardIds\":[\"card\"]}");
            Assert.That(UADeckFileStore.TryRead("Legacy", out DeckSaveData saved, out _), Is.True);
            Assert.That(saved.CardIds.Single(), Is.EqualTo("card"));
        }

        [Test]
        public void CollectionEditAndCreateCarryDifferentRequestsToTheBuilder()
        {
            Write("Selected", "old-card");
            UAMyDecksUI ui = OpenCollection();
            string sceneName = null;
            typeof(UAMyDecksUI).GetField("loadScene", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(ui, new Action<string>(value => sceneName = value));
            ui.OpenDeck("Selected");
            Assert.That(ui.managementPanel.activeSelf, Is.True);
            ui.editButton.onClick.Invoke();
            Assert.That(sceneName, Is.EqualTo("UA Deck Builder Scene"));
            Assert.That(UADeckEditorNavigation.TryTake(out string selected), Is.True);
            Assert.That(selected, Is.EqualTo("Selected"));
            ui.createButton.onClick.Invoke();
            Assert.That(UADeckEditorNavigation.TryTake(out selected), Is.True);
            Assert.That(selected, Is.Null, "Creating a deck must never automatically load a saved deck.");
            Assert.That(UADeckEditorNavigation.TryTake(out _), Is.False, "Navigation requests are consumed once.");
        }

        [Test]
        public void CollectionDeleteWaitsForConfirmationThenRefreshesTheList()
        {
            Write("Selected", "old-card");
            UAMyDecksUI ui = OpenCollection();
            ui.OpenDeck("Selected");
            ui.deleteButton.onClick.Invoke();
            UAYesNoConfirmationDialog confirmation = ui.GetComponentInChildren<UAYesNoConfirmationDialog>(true);
            Assert.That(UADeckFileStore.GetAllDeckNames(), Has.Count.EqualTo(1));
            confirmation.transform.Find("Panel/No Button").GetComponent<Button>().onClick.Invoke();
            Assert.That(UADeckFileStore.GetAllDeckNames(), Has.Count.EqualTo(1));
            ui.deleteButton.onClick.Invoke();
            confirmation.transform.Find("Panel/Yes Button").GetComponent<Button>().onClick.Invoke();
            Assert.That(UADeckFileStore.GetAllDeckNames(), Is.Empty);
            Assert.That(ui.grid.childCount, Is.Zero);
            Assert.That(ui.emptyText.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void SavingExistingNameAtomicallyUpdatesCardsAndCover()
        {
            Write("Original", "old-card");
            var data = new DeckSaveData("Original", "UA", new List<string> { "new-card" }) { CoverCardId = "new-card" };
            Assert.That(UADeckFileStore.TrySaveEditedDeck("Original", "Original", data, out _), Is.True);
            Assert.That(UADeckFileStore.GetAllDeckNames(), Has.Count.EqualTo(1));
            Assert.That(UADeckFileStore.TryRead("Original", out DeckSaveData saved, out _), Is.True);
            Assert.That(saved.CoverCardId, Is.EqualTo("new-card"));
            Assert.That(saved.CardIds.Single(), Is.EqualTo("new-card"));
            Assert.That(Directory.GetFiles(folder, "*.tmp"), Is.Empty);
        }

        private static UAMyDecksUI OpenCollection()
        {
            Scene scene = EditorSceneManager.OpenScene(FYP.UA.Editor.UAMyDecksSceneBuilder.ScenePath);
            UAMyDecksUI ui = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UAMyDecksUI>()).Single();
            typeof(UAMyDecksUI).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
            return ui;
        }

        private void Write(string name, string card)
        {
            Assert.That(UADeckFileStore.TryWrite(name, new DeckSaveData(name, "UA", new List<string> { card }), out _), Is.True);
        }

        private bool SaveEdit(string original, string name, string card)
        {
            MethodInfo method = typeof(UADeckFileStore).GetMethod("TrySaveEditedDeck");
            Assert.That(method, Is.Not.Null, "Editing needs a collision-safe save operation with an original file identity.");
            object[] args = { original, name, new DeckSaveData(name, "UA", new List<string> { card }), null };
            return (bool)method.Invoke(null, args);
        }
    }
}
