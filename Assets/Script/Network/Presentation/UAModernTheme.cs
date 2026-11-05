using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public static class UAModernTheme
    {
        public static readonly Color Background = new Color32(11, 16, 22, 255);
        public static readonly Color Panel = new Color32(17, 24, 32, 255);
        public static readonly Color Raised = new Color32(23, 33, 43, 255);
        public static readonly Color Border = new Color32(37, 49, 59, 255);
        public static readonly Color Accent = new Color32(140, 230, 219, 255);
        public static readonly Color PrimaryText = new Color32(237, 241, 241, 255);
        public static readonly Color SecondaryText = new Color32(136, 150, 159, 255);
        public static readonly Color Ink = new Color32(12, 35, 37, 255);
        public static readonly Color Danger = new Color32(238, 120, 126, 255);
        public static readonly Color Shade = new Color32(3, 11, 20, 190);

        private static readonly HashSet<string> PrimaryButtons = new HashSet<string>(StringComparer.Ordinal)
        {
            "Online Battle Button", "Create room", "Host", "Ready", "Apply",
            "Keep changes", "Save Button", "ConfirmButton", "Confirm Button",
            "Yes Button", "Continue", "Play Again", "AP Draw Button",
            "Switch Phase Button", "Expand Button"
        };

        private static readonly HashSet<string> SurfaceNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Identity", "Actions", "Settings card", "Lobby panel", "Browsing panel",
            "Waiting panel", "Room row template", "Modal", "MainFrame", "Panel",
            "Coach card", "Tutorial panel", "Collapsed Status Bar", "CardDetailPanel",
            "Left_Detail_Panel", "Modern Header", "Modern Filters", "Modern Deck",
            "Modern Library", "Modern Host", "Modern Join"
        };

        private static Font legacyFont;
        private static Font headingLegacyFont;
        private static TMP_FontAsset bodyFont;
        private static TMP_FontAsset headingFont;
        private static Sprite rounded;

        public static Font LegacyFont => legacyFont != null ? legacyFont :
            legacyFont = Resources.Load<Font>("UA-UI/Barlow-Regular");
        public static Font HeadingLegacyFont => headingLegacyFont != null ? headingLegacyFont :
            headingLegacyFont = Resources.Load<Font>("UA-UI/BarlowCondensed-Bold");
        public static TMP_FontAsset BodyFont => bodyFont != null ? bodyFont :
            bodyFont = Resources.Load<TMP_FontAsset>("UA-UI/Barlow-Regular SDF");
        public static TMP_FontAsset HeadingFont => headingFont != null ? headingFont :
            headingFont = Resources.Load<TMP_FontAsset>("UA-UI/BarlowCondensed-Bold SDF");
        public static Sprite Rounded => rounded != null ? rounded :
            rounded = Resources.Load<Sprite>("UA-UI/Modern-Rounded");

        public static void ApplyHierarchy(GameObject root)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                bool heading = text.fontSize >= 34 || text.name == "Title";
                Font font = heading ? HeadingLegacyFont : LegacyFont;
                if (font != null && text.GetComponentInParent<InputField>() == null) text.font = font;
                text.color = TextColor(text.name, text.color.a);
            }
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                TMP_FontAsset font = text.fontSize >= 34 || text.name == "Title" ? HeadingFont : BodyFont;
                if (font != null) text.font = font;
                text.color = TextColor(text.name, text.color.a);
            }
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "Background" && image.transform.parent?.GetComponent<Canvas>() != null)
                    image.color = Background;
                else if (SurfaceNames.Contains(image.name))
                    Surface(image, image.name == "Collapsed Status Bar" ? Raised : Panel);
                else if (image.name == "BackgroundBlocker")
                    image.color = Shade;
            }
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                Button(button, PrimaryButtons.Contains(button.name));
            foreach (InputField input in root.GetComponentsInChildren<InputField>(true))
                Control(input);
            foreach (TMP_InputField input in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                Control(input);
                input.caretColor = Accent;
                input.selectionColor = new Color(Accent.r, Accent.g, Accent.b, .25f);
            }
            foreach (TMP_Dropdown dropdown in root.GetComponentsInChildren<TMP_Dropdown>(true))
                Dropdown(dropdown);
            foreach (Toggle toggle in root.GetComponentsInChildren<Toggle>(true))
            {
                Control(toggle);
                if (toggle.graphic != null) toggle.graphic.color = Accent;
            }
            foreach (Scrollbar scrollbar in root.GetComponentsInChildren<Scrollbar>(true))
            {
                if (scrollbar.TryGetComponent(out Image track)) track.color = Panel;
                if (scrollbar.targetGraphic != null) scrollbar.targetGraphic.color = new Color32(63, 88, 101, 255);
                scrollbar.colors = TintColors();
            }
            foreach (Slider slider in root.GetComponentsInChildren<Slider>(true))
            {
                if (slider.fillRect != null && slider.fillRect.TryGetComponent(out Image fill)) fill.color = Accent;
                if (slider.handleRect != null && slider.handleRect.TryGetComponent(out Image handle)) handle.color = PrimaryText;
                Transform track = slider.transform.Find("Background");
                if (track != null && track.TryGetComponent(out Image trackImage)) trackImage.color = Border;
            }
            foreach (ScrollRect scroll in root.GetComponentsInChildren<ScrollRect>(true))
                if (scroll.TryGetComponent(out Image background)) Surface(background, Panel);
        }

        public static void Surface(Image image, Color color)
        {
            image.color = color;
            if (Rounded != null && image.GetComponent<Mask>() == null)
            {
                image.sprite = Rounded;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
            }
            Outline outline = image.GetComponent<Outline>();
            if (outline == null) outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = Border;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;
        }

        public static void Button(Button button, bool primary = false)
        {
            if (button.transition == Selectable.Transition.None) return;
            bool danger = button.name.IndexOf("Delete", StringComparison.OrdinalIgnoreCase) >= 0 ||
                button.name == "Exit" || button.name == "Leave room";
            Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
            if (image != null) Surface(image, primary ? Accent : Raised);
            button.transition = Selectable.Transition.ColorTint;
            button.colors = TintColors();
            Color foreground = primary ? Ink : danger ? Danger : PrimaryText;
            foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true))
            {
                if (BodyFont != null) text.font = BodyFont;
                text.color = foreground;
            }
            foreach (Text text in button.GetComponentsInChildren<Text>(true))
            {
                if (LegacyFont != null) text.font = LegacyFont;
                text.color = foreground;
            }
        }

        private static void Control(Selectable control)
        {
            if (control.targetGraphic is Image image) Surface(image, Raised);
            control.transition = Selectable.Transition.ColorTint;
            control.colors = TintColors();
        }

        private static void Dropdown(TMP_Dropdown dropdown)
        {
            Control(dropdown);
            if (dropdown.template != null && dropdown.template.TryGetComponent(out Image template))
                Surface(template, Panel);
            foreach (TMP_Text text in dropdown.GetComponentsInChildren<TMP_Text>(true))
                text.color = PrimaryText;
            Transform arrow = dropdown.transform.Find("Arrow");
            if (arrow != null && arrow.TryGetComponent(out Image graphic)) graphic.color = SecondaryText;
        }

        private static ColorBlock TintColors() => new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color(1.15f, 1.2f, 1.2f, 1f),
            selectedColor = new Color(1.15f, 1.2f, 1.2f, 1f),
            pressedColor = new Color(.75f, .85f, .85f, 1f),
            disabledColor = new Color(.65f, .7f, .75f, .45f),
            colorMultiplier = 1f,
            fadeDuration = .12f
        };

        private static Color TextColor(string name, float alpha)
        {
            Color color = name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ? Danger :
                name == "Placeholder" || name == "Subtitle" || name == "Hint" ? SecondaryText : PrimaryText;
            color.a = alpha;
            return color;
        }
    }
}
