using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fusion;
using MyDefense.Battle;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Editor;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using Assert=NUnit.Framework.Assert;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleMonsterPresentationTests
    {
        private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        private Scene _scene;
        private BattleMonsterArtCatalog _catalog;
        private readonly List<BattleMonsterArtView> _views=new();
        private readonly List<MonsterHealthView> _health=new();
        private readonly List<BattleMonsterPresentationCoordinator> _coordinators=new();
        [SetUp] public void SetUp()
        {
            _scene=EditorSceneManager.NewPreviewScene();
            _catalog=Resources.Load<BattleMonsterArtCatalog>(BattleMonsterArtCatalog.ResourcePath);
            Assert.That(_catalog!=null&&_catalog.Available,Is.True,"Generate Battle Presentation Refinement Assets before running these tests.");
        }
        [TearDown] public void TearDown()
        {
            foreach(var coordinator in _coordinators)if(coordinator!=null)coordinator.Suspend();_coordinators.Clear();
            foreach(var view in _views)if(view!=null)view.ReleaseArtwork();_views.Clear();
            foreach(var health in _health)if(health!=null)Invoke(health,"OnDisable");_health.Clear();
            if(_scene.IsValid())EditorSceneManager.ClosePreviewScene(_scene);
        }
        private GameObject Create(string name,params System.Type[] components)
        {var go=new GameObject(name,components);SceneManager.MoveGameObjectToScene(go,_scene);return go;}
        private static object Invoke(object target,string method,params object[] values)=>target.GetType().GetMethod(method,Hidden).Invoke(target,values);
        private static void Set(object target,string field,object value)=>target.GetType().GetField(field,Hidden).SetValue(target,value);
        private static T Get<T>(object target,string field)=>(T)target.GetType().GetField(field,Hidden).GetValue(target);
        private static void Context(BattleRunnerLifecycle lifecycle,string session)
            =>Set(lifecycle,"<SessionContext>k__BackingField",new BattleSessionContext(session,"balance","canonical-hash","content","battle-hash",1));
        private GameObject Monster(out MonsterStat stat)
        {
            var root=GameObject.CreatePrimitive(PrimitiveType.Cube);root.name="Existing logical Monster";SceneManager.MoveGameObjectToScene(root,_scene);
            root.transform.SetPositionAndRotation(new Vector3(2,1.14f,3),Quaternion.Euler(0,123,0));
            root.transform.localScale=Vector3.one*.83f;stat=root.AddComponent<MonsterStat>();stat.InitializeHp(100);return root;
        }
        private BattleMonsterArtView View(GameObject root,string id="NORMAL_MONSTER",float scale=1)
        {var view=root.AddComponent<BattleMonsterArtView>();_views.Add(view);Assert.That(view.Configure(_catalog,id,scale),Is.True);return view;}
        private static readonly string[] Planets =
            { "NEPTUNE","URANUS","SATURN","JUPITER","MARS","EARTH","VENUS","MERCURY","SUN" };

        [TestCase("NORMAL_MONSTER")]
        [TestCase("ELITE_MONSTER")]
        [TestCase("WAVE_BOSS")]
        public void PlanetCornerBankBridgesNetworkTicksAndLevelsOutWithoutSliding(string monsterId)
        {
            var root = Monster(out _);
            var view = View(root);
            var block = new MaterialPropertyBlock();
            var origin = root.transform.position;
            foreach (string map in Planets)
            {
                Assert.True(view.Configure(_catalog, monsterId, 1, null, map));
                float start = Time.unscaledTime;
                Vector4 Move(Vector3 offset, float at)
                {
                    view.UpdatePresentation(origin + offset, false, start + at);
                    view.BodyRenderer.GetPropertyBlock(block);
                    return block.GetVector("_Gait");
                }
                var corner = Vector3.right + Vector3.forward;
                Move(Vector3.right, .1f);
                Assert.Less(view.BodyRenderer.transform.localScale.x, 0f, map);
                var moving = Move(corner, .2f);
                Assert.Greater(moving.z, 0f, map);
                var gap = Move(corner, .24f);
                Assert.GreaterOrEqual(gap.z, moving.z, map);
                var settling = Move(corner, .32f);
                Assert.That(settling.z, Is.GreaterThan(0f).And.LessThan(gap.z), map);
                var still = Move(corner, .51f);
                Assert.AreEqual(0f, still.z, map);
                Assert.AreEqual(moving.x, still.x, map);
                Assert.Less(Move(Vector3.right, .61f).z, 0f, map);
                Move(Vector3.zero, .71f);
                Assert.Greater(view.BodyRenderer.transform.localScale.x, 0f, map);
                Assert.AreEqual(origin, root.transform.position, map);
            }
        }

        [Test]
        public void SharedPaintRetainsIndependentHitsWarningsAndTexturesUntilFinalRelease()
        {
            var a = View(Monster(out var stat));
            var b = View(Monster(out _));
            Assert.True(a.Configure(_catalog, "WAVE_BOSS", 2, null, "NEPTUNE", .5f));
            Assert.True(b.Configure(_catalog, "NORMAL_MONSTER", 1, null, "EARTH"));
            var material = a.BodyRenderer.sharedMaterial;
            Assert.AreSame(material, b.BodyRenderer.sharedMaterial);
            stat.ApplyNetworkState(55, 100, false);
            float now = Get<float>(a, "_flashUntil") - .045f;
            a.UpdatePresentation(a.transform.position, false, now);
            b.UpdatePresentation(b.transform.position, false, now);
            var props = new MaterialPropertyBlock();
            a.BodyRenderer.GetPropertyBlock(props);
            Assert.Greater(props.GetFloat("_Flash"), 0f);
            Assert.Greater(props.GetVector("_BossCue").x, 0f);
            var texture = props.GetTexture("_MainTex");
            b.BodyRenderer.GetPropertyBlock(props);
            Assert.AreNotSame(texture, props.GetTexture("_MainTex"));
            Assert.AreEqual(0f, props.GetFloat("_Flash"));
            Assert.AreEqual(Vector4.zero, props.GetVector("_BossCue"));
            // A pooled controller must not carry a prior life's cues into the daily atlas.
            Assert.True(a.Configure(_catalog, "ELITE_MONSTER", 1));
            a.BodyRenderer.GetPropertyBlock(props);
            Assert.AreEqual(Vector4.zero, props.GetVector("_BossCue"));
            Assert.AreEqual(0f, props.GetFloat("_Flash"));
            Assert.AreSame(material, a.BodyRenderer.sharedMaterial);
            a.ReleaseArtwork();
            a.ReleaseArtwork();
            Assert.True(material != null);
            Assert.AreSame(material, b.BodyRenderer.sharedMaterial);
            b.ReleaseArtwork();
            Assert.True(material == null);
        }

        [Test]
        public void BossWarningIncludesUpperEdgeAndHandsOffToThresholdThenDeath()
        {
            var view = View(Monster(out var stat));
            Assert.True(view.Configure(_catalog, "WAVE_BOSS", 2, null, "SUN", .5f));
            var props = new MaterialPropertyBlock();
            float now = Time.unscaledTime;
            Vector4 Cue(float hp, float at, bool dead = false)
            {
                stat.ApplyNetworkState(hp, 100, dead);
                view.UpdatePresentation(view.transform.position, dead, now + at);
                view.BodyRenderer.GetPropertyBlock(props);
                return props.GetVector("_BossCue");
            }
            Assert.AreEqual(0f, Cue(62.1f, .1f).x);
            Assert.Greater(Cue(62f, .2f).x, 0f);
            Assert.Greater(Cue(50.1f, .3f).x, .98f);
            var threshold = Cue(50, .4f);
            Assert.AreEqual(0f, threshold.x);
            Assert.AreEqual(1f, threshold.w);
            Cue(0, .5f, true);
            var death = Cue(0, 1f, true);
            Assert.AreEqual(0f, death.x);
            Assert.AreEqual(.5f, death.y, .001f);
            Assert.AreEqual(0f, death.w);
            Assert.AreEqual(0f, props.GetFloat("_Flash"));
            Assert.AreEqual(0f, props.GetVector("_Gait").w);
        }

        [Test]
        public void PlanetBossHitFadesBetweenShotsAndDoesNotHideTheWarning()
        {
            var root = Monster(out var stat);
            var view = View(root);
            Assert.True(view.Configure(_catalog,"WAVE_BOSS",2,null,"NEPTUNE",.5f));
            var block = new MaterialPropertyBlock();
            stat.ApplyNetworkState(55,100,false);
            float end = Get<float>(view,"_flashUntil");
            view.UpdatePresentation(root.transform.position,false,end-.045f);
            view.BodyRenderer.GetPropertyBlock(block);
            Assert.AreEqual(.25f,block.GetFloat("_Flash"),.01f);
            Assert.Greater(block.GetVector("_BossCue").x,0);
            view.UpdatePresentation(root.transform.position,false,end);
            view.BodyRenderer.GetPropertyBlock(block);
            Assert.AreEqual(0,block.GetFloat("_Flash"));
            stat.ApplyNetworkState(45,100,false);
            view.UpdatePresentation(root.transform.position,false,end+.01f);
            view.BodyRenderer.GetPropertyBlock(block);
            Assert.AreEqual(1,block.GetVector("_BossCue").w);
            view.UpdatePresentation(root.transform.position,true,end+.02f);
            view.UpdatePresentation(root.transform.position,true,end+.52f);
            view.BodyRenderer.GetPropertyBlock(block);
            Assert.GreaterOrEqual(block.GetVector("_BossCue").y,.49f);
            Assert.AreEqual(0,block.GetFloat("_Flash"));
        }

        [Test]
        public void PlanetSurfaceLivesUntilFinalViewAndHealthClearsTheBodyThroughTurns()
        {
            var root = Monster(out _);
            var health = Health(root,out RectTransform canvas,out _);
            var a = View(root);
            var b = View(Monster(out _));
            foreach (var view in new[]{a,b}) Assert.True(view.Configure(_catalog,"WAVE_BOSS",2,null,"URANUS"));
            var mesh = a.BodyRenderer.GetComponent<MeshFilter>().sharedMesh;
            var fauna = Get<object>(a,"_fauna");
            float top = (float)fauna.GetType().GetField("Top", Hidden | BindingFlags.Public).GetValue(fauna);
            float fit = 1.14f * 301f / 664f;
            Assert.That(top - fit + fit * .52f, Is.EqualTo(.52f).Within(.002f), "A wide boss must keep its hit socket on its body.");
            Assert.AreSame(mesh,b.BodyRenderer.GetComponent<MeshFilter>().sharedMesh);
            b.ReleaseArtwork();
            Assert.True(mesh != null);
            var block = new MaterialPropertyBlock();
            float now = Time.unscaledTime;
            a.UpdatePresentation(root.transform.position+Vector3.forward,false,now+.1f);
            a.BodyRenderer.GetPropertyBlock(block);
            Assert.Greater(block.GetVector("_Gait").z,0);
            Invoke(health,"LateUpdate");
            Assert.Greater(a.BodyRenderer.transform.InverseTransformPoint(canvas.position).y,.65f);
            a.UpdatePresentation(root.transform.position,false,now+.2f);
            a.UpdatePresentation(root.transform.position-Vector3.forward,false,now+.3f);
            a.BodyRenderer.GetPropertyBlock(block);
            Assert.Less(block.GetVector("_Gait").z,0);
            a.ReleaseArtwork();
            Assert.True(mesh == null);
        }

        [TestCase("NORMAL_MONSTER",0)]
        [TestCase("ELITE_MONSTER",1)]
        [TestCase("WAVE_BOSS",2)]
        public void PlanetPaintIsScopedToOneViewAndRestoresNeutralDailyArt(string monsterId,int rank)
        {
            var root = Monster(out var stat);
            var view = View(root,monsterId);
            var block = new MaterialPropertyBlock();
            var skins = new HashSet<Color>();
            var cuts = new HashSet<Vector4>();
            Vector3 before = root.transform.position;
            foreach (var map in Planets)
            {
                Assert.True(view.Configure(_catalog,monsterId,1,null,map,.5f));
                view.BodyRenderer.GetPropertyBlock(block);
                Assert.True(skins.Add(block.GetColor("_Shell")));
                Assert.That(block.GetVector("_Planet").y,Is.EqualTo(rank));
                Assert.Greater(block.GetVector("_Cell").z,0);
                Assert.AreEqual(1f,block.GetVector("_Planet").z);
                Assert.IsTrue(cuts.Add(block.GetVector("_Cell")));
                Assert.AreEqual("Fauna"+((skins.Count-1)/3+1),block.GetTexture("_MainTex").name);
                Assert.Greater(view.BodyRenderer.GetComponent<MeshFilter>().sharedMesh.vertexCount,4);
                view.UpdatePresentation(before+Vector3.right,false,Time.unscaledTime+.1f);
                Assert.Less(view.BodyRenderer.transform.localScale.x,0);
                view.UpdatePresentation(before,false,Time.unscaledTime+.2f);
                Assert.Greater(view.BodyRenderer.transform.localScale.x,0);
                Assert.AreEqual(before,root.transform.position);
            }
            Assert.True(view.Configure(_catalog,monsterId,1,null,"DAILY_CULTIVATION_ZONE"));
            view.BodyRenderer.GetPropertyBlock(block);
            Assert.AreEqual(0,block.GetVector("_Planet").x);
            Assert.AreEqual(0,block.GetVector("_Planet").z);
            Assert.AreEqual(100,stat.CurrentHp);
        }

        private MonsterHealthView Health(GameObject root,out RectTransform canvas,out TMP_Text text)
        {
            var canvasObject=Create("Existing HP canvas",typeof(RectTransform),typeof(Canvas));canvasObject.transform.SetParent(root.transform,false);canvas=(RectTransform)canvasObject.transform;
            var label=Create("HP",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));label.transform.SetParent(canvas,false);text=label.GetComponent<TMP_Text>();
            var health=root.AddComponent<MonsterHealthView>();Set(health,"_monsterStat",root.GetComponent<MonsterStat>());Set(health,"_monsterRenderer",root.GetComponent<Renderer>());
            Set(health,"_healthCanvasRoot",canvas);Set(health,"_hpText",text);Invoke(health,"Awake");Invoke(health,"OnEnable");_health.Add(health);return health;
        }

        private static void PlayerTint(Renderer renderer, int player)
        {
            typeof(FusionKidnapBoardView).GetMethod("ApplyPlayerTint", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { renderer, player });
        }

        [Test]
        public void BoardPlayerTintPreservesSharedMaterialAndOverrides()
        {
            var first = Monster(out _).GetComponent<Renderer>();
            var second = Monster(out _).GetComponent<Renderer>();
            var shared = new Material(Shader.Find("Sprites/Default"));
            try
            {
                first.sharedMaterial = second.sharedMaterial = shared;
                var original = shared.color;
                var block = new MaterialPropertyBlock();
                block.SetFloat("_OtherEffect", 7);
                first.SetPropertyBlock(block);
                PlayerTint(first, 1);
                PlayerTint(second, 2);
                first.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_OtherEffect"), Is.EqualTo(7));
                Assert.That(block.GetColor("_Color"), Is.EqualTo(Color.cyan));
                second.GetPropertyBlock(block);
                Assert.That(block.GetColor("_Color"), Is.EqualTo(Color.magenta));
                Assert.That(shared.color, Is.EqualTo(original));
                Assert.That(first.sharedMaterial, Is.SameAs(shared));
                Assert.That(second.sharedMaterial, Is.SameAs(shared));
            }
            finally { Object.DestroyImmediate(shared); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MonsterFadeHonorsInitialTintAndKeepsUnrelatedProperties(bool indexed)
        {
            var renderer = Monster(out var stat).GetComponent<Renderer>();
            var shared = new Material(Shader.Find("Sprites/Default"));
            try
            {
                renderer.sharedMaterial = shared;
                var original = shared.color;
                var block = new MaterialPropertyBlock();
                block.SetFloat("_OtherEffect", 3);
                block.SetColor("_Color", new Color(1, 0, 1, .45f));
                if (indexed) renderer.SetPropertyBlock(block, 0);
                else renderer.SetPropertyBlock(block);
                var fade = (IEnumerator)Invoke(stat, "FadeOutAndDestroy");
                Assert.That(fade.MoveNext(), Is.True);
                if (indexed) renderer.GetPropertyBlock(block, 0);
                else renderer.GetPropertyBlock(block);
                var tint = block.GetColor("_Color");
                Assert.That(tint.r, Is.EqualTo(1f).Within(.0001f));
                Assert.That(tint.g, Is.Zero);
                Assert.That(tint.b, Is.EqualTo(1f).Within(.0001f));
                Assert.That(tint.a, Is.EqualTo(.45f * Mathf.Clamp01(1-Time.deltaTime)).Within(.0001f));
                Assert.That(block.GetFloat("_OtherEffect"), Is.EqualTo(3));
                Assert.That(renderer.sharedMaterial, Is.SameAs(shared));
                Assert.That(shared.color, Is.EqualTo(original));
            }
            finally { Object.DestroyImmediate(shared); }
        }

        [Test]
        public void PlayerTintHandlesMissingRendererAndMaterial()
        {
            PlayerTint(null, 1);
            var renderer = Create("No material", typeof(MeshRenderer)).GetComponent<Renderer>();
            renderer.sharedMaterial = null;
            PlayerTint(renderer, 2);
            Assert.That(renderer.HasPropertyBlock(), Is.False);
        }

        [Test]
        public void HealthDensityUsesSeparateThresholdsAndClearsOnSessionReset()
        {
            var coordinator = Create("crowd").AddComponent<BattleMonsterPresentationCoordinator>();
            _coordinators.Add(coordinator);
            var views = Get<Dictionary<BattleMonsterNetworkState,BattleMonsterArtView>>(coordinator,"_views");
            var entries = new Stack<BattleMonsterNetworkState>();
            void Check(int count, bool expected)
            {
                while (entries.Count < count)
                {
                    var entry = Create("entry").AddComponent<BattleMonsterNetworkState>();
                    entries.Push(entry);
                    views.Add(entry,null);
                }
                while (entries.Count > count) views.Remove(entries.Pop());
                Invoke(coordinator,"UpdateHealthDensity");
                Assert.AreEqual(expected,Get<bool>(coordinator,"_crowded"));
            }
            Check(31,false);
            Check(32,true);
            Check(25,true);
            Check(24,false);
            Check(32,true);
            coordinator.ClearSession();
            Assert.False(Get<bool>(coordinator,"_crowded"));
        }

        [Test]
        public void CrowdedLaneShowsOnlyDamagedBarsThenRestoresCurrentNumbersAndScale()
        {
            var root = Monster(out var stat);
            var health = Health(root,out var canvas,out var label);
            var slider = Create("HP bar", typeof(RectTransform),typeof(UnityEngine.UI.Slider)).GetComponent<UnityEngine.UI.Slider>();
            slider.transform.SetParent(canvas,false);
            Set(health,"_hpSlider",slider);
            var view = View(root);
            Assert.True(view.Configure(_catalog,"ELITE_MONSTER",1,null,"NEPTUNE"));
            Invoke(health,"LateUpdate");
            var normalScale = canvas.localScale;
            Invoke(view,"SetCrowded",true);
            Assert.False(canvas.gameObject.activeSelf);
            Assert.False(label.enabled);
            int changes = health.TextRefreshCount;
            stat.ApplyNetworkState(31,100,false);
            Invoke(health,"LateUpdate");
            Assert.True(canvas.gameObject.activeSelf);
            Assert.Less(canvas.localScale.x,normalScale.x*.6f);
            Assert.AreEqual(31,slider.value);
            Assert.AreEqual(changes,health.TextRefreshCount);
            stat.ApplyNetworkState(100,100,false);
            Assert.False(canvas.gameObject.activeSelf);
            stat.ApplyNetworkState(27,100,false);
            Invoke(view,"SetCrowded",false);
            Invoke(health,"LateUpdate");
            Assert.AreEqual("27 / 100",label.text);
            Assert.True(label.enabled);
            Assert.AreEqual(normalScale,canvas.localScale);

            Invoke(view,"SetCrowded",true);
            stat.ApplyNetworkState(0,100,true);
            Invoke(view,"LateUpdate");
            Assert.False(canvas.gameObject.activeSelf);
            stat.ApplyNetworkState(100,100,false);
            Assert.True(view.Configure(_catalog,"WAVE_BOSS",2,null,"NEPTUNE",.5f));
            Invoke(view,"SetCrowded",true);
            Invoke(health,"LateUpdate");
            Assert.True(canvas.gameObject.activeSelf);
            Assert.AreEqual(normalScale,canvas.localScale);
            Assert.True(label.enabled);
            Assert.AreEqual("100 / 100",label.text);
        }

        [Test]
        public void CrowdedModeNeverHidesTheOnlyHealthIndicator()
        {
            var root = Monster(out _);
            var health = Health(root,out var canvas,out var label);
            var view = View(root);
            Assert.True(view.Configure(_catalog,"NORMAL_MONSTER",1,null,"MARS"));
            Invoke(view,"SetCrowded",true);
            Invoke(health,"LateUpdate");
            Assert.True(canvas.gameObject.activeSelf && label.enabled);
        }

        [Test]
        public void HealthBillboardTracksCameraSharedLaneScaleAndReactivationWithoutIdleWrites()
        {
            var root = Monster(out var stat);
            var health = Health(root, out var canvas, out _);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var view = View(root);
            Assert.True(view.Configure(_catalog, "NORMAL_MONSTER", 1, null, "EARTH"));
            var a = Create("First camera", typeof(Camera)).GetComponent<Camera>();
            var b = Create("Second camera", typeof(Camera)).GetComponent<Camera>();
            a.transform.rotation = Quaternion.Euler(60, 10, 0);
            b.transform.rotation = Quaternion.Euler(45, -20, 0);
            Invoke(health, "AlignCanvas", a);
            Assert.True(canvas.rotation == a.transform.rotation);
            var initial = canvas.position;
            var scale = canvas.localScale;
            canvas.hasChanged = false;
            Invoke(health, "AlignCanvas", a);
            Assert.False(canvas.hasChanged, "A still canvas should not dirty its transform every frame.");
            typeof(MonsterHealthView).GetProperty("SharedTrackOffset", Hidden)
                .SetValue(health, new Vector2(.24f, .16f));
            Invoke(health, "AlignCanvas", b);
            Assert.True(canvas.rotation == b.transform.rotation);
            var body = view.BodyRenderer.transform;
            Assert.Less(Vector3.Distance(canvas.position, initial + body.right * .24f + body.up * .16f), .0001f);
            root.transform.localScale *= 2f;
            Invoke(health, "AlignCanvas", b);
            Assert.Less(Vector3.Distance(canvas.localScale, scale * .5f), .0001f);
            stat.ApplyNetworkState(0, 100, true);
            Invoke(view, "LateUpdate");
            Assert.False(canvas.gameObject.activeSelf);
            stat.ApplyNetworkState(100, 100, false);
            Assert.True(view.Configure(_catalog, "ELITE_MONSTER", 1, null, "SUN"));
            Invoke(health, "LateUpdate");
            Assert.True(canvas.gameObject.activeSelf);
            Assert.False(view.IsDying);
            Assert.AreEqual(0, view.HitFlashCount);
        }

        [Test]
        public void HealthWithoutStatsUsesLegacyBoundsAndToleratesMissingCamera()
        {
            var root = Monster(out var stat);
            Object.DestroyImmediate(stat);
            var health = Health(root, out var canvas, out _);
            var legacy = root.GetComponent<Renderer>();
            Invoke(health, "AlignCanvas", (object)null);
            Assert.That(canvas.position.y, Is.EqualTo(legacy.bounds.max.y + .25f).Within(.001f));
            health.SetPresentationDead(true);
            Invoke(health, "LateUpdate");
            Assert.False(canvas.gameObject.activeSelf);
            health.SetPresentationDead(false);
            Assert.True(canvas.gameObject.activeSelf);
        }

        [Test]
        public void CanonicalCatalogHasThreeDistinctTwelveFrameWalksAndSoftBlendEffects()
        {
            var textures=new HashSet<Texture2D>();
            foreach(string id in new[]{"NORMAL_MONSTER","ELITE_MONSTER","WAVE_BOSS"})
            {
                BattlePresentationAtlas atlas=_catalog.Resolve(id);Assert.That(atlas.Count,Is.EqualTo(12));Assert.That(textures.Add(atlas.Texture),Is.True);
                var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(atlas.Texture));
                Assert.That(importer.isReadable,Is.False);Assert.That(importer.mipMapsPreserveCoverage,Is.True);
                Assert.That(atlas.Texture.filterMode,Is.EqualTo(FilterMode.Trilinear));Assert.That(atlas.Texture.mipmapCount,Is.GreaterThan(1));
                for(int frame=0;frame<12;frame++)
                {
                    Sprite sprite=atlas.Create(frame,1);
                    try
                    {
                        Assert.That(sprite,Is.Not.Null);Assert.That(sprite.rect.height/sprite.pixelsPerUnit,Is.EqualTo(1).Within(.0001));
                        Assert.That(sprite.pivot.y/sprite.pixelsPerUnit,Is.InRange(0,.02f),"Foot pivot is near the lowest visible pixels rather than cell center.");
                        RectInt cell=BattlePresentationRefinementAssetGenerator.GridCell(atlas.Texture.width,atlas.Texture.height,3,4,frame%3,frame/3);
                        Assert.That(sprite.rect.x+sprite.pivot.x,Is.EqualTo(cell.center.x).Within(.01),"Gait crop must keep the original horizontal registration.");
                    }
                    finally{Object.DestroyImmediate(sprite);}
                }
            }
            Assert.That(_catalog.Resolve("UNMAPPED_MONSTER"),Is.Null);Assert.That(_catalog.Portal.Count,Is.EqualTo(8));Assert.That(_catalog.Merge.Count,Is.EqualTo(6));
            Assert.That(_catalog.EffectShader.name,Is.EqualTo("Sprites/Default"));Assert.That(_catalog.EffectShader,Is.Not.SameAs(_catalog.Shader));
        }

        [Test]
        public void RoundedPortalGridPartitionsNonDivisibleDimensionsWithoutLostOrOverlappingPixels()
        {
            int area=0;
            for(int row=0;row<2;row++)for(int col=0;col<4;col++)
            {
                RectInt cell=BattlePresentationRefinementAssetGenerator.GridCell(1774,887,4,2,col,row);area+=cell.width*cell.height;
                Assert.That(cell.xMin,Is.EqualTo(col==0?0:BattlePresentationRefinementAssetGenerator.GridCell(1774,887,4,2,col-1,row).xMax));
                if(col==3)Assert.That(cell.xMax,Is.EqualTo(1774));
                if(row==0)Assert.That(cell.yMax,Is.EqualTo(887));else Assert.That(cell.yMin,Is.Zero);
            }
            Assert.That(area,Is.EqualTo(1774*887));
            Assert.That(BattlePresentationRefinementAssetGenerator.GridCell(1774,887,4,2,0,0).yMin,
                Is.EqualTo(BattlePresentationRefinementAssetGenerator.GridCell(1774,887,4,2,0,1).yMax));
        }

        [Test]
        public void SharedFrameLeaseSurvivesOneOwnerAndReleasesOnlyOwnedGeometryAfterLastOwner()
        {
            int before=BattlePresentationFrameCache.Count;
            var a=BattlePresentationFrameCache.Acquire(_catalog.Resolve("NORMAL_MONSTER"),0,1.123f);
            var b=BattlePresentationFrameCache.Acquire(_catalog.Resolve("NORMAL_MONSTER"),0,1.123f);
            Sprite sprite=a.Sprite;Mesh mesh=a.Mesh;
            try
            {
                Assert.That(b.Sprite,Is.SameAs(sprite));Assert.That(b.Mesh,Is.SameAs(mesh));Assert.That(BattlePresentationFrameCache.Count,Is.EqualTo(before+1));
                a.Dispose();Assert.That(sprite!=null&&mesh!=null,Is.True);b.Dispose();b.Dispose();
                Assert.That(sprite==null&&mesh==null,Is.True);Assert.That(BattlePresentationFrameCache.Count,Is.EqualTo(before));
                Assert.That(_catalog.Resolve("NORMAL_MONSTER").Texture!=null,Is.True);
            }
            finally{a.Dispose();b.Dispose();}
        }

        [TestCase("NORMAL_MONSTER",1f)]
        [TestCase("ELITE_MONSTER",1f)]
        [TestCase("WAVE_BOSS",2f)]
        public void ActualPaintedViewLeavesLogicalRootColliderAndStatsUntouchedAndRestoresLegacyRenderer(string id,float scale)
        {
            GameObject root=Monster(out MonsterStat stat);var collider=root.GetComponent<BoxCollider>();Bounds colliderBounds=collider.bounds;
            Vector3 position=root.transform.position,originalScale=root.transform.localScale;Quaternion rotation=root.transform.rotation;
            Renderer legacy=root.GetComponent<Renderer>();int before=BattlePresentationFrameCache.Count;
            BattleMonsterArtView view=View(root,id,scale);float now=Time.unscaledTime;
            view.UpdatePresentation(position+new Vector3(-1,0,0),false,now+.1f);
            Assert.That(root.transform.position,Is.EqualTo(position));Assert.That(root.transform.rotation,Is.EqualTo(rotation));Assert.That(root.transform.localScale,Is.EqualTo(originalScale));
            Assert.That(collider.enabled,Is.True);Assert.That(collider.bounds,Is.EqualTo(colliderBounds));Assert.That(root.GetComponentsInChildren<Collider>().Length,Is.EqualTo(1));
            Assert.That(stat.CurrentHp,Is.EqualTo(100));Assert.That(stat.MaxHp,Is.EqualTo(100));Assert.That(stat.IsDead,Is.False);Assert.That(legacy.enabled,Is.False);
            var body=view.BodyRenderer;Material material=body.sharedMaterial;
            Assert.That(body.transform.position.y,Is.EqualTo(BattleMonsterArtView.FootHeight).Within(.000001f));
            var camera = Camera.main;
            var expectedFacing = camera == null ? Quaternion.Euler(25,0,0)
                : camera.transform.rotation * Quaternion.Euler(-25,0,0);
            Assert.That(Quaternion.Angle(body.transform.rotation, expectedFacing), Is.LessThan(.01));
            Assert.That(Get<int>(view,"_direction"),Is.EqualTo(1));Assert.That(Get<bool>(view,"_mirror"),Is.True);
            view.ReleaseArtwork();view.ReleaseArtwork();Assert.That(legacy.enabled,Is.True);Assert.That(material==null&&body==null,Is.True);
            Assert.That(BattlePresentationFrameCache.Count,Is.EqualTo(before));
        }

        [Test]
        public void RemappedMovementChoosesDirectionAndClampsGaitRateWithoutRockingRoot()
        {
            GameObject root=Monster(out _);BattleMonsterArtView view=View(root);Vector3 position=root.transform.position;Quaternion original=root.transform.rotation;
            float now=Time.unscaledTime;view.UpdatePresentation(position+Vector3.forward*10,false,now+.01f);
            Assert.That(Get<int>(view,"_direction"),Is.EqualTo(2));Assert.That(Get<float>(view,"_distance"),Is.InRange(0,.101f));
            view.UpdatePresentation(position+Vector3.back*10,false,now+.02f);
            Assert.That(Get<int>(view,"_direction"),Is.Zero);Assert.That(Get<float>(view,"_distance"),Is.InRange(0,.202f));
            Assert.That(root.transform.rotation,Is.EqualTo(original));Assert.That(root.transform.position,Is.EqualTo(position));
        }

        [TestCase(BattleUnitVisual.Diad)]
        [TestCase(BattleUnitVisual.Mecharon)]
        [TestCase(BattleUnitVisual.Puppeteer1)]
        [TestCase(BattleUnitVisual.Puppeteer2)]
        public void ActualPaintedFlightKeepsEmissionAndSimulationRootButEndsOnTheLockedMovingRemappedMonster(BattleUnitVisual visual)
        {
            GameObject target=Monster(out MonsterStat stat);BattleMonsterArtView monster=View(target);
            GameObject other=Monster(out _);other.transform.position=target.transform.position+Vector3.right*.2f;BattleMonsterArtView otherView=View(other);
            var source=Create("FusionKidnapUnit",typeof(MeshFilter),typeof(MeshRenderer),typeof(UnitData));
            source.transform.position=new Vector3(-3,.8f,-4);source.GetComponent<UnitData>().specId=29;
            var art=source.AddComponent<BattleUnitArtView>();
            var projectile=GameObject.CreatePrimitive(PrimitiveType.Sphere);SceneManager.MoveGameObjectToScene(projectile,_scene);
            var painted=projectile.AddComponent<BattlePaintedProjectileView>();
            var impacts=Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None);
            try
            {
                Assert.That(art.Configure(Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath),visual,true),Is.True);
                BattleUnitArtShot shot=art.CaptureShot(73);projectile.transform.position=shot.SimulationOrigin;
                Vector3 authorityPosition=projectile.transform.position;Bounds collider=projectile.GetComponent<Collider>().bounds;
                Vector3 targetRoot=target.transform.position;Invoke(painted,"PrepareArtwork",art,shot,73UL);
                Invoke(painted,"DrawArtwork",shot.SimulationOrigin,targetRoot,target.transform);
                SpriteRenderer paint=Get<SpriteRenderer>(painted,"_paint");
                var muzzle = shot.ResolveEmissionPoint(monster.ResolveHitPoint(targetRoot));
                Assert.That(Vector3.Distance(paint.transform.position,muzzle),Is.LessThan(.0001),"The muzzle aims at the painted monster from the first frame.");
                Vector3 current=Vector3.Lerp(shot.SimulationOrigin,targetRoot,.5f);
                Invoke(painted,"DrawArtwork",current,targetRoot,target.transform);
                Vector3 expected=current+(muzzle-shot.SimulationOrigin)*.5f+(monster.ResolveHitPoint(targetRoot)-targetRoot)*.5f;
                if(visual>=BattleUnitVisual.Puppeteer1)expected+=Vector3.up*(visual==BattleUnitVisual.Puppeteer2?.38f:.16f);
                Assert.That(Vector3.Distance(paint.transform.position,expected),Is.LessThan(.0001),"Visual correction blends along the unchanged logical flight.");
                // A proxy can supply its remapped lane position before the painted Monster's later update.
                Vector3 remappedRoot=targetRoot+new Vector3(1.7f,0,-11);
                Invoke(painted,"DrawArtwork",remappedRoot,remappedRoot,target.transform);
                Vector3 socket=monster.ResolveHitPoint(remappedRoot);
                Assert.That(Vector3.Distance(paint.transform.position,socket),Is.LessThan(.0001));
                Assert.That(Vector3.Distance(socket,BattleMonsterArtView.ResolveHitPoint(target.transform,remappedRoot)),Is.LessThan(.0001),"Accepted hit and painted flight share the same visual socket.");
                Assert.That(Vector3.Distance(socket,otherView.ResolveHitPoint(other.transform.position)),Is.GreaterThan(1),"A nearby Monster must not replace the locked target.");
                Assert.That(projectile.transform.position,Is.EqualTo(authorityPosition));Assert.That(projectile.GetComponent<Collider>().bounds,Is.EqualTo(collider));
                Assert.That(target.transform.position,Is.EqualTo(targetRoot));Assert.That(stat.CurrentHp,Is.EqualTo(100));
                Invoke(painted,"DrawArtwork",remappedRoot,remappedRoot,null);
                Assert.That(Vector3.Distance(paint.transform.position,remappedRoot),Is.LessThan(.0001),"A missing visual target falls back to the supplied locked logical endpoint, never another Monster.");
            }
            finally
            {
                painted.ReleaseArtwork();art.ReleaseArtwork();
                foreach(var impact in Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None).Where(value=>!impacts.Contains(value)))
                {impact.ReleaseArtwork();Object.DestroyImmediate(impact.gameObject);}
            }
        }

        [Test]
        public void MissingOrReleasedMonsterArtworkUsesTheExistingLogicalPresentationPoint()
        {
            GameObject root=Monster(out _);Vector3 local=new Vector3(-5,1.14f,6);
            Assert.That(BattleMonsterArtView.ResolveHitPoint(root.transform,local),Is.EqualTo(local));
            BattleMonsterArtView view=View(root);Vector3 socket=view.ResolveHitPoint(local);
            Vector3 foot = new Vector3(local.x, BattleMonsterArtView.FootHeight, local.z);
            Vector3 offset = socket - foot;
            Assert.That(offset.magnitude, Is.GreaterThan(.1f));
            Assert.That(Vector3.Angle(offset, view.BodyRenderer.transform.up), Is.LessThan(.05f),
                "The locked hit socket must follow the projected body from the remapped foot position.");
            view.ReleaseArtwork();Assert.That(BattleMonsterArtView.ResolveHitPoint(root.transform,local),Is.EqualTo(local));
        }

        [Test]
        public void AcceptedHitVisualStampRejectsRecycledNetworkIdsAndOldSessionsWithoutChangingLockedHitEligibility()
        {
            Assert.That(BattleProjectileSpawner.MatchesPresentationHitIdentity("session-A",7,"session-A",7),Is.True);
            Assert.That(BattleProjectileSpawner.MatchesPresentationHitIdentity("session-A",7,"session-A",8),Is.False);
            Assert.That(BattleProjectileSpawner.MatchesPresentationHitIdentity("session-A",1,"session-B",1),Is.False);
            Assert.That(BattleProjectileSpawner.MatchesPresentationHitIdentity("",7,"",7),Is.False);
            Assert.That(BattleProjectileSpawner.MatchesPresentationHitIdentity("session-A",0,"session-A",0),Is.False);
            var locked=new NetworkId{Raw=101};var other=new NetworkId{Raw=102};
            Assert.That(BattleProjectileNetworkState.IsIntendedPrimaryTarget(locked,locked),Is.True);
            Assert.That(BattleProjectileNetworkState.IsIntendedPrimaryTarget(locked,other),Is.False);
        }

        [Test]
        public void RepeatedProxyHpDoesNotRestartFlashOrTextAndProxyDeadFadesOnceWithoutOnDied()
        {
            GameObject root=Monster(out MonsterStat stat);MonsterHealthView health=Health(root,out RectTransform canvas,out TMP_Text text);BattleMonsterArtView view=View(root);
            int died=0;stat.OnDied+=()=>died++;
            for(int i=0;i<120;i++)stat.ApplyNetworkState(100,100,false);
            Assert.That(view.HitFlashCount,Is.Zero);Assert.That(health.TextRefreshCount,Is.EqualTo(1));Assert.That(text.text,Is.EqualTo("100 / 100"));
            stat.ApplyNetworkState(75,100,false);for(int i=0;i<120;i++)stat.ApplyNetworkState(75,100,false);
            Assert.That(view.HitFlashCount,Is.EqualTo(1));Assert.That(health.TextRefreshCount,Is.EqualTo(2));
            Invoke(health,"LateUpdate");Assert.That(canvas.position.y,Is.EqualTo(view.BodyRenderer.bounds.max.y+.25f).Within(.001));
            stat.ApplyNetworkState(0,100,true);Invoke(view,"LateUpdate");float deathAt=Get<float>(view,"_deathAt");
            Assert.That(died,Is.Zero,"Proxy ApplyNetworkState does not publish local death callbacks.");Assert.That(view.IsDying,Is.True);Assert.That(canvas.gameObject.activeSelf,Is.False);
            view.UpdatePresentation(root.transform.position,true,deathAt+.5f);Assert.That(view.Opacity,Is.EqualTo(.5f).Within(.01));
            for(int i=0;i<20;i++){stat.ApplyNetworkState(0,100,true);view.UpdatePresentation(root.transform.position,true,deathAt+.8f);}
            Assert.That(Get<float>(view,"_deathAt"),Is.EqualTo(deathAt));Assert.That(view.Opacity,Is.EqualTo(.2f).Within(.01));Assert.That(view.HitFlashCount,Is.EqualTo(1));
            Assert.That(health.TextRefreshCount,Is.EqualTo(3));Invoke(health,"LateUpdate");Assert.That(canvas.gameObject.activeSelf,Is.False);
        }

        [Test]
        public void AcceptedEventGateAllowsOneEffectPerApprovalAndAllowsLaterApprovalOfSamePair()
        {
            var gate=new BattlePresentationEventGate();Assert.That(gate.AcceptMerge(1,3,4),Is.True);Assert.That(gate.AcceptMerge(1,3,4),Is.False);
            Assert.That(gate.AcceptMerge(2,3,4),Is.True,"The same slot pair can be legitimately merged later.");
            Assert.That(gate.AcceptMerge(3,4,4),Is.False,"Selecting the result of Legendary materials is not another two-material Merge.");
            Assert.That(gate.AcceptMerge(3,-1,4),Is.False);Assert.That(gate.AcceptMerge(3,0,24),Is.False);Assert.That(gate.AcceptMerge(0,3,4),Is.False);
            Assert.That(gate.AcceptSpawn(3,1),Is.True);Assert.That(gate.AcceptSpawn(4,1),Is.False);Assert.That(gate.AcceptSpawn(3,2),Is.False);
            gate.Clear();Assert.That(gate.AcceptSpawn(1,1),Is.True,"Runtime IDs and notification sequences may restart in the next session.");
        }

        [Test]
        public void CoordinatorRejectsOldSessionNotificationsAndClearsPendingBeforeReusingSequenceAndRuntimeIds()
        {
            int before=BattlePresentationFrameCache.Count;
            var lifecycle=Create("Lifecycle").AddComponent<BattleRunnerLifecycle>();Context(lifecycle,"session-A");
            var sender=Create("Persistent authority",typeof(NetworkObject)).AddComponent<BattleWaveStateAuthority>();
            var coordinator=Create("Presentation coordinator").AddComponent<BattleMonsterPresentationCoordinator>();_coordinators.Add(coordinator);coordinator.Initialize(lifecycle,null);
            var timing=new BattleSpawnPresentationTime(358,361,1f/64f,Time.unscaledTimeAsDouble);
            Invoke(coordinator,"MergeAccepted",sender,"session-A",1UL,1,3,4);
            Invoke(coordinator,"MergeAccepted",sender,"session-A",1UL,1,3,4);
            Invoke(coordinator,"QueueSpawn",sender,"session-A",2UL,default(NetworkId),1UL,timing);
            Invoke(coordinator,"QueueSpawn",sender,"session-A",3UL,default(NetworkId),1UL,timing);
            Assert.That(Get<IList>(coordinator,"_merges").Count,Is.EqualTo(1));Assert.That(Get<IList>(coordinator,"_spawns").Count,Is.EqualTo(1));
            Context(lifecycle,"session-B");Invoke(coordinator,"MergeAccepted",sender,"session-A",3UL,1,3,4);
            Assert.That(Get<IList>(coordinator,"_merges").Count,Is.Zero);Assert.That(Get<IList>(coordinator,"_spawns").Count,Is.Zero);
            Invoke(coordinator,"MergeAccepted",sender,"session-B",1UL,1,3,4);Invoke(coordinator,"QueueSpawn",sender,"session-B",2UL,default(NetworkId),1UL,timing);
            Assert.That(Get<IList>(coordinator,"_merges").Count,Is.EqualTo(1));Assert.That(Get<IList>(coordinator,"_spawns").Count,Is.EqualTo(1));
            Invoke(coordinator,"ResetFromAuthority",sender);Assert.That(Get<IList>(coordinator,"_merges").Count,Is.Zero);Assert.That(Get<IList>(coordinator,"_spawns").Count,Is.Zero);
            Assert.That(coordinator.MergeEffectCount,Is.Zero);Assert.That(coordinator.SpawnEffectCount,Is.Zero,"Receiving a notification before the actual object/board exists must not fabricate an effect.");
            coordinator.Suspend();coordinator.Suspend();Assert.That(BattlePresentationFrameCache.Count,Is.EqualTo(before));
        }

        [TestCase(358, .0145f)] // Host receives the event in its spawn tick.
        [TestCase(361, .061375f)] // Proxy RPC ran at 361; its LateUpdate ran at predicted tick 392 in the same frame.
        public void FreshBossPortalUsesElapsedWallTimeAfterTheRpc(int rpcTick,float expectedAge)
        {
            var timing=new BattleSpawnPresentationTime(358,rpcTick,1f/64f,9.7471);
            Assert.That(timing.TryGetAge(9.7616,out float age),Is.True);
            Assert.That(age,Is.EqualTo(expectedAge).Within(.00001f));
            Assert.That(timing.TryGetAge(10.2,out _),Is.False,"Waiting for the view cannot revive an old spawn.");
        }

        [Test]
        public void DelayedRpcAlreadyOutsidePortalLifetimeIsSkippedImmediately()
        {
            var timing=new BattleSpawnPresentationTime(358,392,1f/64f,9.7471);
            Assert.That(timing.TryGetAge(9.7471,out float age),Is.False);
            Assert.That(age,Is.EqualTo(34f/64f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SharedPortalKeepsLatestBurstWhenSpawnViewsBecomeReadyOutOfOrder(bool newestFirst)
        {
            var coordinator = Create("Portal coordinator").AddComponent<BattleMonsterPresentationCoordinator>();
            _coordinators.Add(coordinator);
            coordinator.Initialize(null, null);
            var view = View(Monster(out _));
            var delayedView = View(Monster(out _));
            const LaneType first = LaneType.Player1Lane;
            const LaneType second = LaneType.Player2Lane;

            void Present(LaneType lane, ulong sequence, Vector3 position, BattleMonsterArtView monster, float age, float now)
                => Invoke(coordinator, "PresentSpawn", lane, position, sequence, monster, age, now);
            void AssertBurst(LaneType lane, float time, Vector3 position)
            {
                object portal = Invoke(coordinator, "Portal", lane);
                var type = portal.GetType();
                Assert.That((float)type.GetField("BurstAt").GetValue(portal), Is.EqualTo(time).Within(.00001f));
                Assert.That((Vector3)type.GetField("Position").GetValue(portal), Is.EqualTo(position));
            }

            if (newestFirst) Present(first, 12, Vector3.right, view, .02f, 10f);
            Present(first, 11, Vector3.left, view, .32f, 10f);
            if (!newestFirst) Present(first, 12, Vector3.right, view, .02f, 10f);
            AssertBurst(first, 9.98f, Vector3.right);

            // An older RPC arrived later and appears locally more recent. Its Monster still reveals.
            Present(first, 10, Vector3.back, delayedView, .08f, 10.11f);
            AssertBurst(first, 9.98f, Vector3.right);
            Assert.That(Get<float>(delayedView, "_revealAt"), Is.GreaterThan(-100f));
            // A new sequence with an earlier estimated start must not rewind the visible animation either.
            Present(first, 13, Vector3.up, view, .23f, 10.2f);
            AssertBurst(first, 9.98f, Vector3.right);
            Present(first, 14, Vector3.forward, view, .04f, 10.3f);
            Present(second, 8, Vector3.left, view, .32f, 10.3f);
            AssertBurst(first, 10.26f, Vector3.forward);
            AssertBurst(second, 9.98f, Vector3.left);
            Assert.That(coordinator.SpawnEffectCount, Is.EqualTo(6));

            coordinator.ClearSession();
            Present(first, 1, Vector3.zero, view, .01f, 1f);
            AssertBurst(first, .99f, Vector3.zero);
        }

        [Test]
        public void SnapshotMonsterReadinessAloneDoesNotQueueAPortalForALateJoin()
        {
            var lifecycle=Create("Joined lifecycle").AddComponent<BattleRunnerLifecycle>();Context(lifecycle,"already-running");
            var coordinator=Create("Presentation coordinator").AddComponent<BattleMonsterPresentationCoordinator>();
            _coordinators.Add(coordinator);coordinator.Initialize(lifecycle,null);
            var monster=Create("Snapshot Monster",typeof(NetworkObject)).AddComponent<BattleMonsterNetworkState>();
            Invoke(coordinator,"Ready",monster);
            Assert.That(Get<HashSet<BattleMonsterNetworkState>>(coordinator,"_ready"),Does.Contain(monster));
            Assert.That(Get<IList>(coordinator,"_spawns"),Is.Empty);
            Assert.That(coordinator.SpawnEffectCount,Is.Zero);
        }

        [Test]
        public void SpawnReadinessWaitsForActualObjectIdentityViewAndLocalPlacementButNeverReplaysExpiredOrDeadBirths()
        {
            Assert.That(BattlePresentationReadiness.Spawn(false,false,false,false,false,false,false),Is.EqualTo(BattleVisualReadiness.Wait));
            Assert.That(BattlePresentationReadiness.Spawn(true,false,false,false,false,false,false),Is.EqualTo(BattleVisualReadiness.Wait));
            Assert.That(BattlePresentationReadiness.Spawn(true,true,true,false,false,false,false),Is.EqualTo(BattleVisualReadiness.Wait));
            Assert.That(BattlePresentationReadiness.Spawn(true,true,true,false,true,false,false),Is.EqualTo(BattleVisualReadiness.Wait));
            Assert.That(BattlePresentationReadiness.Spawn(true,true,true,false,true,true,false),Is.EqualTo(BattleVisualReadiness.Ready));
            Assert.That(BattlePresentationReadiness.Spawn(true,true,true,true,true,true,false),Is.EqualTo(BattleVisualReadiness.Skip));
            Assert.That(BattlePresentationReadiness.Spawn(true,true,false,false,true,true,false),Is.EqualTo(BattleVisualReadiness.Skip));
            Assert.That(BattlePresentationReadiness.Spawn(false,false,false,false,false,false,true),Is.EqualTo(BattleVisualReadiness.Skip));
        }

        [Test]
        public void PortalLaneRequiresBoundLocalIdentityAndP2PerspectiveAndKeepsDailyBossOnTheP1Lane()
        {
            Assert.That(BattlePresentationReadiness.TryLane(0,false,BattleMonsterLanePolicy.EACH_FIELD,1,out _),Is.False);
            Assert.That(BattlePresentationReadiness.TryLane(2,false,BattleMonsterLanePolicy.EACH_FIELD,1,out _),Is.False);
            Assert.That(BattlePresentationReadiness.TryLane(2,true,BattleMonsterLanePolicy.EACH_FIELD,1,out var remote),Is.True);Assert.That(remote,Is.EqualTo(LaneType.Player2Lane));
            Assert.That(BattlePresentationReadiness.TryLane(2,true,BattleMonsterLanePolicy.EACH_FIELD,2,out var local),Is.True);Assert.That(local,Is.EqualTo(LaneType.Player1Lane));
            Assert.That(BattlePresentationReadiness.TryLane(1,false,BattleMonsterLanePolicy.EACH_FIELD,1,out var soloBoss),Is.True);Assert.That(soloBoss,Is.EqualTo(LaneType.Player1Lane));
            foreach (int viewer in new[]{ 1, 2 })
            {
                Assert.True(BattlePresentationReadiness.TryLane(viewer,true,BattleMonsterLanePolicy.BOSS_SHARED,0,out var shared));
                Assert.AreEqual(LaneType.Player1Lane,shared);
            }
        }
    }
}
