using UnityEngine;
using System.Collections.Generic;

public abstract class BaseBattleManager<T> : MonoBehaviour where T : CardTemplate
{
    [Header("通用战场区域与预制体")]
    public Transform playerHandArea;
    public GameObject battleCardPrefab;

    [Header("测试卡组")]
    public List<string> testDeckIds = new List<string>();

    protected virtual void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            DrawStartingHand();
        }
    }

    public virtual void DrawStartingHand()
    {
        // 清理旧手牌
        foreach (Transform child in playerHandArea) Destroy(child.gameObject);

        for (int i = 0; i < 5; i++)
        {
            if (i >= testDeckIds.Count) break;

            string cardId = testDeckIds[i];
            T data = GetCardData(cardId);
            if (data == null) continue;

            GameObject newCard = Instantiate(battleCardPrefab, playerHandArea);
            BaseBattleCardUI<T> cardUI = newCard.GetComponent<BaseBattleCardUI<T>>();

            if (cardUI != null)
            {
                Sprite cardSprite = GetCardSprite(data);
                cardUI.Init(data, cardSprite);
            }
        }
    }

    // 抽象方法：从对应游戏的 Database 获取数据
    protected abstract T GetCardData(string cardId);
    protected abstract Sprite GetCardSprite(T data);
}