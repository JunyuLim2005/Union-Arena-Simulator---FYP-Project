using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UACardSelectionModalUI : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private CanvasGroup canvasGroup;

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
    private readonly List<UACardSelectionOptionUI> optionUIs = new();
    private readonly UASelectionOrderState<UACardSelectionOptionUI>
        selectedOptions = new();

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
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(true);

        gameObject.SetActive(true);
        currentRequest = request;
        currentTopDeckRequest = null;
        selectedOptions.Clear();

        ClearOptions();

        if (titleText != null)
            titleText.text = request.Title;

        if (descriptionText != null)
            descriptionText.text = request.Description;

        if (confirmButtonText != null)
            confirmButtonText.text = string.IsNullOrEmpty(request.ConfirmText) ? "Confirm" : request.ConfirmText;

        if (cancelButtonText != null)
            cancelButtonText.text = string.IsNullOrEmpty(request.CancelText) ? "Cancel" : request.CancelText;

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

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(true);

        gameObject.SetActive(true);
        currentRequest = null;
        currentTopDeckRequest = request;
        selectedOptions.Clear();

        ClearOptions();

        if (titleText != null)
            titleText.text = request.Title;

        if (descriptionText != null)
            descriptionText.text = request.Description;

        if (confirmButtonText != null)
        {
            confirmButtonText.text =
                string.IsNullOrEmpty(request.ConfirmText)
                    ? "Confirm"
                    : request.ConfirmText;
        }

        if (cancelButtonText != null)
        {
            cancelButtonText.text =
                string.IsNullOrEmpty(request.CancelText)
                    ? "Cancel"
                    : request.CancelText;
        }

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
        Action callback =
            currentRequest != null
                ? currentRequest.OnCancel
                : currentTopDeckRequest?.OnCancel;

        Close();
        callback?.Invoke();
    }

    private void RefreshState()
    {
        if (currentRequest == null && currentTopDeckRequest == null)
            return;

        RefreshOptionVisuals();

        if (selectedCountText != null)
            selectedCountText.text = $"{selectedOptions.Count} / {CurrentMaxSelectCount}";

        if (confirmButton != null)
            confirmButton.interactable =
                selectedOptions.Count >= CurrentMinSelectCount;
    }

    private void RefreshOptionVisuals()
    {
        bool showOrder =
            currentTopDeckRequest != null &&
            currentTopDeckRequest.ShowSelectionOrder;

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
        gameObject.SetActive(true);

        currentRequest = null;
        currentTopDeckRequest = null;
        selectedOptions.Clear();
        ClearOptions();

        int count = cards == null ? 0 : cards.Count;

        if (titleText != null)
            titleText.text = title;

        if (descriptionText != null)
            descriptionText.text = "";

        if (selectedCountText != null)
            selectedCountText.text = count.ToString();

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        if (cancelButtonText != null)
            cancelButtonText.text = "Close";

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

    private int CurrentMinSelectCount =>
        currentRequest != null
            ? currentRequest.MinSelectCount
            : currentTopDeckRequest.MinSelectCount;

    private int CurrentMaxSelectCount =>
        currentRequest != null
            ? currentRequest.MaxSelectCount
            : currentTopDeckRequest.MaxSelectCount;
}
