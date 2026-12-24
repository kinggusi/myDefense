#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

internal sealed class BattleHudTextureImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Battle/Presentation/Hud", System.StringComparison.Ordinal)) return;
        var settings = (TextureImporter)assetImporter;
        settings.textureType = TextureImporterType.Default;
        settings.npotScale = TextureImporterNPOTScale.None;
        settings.textureCompression = TextureImporterCompression.Uncompressed;
        settings.alphaIsTransparency = true;
        settings.wrapMode = TextureWrapMode.Clamp;
        settings.mipmapEnabled = true;
        settings.filterMode = FilterMode.Trilinear;
    }
}
#endif
