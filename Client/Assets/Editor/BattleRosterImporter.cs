#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Preserve the roster, featured pose and augment portrait grids at their native dimensions.
internal sealed class BattleRosterImporter : AssetPostprocessor
{
    // Reimport the original front sheets as well as newly added directions.
    public override uint GetVersion() => 1;

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Battle/Roster/", System.StringComparison.Ordinal)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        SetMobileFormat(importer, "Android", TextureImporterFormat.ETC2_RGBA8);
        SetMobileFormat(importer, "iPhone", TextureImporterFormat.ASTC_6x6);
    }

    private static void SetMobileFormat(TextureImporter importer, string platform, TextureImporterFormat format)
    {
        var settings = importer.GetPlatformTextureSettings(platform);
        settings.name = platform;
        settings.overridden = true;
        settings.maxTextureSize = importer.maxTextureSize;
        settings.textureCompression = TextureImporterCompression.Compressed;
        settings.format = format;
        settings.allowsAlphaSplitting = false;
        importer.SetPlatformTextureSettings(settings);
    }
}
#endif
