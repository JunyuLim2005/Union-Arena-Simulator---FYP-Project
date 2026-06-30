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
    private readonly List<UACardSelectionOptionUI> optionUIs = new();
    private readonly List<UACardSelectionOptionUI> selectedOptions = new();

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
        gameObject.SetActive(true);
        currentRequest = request;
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

    public void ToggleSelection(UACardSelectionOptionUI option)
    {
        if (option == null)
            return;

        if (selectedOptions.Contains(option))
        {
            selectedOptions.Remove(option);
            option.SetSelected(false);
        }
        else
        {
            if (selectedOptions.Count >= currentRequest.MaxSelectCount)
            {
                UACardSelectionOptionUI oldOption = selectedOptions[0];
                selectedOptions.RemoveAt(0);
                oldOption.SetSelected(false);
            }

            selectedOptions.Add(option);
            option.SetSelected(true);
        }

        RefreshState();
    }

    private void Confirm()
    {
        if (currentRequest == null)
            return;

        if (selectedOptions.Count < currentRequest.MinSelectCount)
        {
            Debug.LogWarning("[SelectionModal] Not enough cards selected.");
            return;
        }

        List<UABattleCardUI> selectedCards = new();

        foreach (UACardSelectionOptionUI option in selectedOptions)
        {
            selectedCards.Add(option.SourceCard);
        }

        currentRequest.OnConfirm?.Invoke(selectedCards);
        Close();
    }

    private void Cancel()
    {
        currentRequest?.OnCancel?.Invoke();
        Close();
    }

    private void RefreshState()
    {
        if (currentRequest == null)
            return;

        if (selectedCountText != null)
            selectedCountText.text = $"{selectedOptions.Count} / {currentRequest.MaxSelectCount}";

        if (confirmButton != null)
            confirmButton.interactable = selectedOptions.Count >= currentRequest.MinSelectCount;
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

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        gameObject.SetActive(false);
    }
}