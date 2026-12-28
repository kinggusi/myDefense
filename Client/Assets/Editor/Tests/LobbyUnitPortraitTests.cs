using System;
using System.IO;
using System.Linq;
using GachaShop.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyUnitPortraitTests
{
    [Test] public void MidnightMissingPortraitUsesOnlyMatchingFrontAndRetainsAuthoredLegend()
    {
        var catalog=Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath);
        Assert.AreSame(catalog.Find(1,"LEGEND"),LobbyUnitPortraitCatalog.ForDisplay(1,"LEGEND",catalog));
        Assert.IsNull(LobbyUnitPortraitCatalog.ForDisplay(1,"NORMAL",catalog));
        Assert.IsNull(LobbyUnitPortraitCatalog.ForDisplay(MyDefense.Battle.Presentation.BattleRosterArt.Count + 1,"MYTHIC",catalog));
        var front=LobbyUnitPortraitCatalog.ForDisplay(22,"NORMAL",catalog);
        Assert.NotNull(front);
        Assert.AreSame(Resources.Load<Texture2D>("Battle/Roster/Normal"),front.texture);
        Assert.AreEqual(0,front.rect.x);
        Assert.AreEqual(front.texture.height,front.rect.yMax);
        Assert.AreSame(front,LobbyUnitPortraitCatalog.ForDisplay(22,"NORMAL",catalog));
        Assert.NotNull(LobbyUnitPortraitCatalog.ForDisplay(29,"MYTHIC",catalog));
    }

    [TestCase(41, 0)] [TestCase(42, 1)] [TestCase(43, 2)] [TestCase(44, 3)]
    public void MythicFallbackUsesCorrectLastRowPortraitAndCachesByIdentity(int id, int column)
    {
        var atlas = Resources.Load<Texture2D>("Battle/Roster/AugmentPortraits");
        Assert.NotNull(atlas);
        var portrait = LobbyUnitPortraitCatalog.ForDisplay(id, "MYTHIC", null);
        Assert.NotNull(portrait);
        Assert.AreSame(atlas, portrait.texture);
        float size = atlas.width / 4f;
        Assert.AreEqual(new Rect(column * size, 0, size, size), portrait.rect);
        Assert.IsNull(LobbyUnitPortraitCatalog.ForDisplay(id, "LEGEND", null));
        Assert.AreSame(portrait, LobbyUnitPortraitCatalog.ForDisplay(id, "MYTHIC", null));
    }

    private const long UnmappedId = long.MaxValue;
    [Serializable] private sealed class CanonicalDocument { public CanonicalAlien[] values; }
    [Serializable] private sealed class CanonicalAlien { public long alienId; public string grade; public string name; }

    [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
    public void LegendaryPortraitMatchesCanonicalIdentityAndPreservesSourceCanvas(int id)
    {
        var catalog = Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath);
        Assert.That(catalog, Is.Not.Null);
        string path = LobbyUnitPortraitAssetBuilder.ArtPath + LobbyUnitPortraitAssetBuilder.FileNames[id - 1];
        Sprite sprite = catalog.Find(id, "LEGEND");
        Assert.That(sprite, Is.Not.Null);
        Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo(path));
        Assert.That(catalog.Find(id, "LEGENDARY"), Is.SameAs(sprite));
        Assert.That(catalog.Find(id, "NORMAL"), Is.Null);
        var canonical = JsonUtility.FromJson<CanonicalDocument>("{\"values\":" +
            File.ReadAllText("Assets/StreamingAssets/Balance/generated/alien-spec.json") + "}");
        var alien = canonical.values.Single(a => a.alienId == id);
        Assert.That(alien.grade, Is.EqualTo("LEGEND"));
        Assert.That(alien.name, Is.EqualTo("LEGEND " + id));
        Assert.That(sprite.rect, Is.EqualTo(new Rect(0, 0, sprite.texture.width, sprite.texture.height)));
        Assert.That(sprite.texture.width, Is.LessThanOrEqualTo(512));
        Assert.That(sprite.rect.width, Is.EqualTo(sprite.rect.height));
        Assert.That(sprite.pivot, Is.EqualTo(sprite.rect.size * .5f));
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
        Assert.That(importer.alphaSource, Is.EqualTo(TextureImporterAlphaSource.FromInput));
        Assert.That(importer.alphaIsTransparency, Is.True);
        Assert.That(importer.mipmapEnabled, Is.False);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True);
            Assert.That(texture.width, Is.EqualTo(1254));
            Assert.That(texture.height, Is.EqualTo(1254));
            var pixels = texture.GetPixels32();
            Assert.That(pixels.Any(p => p.a == 0), Is.True, "Transparent background retained");
            Assert.That(pixels.Any(p => p.a == 255), Is.True, "Opaque subject retained");
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
    }

    [Test]
    public void CardRebindingClearsMappedPortraitAndPreservesFallbackSelectionAndTexts()
    {
        WithCard(card =>
        {
            long selected = -1;
            card.SetData(Data(1, "LEGEND"), id => selected = id);
            Assert.That(card.portraitImage.sprite, Is.Not.Null);
            Assert.That(card.portraitImage.enabled, Is.True);
            Assert.That(card.portraitImage.preserveAspect, Is.True);
            Assert.That(card.portraitFallbackText.gameObject.activeSelf, Is.False);
            Assert.That(card.text_Name.text, Is.EqualTo("unchanged name"));
            Assert.That(card.text_Level.text, Is.EqualTo("Lv.13"));
            Assert.That(card.text_Pieces.text, Is.EqualTo("4/15"));
            Assert.That(card.text_Grade.color, Is.EqualTo((Color)new Color32(0x42, 0xe8, 0x87, 255)));
            card.GetComponent<Button>().onClick.Invoke();
            Assert.That(selected, Is.EqualTo(1));
            card.SetData(Data(UnmappedId, "UNIQUE"), id => selected = id);
            Assert.That(card.portraitImage.sprite, Is.Null);
            Assert.That(card.portraitImage.enabled, Is.False);
            Assert.That(card.portraitFallbackText.gameObject.activeSelf, Is.True);
            Assert.That(card.portraitFallbackText.text, Is.EqualTo("U"));
            card.GetComponent<Button>().onClick.Invoke();
            Assert.That(selected, Is.EqualTo(UnmappedId));
        });
    }

    [Test]
    public void UnmappedCardRestoresExistingAuthoredSpriteAfterLegendaryRebind()
    {
        var texture = new Texture2D(8, 16);
        var original = Sprite.Create(texture, new Rect(0, 0, 8, 16), Vector2.one * .5f);
        try
        {
            WithCard(card =>
            {
                card.portraitImage.sprite = original;
                card.SetData(Data(UnmappedId, "UNIQUE"), null);
                Assert.That(card.portraitImage.sprite, Is.SameAs(original));
                card.SetData(Data(2, "LEGEND"), null);
                Assert.That(card.portraitImage.sprite, Is.Not.SameAs(original));
                card.SetData(Data(UnmappedId, "UNIQUE"), null);
                Assert.That(card.portraitImage.sprite, Is.SameAs(original));
                Assert.That(card.portraitFallbackText.gameObject.activeSelf, Is.False);
            });
        }
        finally { UnityEngine.Object.DestroyImmediate(original); UnityEngine.Object.DestroyImmediate(texture); }
    }

    [Test]
    public void GachaSingleAndTenDrawCardsSharePortraitAndClearItWhenReused()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shop/GachaScreen.prefab");
        var instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var cards = instance.GetComponentsInChildren<GachaResultCardView>(true);
            Assert.That(cards.Length, Is.EqualTo(11));
            var expected = Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath).Find(1, "LEGEND");
            Assert.That(expected, Is.Not.Null);
            foreach (var card in cards)
            {
                var draw = new GachaDraw {alienId = 1, grade = "LEGEND"};
                card.Bind(draw, new GachaReward {newlyUnlocked = true, occurrenceCount = 2, piecesAdded = 9, currentLevel = 3, currentPieces = 17});
                var portrait = card.transform.Find("UnitPortrait").GetComponent<Image>();
                Assert.That(portrait.sprite, Is.SameAs(expected));
                Assert.That(portrait.enabled && portrait.preserveAspect && !portrait.raycastTarget, Is.True);
                var grade = card.transform.Find("GradeText").GetComponent<Text>();
                var id = card.transform.Find("AlienIdText").GetComponent<Text>();
                var status = card.transform.Find("StatusText").GetComponent<Text>();
                Assert.That(grade.text, Is.EqualTo("LEGEND"));
                Assert.That(id.text, Is.EqualTo("Alien 1"));
                Assert.That(status.text, Is.EqualTo("신규 획득\n획득 2회 / 조각 +9\nLv.3 / 조각 17"));
                Assert.That(portrait.rectTransform.rect.height, Is.GreaterThan(60f));
                Assert.That(grade.rectTransform.anchorMin.y, Is.GreaterThanOrEqualTo(portrait.rectTransform.anchorMax.y));
                Assert.That(portrait.rectTransform.anchorMin.y, Is.GreaterThanOrEqualTo(id.rectTransform.anchorMax.y));
                Assert.That(id.rectTransform.anchorMin.y, Is.GreaterThanOrEqualTo(status.rectTransform.anchorMax.y));
                card.Hide();
                card.Bind(new GachaDraw {alienId = 1, grade = "NORMAL"}, null);
                Assert.That(portrait.enabled, Is.False);
                Assert.That(portrait.sprite, Is.Null);
                Assert.That(status.text, Is.Empty);
                card.Bind(draw, null);
                Assert.That(portrait.enabled && portrait.sprite == expected, Is.True);
                Assert.That(card.transform.Cast<Transform>().Count(t => t.name == "UnitPortrait"), Is.EqualTo(1));
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }

    [Test]
    public void UnknownIdentityOrMissingEntryKeepsSafeFallback()
    {
        var catalog = ScriptableObject.CreateInstance<LobbyUnitPortraitCatalog>();
        try
        {
            catalog.entries = new[] { new LobbyUnitPortraitCatalog.Entry { alienId = 1, grade = "LEGEND" }, null };
            Assert.That(catalog.Find(1, "LEGEND"), Is.Null);
            Assert.That(catalog.Find(999, null), Is.Null);
            catalog.entries = null;
            Assert.That(catalog.Find(1, "LEGEND"), Is.Null);
        }
        finally { UnityEngine.Object.DestroyImmediate(catalog); }
    }

    private static AlienInventoryDto Data(long id, string grade)
    {
        return new AlienInventoryDto { id = id, grade = grade, name = "unchanged name", owned = true,
            level = 13, pieces = 4, requiredPieces = 15 };
    }

    private static void WithCard(Action<UnitCardUI> action)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Lobby/UnitCard.prefab");
        Assert.That(prefab, Is.Not.Null);
        var instance = UnityEngine.Object.Instantiate(prefab);
        try { action(instance.GetComponent<UnitCardUI>()); }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }
}
