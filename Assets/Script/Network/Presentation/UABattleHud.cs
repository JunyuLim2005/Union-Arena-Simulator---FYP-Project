using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    // Public snapshot data only; the existing presenter owns commands and card visibility.
    public sealed class UABattleHud : MonoBehaviour
    {
        public TMP_Text turnText;
        public TMP_Text localSummary;
        public TMP_Text opponentSummary;
        public TMP_Text opponentEnergy;
        public TMP_Text localLife;
        public TMP_Text opponentLife;
        public TMP_Text handText;
        public TMP_Text logText;
        public RectTransform handRoot;
        public Image[] phaseSurfaces;
        public TMP_Text[] phaseLabels;
        private readonly Queue<string> recent = new Queue<string>();
        private string matchId;
        private string phaseKey;
        private Button settingsButton;
        private GameObject settingsOverlay;
        private CanvasGroup battleControls;
        private bool battleControlsWereInteractable;
        private UAInputCommandAdapter feedbackAdapter;
        private TMP_Text actionFeedback;
        private float feedbackUntil;
        private static readonly UAPhase[] PhaseOrder = {
            UAPhase.Start, UAPhase.Draw, UAPhase.Move,
            UAPhase.Main, UAPhase.Attack, UAPhase.End };

        private void OnEnable()
        {
            if (TryGetComponent(out feedbackAdapter))
                feedbackAdapter.IntentRejected += ShowActionFeedback;
        }

        private void OnDisable()
        {
            if (feedbackAdapter != null)
                feedbackAdapter.IntentRejected -= ShowActionFeedback;
            if (actionFeedback != null) actionFeedback.transform.parent.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (actionFeedback != null && Time.unscaledTime >= feedbackUntil)
                actionFeedback.transform.parent.gameObject.SetActive(false);
        }

        private void ShowActionFeedback(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason) || reason == nameof(RejectReason.None)) return;
            if (actionFeedback == null)
            {
                Canvas canvas = turnText != null ? turnText.canvas : GetComponentInParent<Canvas>();
                if (canvas == null) return;
                var panel = new GameObject("Battle Action Feedback", typeof(RectTransform), typeof(Image),
                    typeof(Canvas), typeof(CanvasGroup));
                panel.transform.SetParent(canvas.transform, false);
                RectTransform rect = (RectTransform)panel.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
                rect.pivot = new Vector2(.5f, 1);
                rect.anchoredPosition = new Vector2(0, -135);
                rect.sizeDelta = new Vector2(860, 82);
                UAModernTheme.Surface(panel.GetComponent<Image>(), UAModernTheme.Raised);
                panel.GetComponent<Image>().raycastTarget = false;
                CanvasGroup group = panel.GetComponent<CanvasGroup>();
                group.blocksRaycasts = group.interactable = false;
                actionFeedback = new GameObject("Action Feedback Message", typeof(RectTransform),
                    typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                actionFeedback.transform.SetParent(panel.transform, false);
                actionFeedback.font = UAModernTheme.BodyFont;
                actionFeedback.fontSize = 23;
                actionFeedback.color = UAModernTheme.Danger;
                actionFeedback.alignment = TextAlignmentOptions.Center;
                actionFeedback.richText = false;
                actionFeedback.raycastTarget = false;
                actionFeedback.rectTransform.anchorMin = Vector2.zero;
                actionFeedback.rectTransform.anchorMax = Vector2.one;
                actionFeedback.rectTransform.offsetMin = new Vector2(16, 8);
                actionFeedback.rectTransform.offsetMax = new Vector2(-16, -8);
            }
            actionFeedback.text = FeedbackMessage(reason);
            GameObject root = actionFeedback.transform.parent.gameObject;
            root.SetActive(true);
            Canvas feedbackCanvas = root.GetComponent<Canvas>();
            feedbackCanvas.overrideSorting = true;
            feedbackCanvas.sortingOrder = 31500;
            feedbackUntil = Time.unscaledTime + 5f;
        }

        private string FeedbackMessage(string reason)
        {
            if (reason.StartsWith("Card type is unavailable", System.StringComparison.Ordinal))
                return "This card's information is unavailable. Please try again.";
            if (!System.Enum.TryParse(reason, out RejectReason rejection)) return reason;
            return rejection switch
            {
                RejectReason.WrongPlayer => feedbackAdapter.CurrentSnapshot?.ActivePlayer != feedbackAdapter.LocalPlayer
                    ? "It is your opponent's turn. You cannot perform this action now."
                    : "This action must be performed by the other player.",
                RejectReason.WrongPhase => "This action is not available in the current phase.",
                RejectReason.InsufficientActionPoints => "Not enough action points (AP) to perform this action.",
                RejectReason.InsufficientEnergy => "Not enough energy of the required color to use this card.",
                RejectReason.PendingDecision => "Finish the current choice before taking another action.",
                RejectReason.PendingEffectSession => "Resolve the current effect before taking another action.",
                RejectReason.InvalidZone => "This card cannot be used in the selected zone.",
                RejectReason.InvalidTarget => "That target does not meet this action's requirements.",
                RejectReason.LineCapacityExceeded => "That line is full. Choose a card to replace.",
                RejectReason.OncePerTurnUsed => "This effect has already been used this turn.",
                RejectReason.EmptyDeck => "Your deck is empty.",
                RejectReason.InvalidSelection => "Choose one of the available cards or options.",
                RejectReason.IncompleteOrdering => "Arrange all required cards before confirming.",
                RejectReason.StaleRevision or RejectReason.FutureRevision => "The game state has changed. Please try again.",
                RejectReason.DuplicateAction => "This action has already been submitted.",
                RejectReason.NoPendingDecision or RejectReason.DecisionMismatch or RejectReason.EffectSessionMismatch
                    => "The current choice has changed. Please choose again.",
                RejectReason.MatchMismatch => "The match has changed. Please wait for synchronization.",
                RejectReason.RuleError => "The action could not be resolved. Please try again.",
                _ => "This action's conditions are not met right now."
            };
        }

        private void Start()
        {
            Canvas canvas = turnText != null ? turnText.canvas : GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var root = new GameObject("Battle Settings", typeof(RectTransform), typeof(Image), typeof(Button));
            root.transform.SetParent(canvas.transform, false);
            RectTransform rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-55, -40);
            rect.sizeDelta = new Vector2(150, 55);
            settingsButton = root.GetComponent<Button>();
            // The opening duel uses order 30000; settings must remain accessible above it.
            Canvas buttonCanvas = root.AddComponent<Canvas>();
            buttonCanvas.overrideSorting = true;
            buttonCanvas.sortingOrder = 31000;
            root.AddComponent<GraphicRaycaster>();
            UAModernTheme.Button(settingsButton, false);
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(root.transform, false);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = UAModernTheme.BodyFont;
            text.text = "Settings";
            text.fontSize = 22;
            text.color = UAModernTheme.PrimaryText;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            settingsButton.onClick.AddListener(() => OpenSettings(canvas));
        }

        private void OpenSettings(Canvas canvas)
        {
            if (settingsOverlay != null) return;
            GameObject prefab = Resources.Load<GameObject>(UASettingsUI.BattleOverlayResourcePath);
            if (prefab == null)
            {
                Debug.LogError("Battle settings overlay is missing.");
                return;
            }
            settingsOverlay = Instantiate(prefab, canvas.transform, false);
            settingsOverlay.transform.localScale = Vector3.one;
            RectTransform rect = (RectTransform)settingsOverlay.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (!canvas.TryGetComponent(out battleControls))
                battleControls = canvas.gameObject.AddComponent<CanvasGroup>();
            battleControlsWereInteractable = battleControls.interactable;
            battleControls.interactable = false;
            CanvasGroup overlayControls = settingsOverlay.AddComponent<CanvasGroup>();
            overlayControls.ignoreParentGroups = true;
            settingsOverlay.GetComponent<UASettingsUI>().ConfigureBattleOverlay(() =>
            {
                settingsOverlay.SetActive(false);
                Destroy(settingsOverlay);
                settingsOverlay = null;
                battleControls.interactable = battleControlsWereInteractable;
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(settingsButton.gameObject);
            });
            settingsOverlay.SetActive(true);
            // Canvas activation restores its serialized sorting flag.
            Canvas overlayCanvas = settingsOverlay.GetComponent<Canvas>();
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = 32000;
        }

        private void OnDestroy()
        {
            if (actionFeedback != null) Destroy(actionFeedback.transform.parent.gameObject);
            if (battleControls != null && settingsOverlay != null)
                battleControls.interactable = battleControlsWereInteractable;
            if (settingsOverlay != null) Destroy(settingsOverlay);
            if (settingsButton != null) Destroy(settingsButton.gameObject);
        }

        public void Apply(PlayerSnapshot snapshot, int localSeat)
        {
            if (snapshot == null) return;
            if (matchId != snapshot.MatchId)
            {
                matchId = snapshot.MatchId;
                if (actionFeedback != null) actionFeedback.transform.parent.gameObject.SetActive(false);
                phaseKey = null;
                recent.Clear();
            }
            PlayerStateSnapshot local = snapshot.Players.FirstOrDefault(player => player.Id.Value == localSeat);
            PlayerStateSnapshot opponent = snapshot.Players.FirstOrDefault(player => player.Id.Value != localSeat);
            Set(localSummary, Summary(local));
            Set(opponentSummary, Summary(opponent));
            Set(opponentEnergy, $"Energy: {opponent?.GeneratedEnergyTotal ?? 0}");
            Set(localLife, "Life  " + (local?.Life.Count ?? 0));
            Set(opponentLife, "Life  " + (opponent?.Life.Count ?? 0));
            Set(handText, "Your hand  /  " + (local?.Hand.Count ?? 0));
            if (handRoot != null && handRoot.TryGetComponent(out HorizontalLayoutGroup handLayout))
            {
                int count = local?.Hand.Count ?? 0;
                handLayout.spacing = count <= 1 ? 8f : Mathf.Min(8f, (handRoot.rect.width - count * 100f) / (count - 1));
            }
            if (snapshot.OpeningDuel?.IsActive == true)
            {
                Set(turnText, $"Opening duel  /  Round {snapshot.OpeningDuel.Round}");
                return;
            }
            if (snapshot.PendingDecision?.Kind == DecisionKind.Mulligan)
            {
                Set(turnText, (snapshot.FirstPlayer.Value == localSeat ? "You go first" : "You go second") + "  /  Opening hand");
                return;
            }
            string active = snapshot.ActivePlayer.Value == localSeat ? "Your turn" : "Opponent's turn";
            string phase = snapshot.Phase == UAPhase.Attack ? "Battle" : snapshot.Phase.ToString();
            Set(turnText, $"Turn {snapshot.TurnNumber:00}  /  {active}  /  {phase}");
            string next = snapshot.TurnNumber + ":" + snapshot.ActivePlayer.Value + ":" + snapshot.Phase;
            if (phaseKey != next)
            {
                phaseKey = next;
                recent.Enqueue($"{snapshot.TurnNumber:00}  {active} · {phase}");
                while (recent.Count > 64) recent.Dequeue();
                Set(logText, string.Join("\n\n", recent.Reverse()));
            }
            for (int index = 0; index < PhaseOrder.Length; index++)
            {
                bool activePhase = snapshot.Phase == PhaseOrder[index];
                if (phaseSurfaces != null && index < phaseSurfaces.Length && phaseSurfaces[index] != null)
                    phaseSurfaces[index].color = activePhase ? new Color32(32, 52, 56, 255) : UAModernTheme.Panel;
                if (phaseLabels != null && index < phaseLabels.Length && phaseLabels[index] != null)
                    phaseLabels[index].color = activePhase ? UAModernTheme.Accent : UAModernTheme.SecondaryText;
            }
        }

        private static string Summary(PlayerStateSnapshot player) => player == null ?
            "Hand  —     Deck  —" : $"Hand  {player.Hand.Count}     Deck  {player.Deck.Count}";
        private static void Set(TMP_Text label, string value) { if (label != null) label.text = value; }
    }
}
