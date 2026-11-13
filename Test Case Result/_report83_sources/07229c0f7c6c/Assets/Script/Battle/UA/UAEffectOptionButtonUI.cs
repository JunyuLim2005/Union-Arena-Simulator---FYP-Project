using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UAEffectOptionButtonUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private TMP_Text indexText;
    [SerializeField] private TMP_Text optionText;
    [SerializeField] private Button button;
    [SerializeField] private Image background;

    [SerializeField] private Color normalColor = new Color(0.08f, 0.09f, 0.12f, 0.95f);
    [SerializeField] private Color hoverColor = new Color(0.16f, 0.22f, 0.32f, 0.95f);

    private UAEffectRule optionRule;
    private Action<UAEffectRule> onClicked;

    public void Init(int index, UAEffectRule rule, Action<UAEffectRule> callback)
    {
        optionRule = rule;
        onClicked = callback;

        if (indexText != null)
            indexText.text = index.ToString();

        if (optionText != null)
            optionText.text = string.IsNullOrEmpty(rule.DisplayText) ? rule.RuleId : rule.DisplayText;

        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked?.Invoke(optionRule));
        }

        SetHover(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetHover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHover(false);
    }

    private void SetHover(bool hover)
    {
        if (background != null)
            background.color = hover ? hoverColor : normalColor;
    }
}