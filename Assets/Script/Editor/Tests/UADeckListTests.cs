using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UADeckListTests
    {
        private const string Character = "UA99BT/EVA-1-001C";
        private const string Event = "UA99BT/EVA-1-002C";
        private GameObject root;
        private UACardDatabase previousDatabase;
        private UADeckBuilderUI ui;

        [SetUp]
        public void SetUp()
        {
            previousDatabase = UACardDatabase.Instance;
            root = new GameObject("Deck list test", typeof(RectTransform), typeof(Canvas));
            GameObject dataRoot = Child(root.transform, "Data");
            dataRoot.SetActive(false);
            UACardDatabase database = dataRoot.AddComponent<UACardDatabase>();
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { database });
            database.Templates[Character] = new UACardTemplate { CardId = Character, Name = "Character", Series = "EVA", CardType = "キャラクター" };
            database.Templates[Event] = new UACardTemplate { CardId = Event, Name = "Event", Series = "EVA", CardType = "イベント" };
            ui = root.AddComponent<UADeckBuilderUI>();
            ui.deckManager = dataRoot.AddComponent<UADeckManager>();
            ui.deckContentParent = Child(root.transform, "Content").transform;
            ui.deckCountText = Label(root.transform, "Count");
            SetOptional(ui, "deckCompletionText", Label(root.transform, "Completion"));
            SetOptional(ui, "deckBreakdownText", Label(root.transform, "Breakdown"));
            SetOptional(ui, "deckEmptyText", Label(root.transform, "Empty"));
            SetOptional(ui, "deckProgressFill", Child(root.transform, "Progress").AddComponent<Image>());
            ui.deckCardPrefab = Child(root.transform, "Template");
            UADeckEntryUI entry = ui.deckCardPrefab.AddComponent<UADeckEntryUI>();
            entry.cardNameText = Label(entry.transform, "Name");
            entry.cardCountText = Label(entry.transform, "Copies");
            SetOptional(entry, "cardNumberText", Label(entry.transform, "Card number"));
            SetOptional(entry, "increaseButton", Child(entry.transform, "Plus").AddComponent<Button>());
            SetOptional(entry, "decreaseButton", Child(entry.transform, "Minus").AddComponent<Button>());
            ui.deckCardPrefab.SetActive(false);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { previousDatabase });
        }

        [Test]
        public void DuplicateCopiesShareOneRowAndPlusMinusChangeOneCopy()
        {
            ui.deckManager.deckList.AddRange(new[] { Character, Character, Event });
            Refresh();
            Assert.That(Rows(), Has.Length.EqualTo(2), "Copies should be represented by a row quantity.");
            UADeckEntryUI row = Rows().Single(entry => Get<TMP_Text>(entry, "cardNumberText").text == "EVA-1-001C");
            Assert.That(row.cardCountText.text, Is.EqualTo("2"));
            Get<Button>(row, "increaseButton").onClick.Invoke();
            Assert.That(ui.deckManager.deckList.Count(id => id == Character), Is.EqualTo(3));
            row = Rows().Single(entry => Get<TMP_Text>(entry, "cardNumberText").text == "EVA-1-001C");
            Get<Button>(row, "decreaseButton").onClick.Invoke();
            Assert.That(ui.deckManager.deckList.Count(id => id == Character), Is.EqualTo(2));
            Assert.That(ui.deckCountText.text, Is.EqualTo("3 / 50"));
        }

        [Test]
        public void HeaderAndFooterTrackProgressAndCardTypes()
        {
            ui.deckManager.deckList.AddRange(new[] { Character, Character, Event });
            Refresh();
            Assert.That(Get<TMP_Text>(ui, "deckBreakdownText").text, Does.Contain("2 Characters").And.Contain("1 Events"));
            Assert.That(Get<TMP_Text>(ui, "deckCompletionText").text, Does.Contain("47"));
            Assert.That(Get<Image>(ui, "deckProgressFill").rectTransform.anchorMax.x, Is.EqualTo(.06f).Within(.001f));
            Assert.That(Get<TMP_Text>(ui, "deckEmptyText").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void RemovingTheLastCopyShowsTheEmptyState()
        {
            ui.deckManager.deckList.Add(Character);
            Refresh();
            Get<Button>(Rows().Single(), "decreaseButton").onClick.Invoke();
            Assert.That(Rows(), Is.Empty);
            Assert.That(Get<TMP_Text>(ui, "deckEmptyText").gameObject.activeSelf, Is.True);
            Assert.That(ui.deckCountText.text, Is.EqualTo("0 / 50"));
        }

        [Test]
        public void IncreasingTheFifthCopyUsesTheExistingErrorPopup()
        {
            ui.deckManager.deckList.AddRange(Enumerable.Repeat(Character, 4));
            Refresh();
            Get<Button>(Rows().First(), "increaseButton").onClick.Invoke();
            Assert.That(ui.deckManager.deckList, Has.Count.EqualTo(4));
            Assert.That(ui.GetComponentInChildren<UAYesNoConfirmationDialog>(true).gameObject.activeSelf, Is.True);
        }

        private UADeckEntryUI[] Rows() => ui.deckContentParent.GetComponentsInChildren<UADeckEntryUI>(true);
        private void Refresh() => typeof(UADeckBuilderUI).GetMethod("RefreshDeckUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
        private static T Get<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name);
            Assert.That(field, Is.Not.Null, "Missing deck-list binding " + name);
            return (T)field.GetValue(target);
        }
        private static void SetOptional(object target, string name, object value) => target.GetType().GetField(name)?.SetValue(target, value);
        private static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }
        private static TextMeshProUGUI Label(Transform parent, string name) => Child(parent, name).AddComponent<TextMeshProUGUI>();
    }
}
