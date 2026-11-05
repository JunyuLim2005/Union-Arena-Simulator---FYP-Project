using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UAOptionSelectionModalUI : MonoBehaviour,
    IUAEffectOptionSelectionView
{
    public static UAOptionSelectionModalUI Instance { get; private set; }

    [Header("Root")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private UACollapsiblePanel collapsiblePanel;

    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text effectText;

    [Header("Tabs")]
    [SerializeField] private Transform tabContent;
    [SerializeField] private UAEffectOptionTabUI tabPrefab;

    [Header("Buttons")]
    [SerializeField] private Button okButton;
    [SerializeField] private Button cancelButton;

    private readonly List<UAEffectOptionTabUI> spawnedTabs = new();
    private IReadOnlyList<UAEffectRule> currentOptions;
    private UAEffectOptionSelectionRequest authoritativeRequest;
    private Action<UAEffectRule> onSelected;
    private Action<string> onAuthoritativeSelected;
    private Action onAuthoritativeCancel;
    private int selectedIndex = 0;
    private bool allowCancel;
    private bool interactionEnabled = true;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (okButton != null)
            okButton.onClick.AddListener(Confirm);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(Cancel);

        Hide();
    }

    public void Open(string title, IReadOnlyList<UAEffectRule> options, Action<UAEffectRule> onOptionSelected, bool allowCancel = false)
    {
        authoritativeRequest = null;
        onAuthoritativeSelected = null;
        onAuthoritativeCancel = null;
        currentOptions = options;
        onSelected = onOptionSelected;
        selectedIndex = 0;
        this.allowCancel = allowCancel;

        ClearTabs();

        if (titleText != null)
            titleText.text = string.IsNullOrEmpty(title) ? "Select effect" : title;

        if (cancelButton != null)
            cancelButton.gameObject.SetActive(allowCancel);

        if (currentOptions != null)
        {
            for (int i = 0; i < currentOptions.Count; i++)
            {
                UAEffectOptionTabUI tab = Instantiate(tabPrefab, tabContent);
                tab.Init(i, SelectTab);
                spawnedTabs.Add(tab);
            }
        }

        SelectTab(0);
        Show();
        SetInteractionEnabled(true);
    }

    public void Open(UAEffectOptionSelectionRequest request,
        Action<string> onSelected, Action onCancel)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        bool sameOperation = authoritativeRequest != null &&
            authoritativeRequest.OperationId == request.OperationId;
        if (!sameOperation)
        {
            ClearTabs();
            selectedIndex = 0;
            onAuthoritativeSelected = onSelected;
            onAuthoritativeCancel = onCancel;
            interactionEnabled = true;
        }
        currentOptions = null;
        this.onSelected = null;
        authoritativeRequest = request;
        allowCancel = request.AllowCancel;

        if (titleText != null)
            titleText.text = string.IsNullOrEmpty(request.Title)
                ? "Select effect"
                : request.Title;
        if (cancelButton != null)
            cancelButton.gameObject.SetActive(request.AllowCancel);

        for (int index = spawnedTabs.Count; index < request.Options.Count; index++)
        {
            UAEffectOptionTabUI tab = Instantiate(tabPrefab, tabContent);
            tab.Init(index, SelectTab);
            spawnedTabs.Add(tab);
        }
        for (int index = 0; index < spawnedTabs.Count; index++)
            spawnedTabs[index].gameObject.SetActive(index < request.Options.Count);

        SelectTab(selectedIndex);
        Show();
        SetInteractionEnabled(interactionEnabled);
        collapsiblePanel?.BeginOperation(request.OperationId, request.Title,
            $"{(request.Options.Count == 0 ? 0 : selectedIndex + 1)}/{request.Options.Count}");
    }

    private void SelectTab(int index)
    {
        int optionCount = authoritativeRequest?.Options.Count ??
            currentOptions?.Count ?? 0;
        if (optionCount == 0)
            return;

        selectedIndex = Mathf.Clamp(index, 0, optionCount - 1);

        for (int i = 0; i < spawnedTabs.Count; i++)
            spawnedTabs[i].SetSelected(i == selectedIndex);

        if (effectText != null)
        {
            if (authoritativeRequest != null)
            {
                effectText.text =
                    authoritativeRequest.Options[selectedIndex].Text;
            }
            else
            {
                UAEffectRule selectedRule = currentOptions[selectedIndex];
                effectText.text = selectedRule.RuleId switch
                {
                    "eva_085r_option_bp_1000" =>
                        "Give another character BP +1000 this turn",
                    "eva_085r_option_move_line" =>
                        "Move one of your characters to another line",
                    _ => string.IsNullOrEmpty(selectedRule.DisplayText)
                        ? selectedRule.RuleId
                        : selectedRule.DisplayText
                };
            }
        }
        if (authoritativeRequest != null)
            collapsiblePanel?.UpdateStatus(authoritativeRequest.Title,
                $"{selectedIndex + 1}/{optionCount}");
    }

    private void Confirm()
    {
        if (authoritativeRequest != null)
        {
            if (!interactionEnabled || authoritativeRequest.Options.Count == 0)
                return;
            string token = authoritativeRequest.Options[selectedIndex].Token;
            Action<string> authoritativeCallback = onAuthoritativeSelected;
            authoritativeCallback?.Invoke(token);
            return;
        }

        if (currentOptions == null || currentOptions.Count == 0)
            return;

        UAEffectRule selectedRule = currentOptions[selectedIndex];
        Action<UAEffectRule> callback = onSelected;

        Close();

        callback?.Invoke(selectedRule);
    }

    public void SetTutorialActivationRequired(bool required)
    {
        if (cancelButton != null) cancelButton.gameObject.SetActive(!required && allowCancel);
    }

    private void Cancel()
    {
        if (authoritativeRequest != null)
        {
            if (!interactionEnabled || !allowCancel)
                return;
            onAuthoritativeCancel?.Invoke();
            return;
        }

        Close();
    }

    public void Close()
    {
        ClearTabs();
        currentOptions = null;
        authoritativeRequest = null;
        onSelected = null;
        onAuthoritativeSelected = null;
        onAuthoritativeCancel = null;
        collapsiblePanel?.EndOperation();
        allowCancel = false;
        Hide();
    }

    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
        if (okButton != null)
            okButton.interactable = enabled;
        if (cancelButton != null)
            cancelButton.interactable = enabled &&
                allowCancel;
        foreach (UAEffectOptionTabUI tab in spawnedTabs)
            tab.SetInteractionEnabled(enabled);
        if (canvasGroup != null)
            canvasGroup.interactable = enabled;
    }

    private void Show()
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
    }

    private void Hide()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void ClearTabs()
    {
        foreach (UAEffectOptionTabUI tab in spawnedTabs)
        {
            if (tab != null)
                Destroy(tab.gameObject);
        }

        spawnedTabs.Clear();

        if (tabContent == null)
            return;

        foreach (Transform child in tabContent)
        {
            Destroy(child.gameObject);
        }
    }
}
