using Fusion;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Assert = NUnit.Framework.Assert;

public sealed class BattleProjectilePrefabTests
{
    private const string ProjectilePath = "Assets/Prefabs/Battle/BattleProjectile.prefab";

    [Test]
    public void StandardDartReplacesTheWhiteSphereWithoutChangingTheNetworkCollider()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
        Assert.That(prefab.GetComponent<MeshRenderer>().enabled, Is.False,
            "The white primitive must never be drawn, including the first render frame.");
        Assert.That(prefab.GetComponent<SphereCollider>().radius, Is.EqualTo(.5f));
        Assert.That(prefab.GetComponent<SphereCollider>().enabled, Is.True);
        Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one));
        var sprites = prefab.GetComponentsInChildren<SpriteRenderer>(true);
        Assert.That(sprites, Has.Length.EqualTo(1));
        Assert.That(AssetDatabase.GetAssetPath(sprites[0].sprite),
            Is.EqualTo("Assets/Art/Battle/Effects/StandardPlasmaDart.png"));
    }

    [Test]
    public void BasicDartReachesTheVisibleContactAndRestartsAtTheNextLaunch()
    {
        var projectile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath));
        try
        {
            var view = projectile.GetComponentInChildren<BattleStandardProjectileView>(true);
            var method = typeof(BattleStandardProjectileView).GetMethod("ProjectDart",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var target = new Vector3(1, 1.14f, -.6f);
            var contact = new Vector3(1, .2f, -1.27f);
            var start = target + Vector3.right * 4;
            Vector3 Position(ulong id, Vector3 at) =>
                (Vector3)method.Invoke(view, new object[] { id, at, target, contact });
            var root = projectile.transform.position;
            Assert.AreEqual(start, Position(1, start));
            Assert.Less(Vector3.Distance(Position(1, (start+target)*.5f), (start+contact)*.5f), .0001f);
            Assert.Less(Vector3.Distance(Position(1, target), contact), .0001f);
            Assert.AreEqual(target + Vector3.left, Position(2, target + Vector3.left));
            Assert.AreEqual(root, projectile.transform.position);
        }
        finally { Object.DestroyImmediate(projectile); }
    }

    [Test]
    public void StandardDartFollowsCameraProjectionAndYieldsToSpecializedShotsAcrossReuse()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
        var projectile = Object.Instantiate(prefab);
        var cameraRoot = new GameObject("Dart test camera");
        var camera = cameraRoot.AddComponent<Camera>();
        var originalImpacts = Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None);
        try
        {
            var dart = projectile.GetComponentInChildren<SpriteRenderer>(true);
            Assert.That(dart, Is.Not.Null);
            var view = dart.GetComponent<BattleStandardProjectileView>();
            Assert.That(view, Is.Not.Null);
            var draw = view.GetType().GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic);
            camera.orthographic = true;
            camera.orthographicSize = 11.794f;
            camera.pixelRect = new Rect(0, 0, 390, 844);
            camera.transform.SetPositionAndRotation(new Vector3(0, 12, -2), Quaternion.Euler(90, 0, 0));
            var at = new Vector3(1, .25f, 2);
            foreach (var heading in new[] { Vector3.forward, Vector3.left, Vector3.right + Vector3.forward })
            {
                draw.Invoke(view, new object[] { camera, at, heading });
                Assert.That(Vector3.Dot(dart.transform.right, heading.normalized), Is.GreaterThan(.999f));
                Assert.That(dart.transform.position, Is.EqualTo(at));
                Assert.That(dart.forceRenderingOff, Is.False);
            }
            float pixelWidth = dart.sprite.bounds.size.x * dart.transform.lossyScale.x * 844f / (2f * camera.orthographicSize);
            Assert.That(pixelWidth, Is.InRange(10f, 14f));
            var special = projectile.AddComponent<BattlePaintedProjectileView>();
            var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            Assert.That(catalog, Is.Not.Null);
            var shot = new BattleUnitArtShot(catalog, BattleUnitVisual.Diad, false, 29, at, at, 1, 1);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            special.GetType().GetMethod("PrepareArtwork", flags).Invoke(special, new object[] { null, shot, 7UL });
            Assert.That(special.GetType().GetMethod("InitializeArtwork", flags).Invoke(special, new object[] { at + Vector3.right }), Is.True);
            Assert.That(dart.enabled, Is.False);
            Assert.That(projectile.GetComponent<MeshRenderer>().enabled, Is.False);
            view.GetType().GetMethod("LateUpdate", flags).Invoke(view, null);
            Assert.That(dart.forceRenderingOff, Is.True, "Dedicated shots must suppress unused basic art.");
            special.ReleaseArtwork();
            Assert.That(dart.enabled, Is.True);
            Assert.That(projectile.GetComponent<MeshRenderer>().enabled, Is.False);
            view.GetType().GetMethod("OnDisable", flags).Invoke(view, null);
            Assert.That(dart.forceRenderingOff, Is.True);
            draw.Invoke(view, new object[] { camera, at + Vector3.left, Vector3.back });
            Assert.That(dart.forceRenderingOff, Is.False);
            Assert.That(dart.transform.position, Is.EqualTo(at + Vector3.left));
        }
        finally
        {
            foreach (var impact in Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None))
                if (System.Array.IndexOf(originalImpacts, impact) < 0) Object.DestroyImmediate(impact.gameObject);
            Object.DestroyImmediate(projectile);
            Object.DestroyImmediate(cameraRoot);
        }
    }

    [Test]
    public void NetworkProjectilePrefabContainsRequiredFusionComponents()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Battle/BattleProjectile.prefab");
        Assert.That(prefab, Is.Not.Null);
        Assert.That(prefab.TryGetComponent<NetworkObject>(out _), Is.True);
        Assert.That(prefab.TryGetComponent<NetworkTransform>(out _), Is.True);
        Assert.That(prefab.TryGetComponent<BattleProjectileNetworkState>(out _), Is.True);
    }

    [Test]
    public void BattleSceneConnectsAuthorityProjectileSpawnerToCanonicalPrefab()
    {
        const string scenePath = "Assets/Scenes/Battle.unity";
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool openedByTest = !scene.IsValid() || !scene.isLoaded;
        if (openedByTest) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            BattleProjectileSpawner[] spawners = System.Linq.Enumerable.ToArray(
                System.Linq.Enumerable.SelectMany(scene.GetRootGameObjects(), root => root.GetComponentsInChildren<BattleProjectileSpawner>(true)));
            Assert.That(spawners, Has.Length.EqualTo(1));
            Assert.That(spawners[0].GetComponent<NetworkObject>(), Is.Not.Null);
            Assert.That(spawners[0].ProjectilePrefab, Is.EqualTo(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Battle/BattleProjectile.prefab")));
        }
        finally
        {
            if (openedByTest) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
