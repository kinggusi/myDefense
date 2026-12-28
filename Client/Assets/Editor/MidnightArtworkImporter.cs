#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Only the Midnight illustrations and icons. Never edits .meta text.</summary>
public sealed class MidnightArtworkImporter : AssetPostprocessor
{
    public const int ImportVersion=6;
    private const string ShopCrystal="Assets/Resources/Lobby/Midnight/gacha-prism-cutout-v5.png";
    private const string StatusIcons="Assets/Resources/Lobby/Midnight/status-material-icons-v3.png";
    private const string ShopIcons="Assets/Resources/Lobby/Midnight/shop-item-icons-v4.png";
    private const string GoldStack="Assets/Resources/"+MidnightShopIconAtlas.GoldStackResource+".png";
    public override uint GetVersion() => ImportVersion;
    private static readonly string[] paths={
        "Assets/Resources/Lobby/Midnight/PanelArt/home.png",
        "Assets/Resources/Lobby/Midnight/PanelArt/growth.png",
        "Assets/Resources/Lobby/Midnight/PanelArt/social.png",
        "Assets/Resources/Lobby/Midnight/PanelArt/clan.png",
        "Assets/Resources/Lobby/Midnight/PanelArt/coop.png",
        "Assets/Resources/Lobby/Midnight/PanelArt/start.png",
        "Assets/Resources/Lobby/Midnight/observatory-background.png",
        "Assets/Resources/Lobby/Midnight/gacha-prism.png",
        "Assets/Resources/Lobby/Midnight/neptune-observatory.png",
        StatusIcons,ShopIcons,GoldStack,
        "Assets/Resources/Lobby/Midnight/main-observatory-v4.png",
        ShopCrystal,
        "Assets/Resources/Lobby/Midnight/upgrade-lab-background-v1.png"};
    public static System.Collections.Generic.IEnumerable<string> ArtworkPaths
    {get{foreach(string path in paths)yield return path;}}
    public static bool IsMidnightArtwork(string path)=>System.Array.IndexOf(paths,path)>=0;
    private void OnPreprocessTexture()
    {
        if(!IsMidnightArtwork(assetPath))return;
        var importer=(TextureImporter)assetImporter;
        importer.textureType=TextureImporterType.Default;
        importer.npotScale=TextureImporterNPOTScale.None;
        importer.maxTextureSize=assetPath==GoldStack?256:2048;
        importer.wrapMode=TextureWrapMode.Clamp;
        // The transparent hero and padded icons are minified up to 30x on phones.
        bool icon=assetPath==StatusIcons||assetPath==ShopIcons||assetPath==GoldStack;
        bool minified=assetPath==ShopCrystal||icon;
        importer.filterMode=minified?FilterMode.Trilinear:FilterMode.Bilinear;
        importer.mipmapEnabled=minified;
        if(icon)importer.alphaIsTransparency=true;
        importer.isReadable=false;
        importer.sRGBTexture=true;
        // Source widths/heights are not block-compression multiples.
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.alphaSource=TextureImporterAlphaSource.FromInput;
    }
}
#endif
