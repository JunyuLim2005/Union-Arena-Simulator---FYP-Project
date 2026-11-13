using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UAEffectOptionTabUI : MonoBehaviour
{
    [SerializeField] private TMP_Text indexText;
    [SerializeField] private Button button;
    [SerializeField] private Image background;

    [SerializeField] private Color normalColor = new Color(0.06f, 0.08f, 0.10f, 0.95f);
    [SerializeField] private Color selectedColor = new Color(0.58f, 0.85f, 0.05f, 1f);

    private int index;
    private Action<int> onClicked;

    public void Init(int optionIndex, Action<int> callback)
    {
        index = optionIndex;
        onClicked = callback;

        if (indexText != null)
            indexText.text = (index + 1).ToString();

        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked?.Invoke(index));
        }

        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        if (background != null)
            background.color = selected ? selectedColor : normalColor;
    }

    public void SetInteractionEnabled(bool enabled)
    {
        if (button != null)
            button.interactable = enabled;
    }
}
