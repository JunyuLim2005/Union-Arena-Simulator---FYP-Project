using UnityEngine;
using UnityEditor;

public class ReimportCardTextures
{
    [MenuItem("Tools/重新导入所有卡图")]
    public static void ReimportAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D",
            new[] { "Assets/Resources/UA-Cards" });

        int total = guids.Length;
        int count = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            count++;

            EditorUtility.DisplayProgressBar(
                "重新导入卡图",
                $"({count}/{total}) {path}",
                (float)count / total
            );
        }

        EditorUtility.ClearProgressBar();
        AssetDatabase.SaveAssets();
        Debug.Log($"[ReimportCardTextures] 完成！共处理 {count} 张图片。");
    }
}