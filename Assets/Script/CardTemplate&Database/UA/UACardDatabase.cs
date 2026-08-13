using UnityEngine;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;

public class UACardDatabase : BaseCardDatabase<UACardTemplate>
{
    public static UACardDatabase Instance { get; private set; }

    public GameObject CardPrefabTemplate;
    public Transform SpawnParent;

    protected override void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            LoadDataFromResources();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void LoadDataFromResources()
    {
        TextAsset jsonAsset = Resources.Load<TextAsset>("UA-Cards/ua_cards_unity");
        if (jsonAsset != null) ParseData(jsonAsset.text);
        else Debug.LogError("[Union Arena] 找不到 JSON 文件！");
    }

    protected override void ParseData(string jsonContent)
    {
        try
        {
            var loadedCards = JsonConvert.DeserializeObject<List<UACardTemplate>>(jsonContent);
            Templates = new Dictionary<string, UACardTemplate>();

            foreach (var card in loadedCards)
            {
                if (!Templates.ContainsKey(card.CardId))
                    Templates[card.CardId] = card;
                else
                    Debug.LogWarning($"[Union Arena] 跳过重复卡牌 ID: {card.CardId}");
            }
        }
        catch (System.Exception e) { Debug.LogError($"[Union Arena] 解析失败: {e.Message}"); }
    }

    public override Sprite GetCardSprite(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath) || resourcePath == "-") return null;
        string cleanPath = resourcePath.Replace(".png", "").Replace(".jpg", "");

        return Resources.Load<Sprite>("UA-Cards/" + cleanPath);
    }

    // 测试用的印卡方法
    public void PrintCardOnScreen(string targetCardId)
    {
        UACardTemplate data = GetCardData(targetCardId);
        if (data == null) return;

        GameObject newCardObj = Instantiate(CardPrefabTemplate, SpawnParent);
        UACardUI uiScript = newCardObj.GetComponent<UACardUI>();

        if (uiScript != null)
        {
            var manager = FindFirstObjectByType<UADeckBuilderUI>();
            uiScript.SetupCard(data, GetCardSprite(data.ImageUrl), manager);
        }
    }
}
