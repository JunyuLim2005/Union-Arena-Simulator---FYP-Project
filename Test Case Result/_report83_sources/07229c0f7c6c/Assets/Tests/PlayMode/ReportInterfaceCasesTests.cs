using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Property = NUnit.Framework.PropertyAttribute;

namespace FYP.UA.Networking.Tests
{
    public sealed class ReportInterfaceCasesTests
    {
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();
        private Type overriddenDatabaseType;
        private object previousDatabase;

        [TearDown]
        public void TearDown()
        {
            foreach (Camera camera in cleanup.OfType<GameObject>().Where(item => item != null)
                .Select(item => item.GetComponent<Camera>()).Where(item => item != null))
                camera.targetTexture = null;
            foreach (UnityEngine.Object item in cleanup.AsEnumerable().Reverse())
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            cleanup.Clear();
            if (overriddenDatabaseType != null)
                overriddenDatabaseType.GetProperty("Instance").GetSetMethod(true).Invoke(null, new[] { previousDatabase });
            overriddenDatabaseType = null; previousDatabase = null;
        }

        [UnityTest, Property("ReportCaseId", "UA_FUNC_001")]
        public IEnumerator NameSearchActuallyRebuildsTheDisplayedCardListIncludingEmptyResults()
        {
            Component builder = CreateBrowser(out Component database, out Transform library);
            AddBrowserCard(database, 1, "Pilot Alpha");
            AddBrowserCard(database, 2, "Pilot Beta");
            AddBrowserCard(database, 3, "Bridge");
            TMP_InputField search = (TMP_InputField)PublicField(builder, "searchInput");
            foreach (var item in new[] { ("pilot", new[] { 1, 2 }), (" PILOT ALPHA ", new[] { 1 }), ("absent-name-927493", Array.Empty<int>()) })
            {
                search.text = item.Item1;
                builder.GetType().GetMethod("ApplyFilters").Invoke(builder, null);
                yield return null; // Flush old cards scheduled for Destroy by production ApplyFilters.
                Assert.That(DisplayedIds(library), Is.EquivalentTo(item.Item2.Select(BrowserId)));
            }
        }

        [UnityTest, Property("ReportCaseId", "UA_FUNC_002")]
        public IEnumerator CombinedFiltersActuallyDisplayOnlyMatchesAndClearRestoresCards()
        {
            Component builder = CreateBrowser(out Component database, out Transform library);
            for (int i = 1; i <= 9; i++)
            {
                object card = AddBrowserCard(database, i, i == 2 ? "Bridge" : "Pilot");
                SetPublic(card, "CardType", i == 3 ? "イベント" : "キャラクター");
                SetPublic(card, "EnergyReq", i == 4 ? "3青1" : i == 5 ? "4赤1" : "3赤1");
                SetPublic(card, "APConsumption", i == 6 ? 1 : 2);
                SetPublic(card, "TriggerEffect", i == 7 ? "-" : "[ドロー]");
                SetPublic(card, "Series", i == 8 ? "SAO" : "HUN");
                SetPublic(card, "Traits", i == 9 ? "Crew" : "Pilot");
            }
            var dropdowns = new List<TMP_Dropdown>();
            foreach (var item in new[] { ("typeDropdown", "Character"), ("colorDropdown", "Red"),
                ("energyDropdown", "3"), ("apDropdown", "2"), ("triggerDropdown", "Draw"),
                ("seriesDropdown", "HUN"), ("traitsDropdown", "Pilot") })
            {
                var child = new GameObject(item.Item1, typeof(RectTransform), typeof(TMP_Dropdown));
                child.transform.SetParent(builder.transform, false);
                TMP_Dropdown dropdown = child.GetComponent<TMP_Dropdown>();
                dropdown.AddOptions(new List<string> { "All", item.Item2 });
                dropdown.SetValueWithoutNotify(1); dropdowns.Add(dropdown);
                SetPublic(builder, item.Item1, dropdown);
            }
            foreach (var item in new[] { ("seriesTokens", "HUN"), ("traitTokens", "Pilot") })
            {
                var tokens = (List<string>)Field(builder, item.Item1);
                tokens.Clear(); tokens.Add("All"); tokens.Add(item.Item2);
            }
            TMP_InputField search = (TMP_InputField)PublicField(builder, "searchInput");
            search.text = "pilot";
            builder.GetType().GetMethod("ApplyFilters").Invoke(builder, null);
            yield return null;
            Assert.That(DisplayedIds(library), Is.EqualTo(new[] { BrowserId(1) }));
            search.text = "";
            foreach (TMP_Dropdown dropdown in dropdowns) dropdown.SetValueWithoutNotify(0);
            builder.GetType().GetMethod("ApplyFilters").Invoke(builder, null);
            yield return null;
            Assert.That(DisplayedIds(library), Is.EquivalentTo(Enumerable.Range(1, 9).Select(BrowserId)));
        }

