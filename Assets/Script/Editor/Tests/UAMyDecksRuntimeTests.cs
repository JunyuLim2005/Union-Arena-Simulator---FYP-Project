using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FYP.UA.EditorTests
{
    public sealed class UAMyDecksRuntimeTests
    {
        [UnityTest]
        public IEnumerator EditRenameSaveAndCreateRunThroughTheAuthoredScenes()
        {
            EditorSceneManager.OpenScene(FYP.UA.Editor.UAMyDecksSceneBuilder.ScenePath);
            yield return new EnterPlayMode();
            string folder = Path.Combine(Application.temporaryCachePath, "my-decks-runtime-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            FieldInfo folderOverride = typeof(UADeckFileStore).GetField("FolderOverrideForTests", BindingFlags.Static | BindingFlags.NonPublic);
            object previousFolder = folderOverride.GetValue(null);
            folderOverride.SetValue(null, folder);
            try
            {
                DeckSaveData data = JsonConvert.DeserializeObject<DeckSaveData>(Resources.Load<TextAsset>("ReportEvaRedDeck").text);
                data.DeckName = "Runtime deck";
                Assert.That(UADeckFileStore.TryWrite("Runtime deck", data, out _), Is.True);
                UAMyDecksUI collection = UnityEngine.Object.FindFirstObjectByType<UAMyDecksUI>();
                collection.Reload();
                collection.OpenDeck("Runtime deck");
                collection.editButton.onClick.Invoke();
                yield return null;
                UADeckBuilderUI editor = UnityEngine.Object.FindFirstObjectByType<UADeckBuilderUI>();
                Assert.That(editor, Is.Not.Null);
                Assert.That(editor.deckNameInput.text, Is.EqualTo("Runtime deck"));
                Assert.That(editor.deckManager.deckList, Is.EqualTo(data.CardIds));
                Assert.That(editor.savedDecksDropdown.gameObject.activeSelf, Is.False);
                UADeckEntryUI[] rows = editor.deckContentParent.GetComponentsInChildren<UADeckEntryUI>();
                Assert.That(rows.Length, Is.EqualTo(data.CardIds.Distinct().Count()));
                rows[0].decreaseButton.onClick.Invoke();
                yield return null;
                Assert.That(editor.deckManager.deckList, Has.Count.EqualTo(49));
                Assert.That(editor.deckProgressFill.rectTransform.anchorMax.x, Is.EqualTo(.98f).Within(.001f));
                editor.deckContentParent.GetComponentsInChildren<UADeckEntryUI>()[0].increaseButton.onClick.Invoke();
                yield return null;
                Assert.That(editor.deckManager.deckList, Has.Count.EqualTo(50));
                editor.deckNameInput.text = "Renamed runtime deck";
                editor.saveDeckButton.onClick.Invoke();
                yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("UA My Decks"));
                Assert.That(UADeckFileStore.GetAllDeckNames(), Is.EqualTo(new[] { "Renamed runtime deck" }));
                collection = UnityEngine.Object.FindFirstObjectByType<UAMyDecksUI>();
                collection.createButton.onClick.Invoke();
                yield return null;
                editor = UnityEngine.Object.FindFirstObjectByType<UADeckBuilderUI>();
                Assert.That(editor.deckManager.deckList, Is.Empty);
                Assert.That(editor.deckNameInput.text, Is.EqualTo("Untitled deck"));
                Assert.That(editor.useCoverButton.interactable, Is.False);
                editor.ReturnToMyDecks();
                yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("UA My Decks"));
            }
            finally
            {
                folderOverride.SetValue(null, previousFolder);
                foreach (string path in Directory.GetFiles(folder)) File.Delete(path);
                Directory.Delete(folder);
            }
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator CloseRuntimeScene()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
