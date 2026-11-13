using System;
using System.Linq;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Editor
{
    public static class UABattleStyleBuilder
    {
        [MenuItem("FYP/UA/Apply Web Battle Blueprint")]
        public static void ApplyBattleOnly()
        {
            var start = new System.Diagnostics.ProcessStartInfo("git", "branch --show-current") {
                WorkingDirectory = System.IO.Directory.GetParent(Application.dataPath).FullName,
                RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                string branch = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                if (branch != "new-ui") throw new InvalidOperationException("Battle blueprint authoring requires the new-ui branch.");
            }
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("UA_WEB_BATTLE_SAVED");
        }

        public static void Apply(Scene scene)
        {
            Canvas canvas = All<Canvas>(scene).First(item => item.isRootCanvas);
            UABattlePresenter presenter = All<UABattlePresenter>(scene).Single();
            var state = new SerializedObject(presenter);
            state.FindProperty("showPublicZonePreviews").boolValue = false;
            state.ApplyModifiedPropertiesWithoutUndo();
            foreach (Camera camera in All<Camera>(scene)) camera.clearFlags = CameraClearFlags.SolidColor;
            UABattleHud hud = presenter.GetComponent<UABattleHud>() ?? presenter.gameObject.AddComponent<UABattleHud>();
            RectTransform oldLayout = Find(scene, "Root_Horizontal_Layout");
            foreach (LayoutGroup layout in oldLayout.GetComponents<LayoutGroup>()) layout.enabled = false;
            Full(oldLayout);
            Full(Find(scene, "Right_Battle_Field"));
            RectTransform board = Panel(canvas.transform, "Modern Battle Board", new Vector2(-36, -20), new Vector2(1160, 890));
            RectTransform opponent = Panel(canvas.transform, "Modern Opponent Summary", new Vector2(-780, 255), new Vector2(280, 300));
            RectTransform local = Panel(canvas.transform, "Modern Player Summary", new Vector2(-780, -65), new Vector2(280, 300));
            Label(opponent, "Modern Player Title", "Opponent", new Vector2(0, 110), new Vector2(240, 36), 27, new Color32(218, 159, 183, 255));
            Label(local, "Modern Player Title", "You", new Vector2(0, 110), new Vector2(240, 36), 27, UAModernTheme.Accent);
            hud.opponentLife = Label(opponent, "Modern Life", "Life  —", new Vector2(0, 70), new Vector2(240, 28), 19);
            hud.localLife = Label(local, "Modern Life", "Life  —", new Vector2(0, 70), new Vector2(240, 28), 19);
            hud.opponentSummary = Label(opponent, "Modern Counts", "Hand  —  /  deck  —", new Vector2(0, -18), new Vector2(240, 30), 19);
            hud.localSummary = Label(local, "Modern Counts", "Hand  —  /  deck  —", new Vector2(0, -18), new Vector2(240, 30), 19);
            Life(Ref(state, "opponentLife"), opponent);
            Life(Ref(state, "playerLife"), local);
            Row(Ref(state, "opponentEnergyLine"), board, 280, "Opponent energy line");
            Row(Ref(state, "opponentFrontLine"), board, 105, "Opponent front line");
            Row(Ref(state, "playerFrontLine"), board, -70, "Your front line");
            Row(Ref(state, "playerEnergyLine"), board, -245, "Your energy line");
            Label(board, "Modern Opponent Header", "Opponent's field", new Vector2(0, 385), new Vector2(1090, 35), 21);
            Label(board, "Modern Divider", "UNION ARENA     /     BATTLE FIELD", new Vector2(0, 17), new Vector2(1070, 20), 17, UAModernTheme.Accent).alignment = TextAlignmentOptions.Center;
            hud.handText = Label(board, "Modern Hand Title", "Your hand", new Vector2(0, -314), new Vector2(1060, 24), 18);
            Move(Ref(state, "playerHand"), board, new Vector2(0, -385), new Vector2(1325, 140));
            Ref(state, "playerHand").localScale = new Vector3(.8f, .8f, 1);
            ConfigureHand(Ref(state, "playerHand"));
            hud.handRoot = Ref(state, "playerHand");
            RectTransform opponentHand = Ref(state, "opponentHand");
            Move(opponentHand, board, new Vector2(0, 380), new Vector2(900, 140));
            CanvasGroup concealed = Get<CanvasGroup>(opponentHand.gameObject);
            concealed.alpha = 0;
            concealed.blocksRaycasts = concealed.interactable = false;

            PublicZones(state, "localZonePanelProvider", local, board, -220);
            PublicZones(state, "opponentZonePanelProvider", opponent, board, 270);
            Status(state, "opponentActionPointsText", opponent, new Vector2(-62, -53), new Vector2(116, 26), 17);
            Status(state, "localActionPointsText", local, new Vector2(-62, -53), new Vector2(116, 26), 17);
            Status(state, "localEnergyText", local, new Vector2(62, -53), new Vector2(116, 26), 17);
            hud.opponentEnergy = Label(opponent, "Modern Opponent Energy", "Energy: 0", new Vector2(62, -53), new Vector2(116, 26), 17);
            SetStatusText(state, "localActionPointsText", "AP 0/0");
            SetStatusText(state, "opponentActionPointsText", "AP 0/0");
            SetStatusText(state, "localEnergyText", "Energy: 0");

            RectTransform phases = Panel(canvas.transform, "Modern Phases", new Vector2(-780, -350), new Vector2(280, 230));
            Label(phases, "Modern Phase Title", "Turn phases", new Vector2(0, 89), new Vector2(240, 28), 21);
            hud.phaseSurfaces = new Image[6];
            hud.phaseLabels = new TMP_Text[6];
            string[] phaseNames = { "Start", "Draw", "Move", "Main", "Battle", "End" };
            for (int index = 0; index < phaseNames.Length; index++)
            {
                RectTransform phase = Panel(phases, "Modern Phase " + index, new Vector2(0, 52 - index * 27), new Vector2(242, 25));
                hud.phaseSurfaces[index] = phase.GetComponent<Image>();
                hud.phaseLabels[index] = Label(phase, "Label", $"0{index + 1}    {phaseNames[index]}", Vector2.zero, new Vector2(220, 25), 18, UAModernTheme.SecondaryText);
            }

            RectTransform detail = Find(scene, "Left_Detail_Panel");
            Move(detail, canvas.transform, new Vector2(744, 45), new Vector2(352, 720));
            foreach (LayoutGroup layout in detail.GetComponents<LayoutGroup>()) layout.enabled = false;
            Label(detail, "Modern Details Title", "Card details", new Vector2(0, 326), new Vector2(308, 40), 27);
            UABattleDetailPanel info = All<UABattleDetailPanel>(scene).Single();
            Place(info.bigCardImage.rectTransform, new Vector2(0, 128), new Vector2(220, 308));
            info.bigCardImage.preserveAspect = true;
            ScrollRect description = detail.GetComponentInChildren<ScrollRect>(true);
            Place((RectTransform)description.transform, new Vector2(0, -195), new Vector2(308, 270));
            foreach (TMP_Text text in description.GetComponentsInChildren<TMP_Text>(true))
            {
                text.fontSize = 19;
                text.font = UAModernTheme.BodyFont;
                text.enableAutoSizing = false;
                text.margin = new Vector4(6, 6, 12, 6);
            }
            VerticalLayoutGroup textLayout = description.content.GetComponent<VerticalLayoutGroup>();
            if (textLayout != null) { textLayout.childControlWidth = true; textLayout.childForceExpandWidth = true; }
            RectTransform log = Panel(canvas.transform, "Modern Battle Log", new Vector2(744, -390), new Vector2(352, 170));
            Label(log, "Modern Log Title", "Recent phases", new Vector2(0, 58), new Vector2(308, 32), 23);
            hud.logText = History(log);

            RectTransform header = Panel(canvas.transform, "Modern Battle Header", new Vector2(0, 480), new Vector2(1840, 80));
            Label(header, "Modern Brand", "UNION ARENA", new Vector2(-720, 0), new Vector2(340, 44), 32);
            Label(header, "Modern Arena Title", "THE ARENA", new Vector2(-320, 0), new Vector2(300, 44), 28);
            hud.turnText = Label(header, "Modern Turn", "Waiting for the match", new Vector2(370, 0), new Vector2(680, 42), 22, UAModernTheme.SecondaryText);
            hud.turnText.alignment = TextAlignmentOptions.Right;
            RectTransform section = Find(scene, "Phase Section");
            foreach (LayoutGroup layout in section.GetComponents<LayoutGroup>()) layout.enabled = false;
            Move(section, Find(scene, "Right_Battle_Field"), new Vector2(-36, -490), new Vector2(1160, 50));
            Move(Find(scene, "CurrentPhaseText"), board, new Vector2(180, 385), new Vector2(700, 44));
            Place(Find(scene, "AP Draw Button"), new Vector2(20, 0), new Vector2(150, 44));
            Place(Find(scene, "Pass Block Button"), new Vector2(205, 0), new Vector2(185, 44));
            Place(Find(scene, "Switch Phase Button"), new Vector2(440, 0), new Vector2(230, 44));
            // CurrentPhaseText is also the presenter's matchStatusText; keep its single bound object visible.
            TMP_Text statusText = Find(scene, "CurrentPhaseText").GetComponent<TMP_Text>();
            statusText.fontSize = 17;
            statusText.margin = Vector4.zero;
            statusText.alignment = TextAlignmentOptions.Right;
            statusText.textWrappingMode = TextWrappingModes.Normal;
            statusText.overflowMode = TextOverflowModes.Ellipsis;
            foreach (Image blocker in All<Image>(scene).Where(image => image.name == "BackgroundBlocker"))
            {
                blocker.sprite = null; blocker.type = Image.Type.Simple; blocker.color = UAModernTheme.Shade;
                Button shield = blocker.GetComponent<Button>(); if (shield != null) shield.transition = Selectable.Transition.None;
                Outline outline = blocker.GetComponent<Outline>(); if (outline != null) UnityEngine.Object.DestroyImmediate(outline);
            }
            foreach (UACollapsiblePanel panel in All<UACollapsiblePanel>(scene))
            {
                StyleOperation(panel);
                panel.transform.SetAsLastSibling();
            }
            foreach (UACardSelectionModalUI viewer in All<UACardSelectionModalUI>(scene).Where(item => item.GetComponent<UACollapsiblePanel>() == null))
                StyleFrame(viewer.transform.Find("MainFrame"));
            foreach (string overlay in new[] { "Read Only Card Inspector", "Match Result Modal", "Tutorial Overlay" })
            {
                Transform top = canvas.transform.Find(overlay);
                if (top != null) top.SetAsLastSibling();
            }
        }

        public static void PopulatePreview(Scene scene)
        {
            var state = new SerializedObject(All<UABattlePresenter>(scene).Single());
            GameObject prefab = (GameObject)state.FindProperty("cardPrefab").objectReferenceValue;
            foreach (string zone in new[] { "opponentEnergyLine", "opponentFrontLine", "playerFrontLine", "playerEnergyLine" })
            {
                RectTransform row = Ref(state, zone);
                for (int index = 0; index < 3; index++)
                {
                    GameObject item = UnityEngine.Object.Instantiate(prefab, row.GetChild(index));
                    item.SetActive(true);
                    Place((RectTransform)item.transform, Vector2.zero, new Vector2(100, 140));
                    PreviewFace(item.GetComponent<UABattleCardUI>(), index);
                    if (zone == "opponentEnergyLine" && index < 2)
                        item.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    UABoardBpBadge.Ensure(row.GetChild(index)).Apply(4000, index == 2 ? 4500 : 4000);
                }
            }
            UABattleCardUI[] hand = Ref(state, "playerHand").GetComponentsInChildren<UABattleCardUI>(true);
            for (int index = 0; index < hand.Length; index++)
            {
                hand[index].gameObject.SetActive(index < 6);
                PreviewFace(hand[index], index);
            }
            UABattleHud hud = All<UABattleHud>(scene).Single();
            hud.turnText.text = "Turn 04  /  Your turn  /  Main";
            hud.localSummary.text = "Hand  6     Deck  32";
            hud.opponentSummary.text = "Hand  5     Deck  31";
            hud.localLife.text = "Life  6"; hud.opponentLife.text = "Life  5";
            hud.handText.text = "Your hand  /  6";
            foreach (var counts in new[] { ("localZonePanelProvider", 32, 2, 1), ("opponentZonePanelProvider", 31, 3, 2) })
            {
                var zone = new SerializedObject(state.FindProperty(counts.Item1).objectReferenceValue);
                ((TMP_Text)zone.FindProperty("deckCountText").objectReferenceValue).text = counts.Item2.ToString();
                ((TMP_Text)zone.FindProperty("graveyardCountText").objectReferenceValue).text = counts.Item3.ToString();
                ((TMP_Text)zone.FindProperty("removeAreaCountText").objectReferenceValue).text = counts.Item4.ToString();
            }
            foreach (var life in new[] { ("playerLife", 6), ("opponentLife", 5) })
            {
                UABattleCardUI[] cards = Ref(state, life.Item1).GetComponentsInChildren<UABattleCardUI>(true);
                for (int index = 0; index < cards.Length; index++) cards[index].gameObject.SetActive(index < life.Item2);
            }
            SetStatusText(state, "localActionPointsText", "AP 2/3");
            SetStatusText(state, "localEnergyText", "Energy: 4");
            SetStatusText(state, "opponentActionPointsText", "AP 1/3");
            hud.opponentEnergy.text = "Energy: 3";
            SetStatusText(state, "matchStatusText", "Main phase · select a card to inspect");
            hud.phaseSurfaces[3].color = new Color32(32, 52, 56, 255);
            hud.phaseLabels[3].color = UAModernTheme.Accent;
            hud.logText.text = string.Join("\n\n", Enumerable.Range(0, 12).Select(index =>
                $"{4 - index / 6:00}  Your turn · " + new[] { "Main", "Move", "Draw", "Start", "End", "Battle" }[index % 6]));
            Label(All<Canvas>(scene).First(item => item.isRootCanvas).transform, "Modern Preview Note", "Illustrative preview · sample cards and counts", new Vector2(744, -503), new Vector2(350, 40), 15, UAModernTheme.SecondaryText);
            UABattleDetailPanel detail = All<UABattleDetailPanel>(scene).Single();
            detail.bigCardImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UA-UI/Hero-079.png");
            foreach (TMP_Text effect in Find(scene, "Left_Detail_Panel").GetComponentsInChildren<ScrollRect>(true).Single().content.GetComponentsInChildren<TMP_Text>(true))
                effect.text = "<b>Evangelion Unit-01</b>\n\nEnergy  7     BP  5,000     AP  1\n\nCharacter · Evangelion\n\nHover a card to read its complete effects. Pending selections are kept while inspecting the field.";
        }

        private static void PreviewFace(UABattleCardUI card, int index)
        {
            card.cardImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UA-UI/Hero-" + new[] { "079", "080", "081" }[index % 3] + ".png");
            card.cardImage.color = Color.white;
            Transform back = card.transform.Find("CardBack"); if (back != null) back.gameObject.SetActive(false);
        }

        private static void SetStatusText(SerializedObject state, string field, string value)
        {
            var component = state.FindProperty(field).objectReferenceValue;
            if (component is TMP_Text tmp) tmp.text = value;
            if (component is Text legacy) legacy.text = value;
        }

        private static void PublicZones(SerializedObject presenter, string provider, Transform summary, Transform board, float deckY)
        {
            var zone = new SerializedObject(presenter.FindProperty(provider).objectReferenceValue);
            foreach (var item in new[] { ("graveyardButton", -91f), ("removeAreaButton", -133f) })
            {
                Button button = (Button)zone.FindProperty(item.Item1).objectReferenceValue;
                Move((RectTransform)button.transform, summary, new Vector2(0, item.Item2), new Vector2(248, 36));
                TMP_Text label = button.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "Label");
                TMP_Text count = button.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "Count");
                Place(label.rectTransform, new Vector2(-25, 0), new Vector2(180, 32));
                label.fontSize = 18; label.alignment = TextAlignmentOptions.Left;
                label.margin = Vector4.zero;
                Place(count.rectTransform, new Vector2(96, 0), new Vector2(42, 32));
                count.fontSize = 19; count.alignment = TextAlignmentOptions.Right;
                count.margin = Vector4.zero;
                RectTransform shade = Element(button.transform, "Modern Zone Shade");
                Full(shade);
                Image image = Get<Image>(shade.gameObject); image.color = new Color(0.07f, .11f, .15f, .94f); image.raycastTarget = false;
                shade.SetAsFirstSibling();
            }
            TMP_Text deckCount = (TMP_Text)zone.FindProperty("deckCountText").objectReferenceValue;
            RectTransform deck = (RectTransform)deckCount.transform.parent;
            Move(deck, board, new Vector2(486, deckY), new Vector2(60, 84));
            TMP_Text deckLabel = deck.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "Label");
            Place(deckLabel.rectTransform, new Vector2(0, 57), new Vector2(90, 28)); deckLabel.fontSize = 16;
            Place(deckCount.rectTransform, new Vector2(0, -57), new Vector2(90, 28)); deckCount.fontSize = 19;
        }

        private static void Life(RectTransform life, Transform parent)
        {
            Move(life, parent, new Vector2(0, 30), new Vector2(1080, 140));
            foreach (LayoutGroup old in life.GetComponents<LayoutGroup>())
                if (!(old is HorizontalLayoutGroup)) UnityEngine.Object.DestroyImmediate(old);
            HorizontalLayoutGroup row = Get<HorizontalLayoutGroup>(life.gameObject);
            row.padding = new RectOffset(); row.spacing = 48; row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlHeight = row.childControlWidth = true;
            row.childForceExpandHeight = row.childForceExpandWidth = false;
            life.localScale = new Vector3(.22f, .22f, 1);
        }

        private static void Row(RectTransform row, Transform board, float y, string caption)
        {
            Move(row, board, new Vector2(-20, y), new Vector2(760, 140));
            foreach (LayoutGroup layout in row.GetComponents<LayoutGroup>()) layout.enabled = false;
            for (int index = 0; index < 4; index++)
            {
                RectTransform slot = (RectTransform)row.GetChild(index);
                Place(slot, new Vector2(-270 + index * 180, 0), new Vector2(100, 140));
                UABoardBpBadge badge = UABoardBpBadge.Ensure(slot);
                RectTransform badgeRect = (RectTransform)badge.transform;
                badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(.5f, 0);
                badgeRect.pivot = new Vector2(.5f, 0);
                badgeRect.anchoredPosition = new Vector2(0, 4);
                badgeRect.sizeDelta = new Vector2(98, 26);
                UAModernTheme.Surface(badge.GetComponent<Image>(), new Color32(10, 18, 30, 250));
                badge.Apply(null, null);
                badge.GetComponentInChildren<TMP_Text>(true).font = UAModernTheme.BodyFont;
            }
            Label(board, "Modern " + caption, caption, new Vector2(-469, y), new Vector2(160, 70), 16, UAModernTheme.SecondaryText);
        }

        private static void ConfigureHand(RectTransform hand)
        {
            HorizontalLayoutGroup layout = Get<HorizontalLayoutGroup>(hand.gameObject);
            layout.padding = new RectOffset(); layout.spacing = 8; layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = layout.childForceExpandWidth = false;
        }

        private static TMP_Text History(RectTransform panel)
        {
            RectTransform root = Element(panel, "Scroll View");
            Place(root, new Vector2(0, -14), new Vector2(308, 112));
            ScrollRect scroll = Get<ScrollRect>(root.gameObject);
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 24;
            RectTransform viewport = Element(root, "Viewport");
            Full(viewport); viewport.offsetMax = new Vector2(-18, 0);
            Get<RectMask2D>(viewport.gameObject);
            Image hitArea = Get<Image>(viewport.gameObject);
            hitArea.color = Color.clear; hitArea.raycastTarget = true;
            Transform oldText = panel.Find("Modern Log Entries");
            if (oldText != null) oldText.SetParent(viewport, false);
            TMP_Text text = Label(viewport, "Modern Log Entries", "Waiting for the match.", Vector2.zero, Vector2.zero, 17, UAModernTheme.SecondaryText);
            RectTransform content = text.rectTransform;
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            text.alignment = TextAlignmentOptions.TopLeft;
            ContentSizeFitter fitter = Get<ContentSizeFitter>(content.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            RectTransform track = Element(root, "Scrollbar Vertical");
            Full(track); track.anchorMin = new Vector2(1, 0); track.anchorMax = Vector2.one;
            track.pivot = new Vector2(1, .5f); track.sizeDelta = new Vector2(10, 0);
            track.anchoredPosition = Vector2.zero;
            UAModernTheme.Surface(Get<Image>(track.gameObject), UAModernTheme.Raised);
            RectTransform handle = Element(track, "Handle"); Full(handle);
            Image handleImage = Get<Image>(handle.gameObject); UAModernTheme.Surface(handleImage, UAModernTheme.Accent);
            Scrollbar scrollbar = Get<Scrollbar>(track.gameObject);
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle; scrollbar.targetGraphic = handleImage;
            scroll.content = content; scroll.viewport = viewport; scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            UAModernTheme.ApplyHierarchy(root.gameObject);
            text.color = UAModernTheme.SecondaryText;
            handleImage.color = UAModernTheme.Accent;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1;
            return text;
        }

        private static void StyleOperation(UACollapsiblePanel panel)
        {
            Transform bar = panel.transform.Find("Collapsed Status Bar");
            if (bar != null)
            {
                var rect = (RectTransform)bar;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
                rect.pivot = new Vector2(.5f, 1);
                rect.anchoredPosition = new Vector2(-36, -104);
                TMP_Text status = bar.Find("Status")?.GetComponent<TMP_Text>();
                if (status != null) status.fontSize = 21;
            }
            Transform frame = panel.transform.Find("MainFrame");
            if (panel.GetComponent<UAMatchResultDialog>() != null && frame != null)
            {
                Place((RectTransform)frame, Vector2.zero, new Vector2(620, 390));
                Transform view = frame.Find("Collapse Button");
                if (view != null) Place((RectTransform)view, new Vector2(140, -112), new Vector2(260, 56));
                return;
            }
            StyleFrame(frame);
        }

        private static void StyleFrame(Transform frame)
        {
            if (frame != null)
            {
                // Existing modal controllers retain their content, selection and lifecycle.
                Place((RectTransform)frame, Vector2.zero, new Vector2(1100, 640));
                foreach (LayoutGroup layout in frame.GetComponents<LayoutGroup>()) layout.enabled = false;
                Transform collapse = frame.Find("Collapse Button");
                if (collapse != null) Place((RectTransform)collapse, new Vector2(445, 280), new Vector2(160, 42));
                Transform header = frame.Find("Header");
                if (header != null)
                {
                    Place((RectTransform)header, new Vector2(0, 235), new Vector2(1020, 100));
                    foreach (LayoutGroup layout in header.GetComponents<LayoutGroup>()) layout.enabled = false;
                    Transform titles = header.Find("LeftTitles");
                    if (titles != null) Place((RectTransform)titles, new Vector2(-120, 0), new Vector2(780, 100));
                    foreach (TMP_Text text in header.GetComponentsInChildren<TMP_Text>(true))
                    {
                        text.font = text.name == "TitleText" ? UAModernTheme.HeadingFont : UAModernTheme.BodyFont;
                        text.margin = Vector4.zero;
                        if (text.name == "TitleText") { Place(text.rectTransform, new Vector2(-20, 20), new Vector2(740, 42)); text.fontSize = 28; }
                        if (text.name == "DescText") { Place(text.rectTransform, new Vector2(-20, -26), new Vector2(740, 42)); text.fontSize = 18; }
                        if (text.name == "SelectedCountText") { Place(text.rectTransform, new Vector2(430, -40), new Vector2(140, 34)); text.fontSize = 20; }
                    }
                }
                Transform footer = frame.Find("Footer");
                if (footer != null) Place((RectTransform)footer, new Vector2(0, -265), new Vector2(1020, 70));
                Transform cards = frame.Find("CardGridScrollView");
                if (cards != null)
                {
                    Place((RectTransform)cards, new Vector2(0, -20), new Vector2(1020, 360));
                    ScrollRect scroll = cards.GetComponentInChildren<ScrollRect>(true);
                    Full((RectTransform)scroll.transform);
                    scroll.content.anchorMin = scroll.content.anchorMax = new Vector2(0, .5f);
                    scroll.content.pivot = new Vector2(0, .5f);
                    scroll.content.sizeDelta = new Vector2(0, 300);
                    scroll.content.anchoredPosition = Vector2.zero;
                    HorizontalLayoutGroup row = Get<HorizontalLayoutGroup>(scroll.content.gameObject);
                    row.padding = new RectOffset(12, 12, 6, 6); row.spacing = 16;
                    row.childAlignment = TextAnchor.MiddleLeft;
                    row.childControlWidth = row.childControlHeight = false;
                    row.childForceExpandWidth = row.childForceExpandHeight = false;
                    ContentSizeFitter fitter = Get<ContentSizeFitter>(scroll.content.gameObject);
                    fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                    fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                }
                Transform body = frame.Find("Body");
                if (body != null)
                {
                    Place((RectTransform)body, new Vector2(0, -30), new Vector2(1020, 310));
                    foreach (LayoutGroup layout in body.GetComponents<LayoutGroup>()) layout.enabled = false;
                    foreach (TMP_Text text in body.GetComponentsInChildren<TMP_Text>(true))
                    {
                        Full(text.rectTransform); text.margin = new Vector4(20, 20, 20, 20);
                        text.font = UAModernTheme.BodyFont;
                        text.fontSize = 24; text.textWrappingMode = TextWrappingModes.Normal;
                        text.alignment = TextAlignmentOptions.TopLeft;
                    }
                }
                Transform tabs = frame.Find("Tab Bar");
                if (tabs != null)
                {
                    Place((RectTransform)tabs, new Vector2(0, 150), new Vector2(1020, 48));
                    Transform content = tabs.Find("Content");
                    if (content != null)
                    {
                        Place((RectTransform)content, Vector2.zero, new Vector2(1020, 48));
                        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>(); if (fitter != null) fitter.enabled = false;
                    }
                }
            }
        }

        private static void Status(SerializedObject state, string property, Transform parent, Vector2 position, Vector2 size, int fontSize)
        {
            if (!(state.FindProperty(property).objectReferenceValue is Component text)) return;
            Move((RectTransform)text.transform, parent, position, size);
            if (text is TMP_Text tmp) { tmp.fontSize = fontSize; tmp.font = UAModernTheme.BodyFont; tmp.alignment = TextAlignmentOptions.Left; tmp.margin = Vector4.zero; }
            if (text is Text legacy) { legacy.fontSize = fontSize; legacy.alignment = TextAnchor.MiddleLeft; }
        }
        private static RectTransform Ref(SerializedObject state, string name) => (RectTransform)state.FindProperty(name).objectReferenceValue;
        private static System.Collections.Generic.IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        private static RectTransform Find(Scene scene, string name) => All<RectTransform>(scene).Single(item => item.name == name);
        private static T Get<T>(GameObject root) where T : Component
        {
            T component = root.GetComponent<T>();
            return component != null ? component : root.AddComponent<T>();
        }
        private static RectTransform Element(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return (RectTransform)existing;
            var item = new GameObject(name, typeof(RectTransform)); item.transform.SetParent(parent, false); return (RectTransform)item.transform;
        }
        private static RectTransform Panel(Transform parent, string name, Vector2 position, Vector2 size)
        {
            RectTransform rect = Element(parent, name); Place(rect, position, size);
            UAModernTheme.Surface(Get<Image>(rect.gameObject), UAModernTheme.Panel);
            rect.GetComponent<Image>().raycastTarget = false; rect.SetAsFirstSibling(); return rect;
        }
        private static TMP_Text Label(Transform parent, string name, string copy, Vector2 position, Vector2 size, int fontSize, Color? color = null)
        {
            RectTransform rect = Element(parent, name); Place(rect, position, size);
            TMP_Text label = Get<TextMeshProUGUI>(rect.gameObject);
            label.font = fontSize >= 27 ? UAModernTheme.HeadingFont : UAModernTheme.BodyFont;
            label.fontSize = fontSize; label.text = copy; label.color = color ?? UAModernTheme.PrimaryText;
            label.alignment = TextAlignmentOptions.Left; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.Normal; return label;
        }
        private static void Move(RectTransform rect, Transform parent, Vector2 position, Vector2 size) { rect.SetParent(parent, false); Place(rect, position, size); }
        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = position; rect.sizeDelta = size; rect.localScale = Vector3.one;
        }
        private static void Full(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one; }
    }
}