        [UnityTest, Property("ReportCaseId", "UA_NFR_001")]
        public IEnumerator LocalButtonFeedbackIsRenderedWithinOneSecondForAtLeast95Percent()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("UA_NFR_001 requires a graphics device: -nographics cannot measure rendered UI feedback.");

            // Production dialog/buttons and animation; isolated camera prevents unrelated
            // scene animation from being mistaken for response pixels. Automatic rendering
            // is used (Camera.Render is unsupported by some scriptable render pipelines).
            var cameraRoot = Track(new GameObject("Report UI response camera", typeof(Camera)));
            Camera camera = cameraRoot.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.magenta;
            camera.cullingMask = 1 << 30;
            camera.orthographic = true;
            camera.orthographicSize = 270;
            camera.nearClipPlane = .1f; camera.farClipPlane = 100;
            RenderTexture target = Track(new RenderTexture(960, 540, 24));
            target.Create(); camera.targetTexture = target;
            Texture2D pixels = Track(new Texture2D(960, 540, TextureFormat.RGB24, false));
            var canvasRoot = Track(new GameObject("Report rendered UI", typeof(RectTransform), typeof(Canvas)));
            Canvas canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 10;
            UAYesNoConfirmationDialog dialog = UAYesNoConfirmationDialog.Create(canvas.transform, "Report confirmation");
            dialog.Show("report-response", "End phase?", "Confirm your phase choice.", "Yes", "No", null, null);
            foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 30;
            yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            Color32[] initial = ReadFrame(target, pixels);
            Assert.That(initial.Any(color => color.r != initial[0].r || color.g != initial[0].g || color.b != initial[0].b),
                Is.True, "The render target must contain actual UI pixels, not only a camera clear.");

            var measurement = new ResponseMeasurements {
                unityVersion = Application.unityVersion, operatingSystem = SystemInfo.operatingSystem,
                graphicsDevice = SystemInfo.graphicsDeviceName, width = 960, height = 540,
                method = "Stopwatch from production Button.onClick to first changed rendered UI frame; automatic camera RenderTexture readback after frame yield",
                interactions = new List<ResponseInteraction>() };
            for (int i = 0; i < 20; i++)
            {
                bool collapse = i % 2 == 0;
                Button button = dialog.transform.Find(collapse ? "Panel/Collapse Button" : "Collapsed Status Bar/Expand Button").GetComponent<Button>();
                Assert.That(button.isActiveAndEnabled && button.interactable, Is.True);
                Color32[] before = ReadFrame(target, pixels);
                var timer = Stopwatch.StartNew();
                button.onClick.Invoke();
                bool changed = false;
                do
                {
                    yield return null;
                    Color32[] after = ReadFrame(target, pixels);
                    changed = Different(before, after);
                } while (!changed && timer.Elapsed.TotalSeconds < 2);
                timer.Stop();
                measurement.interactions.Add(new ResponseInteraction {
                    index = i + 1, action = collapse ? "Minimize confirmation" : "Restore confirmation",
                    milliseconds = timer.Elapsed.TotalMilliseconds, renderedChange = changed });
                Assert.That(dialog.CollapsiblePanel.IsCollapsed, Is.EqualTo(collapse));
                // Allow the production 0.2s transition to settle before the next
                // baseline. This delay is outside that interaction's measurement.
                yield return new WaitForSecondsRealtime(.25f);
            }
            measurement.withinOneSecond = measurement.interactions.Count(item => item.renderedChange && item.milliseconds <= 1000);
            measurement.fraction = measurement.withinOneSecond / (double)measurement.interactions.Count;
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "tmp", "report-ui-response-times.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string json = JsonUtility.ToJson(measurement, true);
            File.WriteAllText(path, json);
            TestContext.Out.WriteLine(json);
            TestContext.Out.WriteLine("Per-interaction evidence: " + path);
            Assert.That(measurement.fraction, Is.GreaterThanOrEqualTo(.95),
                "At least 19 of the 20 recorded local interactions must visibly render feedback within one second.");
        }

