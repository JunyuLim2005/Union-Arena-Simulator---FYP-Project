using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public abstract class BaseCardDatabase<T> : MonoBehaviour where T : CardTemplate
{
    // 泛型字典
    public Dictionary<string, T> Templates = new Dictionary<string, T>();

    // 让子类去实现具体的 JSON 解析
    protected abstract void ParseData(string jsonContent);

    public T GetCardData(string cardId)
    {
        if (Templates.TryGetValue(cardId, out T data)) return data;
        return null;
    }

    // --- 以下是你原本完美的网络图片缓存逻辑，完全保留且通用 ---
    public IEnumerator FetchCardDataRoutine(string dataUrl)
    {
        using (UnityWebRequest request = UnityWebRequest.Get(dataUrl))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("获取卡牌数据失败: " + request.error);
                yield break;
            }
            ParseData(request.downloadHandler.text);
        }
    }

    protected abstract void Awake();
}
