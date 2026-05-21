using UnityEngine;
using UnityEditor;

public class CardTextureImporter : AssetPostprocessor
{
    // 只处理这个路径下的图片，按需修改
    private const string TARGET_PATH = "Assets/Resources/UA-Cards";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(TARGET_PATH)) return;

        TextureImporter importer = (TextureImporter)assetImporter;

        // ── Texture Type ──────────────────────────
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;

        // ── Sprite 设置 ───────────────────────────
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        settings.spritePixelsPerUnit = 100;
        settings.spriteMeshType = SpriteMeshType.Tight;
        settings.spriteExtrude = 1;
        settings.spritePivot = new Vector2(0.5f, 0.5f);
        settings.alphaIsTransparency = true;

        importer.SetTextureSettings(settings);

        // ── Advanced ──────────────────────────────
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 1;
        importer.mipmapEnabled = false;
        importer.isReadable = false;

        // ── Default 平台设置 ──────────────────────
        var defaultSettings = new TextureImporterPlatformSettings
        {
            name = "DefaultTexturePlatform",
            overridden = false,   // 使用 Default，不 override
            maxTextureSize = 2048,
            resizeAlgorithm = TextureResizeAlgorithm.Mitchell,
            format = TextureImporterFormat.Automatic,
            compressionQuality = (int)TextureCompressionQuality.Normal,
            textureCompression = TextureImporterCompression.Uncompressed  // Compression: None
        };
        importer.SetPlatformTextureSettings(defaultSettings);

        Debug.Log($"[CardTextureImporter] 自动设置完成: {assetPath}");
    }
}