using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UAOptionSelectionModalUI : MonoBehaviour
{
    public static UAOptionSelectionModalUI Instance { get; private set; }

    [Header("Root")]
    [SerializeField] private CanvasGroup canvasGroup;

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
    private Action<UAEffectRule> onSelected;
    private int selectedIndex = 0;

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
            cancelButton.onClick.AddListener(Close);

        Hide();
    }

    public void Open(string title, IReadOnlyList<UAEffectRule> options, Action<UAEffectRule> onOptionSelected, bool allowCancel = false)
    {
        currentOptions = options;
        onSelected = onOptionSelected;
        selectedIndex = 0;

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
    }

    private void SelectTab(int index)
    {
        if (currentOptions == null || currentOptions.Count == 0)
            return;

        selectedIndex = Mathf.Clamp(index, 0, currentOptions.Count - 1);

        for (int i = 0; i < spawnedTabs.Count; i++)
            spawnedTabs[i].SetSelected(i == selectedIndex);

        UAEffectRule selectedRule = currentOptions[selectedIndex];

        if (effectText != null)
            effectText.text = string.IsNullOrEmpty(selectedRule.DisplayText)
                ? selectedRule.RuleId
                : selectedRule.DisplayText;
    }

    private void Confirm()
    {
        if (currentOptions == null || currentOptions.Count == 0)
            return;

        UAEffectRule selectedRule = currentOptions[selectedIndex];
        Action<UAEffectRule> callback = onSelected;

        Close();

        callback?.Invoke(selectedRule);
    }
    private void Close()
    {
        ClearTabs();
        currentOptions = null;
        onSelected = null;
        Hide();
    }

    private void Show()
    {
        gameObject.SetActive(true);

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