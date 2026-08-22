using FYP.CardContent;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public abstract class BaseDeckBuilderUI<T> : MonoBehaviour where T : CardTemplate
{
    [Header("通用 UI 引用")]
    public Transform libraryContentParent;
    public GameObject cardPrefab;

    [Header("通用详情面板")]
    public Image bigCardImage;
    public TextMeshProUGUI cardNameText;
    public TextMeshProUGUI cardEffectText;

    [Header("通用搜索框")]
    public TMP_InputField searchInput;
    public Button searchButton;

    [Header("卡组区域")]
    public Transform deckContentParent;    // 卡组列表的ScrollView Content
    public GameObject deckCardPrefab;      // 卡组里显示的卡牌Prefab（可以更小）
    public TextMeshProUGUI deckCountText;  // 显示 "20/50" 这种数量
    protected virtual void Start()
    {
        if (searchButton != null) searchButton.onClick.AddListener(ApplyFilters);
        OnInit();
        Invoke(nameof(ApplyFilters), 0.5f);
    }
    protected virtual void RefreshDeckUI() { }
    protected abstract void OnInit();
    protected abstract bool IsCardMatchFilters(T data, string searchKeyword);
    protected abstract IEnumerable<T> GetCardTemplates();
    protected abstract string GetFormattedEffect(T data);
    protected abstract void SetupCardUI(GameObject cardObj, T data);

    public virtual void ApplyFilters()
    {
        foreach (Transform child in libraryContentParent) Destroy(child.gameObject);

        string keyword = searchInput != null ? searchInput.text.ToLower().Trim() : "";
        int count = 0;

        foreach (var data in GetCardTemplates())
        {
            if (IsCardMatchFilters(data, keyword))
            {
                if (count >= 150) break;
                GameObject newCard = Instantiate(cardPrefab, libraryContentParent);
                SetupCardUI(newCard, data);
                count++;
            }
        }
    }

    public virtual void ShowCardDetail(T data)
    {
        if (bigCardImage != null)
        {
            bigCardImage.color = Color.white;
            bigCardImage.preserveAspect = true;
            CardArtBinder binder = GetComponent<CardArtBinder>() ??
                gameObject.AddComponent<CardArtBinder>();
            binder.Bind(bigCardImage, data.ImageUrl);
        }

        if (cardNameText != null) cardNameText.text = data.Name;
        if (cardEffectText != null) cardEffectText.text = GetFormattedEffect(data);

        Canvas.ForceUpdateCanvases();
        if (cardEffectText != null && cardEffectText.transform.parent != null)
        {
            RectTransform rt = cardEffectText.transform.parent.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = Vector2.zero;
        }
    }

    // 供 CardUI 调用的接口
    public virtual void AddCardToDeck(string cardId) { }

    public virtual void RemoveCardFromDeck(string cardId) { }
}