        [UnityTest, Property("ReportCaseId", "UA_NFR_002")]
        public IEnumerator MainGameplayScreenShowsResourcesLifePhaseAndActivePlayerForEitherSeat()
        {
            yield return LoadBattle();
            UABattlePresenter presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            UABattleHud hud = presenter.GetComponent<UABattleHud>();
            Assert.That(hud, Is.Not.Null);
            foreach (int seat in new[] { 0, 1 })
            {
                presenter.ConfigureLocalPlayer(new PlayerId(seat));
                foreach (UAPhase phase in new[] { UAPhase.Main, UAPhase.Attack, UAPhase.End })
                {
                    presenter.ApplySnapshot(Snapshot(10 + seat * 10 + (int)phase, phase, seat));
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    AssertAccessible((Component)Field(presenter, "localActionPointsText"), "AP 2/3");
                    AssertAccessible((Component)Field(presenter, "localEnergyText"), "Energy: " + (seat == 0 ? 4 : 6));
                    AssertAccessible(hud.opponentEnergy, "Energy: " + (seat == 0 ? 6 : 4));
                    AssertAccessible(hud.localLife, "Life  " + (seat == 0 ? 5 : 3));
                    AssertAccessible(hud.opponentLife, "Life  " + (seat == 0 ? 3 : 5));
                    AssertAccessible(hud.turnText, "Your turn");
                    Assert.That(hud.turnText.text, Does.Contain(phase == UAPhase.Attack ? "Battle" : phase.ToString()));
                }
                presenter.ApplySnapshot(Snapshot(19 + seat * 10, UAPhase.End, 1 - seat));
                yield return null;
                AssertAccessible(hud.turnText, "Opponent's turn");
            }
        }

        [UnityTest, Property("ReportCaseId", "UA_NFR_003")]
        public IEnumerator LegalLocalSelectionsAreOutlinedAndInvalidSelectionsAreNot()
        {
            yield return LoadBattle();
            UABattlePresenter presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            presenter.ConfigureLocalPlayer(new PlayerId(0));
            presenter.ApplySnapshot(SelectionSnapshot(100, UAPhase.Main));
            yield return null;
            Assert.That(presenter.TryGetCardRect("instance:legal-hand", out RectTransform legal), Is.True);
            Assert.That(presenter.TryGetCardRect("instance:illegal-hand", out RectTransform invalid), Is.True);
            Image outline = legal.Find("ActionableOutline")?.GetComponent<Image>();
            Assert.That(outline != null && outline.enabled && outline.gameObject.activeInHierarchy, Is.True);
            Image invalidOutline = invalid.Find("ActionableOutline")?.GetComponent<Image>();
            Assert.That(invalidOutline == null || !invalidOutline.enabled, Is.True);
            presenter.ApplySnapshot(SelectionSnapshot(101, UAPhase.End));
            yield return null;
            Assert.That(outline == null || !outline.enabled, Is.True, "A target must stop appearing legal after its phase ends.");
        }

        [UnityTest, Property("ReportCaseId", "UA_NFR_003")]
        public IEnumerator RejectedGameplayActionHasUnderstandableVisibleFeedback()
        {
            yield return LoadBattle();
            UABattlePresenter presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            presenter.ConfigureLocalPlayer(new PlayerId(0));
            presenter.ApplySnapshot(Snapshot(100, UAPhase.Main, 0));
            UAInputCommandAdapter input = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            Assert.That(input, Is.Not.Null);
            input.NotifyCommandRejected(RejectReason.InsufficientActionPoints);
            yield return null;
            string[] visible = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(label => label.isActiveAndEnabled && EffectiveAlpha(label.transform) > .01f)
                .Select(label => label.text.ToLowerInvariant()).ToArray();
            Assert.That(visible.Any(text => (text.Contains("not enough") || text.Contains("insufficient")) &&
                (text.Contains("action point") || text.Contains(" ap"))), Is.True,
                "A rejected action needs a visible explanation of insufficient AP. LastRejectionReason and Console output alone do not satisfy the report.");
        }

