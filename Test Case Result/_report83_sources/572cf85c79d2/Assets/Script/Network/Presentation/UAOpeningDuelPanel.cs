using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    // Renders only the local player's authoritative projection. Never owns opponent choices.
    public sealed class UAOpeningDuelPanel : MonoBehaviour
    {
        private GameObject overlay;
        private TMP_Text title, description, result, hint;
        private readonly Button[] choices = new Button[3];
        private Button confirm, first, second;
        private PlayerSnapshot snapshot;
        private UAInputCommandAdapter adapter;
        private int localSeat;
        private RpsChoice? selected;
        private bool submitting;
        private bool hidden;
        public Canvas HostCanvas { get; set; }

        public void Render(PlayerSnapshot next, int seat, UAInputCommandAdapter input)
        {
            hidden = false;
            if (adapter != input)
            {
                Unbind();
                adapter = input;
                if (adapter != null)
                {
                    adapter.IntentRejected += HandleRejected;
                    adapter.AttackIntentStateChanged += Refresh;
                }
            }
            if (snapshot?.MatchId != next?.MatchId || snapshot?.OpeningDuel?.Round != next?.OpeningDuel?.Round ||
                snapshot?.OpeningDuel?.Phase != next?.OpeningDuel?.Phase)
            { selected = null; submitting = false; }
            snapshot = next;
            localSeat = seat;
            if (next?.OpeningDuel?.OwnChoice != null)
            { selected = next.OpeningDuel.OwnChoice; submitting = false; }
            if (next?.OpeningDuel?.IsActive != true || next.Outcome != MatchOutcome.InProgress)
            { Hide(); return; }
            if (overlay == null) Build();
            Refresh();
        }

        public void RenderRecovery(PlayerSnapshot next, int seat, UAInputCommandAdapter input)
        {
            submitting = false;
            Render(next, seat, input);
        }
        public void Hide() { hidden = true; if (overlay != null) overlay.SetActive(false); }
        private void OnDisable() => Hide();
        private void OnEnable() { hidden = false; if (snapshot != null) Refresh(); }
        private void OnDestroy()
        {
            Unbind();
            if (overlay == null) return;
            if (Application.isPlaying) Destroy(overlay); else DestroyImmediate(overlay);
        }
        private void Unbind()
        {
            if (adapter == null) return;
            adapter.IntentRejected -= HandleRejected;
            adapter.AttackIntentStateChanged -= Refresh;
        }
        private void HandleRejected(string _) { submitting = false; Refresh(); }

        private void Refresh()
        {
            OpeningDuelSnapshot duel = snapshot?.OpeningDuel;
            if (overlay == null || hidden || duel?.IsActive != true || !isActiveAndEnabled || snapshot.Outcome != MatchOutcome.InProgress)
            { if (overlay != null) overlay.SetActive(false); return; }
            overlay.SetActive(true);
            bool choosing = duel.Phase == OpeningDuelPhase.Choosing;
            bool canChoose = choosing && !duel.OwnChoice.HasValue && !submitting && adapter?.InputEnabled == true;
            bool won = duel.Winner?.Value == localSeat;
            title.text = choosing ? "ROCK / PAPER / SCISSORS" : won ? "YOU WON" : "OPPONENT WON";
            description.text = choosing ? $"Round {duel.Round}  /  Choose, then lock in your move." :
                won ? "Choose whether you go first or second." : "Waiting for your opponent to choose turn order.";
            if (choosing)
            {
                result.text = duel.RevealedZero.HasValue
                    ? $"Last round: {duel.RevealedZero} vs {duel.RevealedOne}  /  Tie. Play again."
                    : "Both moves are revealed after both players lock in.";
                hint.text = duel.OwnChoice.HasValue ? $"Locked: {duel.OwnChoice}  /  Waiting for opponent..." :
                    submitting ? "Submitting your choice..." : duel.OpponentLocked ? "Opponent has locked in. Your move stays hidden until you confirm." :
                    "Your opening hand is dealt after turn order is decided.";
            }
            else
            {
                RpsChoice? own = localSeat == 0 ? duel.RevealedZero : duel.RevealedOne;
                RpsChoice? opponent = localSeat == 0 ? duel.RevealedOne : duel.RevealedZero;
                result.text = $"You: {own}          Opponent: {opponent}";
                hint.text = submitting ? "Confirming turn order..." : "The first player starts with 1 AP. The second player starts with 2 AP.";
            }
            for (int index = 0; index < choices.Length; index++)
            {
                choices[index].gameObject.SetActive(choosing);
                choices[index].interactable = canChoose;
                UAModernTheme.Button(choices[index], selected == (RpsChoice)index);
            }
            confirm.gameObject.SetActive(choosing);
            confirm.interactable = canChoose && selected.HasValue;
            first.gameObject.SetActive(!choosing && won);
            second.gameObject.SetActive(!choosing && won);
            first.interactable = second.interactable = !choosing && won && !submitting && adapter?.InputEnabled == true;
        }

        private void Select(RpsChoice choice) { selected = choice; Refresh(); }
        private void Confirm()
        {
            if (!confirm.interactable || !selected.HasValue) return;
            submitting = true;
            Refresh();
            adapter.RequestRpsChoice(snapshot.OpeningDuel.Round, selected.Value);
        }
        private void ChooseOrder(bool goFirst)
        {
            if (!(goFirst ? first : second).interactable) return;
            submitting = true;
            Refresh();
            adapter.RequestTurnOrder(goFirst);
        }

        private void Build()
        {
            Canvas canvas = (HostCanvas != null ? HostCanvas : GetComponentInParent<Canvas>())?.rootCanvas;
            if (canvas == null) return;
            RectTransform root = Rect(canvas.transform, "Opening Duel Overlay", Vector2.zero, Vector2.zero);
            overlay = root.gameObject;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.sizeDelta = Vector2.zero;
            Image shade = overlay.AddComponent<Image>(); shade.color = UAModernTheme.Shade;
            Canvas modalCanvas = overlay.AddComponent<Canvas>(); modalCanvas.overrideSorting = true; modalCanvas.sortingOrder = 30000;
            overlay.AddComponent<GraphicRaycaster>();
            RectTransform card = Rect(root, "Opening Duel Card", Vector2.zero, new Vector2(960, 540));
            UAModernTheme.Surface(card.gameObject.AddComponent<Image>(), UAModernTheme.Panel);
            title = Text(card, "Opening title", new Vector2(0, 198), new Vector2(880, 64), 46);
            description = Text(card, "Opening description", new Vector2(0, 140), new Vector2(880, 44), 24);
            result = Text(card, "Opening result", new Vector2(0, 76), new Vector2(880, 54), 25);
            for (int index = 0; index < choices.Length; index++)
            {
                RpsChoice choice = (RpsChoice)index;
                choices[index] = Button(card, choice.ToString(), new Vector2((index - 1) * 280, -30), new Vector2(252, 100), false);
                choices[index].onClick.AddListener(() => Select(choice));
            }
            confirm = Button(card, "Confirm choice", new Vector2(0, -152), new Vector2(340, 58), true);
            confirm.onClick.AddListener(Confirm);
            first = Button(card, "Go First", new Vector2(-190, -76), new Vector2(340, 72), true);
            second = Button(card, "Go Second", new Vector2(190, -76), new Vector2(340, 72), false);
            first.onClick.AddListener(() => ChooseOrder(true)); second.onClick.AddListener(() => ChooseOrder(false));
            hint = Text(card, "Opening hint", new Vector2(0, -222), new Vector2(880, 64), 22);
            hint.color = UAModernTheme.SecondaryText;
        }
        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }
        private static TMP_Text Text(Transform parent, string name, Vector2 position, Vector2 size, float fontSize)
        {
            var text = Rect(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = fontSize >= 40 ? UAModernTheme.HeadingFont : UAModernTheme.BodyFont;
            text.fontSize = fontSize; text.color = UAModernTheme.PrimaryText;
            text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
            return text;
        }
        private static Button Button(Transform parent, string name, Vector2 position, Vector2 size, bool primary)
        {
            RectTransform rect = Rect(parent, name, position, size);
            rect.gameObject.AddComponent<Image>();
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            TMP_Text text = Text(rect, "Label", Vector2.zero, size - new Vector2(24, 12), 30);
            text.text = name;
            UAModernTheme.Button(button, primary);
            return button;
        }
    }
}
