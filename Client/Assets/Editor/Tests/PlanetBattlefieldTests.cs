using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyDefense.Battle;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using MyDefense.Battle.Showroom;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class PlanetBattlefieldTests
    {
        private static PlanetContentProfile Profile(string map)
        {
            var profile = AssetDatabase.LoadAssetAtPath<PlanetContentProfile>(
                "Assets/Resources/Battle/PlanetContent/Profiles/" + map + ".asset");
            Assert.That(profile, Is.Not.Null);
            Assert.That(profile.RequiresBattlefieldTheme, Is.True, "Run GenerateBattlefieldContent first: " + map);
            return profile;
        }

        [Test]
        public void AllNineProfilesRequireTheirOwnTerrainAndExplicitOriginalOrMatteSurfaceRecipe()
        {
            var terrains = new HashSet<Texture2D>(); var atlases = new HashSet<Texture2D>();
            foreach (string map in PlanetContentCatalog.CanonicalMapIds)
            {
                PlanetContentProfile profile = Profile(map);
                Assert.That(profile.ValidateBattlefieldTheme(out string error), Is.True, error);
                Assert.That(profile.BackgroundSprite, Is.Null);
                Assert.That(AssetDatabase.GetAssetPath(profile.EnvironmentMaterial.GetTexture("_OrbitalSky")),
                    Is.EqualTo("Assets/Art/Battle/Planets/" + map + "_Background.png"),
                    "The area behind the HUD must use the selected planet's own environment.");
                var skyImport = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Battle/Planets/" + map + "_Background.png");
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    var settings = skyImport.GetPlatformTextureSettings(platform);
                    Assert.That(settings.overridden && settings.maxTextureSize <= 1024, Is.True);
                    Assert.That(settings.format, Is.EqualTo(platform == "Android" ? TextureImporterFormat.ETC2_RGB4 : TextureImporterFormat.ASTC_6x6));
                }
                Assert.That(profile.EnvironmentMaterial.mainTexture, Is.SameAs(profile.BattlefieldTerrain));
                Assert.That(terrains.Add(profile.BattlefieldTerrain), Is.True, "Terrain cannot silently reuse a different planet.");
                string terrainPath=AssetDatabase.GetAssetPath(profile.BattlefieldTerrain);
                bool detailed=terrainPath.StartsWith("Assets/Art/Battle/Planets/SFDetailBattlefields/",StringComparison.Ordinal);
                bool matte=detailed||terrainPath.StartsWith("Assets/Art/Battle/Planets/MatteBattlefields/",StringComparison.Ordinal);
                string folder=detailed?"Assets/Art/Battle/Planets/SFDetailBattlefields/":matte?"Assets/Art/Battle/Planets/MatteBattlefields/":"Assets/Art/Battle/Planets/Battlefields/";
                Assert.That(terrainPath,Is.EqualTo(folder+map+"_Terrain.png"));
                Assert.That(AssetDatabase.GetAssetPath(profile.BattlefieldSurfaces),Is.EqualTo(matte?"Assets/Art/Battle/Planets/MatteBattlefields/SF_MatteSurfaces.png":folder+map+"_Surfaces.png"));
                if(!matte)Assert.That(atlases.Add(profile.BattlefieldSurfaces), Is.True, "Original Surfaces cannot silently reuse a different planet.");
                foreach (Texture2D texture in new[] { profile.BattlefieldTerrain, profile.BattlefieldSurfaces })
                {
                    Assert.That(texture.mipmapCount, Is.GreaterThan(1), map + " needs mipmaps for steep minification.");
                    Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Trilinear));
                    Assert.That(texture.anisoLevel, Is.EqualTo(4));
                }
            }
            PlanetContentProfile venus = Profile("VENUS");
            bool matteVenus=AssetDatabase.GetAssetPath(venus.BattlefieldTerrain).Contains("/MatteBattlefields/")||AssetDatabase.GetAssetPath(venus.BattlefieldTerrain).Contains("/SFDetailBattlefields/");
            Assert.That(venus.BattlefieldAtlasSplit.y, Is.EqualTo(matteVenus ? .5f : 665f / 1254f).Within(.00001f));
            Rect tile = PlanetBattlefieldView.Cell(venus, 0, 1), lane = PlanetBattlefieldView.Cell(venus, 0, 0);
            Assert.That(tile.yMin, Is.GreaterThan(venus.BattlefieldAtlasSplit.y));
            Assert.That(lane.yMax, Is.LessThan(venus.BattlefieldAtlasSplit.y));
            Assert.That(tile.xMax, Is.LessThan(venus.BattlefieldAtlasSplit.x));
            Assert.That(PlanetBattlefieldView.Cell(venus, 1, 0).xMin, Is.GreaterThan(venus.BattlefieldAtlasSplit.x));
        }

        [Test]
        public void NeptuneMidnightRimShowsSkyOnlyOutsideThePlate()
        {
            PlanetContentProfile profile = Profile("NEPTUNE");
            string path = AssetDatabase.GetAssetPath(profile.BattlefieldTerrain);
            if (!path.Contains("/SFDetailBattlefields/")) Assert.Ignore("Requires the detailed SF theme.");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True);
            Assert.That(importer.alphaSource, Is.EqualTo(TextureImporterAlphaSource.FromInput));
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("The orbital blend requires a graphics device.");

            var material = new Material(profile.EnvironmentMaterial);
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(128, 160, 0, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                // Keep the entire blit inside the world fade so only the art can reveal the sky.
                material.SetVector("_ArenaXZ", new Vector4(0, 0, 100, 100));
                material.SetTexture("_OrbitalSky", Texture2D.whiteTexture);
                material.EnableKeyword("BATTLE_ORBITAL_SKY");
                Graphics.Blit(profile.BattlefieldTerrain, target, material);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                foreach (int x in new[] { 1, target.width - 2 })
                    Assert.That(pixels.GetPixel(x, 80).grayscale, Is.GreaterThan(.95f), "Sky outside the rim");
                foreach (int x in new[] { 8, 64, 119 })
                    Assert.That(pixels.GetPixel(x, 60).grayscale, Is.LessThan(.65f), "Solid rails and deck");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void AuthoredLaneRibbonMapsUAcrossWidthVAlongTravelAndFacesUp()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Battle.unity");
            var root = new GameObject("Lane UV regression"); SceneManager.MoveGameObjectToScene(root, scene);
            PlanetBattlefieldView view = null;
            try
            {
                PlanetContentProfile profile = Profile("NEPTUNE");
                view = new PlanetBattlefieldView(root.transform, profile, PlanetBattlefieldLayout.FromScene(scene));
                Mesh mesh = view.Root.transform.Find("Planet tiles lanes and borders").GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices; Vector2[] uv = mesh.uv;
                int first = -1;
                for (int i = 0; i < vertices.Length; i += 4)
                    if (Enumerable.Range(i, 4).All(index => Mathf.Abs(view.Root.transform.TransformPoint(vertices[index]).y - .012f) < .00001f))
                    { first = i; break; }
                Assert.That(first, Is.GreaterThanOrEqualTo(0), "Find an actual Player1 Lane quad, excluding tiles and border.");
                Rect cell = PlanetBattlefieldView.Cell(profile, 0, 0);
                Assert.That(uv[first], Is.EqualTo(cell.min));
                Assert.That(uv[first + 1].x, Is.EqualTo(uv[first].x));
                Assert.That(uv[first + 1].y, Is.EqualTo(cell.yMax));
                Assert.That(uv[first + 2], Is.EqualTo(cell.max));
                Assert.That(uv[first + 3].x, Is.EqualTo(cell.xMax));
                Assert.That(uv[first + 3].y, Is.EqualTo(uv[first].y));
                Assert.That(Vector3.Dot((vertices[first + 1] - vertices[first]).normalized, Vector3.forward),
                    Is.GreaterThan(.99f), "V follows the first authored northbound segment; rails must not turn into crossbars.");
                Assert.That(mesh.normals[first].y, Is.GreaterThan(.99f), "The road surface winding must face upward.");
            }
            finally { view?.Dispose(); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void OppositeTurnsBossAndRemovedImpactsShareOneVisibleChannel()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Battle.unity");
            var root = new GameObject("Shared lane projection");
            SceneManager.MoveGameObjectToScene(root, scene);
            PlanetBattlefieldView field = null;
            BattleMonsterArtView art = null;
            try
            {
                var layout = PlanetBattlefieldLayout.FromScene(scene);
                field = new PlanetBattlefieldView(root.transform, Profile("NEPTUNE"), layout);
                var material = field.Root.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                Assert.That(material.shader.name, Is.EqualTo("MyDefense/Battle/OrbitalDeck"));
                Assert.False(ShaderUtil.ShaderHasError(material.shader));
                Vector4 pads = material.GetVector("_Pads");
                float middle = (pads.x + pads.y - pads.w) * .5f;
                Assert.That(pads.w, Is.InRange(.40f, .55f));
                Assert.That(pads.z, Is.EqualTo(middle).Within(.001f));
                var monster = new GameObject("Stationary logical root");
                SceneManager.MoveGameObjectToScene(monster, scene);
                art = monster.AddComponent<BattleMonsterArtView>();
                var catalog = Resources.Load<BattleMonsterArtCatalog>(BattleMonsterArtCatalog.ResourcePath);
                var lanes = scene.GetRootGameObjects().Single(go => go.GetComponent<PathManager>() != null)
                    .GetComponentsInChildren<WaypointGroup>(true).OrderBy(group => group.Lane).ToArray();
                float[] runs = { layout.Paths[0].Max(v => v.z), layout.Paths[1].Min(v => v.z), layout.Paths[2][0].z };
                var lift = typeof(PlanetBattlefieldView).GetMethod("SharedTrackWeight", BindingFlags.Instance | BindingFlags.NonPublic);
                float Weight(float z) => (float)lift.Invoke(field, new object[] { z });
                Assert.That(Weight(runs[0]), Is.EqualTo(1f));
                Assert.That(Weight(runs[1]), Is.EqualTo(1f));
                Assert.That(Weight(runs[1] + .425f), Is.EqualTo(.5f).Within(.001f));
                Assert.That(Weight(runs[1] + 1f), Is.Zero);
                Assert.That(Weight(runs[0] - 1f), Is.Zero);
                var offset = typeof(PlanetBattlefieldView).GetMethod("HealthOffset", BindingFlags.Instance | BindingFlags.NonPublic);
                Vector2 Bar(float x, int lane) => (Vector2)offset.Invoke(field,
                    new object[] { new Vector3(x, 0, runs[0]), lane, .37f });
                float edge = (layout.Paths[0].Max(v=>v.x) - layout.Paths[0].Min(v=>v.x)) / 2;
                Assert.That(Bar(edge,0), Is.EqualTo(Vector2.zero));
                Assert.That(Bar(0,1), Is.EqualTo(Vector2.zero));
                Assert.That(Bar(0,2).y, Is.GreaterThan(.355f));
                Assert.That(Bar(edge,1).x, Is.GreaterThan(.5f));
                Assert.That(Bar(-edge,1).x, Is.LessThan(-.5f));
                for (int i = 0; i < runs.Length; ++i)
                {
                    float scale = i == 2 ? 2f : 1f;
                    Vector3 point = new Vector3(.5f, 1.14f, runs[i]);
                    monster.transform.position = point;
                    Assert.True(art.Configure(catalog, i == 2 ? "WAVE_BOSS" : "NORMAL_MONSTER",
                        scale, null, "NEPTUNE", 0f, field));
                    art.UpdatePresentation(point, false, 1f);
                    var rotation = BattleSpriteGeometry.ViewRotation;
                    var contact = art.ResolveHitPoint(point);
                    var body = art.BodyRenderer.transform.position + rotation * (Vector3.up * (.78f * scale * .52f));
                    Assert.That(Vector3.Distance(body, contact), Is.LessThan(.001f));
                    Assert.That(contact.z, Is.EqualTo(middle).Within(.001f));
                    var stamp = new BattleImpactStamp { LaneCode=i+1, CanonicalRoot=point, BodyHeight=.78f*scale };
                    Assert.True(stamp.TryProject(1, null, null, rotation, out var removed, field));
                    Assert.That(Vector3.Distance(contact, removed), Is.LessThan(.001f));
                    Assert.True(stamp.TryProject(2, lanes[i].Waypoints, lanes[i == 0 ? 1 : 0].Waypoints,
                        rotation, out var swapped, field));
                    Assert.That(swapped.z, Is.EqualTo(middle).Within(.001f));
                    if (i < 2)
                    {
                        Vector3 corner = layout.Paths[i].First(p => Mathf.Approximately(p.z, runs[i]));
                        Vector3 approach = corner + Vector3.forward * (i == 0 ? -.001f : .001f);
                        float step = Vector3.Distance(art.ResolveHitPoint(corner), art.ResolveHitPoint(approach));
                        Assert.That(step, Is.InRange(.0005f, .002f), "No pinning or jump at the turn.");
                    }
                    Assert.AreEqual(point, monster.transform.position);
                }
            }
            finally
            {
                if (art != null) art.ReleaseArtwork();
                field?.Dispose();
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MissingRequiredTextureFailsBeforeCreatingAnyPresentationInsteadOfFallingBack(bool missingTerrain)
        {
            PlanetContentProfile original = Profile("NEPTUNE");
            PlanetContentProfile broken = Object.Instantiate(original);
            var root = new GameObject("Missing battlefield art");
            var applicator = root.AddComponent<PlanetContentApplicator>();
            try
            {
                broken.ConfigureBattlefieldForEditor(true, missingTerrain ? null : original.BattlefieldTerrain,
                    missingTerrain ? original.BattlefieldSurfaces : null);
                Assert.That(applicator.TryApplyResolvedProfile("NEPTUNE", broken, out string error), Is.False);
                Assert.That(error, Does.Contain("no SF/background fallback"));
                Assert.That(applicator.ActiveEnvironment, Is.Null); Assert.That(applicator.ActiveBattlefield, Is.Null);
            }
            finally { applicator.Clear(); Object.DestroyImmediate(root); Object.DestroyImmediate(broken); }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void MissingOrTooShortPathFailsBeforeAllocatingGround(int missingLane)
        {
            var slots = Enumerable.Range(0, 24).Select(i => new Vector3(i % 6, 0f, i / 6)).ToArray();
            Vector3[][] paths = { new[] { Vector3.zero, Vector3.right }, new[] { Vector3.forward, Vector3.one },
                new[] { Vector3.left, Vector3.right } };
            paths[missingLane] = missingLane == 0 ? null : new[] { Vector3.zero };
            Assert.Throws<ArgumentException>(() => new PlanetBattlefieldLayout(slots, slots, paths[0], paths[1], paths[2]));
        }

        [Test]
        public void ActualBattleThemePreservesBoardsPathsPhysicsAndRestoresSfUnderlayAcrossReplacementFailureAndClear()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Battle.unity");
            var root = new GameObject("Battlefield lifecycle test"); SceneManager.MoveGameObjectToScene(root, scene);
            var applicator = root.AddComponent<PlanetContentApplicator>();
            var baseline = root.AddComponent<BattleBoardSurfaceView>();
            PlanetContentProfile invalid = null, legacy = null;
            try
            {
                Transform p1 = scene.GetRootGameObjects().Single(go => go.name == "GridManager").transform;
                Transform p2 = scene.GetRootGameObjects().Single(go => go.name == "EnemyGridParent").transform;
                Transform path = scene.GetRootGameObjects().Single(go => go.GetComponent<PathManager>() != null).transform;
                Camera camera = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)).First();
                applicator.ConfigureForTests(null, null, camera);
                Assert.That(baseline.Configure(p1, p2, Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath)), Is.True);
                var unchanged = p1.GetComponentsInChildren<Transform>(true).Concat(p2.GetComponentsInChildren<Transform>(true))
                    .Concat(path.GetComponentsInChildren<Transform>(true)).ToArray();
                Vector3[] positions = unchanged.Select(item => item.position).ToArray();
                Quaternion[] rotations = unchanged.Select(item => item.rotation).ToArray();
                Collider[] colliders = unchanged.SelectMany(item => item.GetComponents<Collider>()).ToArray();
                bool[] collisionStates = colliders.Select(item => item.enabled).ToArray();
                var sf = unchanged.SelectMany(item => item.GetComponents<MeshRenderer>()).Where(item => item.name == "Painted tile top").ToArray();
                Assert.That(sf.Length, Is.EqualTo(48));
                Assert.That(applicator.TryApplyResolvedProfile("NEPTUNE", Profile("NEPTUNE"), out string error), Is.True, error);
                PlanetBattlefieldView first = applicator.ActiveBattlefield;
                Assert.That(first.TileCount, Is.EqualTo(48));
                Assert.That(first.Root.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(2), "Two additional combined renderers; the existing SF underlay is retained.");
                Assert.That(first.Root.GetComponentsInChildren<Collider>(), Is.Empty);
                Assert.That(first.Root.GetComponentsInChildren<Fusion.NetworkObject>(), Is.Empty);
                Assert.That(applicator.ActiveEnvironment.transform.Find("PlanetBackgroundSprite"), Is.Null);
                Mesh[] firstMeshes = first.Root.GetComponentsInChildren<MeshFilter>().Select(item => item.sharedMesh).ToArray();
                Material[] firstMaterials = first.Root.GetComponentsInChildren<MeshRenderer>().Select(item => item.sharedMaterial).ToArray();
                Assert.That(applicator.TryApplyResolvedProfile("NEPTUNE", Profile("NEPTUNE"), out error), Is.True, error);
                Assert.That(applicator.ActiveBattlefield, Is.SameAs(first));
                Assert.That(applicator.TryApplyResolvedProfile("MARS", Profile("MARS"), out error), Is.True, error);
                Assert.That(firstMeshes.All(mesh => mesh == null), Is.True);
                Assert.That(firstMaterials.All(material => material == null), Is.True);
                PlanetBattlefieldView mars = applicator.ActiveBattlefield;
                invalid = Object.Instantiate(Profile("MARS")); invalid.ConfigureBattlefieldForEditor(true, null, invalid.BattlefieldSurfaces);
                Assert.That(applicator.TryApplyResolvedProfile("MARS", invalid, out _), Is.False);
                Assert.That(applicator.ActiveBattlefield, Is.SameAs(mars), "Invalid replacement preserves the complete previous theme.");
                legacy = Object.Instantiate(Profile("MARS")); legacy.ConfigureBattlefieldForEditor(false, null, null);
                Assert.That(applicator.TryApplyResolvedProfile("MARS", legacy, out error), Is.True, error);
                Assert.That(applicator.ActiveBattlefield, Is.Null); Assert.That(mars.Root == null, Is.True);
                Assert.That(sf.All(renderer => renderer != null && renderer.enabled), Is.True);
                for (int i = 0; i < unchanged.Length; i++)
                { Assert.That(unchanged[i].position, Is.EqualTo(positions[i])); Assert.That(unchanged[i].rotation, Is.EqualTo(rotations[i])); }
                for (int i = 0; i < colliders.Length; i++) Assert.That(colliders[i].enabled, Is.EqualTo(collisionStates[i]));
                Assert.That(applicator.TryApplyResolvedProfile("NEPTUNE", Profile("NEPTUNE"), out error), Is.True, error);
                PlanetBattlefieldView final = applicator.ActiveBattlefield;
                applicator.Clear(); Assert.That(final.Root == null, Is.True); Assert.That(sf.All(renderer => renderer.enabled), Is.True);
                Assert.That(Profile("NEPTUNE").BattlefieldTerrain, Is.Not.Null, "Owned cleanup must never destroy source assets.");
            }
            finally
            {
                applicator.Clear(); baseline.ReleaseSurfaces();
                if (invalid != null) Object.DestroyImmediate(invalid); if (legacy != null) Object.DestroyImmediate(legacy);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void ContentShowroomUsesTheSameThemeWithFourNonCombatUnitsAndSixtyDegreePreview()
        {
            const string key = "MyDefense.BattleShowroom.v1.Content";
            bool hadSettings = PlayerPrefs.HasKey(key); string prior = PlayerPrefs.GetString(key);
            Scene scene = EditorSceneManager.OpenPreviewScene(BattleShowroomScenes.Content);
            var content = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleShowroomContent>(true)).Single();
            var applicator = content.GetComponent<PlanetContentApplicator>();
            try
            {
                BattleShowroomPreferences.Save("Content", new BattleShowroomContent.Settings
                    { mapId = "NEPTUNE", showGeometry = false, showComparisonUnits = true });
                Invoke(content, "Start"); Invoke(content, "LateUpdate");
                Assert.That(applicator.ActiveBattlefield, Is.Not.Null);
                Assert.That(applicator.ActiveBattlefield.TileCount, Is.EqualTo(48));
                BattleUnitArtView[] units = content.GetComponentsInChildren<BattleUnitArtView>();
                Assert.That(units.Length, Is.EqualTo(4));
                Assert.That(units.Select(unit => unit.Visual), Is.EquivalentTo(Enum.GetValues(typeof(BattleUnitVisual))));
                Assert.That(units.Single(unit => unit.Visual == BattleUnitVisual.Diad).transform.position.z
                    - units.Single(unit => unit.Visual == BattleUnitVisual.Puppeteer1).transform.position.z, Is.GreaterThan(2f));
                Assert.That(units.Single(unit => unit.Visual == BattleUnitVisual.Mecharon).transform.position.z
                    - units.Single(unit => unit.Visual == BattleUnitVisual.Puppeteer2).transform.position.z, Is.GreaterThan(2f),
                    "Comparison rows need enough ground separation for the elevated body silhouettes.");
                Assert.That(units.All(unit => unit.GetComponent<UnitAttack>() == null && unit.GetComponent<UnitData>().specId == 0), Is.True);
                Assert.That(scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Fusion.NetworkRunner>(true)), Is.Empty);
                Camera camera = (Camera)typeof(BattleShowroomContent).GetField("_battleCamera", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(content);
                Assert.That(Mathf.DeltaAngle(camera.transform.eulerAngles.x, 60f), Is.EqualTo(0f).Within(.01f));
                Assert.That(Mathf.DeltaAngle(camera.transform.eulerAngles.y, 0f), Is.EqualTo(0f).Within(.01f));
                var settings = (BattleShowroomContent.Settings)typeof(BattleShowroomContent).GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(content);
                Assert.That(settings.showGeometry, Is.False);
                BattleUnitArtCatalog artwork = units[0].Catalog;
                settings.mapId = "MARS"; Assert.That(Invoke(content, "ApplyMap"), Is.EqualTo(true));
                Assert.That(content.GetComponentsInChildren<BattleUnitArtView>().All(unit => unit.Catalog == artwork), Is.True);
            }
            finally
            {
                Invoke(content, "ClearComparisonUnits"); applicator.Clear(); EditorSceneManager.ClosePreviewScene(scene);
                if (hadSettings) PlayerPrefs.SetString(key, prior); else PlayerPrefs.DeleteKey(key); PlayerPrefs.Save();
            }
        }

        private static object Invoke(object target, string name)
            => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
