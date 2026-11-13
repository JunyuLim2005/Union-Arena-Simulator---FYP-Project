using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UASettingsSceneBuilderTests
    {
        private static readonly string[] SceneReferences =
        {
            "bgmSlider", "bgmValueText", "sfxSlider", "sfxValueText",
            "testSfxButton", "displayModeDropdown", "resolutionDropdown",
            "cardLanguageDropdown",
            "backButton", "applyButton", "errorText", "confirmationOverlay",
            "countdownText", "keepButton", "revertButton", "bgmSource", "sfxSource"
        };

        [Test]
        public void DropdownOptionsUseReadableDarkPaletteInEveryState()
        {
            FYP.UA.Editor.UASettingsSceneBuilder.Build();
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (TMP_Dropdown dropdown in All<TMP_Dropdown>(roots))
            {
                Toggle item = dropdown.template.GetComponentInChildren<Toggle>(true);
                Assert.That(item.targetGraphic.color, Is.EqualTo(UAModernTheme.Raised), dropdown.name);
                Assert.That(item.transition, Is.EqualTo(Selectable.Transition.ColorTint));
                ColorBlock colors = item.colors;
                Assert.That(colors.normalColor, Is.EqualTo(Color.white));
                Assert.That(colors.highlightedColor, Is.EqualTo(new Color(1.15f, 1.2f, 1.2f, 1f)));
                Assert.That(colors.selectedColor, Is.EqualTo(colors.highlightedColor));
                Assert.That(colors.pressedColor, Is.EqualTo(new Color(.75f, .85f, .85f, 1f)));
                Assert.That(colors.disabledColor, Is.EqualTo(new Color(.65f, .7f, .75f, .45f)));
                Assert.That(colors.colorMultiplier, Is.EqualTo(1));
                foreach (TMP_Text text in dropdown.GetComponentsInChildren<TMP_Text>(true))
                    Assert.That(text.color, Is.EqualTo(UAModernTheme.PrimaryText), text.name);
            }
        }

        [TestCase("renamed-back")]
        [TestCase("duplicates-and-stale")]
        [TestCase("reordered-canonical")]
        [TestCase("inactive-authored-objects")]
        [TestCase("removed-listener")]
        [TestCase("disabled-listener")]
        public void RebuildReconcilesSavedOwnedHierarchy(string mutation)
        {
            FYP.UA.Editor.UASettingsSceneBuilder.Build();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            byte[] original = File.ReadAllBytes(CardContentBuildSceneOrder.SettingsScenePath);
            GameObject[] roots = scene.GetRootGameObjects();
            Transform canvas = roots.Single(root => root.name == "Canvas").transform;
            Transform card = canvas.Find("Background/Settings card");
            string[] canonicalPaths = All<Transform>(roots).Select(Path).OrderBy(path => path).ToArray();
            GlobalObjectId titleId = GlobalObjectId.GetGlobalObjectIdSlow(card.Find("Title"));
            try
            {
                if (mutation == "renamed-back")
                    card.Find("Back").name = "Obsolete Back";
                else if (mutation == "reordered-canonical")
                {
                    string[] reordered = { "BGM volume label", "BGM slider", "Audio title", "Title" };
                    for (int index = 0; index < reordered.Length; index++)
                        card.Find(reordered[index]).SetSiblingIndex(index);
                    CollectionAssert.AreEqual(reordered, Children(card).Take(4));
                }
                else if (mutation == "inactive-authored-objects")
                {
                    canvas.gameObject.SetActive(false);
                    roots.Single(root => root.name == "EventSystem").SetActive(false);
                    card.gameObject.SetActive(false);
                    card.Find("Title").gameObject.SetActive(false);
                    card.Find("Back").gameObject.SetActive(false);
                    canvas.Find("Display confirmation overlay").gameObject.SetActive(true);
                    canvas.Find("Display confirmation overlay/Modal").gameObject.SetActive(false);
                    foreach (TMP_Dropdown dropdown in All<TMP_Dropdown>(roots))
                        dropdown.template.gameObject.SetActive(true);
                }
                else if (mutation == "removed-listener")
                    UnityEngine.Object.DestroyImmediate(canvas.GetComponent<AudioListener>());
                else if (mutation == "disabled-listener")
                {
                    AudioListener listener = canvas.GetComponent<AudioListener>();
                    if (listener == null)
                        listener = canvas.gameObject.AddComponent<AudioListener>();
                    listener.enabled = false;
                }
                else
                {
                    UnityEngine.Object.Instantiate(card.Find("Apply").gameObject, card).name = "Apply";
                    UnityEngine.Object.Instantiate(canvas.gameObject).name = "Canvas";
                    new GameObject("Unexpected root");
                    new GameObject("Unexpected child").transform.SetParent(card, false);
                    new GameObject("Unexpected nested child").transform.SetParent(card.Find("Title"), false);
                }
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
                FYP.UA.Editor.UASettingsSceneBuilder.BuildTwiceAndValidate();
                roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
                CollectionAssert.AreEqual(new[] { "Canvas", "EventSystem" }, roots.Select(root => root.name));
                canvas = roots.Single(root => root.name == "Canvas").transform;
                CollectionAssert.AreEqual(new[] { "Background", "Modern Header", "Display confirmation overlay" }, Children(canvas));
                CollectionAssert.AreEqual(new[] { "Settings card" }, Children(canvas.Find("Background")));
                CollectionAssert.AreEqual(new[]
                {
                    "Title", "Audio title", "BGM volume label", "BGM slider", "BGM value",
                    "SFX volume label", "SFX slider", "SFX value", "Test SFX", "Display title",
                    "Display mode label", "Display mode dropdown", "Resolution label", "Resolution dropdown",
                    "Card language label", "Card language dropdown",
                    "Error", "Back", "Apply"
                }, Children(canvas.Find("Background/Settings card")));
                CollectionAssert.AreEqual(new[] { "Modal" }, Children(canvas.Find("Display confirmation overlay")));
                CollectionAssert.AreEqual(new[] { "Title", "Countdown", "Keep changes", "Revert" },
                    Children(canvas.Find("Display confirmation overlay/Modal")));
                CollectionAssert.AreEqual(canonicalPaths, All<Transform>(roots).Select(Path).OrderBy(path => path));
                CollectionAssert.AreEquivalent(new[] { "Test SFX", "Back", "Apply", "Keep changes", "Revert" },
                    All<Button>(roots).Select(button => button.name));
                Transform rebuiltTitle = roots.Single(root => root.name == "Canvas").transform.Find("Background/Settings card/Title");
                Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(rebuiltTitle), Is.EqualTo(titleId),
                    "Unchanged canonical objects must preserve their saved IDs.");
                AssertCanonicalActiveStates(roots);
                if (mutation is "removed-listener" or "disabled-listener")
                {
                    Assert.That(All<AudioListener>(roots), Has.Length.EqualTo(1));
                    Assert.That(All<AudioListener>(roots).Single().enabled, Is.True);
                    Assert.That(All<AudioListener>(roots).Single().gameObject.activeInHierarchy, Is.True);
                }
                if (mutation is "reordered-canonical" or "inactive-authored-objects" or "disabled-listener")
                    CollectionAssert.AreEqual(original, File.ReadAllBytes(CardContentBuildSceneOrder.SettingsScenePath),
                        "Restoring canonical state must preserve all saved IDs and original scene bytes.");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                AssetDatabase.ReleaseCachedFileHandles();
                string restorePath = CardContentBuildSceneOrder.SettingsScenePath + ".restore";
                File.WriteAllBytes(restorePath, original);
                File.Replace(restorePath, CardContentBuildSceneOrder.SettingsScenePath, null);
                AssetDatabase.ImportAsset(CardContentBuildSceneOrder.SettingsScenePath);
            }
        }

        [Test]
        public void RepeatedBuildProducesCompleteSettingsScene()
        {
            FYP.UA.Editor.UASettingsSceneBuilder.BuildTwiceAndValidate();
            var scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.SettingsScenePath);
            GameObject[] roots = scene.GetRootGameObjects();
            Assert.That(All<Canvas>(roots), Has.Length.EqualTo(1));
            Assert.That(All<EventSystem>(roots), Has.Length.EqualTo(1));
            Assert.That(All<UASettingsUI>(roots), Has.Length.EqualTo(1));
            Assert.That(All<Slider>(roots), Has.Length.EqualTo(2));
            Assert.That(All<TMP_Dropdown>(roots), Has.Length.EqualTo(3));
            Assert.That(All<AudioSource>(roots), Has.Length.EqualTo(2));
            Assert.That(All<AudioListener>(roots), Has.Length.EqualTo(1));
            AudioListener listener = All<AudioListener>(roots).Single();
            Assert.That(listener.enabled, Is.True);
            Assert.That(listener.gameObject.activeInHierarchy, Is.True);
            Assert.That(listener.gameObject.name, Is.EqualTo("Canvas"));
            Assert.That(listener.gameObject.scene, Is.EqualTo(scene));
            Assert.That(All<Camera>(roots), Is.Empty);
            AssertCanonicalActiveStates(roots);
            CollectionAssert.AreEquivalent(new[] { "Test SFX", "Back", "Apply", "Keep changes", "Revert" },
                All<Button>(roots).Select(button => button.name));
            var state = new SerializedObject(All<UASettingsUI>(roots).Single());
            foreach (string field in SceneReferences)
            {
                UnityEngine.Object reference = state.FindProperty(field).objectReferenceValue;
                Assert.That(reference, Is.Not.Null, field);
                GameObject target = reference is GameObject go ? go : ((Component)reference).gameObject;
                Assert.That(target.scene, Is.EqualTo(scene), field);
            }
            var overlay = (GameObject)state.FindProperty("confirmationOverlay").objectReferenceValue;
            Assert.That(overlay.activeSelf, Is.False);
            Assert.That(overlay.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(overlay.transform.GetSiblingIndex(), Is.EqualTo(overlay.transform.parent.childCount - 1));
            Assert.That(All<CanvasScaler>(roots).Single().referenceResolution, Is.EqualTo(new Vector2(1920, 1080)));
            Assert.That(((Button)state.FindProperty("applyButton").objectReferenceValue).interactable, Is.False);
            CollectionAssert.IsSubsetOf(new[]
            {
                "Settings", "Audio", "BGM volume", "25%", "SFX volume", "80%", "Test SFX", "Display",
                "Display mode", "Resolution", "Back", "Apply", "Keep display changes?",
                "Reverting in 10 seconds.", "Keep changes", "Revert"
            }, All<Text>(roots).Select(text => text.text).Concat(All<TMP_Text>(roots).Select(text => text.text)).ToArray());
            var mode = (TMP_Dropdown)state.FindProperty("displayModeDropdown").objectReferenceValue;
            var resolution = (TMP_Dropdown)state.FindProperty("resolutionDropdown").objectReferenceValue;
            var language = (TMP_Dropdown)state.FindProperty("cardLanguageDropdown").objectReferenceValue;
            CollectionAssert.AreEqual(new[] { "Japanese", "English" }, language.options.Select(option => option.text));
            CollectionAssert.AreEqual(new[] { "Windowed", "Borderless" }, mode.options.Select(option => option.text));
            CollectionAssert.AreEqual(new[] { "1280 × 720", "1600 × 900", "1920 × 1080" }, resolution.options.Select(option => option.text));
            Assert.That(mode.value, Is.EqualTo(1));
            Assert.That(resolution.value, Is.EqualTo(2));
            Assert.That(AssetDatabase.GetAssetPath(state.FindProperty("battleMusic").objectReferenceValue),
                Is.EqualTo("Assets/Audio/UA/Battle/Slow Stride Loop.ogg"));
            Assert.That(AssetDatabase.GetAssetPath(state.FindProperty("testSfx").objectReferenceValue),
                Is.EqualTo("Assets/Audio/UA/SFX/draw.wav"));
            foreach (string field in new[] { "bgmSlider", "sfxSlider" })
            {
                var slider = (Slider)state.FindProperty(field).objectReferenceValue;
                Assert.That(slider.minValue, Is.Zero);
                Assert.That(slider.maxValue, Is.EqualTo(1));
                Assert.That(slider.wholeNumbers, Is.False);
                Assert.That(slider.value, Is.EqualTo(field == "bgmSlider" ? 0.25f : 0.8f));
            }
            var bgm = (AudioSource)state.FindProperty("bgmSource").objectReferenceValue;
            var sfx = (AudioSource)state.FindProperty("sfxSource").objectReferenceValue;
            Assert.That(bgm.loop, Is.True);
            Assert.That(sfx.loop, Is.False);
            foreach (AudioSource source in new[] { bgm, sfx })
            {
                Assert.That(source.playOnAwake, Is.False);
                Assert.That(source.spatialBlend, Is.Zero);
            }
        }

        [TestCase("active")]
        [TestCase("raycast")]
        [TestCase("order")]
        [TestCase("reference")]
        [TestCase("slider")]
        [TestCase("dropdown")]
        [TestCase("audio")]
        [TestCase("extra-button")]
        [TestCase("renamed-button")]
        [TestCase("listener-missing")]
        [TestCase("listener-disabled")]
        [TestCase("listener-inactive")]
        [TestCase("listener-extra")]
        public void ProductionVerifierRejectsBrokenSettingsContract(string defect)
        {
            FYP.UA.Editor.UASettingsSceneBuilder.Build();
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            var ui = All<UASettingsUI>(roots).Single();
            var state = new SerializedObject(ui);
            var overlay = (GameObject)state.FindProperty("confirmationOverlay").objectReferenceValue;
            AudioListener listener = null;
            if (defect.StartsWith("listener", StringComparison.Ordinal))
            {
                listener = ui.GetComponent<AudioListener>();
                if (listener == null)
                    listener = ui.gameObject.AddComponent<AudioListener>();
            }
            switch (defect)
            {
                case "active": overlay.SetActive(true); break;
                case "raycast": overlay.GetComponent<Image>().raycastTarget = false; break;
                case "order": overlay.transform.SetAsFirstSibling(); break;
                case "reference": state.FindProperty("backButton").objectReferenceValue = null; state.ApplyModifiedPropertiesWithoutUndo(); break;
                case "slider": UnityEngine.Object.DestroyImmediate(All<Slider>(roots)[0]); break;
                case "dropdown": UnityEngine.Object.DestroyImmediate(All<TMP_Dropdown>(roots)[0]); break;
                case "audio": UnityEngine.Object.DestroyImmediate(All<AudioSource>(roots)[0]); break;
                case "extra-button": new GameObject("Unexpected button", typeof(RectTransform), typeof(Button)).transform.SetParent(ui.transform.Find("Background/Settings card"), false); break;
                case "renamed-button": All<Button>(roots).Single(button => button.name == "Back").name = "Obsolete Back"; break;
                case "listener-missing": UnityEngine.Object.DestroyImmediate(listener); break;
                case "listener-disabled": listener.enabled = false; break;
                case "listener-inactive": listener.gameObject.SetActive(false); break;
                case "listener-extra": new GameObject("Extra listener", typeof(AudioListener)).transform.SetParent(ui.transform.Find("Background/Settings card"), false); break;
            }
            var verifier = Type.GetType("FYP.UA.Editor.UANetworkBuildVerifier, Assembly-CSharp-Editor", true);
            var validate = verifier.GetMethod("ValidateSettingsRoots", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(validate, Is.Not.Null);
            var exception = Assert.Throws<TargetInvocationException>(() => validate.Invoke(null, new object[] { roots }));
            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private static T[] All<T>(GameObject[] roots) where T : Component =>
            roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static string Path(Transform item) =>
            item.parent == null ? item.name : Path(item.parent) + "/" + item.name;

        private static string[] Children(Transform parent) => parent.Cast<Transform>().Select(child => child.name).ToArray();

        private static void AssertCanonicalActiveStates(GameObject[] roots)
        {
            GameObject overlay = roots.Single(root => root.name == "Canvas").transform.Find("Display confirmation overlay").gameObject;
            GameObject[] hidden = All<TMP_Dropdown>(roots).Select(dropdown => dropdown.template.gameObject)
                .Append(overlay).ToArray();
            foreach (Transform item in All<Transform>(roots))
                Assert.That(item.gameObject.activeSelf, Is.EqualTo(!hidden.Contains(item.gameObject)), Path(item));
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }
    }
}
