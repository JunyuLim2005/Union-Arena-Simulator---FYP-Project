using System;
using System.Collections.Generic;
using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public sealed class UATutorialLessonMenu : MonoBehaviour
    {
        private readonly Dictionary<UATutorialLesson, Button> entries = new Dictionary<UATutorialLesson, Button>();
        private readonly Dictionary<UATutorialLesson, TMP_Text> badges = new Dictionary<UATutorialLesson, TMP_Text>();
        private TMP_Text selectedTitle, description, status;
        private UATutorialLesson selected = UATutorialLesson.FullBasics;
        public event Action<UATutorialLesson> LessonRequested;
        public event Action BackRequested;

        public static UATutorialLessonMenu Create(Transform host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            RectTransform root = Rect("Tutorial Lessons", host, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = UAModernTheme.Background;
            var menu = root.gameObject.AddComponent<UATutorialLessonMenu>();
            menu.Build();
            menu.Show();
            return menu;
        }

        public void Show()
        {
            gameObject.SetActive(true);
            foreach (var badge in badges)
                badge.Value.text = UATutorialProgressStore.IsComplete(badge.Key) ? "COMPLETE" : "";
            SelectLesson(selected);
        }

        public void SelectLesson(UATutorialLesson lesson)
        {
            UATutorialLessonInfo info = UATutorialLessons.Get(lesson);
            selected = lesson;
            selectedTitle.text = info.Title;
            description.text = info.Description;
            status.text = UATutorialProgressStore.IsComplete(lesson) ? "Completed • Ready to replay" : "Ready to learn";
            foreach (var entry in entries)
            {
                UAModernTheme.Button(entry.Value);
                entry.Value.GetComponent<Image>().color = entry.Key == lesson ? UAModernTheme.Border : UAModernTheme.Raised;
            }
        }

        private void Build()
        {
            Label("Title", transform, "TRAINING / LESSONS", 34, new Vector2(.035f, .88f), new Vector2(.75f, .97f));
            MakeButton("Back", transform, "Back", new Vector2(.85f, .9f), new Vector2(.965f, .96f), () => BackRequested?.Invoke());
            Label("Subtitle", transform, "Choose a lesson. Your completed lessons are saved on this device.", 20,
                new Vector2(.035f, .82f), new Vector2(.96f, .89f), UAModernTheme.SecondaryText);
            RectTransform listPanel = Rect("Lesson list", transform, new Vector2(.035f, .055f), new Vector2(.52f, .815f));
            UAModernTheme.Surface(listPanel.gameObject.AddComponent<Image>(), UAModernTheme.Panel);
            RectTransform viewport = Rect("Viewport", listPanel, Vector2.zero, Vector2.one, new Vector2(12, 10), new Vector2(-12, -10));
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 4;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = listPanel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            string previousGroup = null;
            foreach (UATutorialLessonInfo info in UATutorialLessons.All)
            {
                if (info.Group != previousGroup)
                {
                    TMP_Text group = Label("Group " + info.Group, content, info.Group.ToUpperInvariant(), 16, Vector2.zero, Vector2.one, UAModernTheme.SecondaryText);
                    group.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;
                    previousGroup = info.Group;
                }
                UATutorialLesson lesson = info.Lesson;
                Button button = MakeButton("Lesson " + lesson, content, "", Vector2.zero, Vector2.one, () => SelectLesson(lesson));
                button.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
                Label("Lesson title", button.transform, info.Title, 18, new Vector2(.025f, 0), new Vector2(.78f, 1));
                TMP_Text badge = Label("Completion", button.transform, "", 13, new Vector2(.79f, 0), new Vector2(.975f, 1), UAModernTheme.Accent);
                badge.alignment = TextAlignmentOptions.MidlineRight;
                entries.Add(lesson, button);
                badges.Add(lesson, badge);
            }
            RectTransform detail = Rect("Lesson detail", transform, new Vector2(.54f, .055f), new Vector2(.965f, .815f));
            UAModernTheme.Surface(detail.gameObject.AddComponent<Image>(), UAModernTheme.Panel);
            Label("Detail heading", detail, "SELECTED LESSON", 18, new Vector2(.06f, .85f), new Vector2(.94f, .94f), UAModernTheme.SecondaryText);
            selectedTitle = Label("Selected title", detail, "", 32, new Vector2(.06f, .65f), new Vector2(.94f, .85f));
            description = Label("Description", detail, "", 22, new Vector2(.06f, .3f), new Vector2(.94f, .64f), UAModernTheme.SecondaryText);
            description.alignment = TextAlignmentOptions.TopLeft;
            status = Label("Progress", detail, "", 18, new Vector2(.06f, .2f), new Vector2(.94f, .28f), UAModernTheme.Accent);
            Button start = MakeButton("Start Lesson", detail, "Start Lesson", new Vector2(.06f, .065f), new Vector2(.94f, .175f), () => LessonRequested?.Invoke(selected));
            UAModernTheme.Button(start, true);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private static TMP_Text Label(string name, Transform parent, string text, float size, Vector2 min, Vector2 max, Color? color = null)
        {
            var label = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            if (UAModernTheme.BodyFont != null) label.font = size >= 30 ? UAModernTheme.HeadingFont : UAModernTheme.BodyFont;
            label.fontSize = size;
            label.color = color ?? UAModernTheme.PrimaryText;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            label.enableWordWrapping = true;
            return label;
        }

        private static Button MakeButton(string name, Transform parent, string caption, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction click)
        {
            RectTransform rect = Rect(name, parent, min, max);
            Image image = rect.gameObject.AddComponent<Image>();
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (caption.Length > 0)
            {
                TMP_Text label = Label("Label", rect, caption, 22, Vector2.zero, Vector2.one);
                label.alignment = TextAlignmentOptions.Center;
            }
            UAModernTheme.Button(button);
            button.onClick.AddListener(click);
            return button;
        }
    }
}
