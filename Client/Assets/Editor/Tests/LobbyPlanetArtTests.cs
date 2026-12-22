using MyDefense.Battle.Runtime;
using MyDefense.Lobby;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyPlanetArtTests
{
    [TestCase(1080, 1325)]
    [TestCase(1080, 1565)]
    [TestCase(1080, 1805)]
    public void WindowPreservesGlobeAndUsesEachCanonicalSelection(int width, int height)
    {
        var root = new GameObject("WindowFixture",typeof(RectTransform));
        try
        {
            var body = (RectTransform)root.transform;
            body.sizeDelta = new Vector2(width,height);
            var image = MidnightLobbyTheme.Art(body,"MidnightPlanet",MidnightLobbyTheme.MainResource,.04f,.31f,.96f,1);
            var art = image.gameObject.AddComponent<LobbyPlanetArt>();
            var plate = ShopCatalogView.Rect("Plate",body);
            art.Initialize(body,plate);
            art.Fit(body.rect.size);
            Assert.IsFalse(image.raycastTarget);
            Assert.That(image.material.shader.name,Is.EqualTo("MyDefense/UI/PlanetWindow"));
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(image.material.shader));
            Assert.Greater(image.uvRect.yMax,.875f);
            var record = plate.Find("WaveRecord").GetComponent<Image>();
            var maps = PlanetContentCatalog.CanonicalMapIds;
            for (int i=0; i<maps.Count; i++)
            {
                art.Select(maps[i], true, 42, 80);
                Assert.That(image.material.GetFloat("_Planet"),Is.EqualTo((float)i));
                Assert.IsTrue(record.enabled);
                Assert.That(record.rectTransform.anchorMax.x,Is.EqualTo(42f/80f).Within(.001f));
                art.Select(maps[i], false, 42, 80);
                Assert.IsFalse(record.enabled);
            }
            foreach (var graphic in body.GetComponentsInChildren<Graphic>())
                Assert.False(graphic.raycastTarget,graphic.name);
            Object.DestroyImmediate(art);
            Assert.AreEqual(Graphic.defaultGraphicMaterial,image.material);
            int children = body.childCount;
            image.gameObject.AddComponent<LobbyPlanetArt>().Initialize(body,plate);
            Assert.AreEqual(children,body.childCount);
            Assert.AreEqual(1,plate.childCount);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
