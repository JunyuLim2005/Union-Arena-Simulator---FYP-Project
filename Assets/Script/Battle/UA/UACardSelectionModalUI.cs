using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UACardSelectionModalUI : MonoBehaviour,
    IUAEffectCardSelectionAnimationSource
{
    private const float MinimumButtonWidth = 160f;
    private const float ButtonHorizontalPadding = 32f;

    [Header("Root")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private UACollapsiblePanel collapsiblePanel;

    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text selectedCountText;

    [Header("Cards")]
    [SerializeField] private Transform cardGridContent;
    [SerializeField] private UACardSelectionOptionUI optionPrefab;

    [Header("Buttons")]
    [SerializeField] private Button cancelButton;
    [SerializeField] private Button confirmButton;
    [SerializeField] private TMP_Text confirmButtonText;
    [SerializeField] private TMP_Text cancelButtonText;

    private UACardSelectionRequest currentRequest;
    private UATopDeckSelectionRequest currentTopDeckRequest;
    private UAEffectCardSelectionRequest authoritativeRequest;
    private Action<IReadOnlyList<string>> authoritativeConfirm;
    private Action authoritativeCancel;
    private string operationId;
    private bool authoritativeInteractionEnabled = true;
    private readonly List<UACardSelectionOptionUI> optionUIs = new();
    private readonly UASelectionOrderState<UACardSelectionOptionUI>
        selectedOptions = new();

    public string CurrentViewerKey { get; private set; }
    public Transform AnimationRoot => cardGridContent;

    public bool TryGetCandidateVisual(string token, out GameObject visual)
    {
        UACardSelectionOptionUI option = authoritativeRequest == null ||
            string.IsNullOrWhiteSpace(token)
            ? null
            : optionUIs.FirstOrDefault(candidate => candidate != null &&
                string.Equals(candidate.AuthoritativeToken, token,
                    StringComparison.Ordinal));
        visual = option?.Visual;
        return visual != null;
    }

    private void Awake()
    {
        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveAllListeners();
            cancelButton.onClick.AddListener(Cancel);
        }

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(Confirm);
        }

    }

    public void Open(UACardSelectionRequest request)
    {
        ResetModesAndOptions();
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(true);

        gameObject.SetActive(true);
        currentRequest = request;

        if (titleText != null)
            titleText.text = request.Title;

        if (descriptionText != null)
            descriptionText.text = request.Description;

        SetButtonText(confirmButton, confirmButtonText,
            request.ConfirmText, "Confirm");
        SetButtonText(cancelButton, cancelButtonText,
            request.CancelText, "Cancel");

        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(request.AllowCancel);
            cancelButton.interactable = request.AllowCancel;
        }
        foreach (UABattleCardUI card in request.Cards)
        {
            UACardSelectionOptionUI option = Instantiate(optionPrefab, cardGridContent);
            option.Init(card, this);
            optionUIs.Add(option);
        }

        gameObject.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        RefreshState();
    }

    public void Open(UATopDeckSelectionRequest request)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        try
        {
            OpenTopDeck(request);
        }
        catch
        {
            Close();
            throw;
        }
    }

    private void OpenTopDeck(UATopDeckSelectionRequest request)
    {
        ResetModesAndOptions();
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(true);

        gameObject.SetActive(true);
        currentTopDeckRequest = request;

        if (titleText != null)
            titleText.text = request.Title;

        if (descriptionText != null)
            descriptionText.text = request.Description;

        SetButtonText(confirmButton, confirmButtonText,
            request.ConfirmText, "Confirm");
        SetButtonText(cancelButton, cancelButtonText,
            request.CancelText, "Cancel");

        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(request.AllowCancel);
            cancelButton.interactable = request.AllowCancel;
        }

        foreach (UATopDeckSelectionItem item in request.Cards)
        {
            UACardSelectionOptionUI option =
                Instantiate(optionPrefab, cardGridContent);
            option.InitTopDeck(item, this);
            optionUIs.Add(option);
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        RefreshState();
    }

    public void ToggleSelection(UACardSelectionOptionUI option)
    {
        if (option == null)
            return;

        if (authoritativeRequest != null && !authoritativeInteractionEnabled)
            return;

        if (authoritativeRequest != null &&
            string.IsNullOrWhiteSpace(option.AuthoritativeToken))
            return;

        if (option.TopDeckItem != null &&
            !option.TopDeckItem.IsSelectable)
        {
            return;
        }

        selectedOptions.Toggle(option, CurrentMaxSelectCount);

        RefreshState();
    }

    private void Confirm()
    {
        if (authoritativeRequest != null)
        {
            if (!authoritativeInteractionEnabled)
                return;
            if (selectedOptions.Count < authoritativeRequest.MinimumSelections ||
                selectedOptions.Count > authoritativeRequest.MaximumSelections)
                return;
            string[] tokens = selectedOptions.Items
                .Select(item => item.AuthoritativeToken).ToArray();
            SetAuthoritativeInteractionEnabled(false);
            authoritativeConfirm?.Invoke(tokens);
            return;
        }

        if (currentRequest == null && currentTopDeckRequest == null)
            return;

        if (selectedOptions.Count < CurrentMinSelectCount)
        {
            Debug.LogWarning("[SelectionModal] Not enough cards selected.");
            return;
        }

        if (currentRequest != null)
        {
            List<UABattleCardUI> selectedCards = new();

            foreach (UACardSelectionOptionUI option in selectedOptions.Items)
                selectedCards.Add(option.SourceCard);

            Action<List<UABattleCardUI>> callback = currentRequest.OnConfirm;
            Close();
            callback?.Invoke(selectedCards);
            return;
        }

        List<UATopDeckSelectionItem> selectedItems = new();

        foreach (UACardSelectionOptionUI option in selectedOptions.Items)
        {
            if (option.TopDeckItem == null ||
                !option.TopDeckItem.IsSelectable)
            {
                Debug.LogError(
                    "[SelectionModal] A non-selectable top-deck item entered the selection.");
                return;
            }

            selectedItems.Add(option.TopDeckItem);
        }

        Action<List<UATopDeckSelectionItem>> topDeckCallback =
            currentTopDeckRequest.OnConfirm;
        Close();
        topDeckCallback?.Invoke(selectedItems);
    }

    private void Cancel()
    {
        if (authoritativeRequest != null)
        {
            if ((CurrentViewerKey == null && !authoritativeInteractionEnabled) ||
                !authoritativeRequest.AllowCancel)
                return;
            SetAuthoritativeInteractionEnabled(false);
            authoritativeCancel?.Invoke();
            return;
        }

        Action callback =
            currentRequest != null
                ? currentRequest.OnCancel
                : currentTopDeckRequest?.OnCancel;

        Close();
        callback?.Invoke();
    }

    private void RefreshState()
    {
        if (currentRequest == null && currentTopDeckRequest == null &&
            authoritativeRequest == null)
            return;

        RefreshOptionVisuals();

        if (selectedCountText != null)
            selectedCountText.text = $"{selectedOptions.Count} / {CurrentMaxSelectCount}";

        if (confirmButton != null)
            confirmButton.interactable =
                selectedOptions.Count >= CurrentMinSelectCount;
        if (authoritativeRequest != null)
        {
            SetAuthoritativeInteractionEnabled(authoritativeInteractionEnabled);
            collapsiblePanel?.UpdateStatus(authoritativeRequest.Title,
                $"{selectedOptions.Count}/{CurrentMaxSelectCount}");
        }
    }

    private void RefreshOptionVisuals()
    {
        bool showOrder =
            currentTopDeckRequest != null &&
                currentTopDeckRequest.ShowSelectionOrder ||
            authoritativeRequest != null &&
                authoritativeRequest.ShowSelectionOrder;

        foreach (UACardSelectionOptionUI option in optionUIs)
        {
            int order = selectedOptions.GetOrder(option);
            option.SetSelected(order > 0);
            option.SetSelectionOrder(showOrder ? order : 0);
        }
    }

    private void ClearOptions()
    {
        foreach (UACardSelectionOptionUI option in optionUIs)
        {
            if (option != null)
                Destroy(option.gameObject);
        }

        optionUIs.Clear();

        if (cardGridContent == null)
            return;

        foreach (Transform child in cardGridContent)
        {
            Destroy(child.gameObject);
        }
    }

    private void Close()
    {
        ClearOptions();
        selectedOptions.Clear();
        currentRequest = null;
        currentTopDeckRequest = null;
        authoritativeRequest = null;
        authoritativeConfirm = null;
        authoritativeCancel = null;
        operationId = null;
        collapsiblePanel?.EndOperation();
        CurrentViewerKey = null;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        gameObject.SetActive(false);
    }

    public void OpenViewer(string title, IReadOnlyList<UACardTemplate> cards)
    {
        if (authoritativeRequest != null)
            return;
        ResetModesAndOptions();
        gameObject.SetActive(true);

        int count = cards == null ? 0 : cards.Count;

        if (titleText != null)
            titleText.text = title;

        if (descriptionText != null)
            descriptionText.text = "";

        if (selectedCountText != null)
            selectedCountText.text = count.ToString();

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        SetButtonText(cancelButton, cancelButtonText, "Close", "Cancel");

        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(true);
            cancelButton.interactable = true;
        }

        if (cards != null)
        {
            foreach (UACardTemplate card in cards)
            {
                UACardSelectionOptionUI option = Instantiate(optionPrefab, cardGridContent);
                option.InitView(card);
                optionUIs.Add(option);
            }
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
    }

    public void OpenAuthoritative(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> onConfirm, Action onCancel)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));
        string nextOperationId = string.IsNullOrWhiteSpace(request.OperationId)
            ? BuildRequestFingerprint(request)
            : request.OperationId;
        bool sameOperation = authoritativeRequest != null && operationId == nextOperationId;
        if (!sameOperation)
        {
            ResetModesAndOptions();
            operationId = nextOperationId;
            authoritativeInteractionEnabled = true;
            authoritativeConfirm = onConfirm;
            authoritativeCancel = onCancel;
        }
        authoritativeRequest = request;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        if (titleText != null)
            titleText.text = request.Title;
        if (descriptionText != null)
            descriptionText.text = request.Description;
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(true);
        if (cancelButton != null)
            cancelButton.gameObject.SetActive(request.AllowCancel);
        SetButtonText(confirmButton, confirmButtonText,
            request.ConfirmText, "Confirm");
        SetButtonText(cancelButton, cancelButtonText,
            request.CancelText, "Cancel");
        var visibleOptions = new HashSet<UACardSelectionOptionUI>();
        foreach (UAEffectCardCandidate candidate in request.Candidates)
        {
            UACardTemplate card = string.IsNullOrWhiteSpace(
                candidate.DefinitionId) ||
                UACardDatabase.Instance == null
                ? null
                : UACardDatabase.Instance.GetCardData(candidate.DefinitionId);
            UACardSelectionOptionUI option = optionUIs.FirstOrDefault(item =>
                item != null && !visibleOptions.Contains(item) &&
                item.AuthoritativeToken == candidate.Token);
            if (option == null)
            {
                option = Instantiate(optionPrefab, cardGridContent);
                optionUIs.Add(option);
            }
            visibleOptions.Add(option);
            option.gameObject.SetActive(true);
            option.transform.SetAsLastSibling();
            option.InitAuthoritative(card, candidate.DefinitionId,
                candidate.Token, candidate.DisplayText, this, card == null);
        }
        foreach (UACardSelectionOptionUI option in optionUIs)
            option.gameObject.SetActive(visibleOptions.Contains(option));
        SetCanvasVisible(true);
        RefreshState();
        collapsiblePanel?.BeginOperation(operationId, request.Title,
            $"{selectedOptions.Count}/{request.MaximumSelections}");
    }

    private static string BuildRequestFingerprint(UAEffectCardSelectionRequest request) =>
        string.Join(":", request.Title, request.MinimumSelections,
            request.MaximumSelections, string.Join("|",
                request.Candidates.Select(candidate => candidate.Token)));

    public void SetAuthoritativeInteractionEnabled(bool enabled)
    {
        if (authoritativeRequest == null)
            return;
        authoritativeInteractionEnabled = enabled;
        if (confirmButton != null)
        {
            confirmButton.interactable = enabled &&
                selectedOptions.Count >=
                    authoritativeRequest.MinimumSelections;
        }
        if (cancelButton != null)
        {
            cancelButton.interactable = CurrentViewerKey != null ||
                enabled && authoritativeRequest.AllowCancel;
        }
        foreach (UACardSelectionOptionUI option in optionUIs)
        {
            Button optionButton = option == null
                ? null
                : option.GetComponent<Button>();
            if (optionButton != null)
                optionButton.interactable = enabled &&
                    !string.IsNullOrWhiteSpace(option.AuthoritativeToken);
        }
    }

    public void CloseAuthoritative()
    {
        if (authoritativeRequest != null || CurrentViewerKey != null)
            Close();
    }

    public void OpenDefinitionViewer(string viewerKey, string title,
        IReadOnlyList<string> definitionIds)
    {
        if (authoritativeRequest != null)
            return;
        ResetModesAndOptions();
        CurrentViewerKey = viewerKey;
        gameObject.SetActive(true);
        if (titleText != null)
            titleText.text = title;
        if (descriptionText != null)
            descriptionText.text = string.Empty;
        string[] ids = (definitionIds ?? Array.Empty<string>()).ToArray();
        if (selectedCountText != null)
            selectedCountText.text = ids.Length.ToString();
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);
        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(true);
            cancelButton.interactable = true;
        }
        SetButtonText(cancelButton, cancelButtonText, "Close", "Cancel");
        foreach (string definitionId in ids)
        {
            UACardTemplate card = UACardDatabase.Instance == null
                ? null
                : UACardDatabase.Instance.GetCardData(definitionId);
            UACardSelectionOptionUI option =
                Instantiate(optionPrefab, cardGridContent);
            option.InitAuthoritative(card, definitionId, null, string.Empty,
                this,
                card == null);
            Button optionButton = option.GetComponent<Button>();
            if (optionButton != null)
                optionButton.interactable = false;
            optionUIs.Add(option);
        }
        SetCanvasVisible(true);
    }

    public void OpenDefinitionSelectionViewer(string viewerKey, string title,
        IReadOnlyList<UAPublicZoneCardView> items,
        Action<string> onConfirm)
    {
        if (authoritativeRequest != null && CurrentViewerKey == null)
            return;
        var request = new UAEffectCardSelectionRequest(viewerKey, title,
            1, 1, true, false,
            (items ?? Array.Empty<UAPublicZoneCardView>()).Select(item =>
                new UAEffectCardCandidate(
                    item.CanActivate ? item.InstanceId : string.Empty,
                    item.DefinitionId, string.Empty)),
            "Choose a card to activate", "Confirm", "Cancel");
        OpenAuthoritative(request, tokens =>
        {
            if (tokens != null && tokens.Count == 1 &&
                !string.IsNullOrWhiteSpace(tokens[0]))
                onConfirm?.Invoke(tokens[0]);
        }, Close);
        CurrentViewerKey = viewerKey;
        SetAuthoritativeInteractionEnabled(true);
    }

    public void OpenUnderCardViewer(string viewerKey, string title,
        IReadOnlyList<UAUnderCardViewerItem> items)
    {
        if (authoritativeRequest != null)
            return;
        ResetModesAndOptions();
        CurrentViewerKey = viewerKey;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        if (titleText != null)
            titleText.text = title;
        if (descriptionText != null)
            descriptionText.text = string.Empty;
        UAUnderCardViewerItem[] viewerItems =
            (items ?? Array.Empty<UAUnderCardViewerItem>()).ToArray();
        if (selectedCountText != null)
            selectedCountText.text = viewerItems.Length.ToString();
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);
        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(true);
            cancelButton.interactable = true;
        }
        SetButtonText(cancelButton, cancelButtonText, "Close", "Cancel");
        foreach (UAUnderCardViewerItem item in viewerItems)
        {
            UACardTemplate card = string.IsNullOrWhiteSpace(item.DefinitionId) ||
                UACardDatabase.Instance == null
                ? null
                : UACardDatabase.Instance.GetCardData(item.DefinitionId);
            UACardSelectionOptionUI option =
                Instantiate(optionPrefab, cardGridContent);
            option.InitAuthoritative(card, item.DefinitionId, null,
                string.Empty, this, item.ShowCardBack);
            Button optionButton = option.GetComponent<Button>();
            if (optionButton != null)
                optionButton.interactable = false;
            optionUIs.Add(option);
        }
        SetCanvasVisible(true);
    }

    private void ResetModesAndOptions()
    {
        currentRequest = null;
        currentTopDeckRequest = null;
        authoritativeRequest = null;
        authoritativeConfirm = null;
        authoritativeCancel = null;
        operationId = null;
        CurrentViewerKey = null;
        selectedOptions.Clear();
        ClearOptions();
    }

    private void SetCanvasVisible(bool visible)
    {
        if (canvasGroup == null)
            return;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    private static void SetButtonText(Button button, TMP_Text label,
        string value, string fallback)
    {
        if (label == null)
            return;

        label.text = string.IsNullOrEmpty(value) ? fallback : value;
        label.enableWordWrapping = false;
        if (button == null)
            return;

        LayoutElement layout = button.GetComponent<LayoutElement>();
        if (layout == null)
            return;

        label.ForceMeshUpdate();
        layout.preferredWidth = Mathf.Max(MinimumButtonWidth,
            label.preferredWidth + ButtonHorizontalPadding);
        if (button.transform.parent is RectTransform parent)
            LayoutRebuilder.MarkLayoutForRebuild(parent);
    }

    private int CurrentMinSelectCount =>
        authoritativeRequest != null
            ? authoritativeRequest.MinimumSelections
            : currentRequest != null
                ? currentRequest.MinSelectCount
                : currentTopDeckRequest.MinSelectCount;

    private int CurrentMaxSelectCount =>
        authoritativeRequest != null
            ? authoritativeRequest.MaximumSelections
            : currentRequest != null
                ? currentRequest.MaxSelectCount
                : currentTopDeckRequest.MaxSelectCount;
}
