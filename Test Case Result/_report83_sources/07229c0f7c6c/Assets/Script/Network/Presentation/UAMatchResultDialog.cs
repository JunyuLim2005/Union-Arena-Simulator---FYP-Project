using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum UAMatchResultKind
{
    Victory,
    Defeat
}

public sealed class UAMatchResultDialog : MonoBehaviour
{
    private static readonly Color VictoryColor =
        new(25f / 255f, 135f / 255f, 84f / 255f, 1f);
    private static readonly Color DefeatColor =
        new(220f / 255f, 53f / 255f, 69f / 255f, 1f);

    [SerializeField] private GameObject fullContent;
    [SerializeField] private Image backdrop;
    [SerializeField] private Image accent;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private Button returnToLobbyButton;
    [SerializeField] private Button viewBattlefieldButton;
    [SerializeField] private UACollapsiblePanel collapsiblePanel;

    private Func<Task> returnAction;
    private string currentOperationId;
    private bool leaving;

    public bool IsShowing => collapsiblePanel != null &&
        collapsiblePanel.IsOpen;
    public UACollapsiblePanel CollapsiblePanel => collapsiblePanel;

    private void Awake()
    {
        returnToLobbyButton.onClick.RemoveListener(HandleReturnClicked);
        returnToLobbyButton.onClick.AddListener(HandleReturnClicked);
    }

    public void Show(string matchId, UAMatchResultKind result,
        Func<Task> returnToLobby)
    {
        if (string.IsNullOrWhiteSpace(matchId))
            throw new ArgumentException("Match id is required.",
                nameof(matchId));
        if (!Enum.IsDefined(typeof(UAMatchResultKind), result))
            throw new ArgumentOutOfRangeException(nameof(result));

        string operationId = $"match-result:{matchId}:" +
            result.ToString().ToLowerInvariant();
        bool sameOperation = collapsiblePanel.IsOpen &&
            string.Equals(currentOperationId, operationId,
                StringComparison.Ordinal);
        returnAction = returnToLobby;
        if (sameOperation)
        {
            returnToLobbyButton.interactable = !leaving &&
                returnAction != null;
            return;
        }

        currentOperationId = operationId;
        leaving = false;
        bool victory = result == UAMatchResultKind.Victory;
        accent.color = victory ? VictoryColor : DefeatColor;
        titleText.text = victory ? "VICTORY" : "DEFEAT";
        descriptionText.text = victory
            ? "You won the match."
            : "Your opponent won the match.";
        feedbackText.text = string.Empty;
        returnToLobbyButton.interactable = returnAction != null;
        viewBattlefieldButton.interactable = true;
        gameObject.SetActive(true);
        collapsiblePanel.BeginOperation(operationId, "Match result",
            victory ? "Victory" : "Defeat");
        transform.SetAsLastSibling();
    }

    public void HideForLifecycle()
    {
        returnAction = null;
        currentOperationId = null;
        leaving = false;
        collapsiblePanel?.EndOperation();
        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    private async void HandleReturnClicked()
    {
        if (leaving || returnAction == null)
            return;

        leaving = true;
        returnToLobbyButton.interactable = false;
        viewBattlefieldButton.interactable = false;
        feedbackText.text = "Leaving the match…";
        try
        {
            Func<Task> action = returnAction;
            await action();
        }
        catch (Exception error)
        {
            Debug.LogWarning("[UAMatchResultDialog] Match leave failed: " +
                error.GetType().Name);
            if (this == null)
                return;
            leaving = false;
            returnToLobbyButton.interactable = true;
            viewBattlefieldButton.interactable = true;
            feedbackText.text =
                "Unable to leave the match. Please try again.";
        }
    }

    private void OnDestroy()
    {
        if (returnToLobbyButton != null)
            returnToLobbyButton.onClick.RemoveListener(HandleReturnClicked);
        returnAction = null;
    }
}
