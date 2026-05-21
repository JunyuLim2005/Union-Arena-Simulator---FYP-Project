using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System.IO;

public abstract class BaseCardDatabase<T> : MonoBehaviour where T : CardTemplate
{
    // 泛型字典
    public Dictionary<string, T> Templates = new Dictionary<string, T>();
    protected Dictionary<string, Texture2D> ImageCache = new Dictionary<string, Texture2D>();

    // 让子类去实现具体的 JSON 解析
    protected abstract void ParseData(string jsonContent);

    // 留给子类的接口，获取图片
    public abstract Sprite GetCardSprite(string resourcePath);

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
    public void GetCardImage(string cardId, string imageUrl, System.Action<Texture2D> onImageLoaded)
    {
        if (ImageCache.ContainsKey(cardId))
        {
            onImageLoaded?.Invoke(ImageCache[cardId]);
            return;
        }
        StartCoroutine(DownloadOrLoadImage(cardId, imageUrl, onImageLoaded));
    }

    private IEnumerator DownloadOrLoadImage(string cardId, string url, System.Action<Texture2D> callback)
    {
        string cacheFolder = Path.Combine(Application.persistentDataPath, "CardImages");
        if (!Directory.Exists(cacheFolder)) Directory.CreateDirectory(cacheFolder);

        string filePath = Path.Combine(cacheFolder, cardId + ".png");
        Texture2D texture = null;

        if (File.Exists(filePath))
        {
            byte[] fileData = File.ReadAllBytes(filePath);
            texture = new Texture2D(2, 2);
            texture.LoadImage(fileData);
        }
        else
        {
            using (UnityWebRequest uwr = UnityWebRequestTexture.GetTexture(url))
            {
                yield return uwr.SendWebRequest();
                if (uwr.result == UnityWebRequest.Result.Success)
                {
                    texture = DownloadHandlerTexture.GetContent(uwr);
                    File.WriteAllBytes(filePath, texture.EncodeToPNG());
                }
            }
        }

        if (texture != null)
        {
            ImageCache[cardId] = texture;
            callback?.Invoke(texture);
        }
    }
}