        private static IEnumerator LoadBattle()
        {
            yield return SceneManager.LoadSceneAsync("UA Battle Zone", LoadSceneMode.Single);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FieldSelectionLineLabelsStayVisibleAndSelectTheCorrectCopy()
        {
            yield return LoadBattle();
            Type adapterType = Type.GetType("UAAuthoritativeSelectionViewAdapter, Assembly-CSharp", true);
            Component adapter = UnityEngine.Object.FindObjectsByType(adapterType,
                FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Single();
            var view = (IUAEffectCardSelectionView)adapter;
            var visuals = (IUAEffectCardSelectionAnimationSource)adapter;
            string[] selected = null;
            view.Open(new UAEffectCardSelectionRequest("line-badges", "Choose a character",
                1, 1, false, false, new[] {
                    new UAEffectCardCandidate("front-copy", "UA44BT/EVA-1-003U", "Front line"),
                    new UAEffectCardCandidate("energy-copy", "UA44BT/EVA-1-003U", "Energy line")
                }), tokens => selected = tokens.ToArray(), () => { });
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (var item in new[] { ("front-copy", "Front line"), ("energy-copy", "Energy line") })
            {
                Assert.That(visuals.TryGetCandidateVisual(item.Item1, out GameObject option), Is.True);
                TMP_Text label = option.transform.Find("ZoneLabel")?.GetComponent<TMP_Text>();
                AssertAccessible(label, item.Item2);
                RectTransform candidate = (RectTransform)option.transform;
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(candidate, label.rectTransform);
                Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(candidate.rect.yMin - .1f),
                    "The position label must stay inside its selectable card so a viewport mask cannot clip it.");
                Assert.That(bounds.max.y, Is.LessThanOrEqualTo(candidate.rect.yMax + .1f));
                Assert.That(label.raycastTarget, Is.False);
            }
            Assert.That(visuals.TryGetCandidateVisual("energy-copy", out GameObject energy), Is.True);
            var energyLabel = (RectTransform)energy.transform.Find("ZoneLabel");
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { position = RectTransformUtility.WorldToScreenPoint(null,
                    energyLabel.TransformPoint(energyLabel.rect.center)) };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            GameObject handler = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<
                UnityEngine.EventSystems.IPointerClickHandler>(hits[0].gameObject);
            Assert.That(handler != null && handler.transform.IsChildOf(energy.transform), Is.True,
                "Clicking the position badge must still select that card.");
            UnityEngine.EventSystems.ExecuteEvents.Execute(handler, pointer,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            var modal = (Component)Field(adapter, "modalUI");
            ((Button)Field(modal, "confirmButton")).onClick.Invoke();
            Assert.That(selected, Is.EqualTo(new[] { "energy-copy" }),
                "Selecting Energy line must keep the correct candidate token even when card numbers match.");
        }

        [UnityTest]
        public IEnumerator OpponentTurnPhaseButtonExplainsWhyNoPhaseCanBeSelected()
        {
            yield return LoadBattle();
            var presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            var input = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            input.Configure(commands.Add, 0);
            presenter.ConfigureLocalPlayer(new PlayerId(0));
            presenter.ApplyRecoverySnapshot(Snapshot(101, UAPhase.Main, 1));
            input.SetInputEnabled(true);
            Button button = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Single(item => item.name == "Switch Phase Button");
            button.onClick.Invoke();
            yield return null;
            Assert.That(VisibleFeedback().ToLowerInvariant(), Does.Contain("opponent").And.Contain("turn"));
            Assert.That(commands, Is.Empty);
        }

        [UnityTest]
        public IEnumerator InvalidHandDragExplainsPhaseRestrictionWithoutSendingCommand()
        {
            yield return LoadBattle();
            var presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            var input = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            input.Configure(commands.Add, 0);
            presenter.ConfigureLocalPlayer(new PlayerId(0));
            presenter.ApplyRecoverySnapshot(SelectionSnapshot(102, UAPhase.End));
            input.SetInputEnabled(true);
            Assert.That(presenter.TryGetCardRect("instance:legal-hand", out RectTransform card), Is.True);
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, pointerDrag = card.gameObject };
            card.GetComponent<UAPresentedCardIntentRelay>().OnBeginDrag(pointer);
            yield return null;
            Assert.That(VisibleFeedback().ToLowerInvariant(), Does.Contain("phase"));
            Assert.That(pointer.pointerDrag, Is.Null);
            Assert.That(commands, Is.Empty);
        }

        private static string VisibleFeedback() => string.Join("\n",
            UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Where(label => label.name == "Action Feedback Message" &&
                    label.isActiveAndEnabled && EffectiveAlpha(label.transform) > .01f)
                .Select(label => label.text));

        [UnityTest]
        public IEnumerator FeedbackExplainsConditionsSurvivesSnapshotsAndExpiresWhilePaused()
        {
            yield return LoadBattle();
            var presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            var input = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            presenter.ConfigureLocalPlayer(new PlayerId(0));
            presenter.ApplyRecoverySnapshot(Snapshot(110, UAPhase.Main, 0));
            input.NotifyCommandRejected(RejectReason.InsufficientEnergy);
            yield return null;
            Assert.That(VisibleFeedback().ToLowerInvariant(), Does.Contain("not enough").And.Contain("energy"));
            presenter.ApplySnapshot(Snapshot(111, UAPhase.Main, 0));
            yield return null;
            Assert.That(VisibleFeedback().ToLowerInvariant(), Does.Contain("energy"),
                "Routine snapshots must not erase feedback before it can be read.");
            input.NotifyCommandRejected(RejectReason.InvalidTarget);
            yield return null;
            Assert.That(VisibleFeedback().ToLowerInvariant(), Does.Contain("target").And.Not.Contain("energy"));
            TMP_Text label = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Single(item => item.name == "Action Feedback Message");
            CanvasGroup group = label.transform.parent.GetComponent<CanvasGroup>();
            Assert.That(group.blocksRaycasts || group.interactable || label.raycastTarget, Is.False,
                "Feedback must not intercept gameplay clicks or keyboard navigation.");
            float previousScale = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                yield return new WaitForSecondsRealtime(5.2f);
                Assert.That(VisibleFeedback(), Is.Empty);
            }
            finally { Time.timeScale = previousScale; }
            input.NotifyCommandRejected(RejectReason.OncePerTurnUsed);
            yield return null;
            Assert.That(VisibleFeedback().ToLowerInvariant(), Does.Contain("already").And.Contain("turn"));
        }
        private Component CreateBrowser(out Component database, out Transform library)
        {
            overriddenDatabaseType = Type.GetType("UACardDatabase, Assembly-CSharp", true);
            previousDatabase = overriddenDatabaseType.GetProperty("Instance").GetValue(null);
            GameObject data = Track(new GameObject("Report browser data")); data.SetActive(false);
            database = data.AddComponent(overriddenDatabaseType);
            overriddenDatabaseType.GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { database });
            GameObject root = Track(new GameObject("Report browser", typeof(RectTransform), typeof(Canvas)));
            Component builder = root.AddComponent(Type.GetType("UADeckBuilderUI, Assembly-CSharp", true));
            ((Behaviour)builder).enabled = false; // Explicit interaction calls, no unrelated startup/saved-deck IO.
            GameObject content = new GameObject("Displayed cards", typeof(RectTransform));
            content.transform.SetParent(root.transform, false); library = content.transform;
            SetPublic(builder, "libraryContentParent", library);
            GameObject prefab = Track(new GameObject("Report card item", typeof(RectTransform), typeof(Image)));
            prefab.AddComponent(Type.GetType("UACardUI, Assembly-CSharp", true));
            SetPublic(builder, "cardPrefab", prefab);
            GameObject search = new GameObject("Search", typeof(RectTransform), typeof(TMP_InputField));
            search.transform.SetParent(root.transform, false);
            SetPublic(builder, "searchInput", search.GetComponent<TMP_InputField>());
            return builder;
        }
        private static string BrowserId(int i) => $"UA99BT/HUN-1-{i:000}C";
        private static object AddBrowserCard(Component database, int index, string name)
        {
            object card = Activator.CreateInstance(Type.GetType("UACardTemplate, Assembly-CSharp", true));
            SetPublic(card, "CardId", BrowserId(index)); SetPublic(card, "Name", name);
            var templates = (IDictionary)PublicField(database, "Templates");
            templates[BrowserId(index)] = card;
            return card;
        }
        private static string[] DisplayedIds(Transform library) => library.Cast<Transform>().Select(item => {
            Component card = item.GetComponent(Type.GetType("UACardUI, Assembly-CSharp", true));
            object data = card.GetType().BaseType.GetField("currentData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(card);
            return (string)PublicField(data, "CardId");
        }).ToArray();
        private static object PublicField(object target, string name) => target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy).GetValue(target);
        private static void SetPublic(object target, string name, object value) => target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy).SetValue(target, value);
        private static PlayerSnapshot Snapshot(long revision, UAPhase phase, int active) => new PlayerSnapshot(
            "report-interface", revision, 2, new PlayerId(active), phase, AttackStep.None, MatchOutcome.InProgress,
            null, new[] { Player(0, 4, 5), Player(1, 6, 3) }, null, null, null, null,
            Array.Empty<TimedEffectSnapshot>(), null, null);
        private static PlayerStateSnapshot Player(int seat, int energy, int life, ZoneSnapshot hand = null) =>
            new PlayerStateSnapshot(new PlayerId(seat), 3, 2, energy, 1, Empty(), hand ?? Empty(),
                new ZoneSnapshot(life, Array.Empty<CardSnapshot>()), Empty(), Empty(), Empty(), Empty(), Empty());
        private static ZoneSnapshot Empty() => new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
        private static PlayerSnapshot SelectionSnapshot(long revision, UAPhase phase)
        {
            CardSnapshot Card(string key, int slot) => new CardSnapshot(key, "UA44BT/EVA-1-003U", null,
                new PlayerId(0), new PlayerId(0), CardZone.Hand, slot, CardOrientation.Active, false,
                null, null, Array.Empty<CardModifierSnapshot>());
            return new PlayerSnapshot("report-selection", revision, 2, new PlayerId(0), phase,
                AttackStep.None, MatchOutcome.InProgress, null,
                new[] { Player(0, 4, 5, new ZoneSnapshot(2, new[] { Card("legal-hand", 0), Card("illegal-hand", 1) })), Player(1, 6, 3) },
                null, null, null, null, Array.Empty<TimedEffectSnapshot>(), null, null, null,
                new[] { "legal-hand" }, Array.Empty<string>());
        }
        private static object Field(object item, string name) => item.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(item);
        private static void AssertAccessible(Component label, string expected)
        {
            Assert.That(label, Is.Not.Null);
            string text = label is TMP_Text tmp ? tmp.text : label.GetComponent<Text>()?.text;
            Assert.That(text, Does.Contain(expected));
            Assert.That(label.gameObject.activeInHierarchy && EffectiveAlpha(label.transform) > .01f, Is.True);
            Canvas canvas = label.GetComponentInParent<Canvas>();
            Assert.That(canvas != null && canvas.isActiveAndEnabled, Is.True, "Essential information must be on the gameplay Canvas.");
            var rect = label.transform as RectTransform;
            Assert.That(rect, Is.Not.Null);
            Vector3[] corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            Assert.That(new Rect(min, max - min).Overlaps(new Rect(0, 0, Screen.width, Screen.height)), Is.True,
                "Essential HUD label must be in the visible gameplay viewport.");
        }
        private static float EffectiveAlpha(Transform transform)
        {
            float alpha = 1;
            for (Transform item = transform; item != null; item = item.parent)
                if (item.TryGetComponent(out CanvasGroup group)) alpha *= group.alpha;
            return alpha;
        }
        private T Track<T>(T value) where T : UnityEngine.Object { cleanup.Add(value); return value; }
        private static Color32[] ReadFrame(RenderTexture target, Texture2D pixels)
        {
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                pixels.Apply(false);
                return pixels.GetPixels32();
            }
            finally { RenderTexture.active = previous; }
        }
        private static bool Different(Color32[] before, Color32[] after)
        {
            int changed = 0;
            for (int i = 0; i < before.Length; i += 4)
                if (Math.Abs(before[i].r - after[i].r) + Math.Abs(before[i].g - after[i].g) + Math.Abs(before[i].b - after[i].b) > 12 && ++changed >= 100)
                    return true;
            return false;
        }
        [Serializable] private sealed class ResponseMeasurements
        {
            public string unityVersion, operatingSystem, graphicsDevice, method;
            public int width, height, withinOneSecond;
            public double fraction;
            public List<ResponseInteraction> interactions;
        }
        [Serializable] private sealed class ResponseInteraction
        {
            public int index;
            public string action;
            public double milliseconds;
            public bool renderedChange;
        }
    }
}
