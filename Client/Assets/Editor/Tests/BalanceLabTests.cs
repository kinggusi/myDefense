using System;
using System.Collections;
using System.Linq;
using System.IO;
using Fusion;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using MyDefenseGame.Editor.FeatureTesting;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Assert = NUnit.Framework.Assert;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BalanceLabTests
    {
        [TestCase(320,480)] [TestCase(640,480)] [TestCase(1008,656)] [TestCase(1280,720)]
        public void LabUiFitsPanelAndKeepsInputAndBothSelectorArrowsWithinWidth(int width,int height)
        {
            Rect panel=DevelopmentBalanceLab.ControlsRectFor(width,height);
            Assert.That(panel.xMin,Is.GreaterThanOrEqualTo(0));Assert.That(panel.xMax,Is.LessThanOrEqualTo(width));
            Assert.That(panel.yMax,Is.LessThanOrEqualTo(height));
            float content=DevelopmentBalanceLab.ContentWidthFor(panel.width,16);
            Assert.That(content,Is.LessThan(panel.width));Assert.That(content,Is.GreaterThan(200));
            float input=DevelopmentBalanceLab.InputWidthFor(content),arrow=DevelopmentBalanceLab.ArrowWidthFor(content);
            Assert.That(content-input-8,Is.GreaterThan(90));Assert.That(content-arrow*2-8,Is.GreaterThan(100));
            Rect preview=DevelopmentBalanceLab.PreviewRectFor(width,height);
            Assert.That(preview.xMin*width,Is.GreaterThanOrEqualTo(panel.xMax));Assert.That(preview.xMax,Is.EqualTo(1).Within(.0001f));
        }
        [Test] public void LabUiLongUnbrokenPathsWrapWithoutLosingCharacters()
        {
            // Batch EditMode can start before the first Inspector initializes EditorStyles.
            var label = Application.isBatchMode
                ? EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector).label
                : EditorStyles.label;
            var style = new GUIStyle(label) { wordWrap = true };
            string token="C:/Users/Test/AppData/LocalLow/MyDefense/BalanceLab/"+new string('W',100)+".json";
            string wrapped=DevelopmentBalanceLab.WrapLongTokens(token,180,style);
            Assert.That(wrapped,Does.Contain("\n"));Assert.That(wrapped.Replace("\n",""),Is.EqualTo(token));
            foreach(string line in wrapped.Split('\n'))Assert.That(style.CalcSize(new GUIContent(line)).x,Is.LessThanOrEqualTo(180));
        }
        private static AppliedDamageObservation Hit(float amount = 10f, float accepted = 10f, bool killed = false,
            DamageObservationKind kind = DamageObservationKind.Direct, string session = "test", long attacker = 1, ulong target = 1)
            => new(new DamagePayload { BattleSessionId = session, AttackerId = attacker, TargetRuntimeId = target, Amount = amount, ObservationKind = kind }, accepted, killed);
        private static BalanceLabMeasurement Meter() { var m = new BalanceLabMeasurement("test", 10f, new long[] { 1 }); m.RegisterTarget(1, 0f); return m; }
        [Test] public void FixedWindowIncludesIdleAndOverkillDoesNotInflateDps()
        {
            var m = Meter(); Assert.True(m.Record(Hit(100, 30, true), 2f)); m.Finish(10f, true, "done");
            Assert.That(m.Result.actualDps, Is.EqualTo(3f)); Assert.That(m.Result.overkill, Is.EqualTo(70f));
            Assert.That(m.Result.kills, Is.EqualTo(1)); Assert.That(m.Result.meanTargetTtkSeconds, Is.EqualTo(2f));
        }
        [Test] public void PartialResultFreezesAndCannotBeConvertedToComplete()
        {
            var m = Meter(); m.Record(Hit(), 1f); m.Finish(2, false, "cancel");
            m.Advance(10); m.Shot("test", 1); m.Finish(10, true, "done");
            Assert.False(m.Record(Hit(), 2)); Assert.False(m.RegisterTarget(2, 2));
            Assert.False(m.Result.completed); Assert.That(m.Result.elapsedSeconds, Is.EqualTo(2)); Assert.That(m.Result.actualDps, Is.EqualTo(5)); Assert.That(m.Result.shots, Is.Zero);
        }
        [Test] public void SessionAttackerTargetAndTimeAreFiltered()
        {
            var m = Meter(); Assert.False(m.Record(Hit(session:"other"), 1)); Assert.False(m.Record(Hit(attacker:2), 1));
            Assert.False(m.Record(Hit(target:2), 1)); Assert.False(m.Record(Hit(), -1)); Assert.False(m.Record(Hit(), 10.001f));
            Assert.False(m.Record(Hit(amount:float.NaN), 1)); Assert.False(m.Record(Hit(accepted:0), 1));
            m.Shot("other",1); m.Shot("test",2); Assert.That(m.Result.effectiveDamage, Is.Zero); Assert.That(m.Result.shots, Is.Zero);
        }
        [Test] public void CategoriesAndSpawnRelativeTtkAreMeasured()
        {
            var m = Meter(); m.RegisterTarget(2, 3f); m.Record(Hit(), 1f); m.Record(Hit(kind:DamageObservationKind.Splash), 2f);
            m.Record(Hit(kind:DamageObservationKind.DamageOverTime,target:2,killed:true), 5f);
            Assert.False(m.Record(Hit(target:2,killed:true),6f)); Assert.That(m.Result.kills, Is.EqualTo(1));
            Assert.That(m.Result.directDamage, Is.EqualTo(10)); Assert.That(m.Result.splashDamage, Is.EqualTo(10)); Assert.That(m.Result.dotDamage, Is.EqualTo(10));
            Assert.That(m.Result.meanTargetTtkSeconds, Is.EqualTo(2)); Assert.That(m.Result.firstKillSeconds, Is.EqualTo(5));
        }
        [Test] public void FloatHpQuantizationStillCountsActualAcceptedLoss()
        { var m=Meter(); Assert.True(m.Record(Hit(.005f,.0078125f),1)); Assert.That(m.Result.effectiveDamage,Is.EqualTo(.0078125f)); Assert.That(m.Result.overkill,Is.Zero); }
        [Test] public void DiagnosticsCannotPreventDamageOrOtherSubscribers()
        {
            var go=new GameObject("observer test");
            try {
                var stat=go.AddComponent<MonsterStat>(); stat.InitializeHp(100); int observed=0;
                stat.DevelopmentDamageApplied += _ => throw new InvalidOperationException("intentional observer failure");
                stat.DevelopmentDamageApplied += hit => { observed++; Assert.That(hit.EffectiveDamage,Is.EqualTo(10)); };
                LogAssert.Expect(UnityEngine.LogType.Exception, "InvalidOperationException: intentional observer failure");
                stat.ApplyDamage(Hit().Payload); Assert.That(stat.CurrentHp,Is.EqualTo(90)); Assert.That(observed,Is.EqualTo(1));
            } finally {Object.DestroyImmediate(go);}
        }
        [TestCase(-1)] [TestCase(24)] [TestCase(int.MaxValue)] public void SlotBoundsRejectOverflow(int slot)
        { var settings=new BalanceLabSettings {monsterId="test",firstSlot=slot}; Assert.False(settings.Validate(out _)); }
        [Test] public void SettingsRoundTripAndFiniteBounds()
        {
            var s=new BalanceLabSettings {monsterId="test",manualStats=true}; Assert.True(s.Validate(out _));
            var copy=JsonUtility.FromJson<BalanceLabSettings>(JsonUtility.ToJson(s)); Assert.True(copy.Validate(out _));
            s.damage=float.NaN; Assert.False(s.Validate(out _)); s.damage=10; s.repeats=11; Assert.False(s.Validate(out _));
        }
        [Test] public void IncompleteWindowCannotBeMarkedComplete()
        { var m=Meter(); Assert.False(m.RegisterTarget(2,11)); m.Finish(2,true,"early"); Assert.False(m.Result.completed); }
        [Test] public void ExplicitTemplateProfilePreservesDefaultsAndSurvivesSerialization()
        {
            var p=ScriptableObject.CreateInstance<UnitPresentationProfile>(); var restored=ScriptableObject.CreateInstance<UnitPresentationProfile>();
            try {
                p.alienSpecId=1; p.presentationKey="test"; p.animationArchetype=BattleUnitVisual.Mecharon;
                p.fallbackCatalog=Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath); p.ApplyArchetypeDefaults();
                Assert.True(p.IsValid(false,out string reason),reason); Assert.That(p.worldHeight,Is.EqualTo(1.36f));
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(p),restored);
                Assert.True(restored.IsValid(false,out reason),reason); Assert.AreSame(restored.fallbackCatalog.Unit(BattleUnitVisual.Mecharon),restored.Body);
                Assert.Throws<ArgumentException>(()=>new UnitPresentationRegistry(new[]{p,restored}));
                p.animationArchetype=(BattleUnitVisual)999; Assert.False(p.IsValid(false,out _));
            } finally {Object.DestroyImmediate(p);Object.DestroyImmediate(restored);}
        }
        [Test] public void InvalidAtlasBoundsAreRejectedWithoutChangingLegacyAvailability()
        {
            var texture=new Texture2D(6,1);
            try { var effect=new BattleEffectArt(texture,Enumerable.Repeat(new RectInt(0,0,0,0),6).ToArray()); Assert.True(effect.Available);Assert.False(effect.HasValidBounds);
                var body=new BattleDirectionArt(texture,null,new[]{new RectInt(0,0,1,1),new RectInt(1,0,1,1),new RectInt(5,0,2,1)},null); Assert.False(body.HasValidBounds);
            } finally {Object.DestroyImmediate(texture);}
        }
        [Test] public void RegistrationCreatesExplicitCanonicalProfileAndReloadsIt()
        {
            const string key="__balance-lab-registration-test";
            string path="Assets/Resources/"+UnitPresentationProfile.ResourceFolder+"/"+key+".asset";
            Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(path));
            try {
                var p=UnitPresentationRegistrationWindow.Register(1,key,BattleUnitVisual.Diad,Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath),new Texture2D[4],new Texture2D[4],null);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
                var loaded=AssetDatabase.LoadAssetAtPath<UnitPresentationProfile>(path); Assert.True(loaded.IsValid(false,out string reason),reason);
                Assert.True(UnitPresentationRegistry.Load().TryGet(1,out var registered)); Assert.AreEqual(key,registered.presentationKey);
            } finally {AssetDatabase.DeleteAsset(path);}
        }
        [Test] public void RegistrationPreflightFailureDoesNotChangeSourceImporter()
        {
            string path="Assets/Art/Battle/ShowroomConcepts/DiadBoardViews.png";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);Assert.NotNull(texture);
            string before=EditorJsonUtility.ToJson(AssetImporter.GetAtPath(path));
            var invalid=ScriptableObject.CreateInstance<BattleUnitArtCatalog>();
            try {
                Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.Register(1,"__invalid-profile",BattleUnitVisual.Diad,invalid,
                    new[]{texture,texture,texture,texture},new Texture2D[4],null));
                Assert.That(EditorJsonUtility.ToJson(AssetImporter.GetAtPath(path)),Is.EqualTo(before));
                Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.Register(1,"__invalid-dark",BattleUnitVisual.Diad,invalid,
                    new Texture2D[4],new[]{texture,null,null,null},null));
            } finally {Object.DestroyImmediate(invalid);}
        }
        [Test] public void RegistrationAcceptsNativePngLargerThanCurrentImportSize()
        {
            const string folder="Assets/__BalanceLabRegistrationFixture";
            const string key="__balance-lab-native-png-test";
            string profilePath="Assets/Resources/"+UnitPresentationProfile.ResourceFolder+"/"+key+".asset";
            Assert.False(AssetDatabase.IsValidFolder(folder));Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(profilePath));
            AssetDatabase.CreateFolder("Assets","__BalanceLabRegistrationFixture");
            var raw=new Texture2D(3072,12,TextureFormat.RGBA32,false);
            try {
                raw.SetPixels32(Enumerable.Repeat(new Color32(30,200,120,255),3072*12).ToArray());raw.Apply();
                string png=folder+"/pose.png";File.WriteAllBytes(png,raw.EncodeToPNG());AssetDatabase.ImportAsset(png);
                var importer=(TextureImporter)AssetImporter.GetAtPath(png);importer.maxTextureSize=256;importer.npotScale=TextureImporterNPOTScale.ToNearest;importer.SaveAndReimport();
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(png);Assert.That(texture.width,Is.LessThan(3072));
                var catalog=Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                var invalid=ScriptableObject.CreateInstance<BattleUnitArtCatalog>();
                string originalImporter=EditorJsonUtility.ToJson(importer);
                try {
                    invalid.Configure(catalog.Unit(BattleUnitVisual.Diad),catalog.Unit(BattleUnitVisual.Mecharon),catalog.Unit(BattleUnitVisual.Puppeteer1),catalog.Doll,
                        new BattleEffectArt(texture,new RectInt[6]),catalog.Effects(BattleUnitVisual.Mecharon),catalog.Effects(BattleUnitVisual.Puppeteer1),catalog.BoardTexture,catalog.ReliefShader,catalog.BoardShader);
                    Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.Register(1,key,BattleUnitVisual.Diad,invalid,
                        new[]{texture,texture,texture,texture},new Texture2D[4],null));
                    Assert.That(EditorJsonUtility.ToJson(AssetImporter.GetAtPath(png)),Is.EqualTo(originalImporter),"Importer settings must roll back after final validation failure");
                    Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(png).width,Is.LessThan(3072));
                } finally {Object.DestroyImmediate(invalid);}
                var profile=UnitPresentationRegistrationWindow.Register(1,key,BattleUnitVisual.Diad,catalog,
                    new[]{texture,texture,texture,texture},new Texture2D[4],texture);
                Assert.True(profile.IsValid(false,out string reason),reason); Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(png).width,Is.EqualTo(3072));
                Resources.UnloadAsset(profile);
                var restored=AssetDatabase.LoadAssetAtPath<UnitPresentationProfile>(profilePath);
                Assert.True(restored.useCustomBody);Assert.True(restored.useCustomEffects);
                Assert.True(restored.Body.HasValidBounds);Assert.True(restored.Effects.HasValidBounds);
                var sprite=restored.Body.Pose(BattleArtPose.Attack).Create(BattleArtFacing.Front,1.44f,false);
                var effect=restored.Effects.Create(4);
                try {Assert.NotNull(sprite);Assert.NotNull(effect);}finally{Object.DestroyImmediate(sprite);Object.DestroyImmediate(effect);}
            } finally {Object.DestroyImmediate(raw);AssetDatabase.DeleteAsset(profilePath);AssetDatabase.DeleteAsset(folder);}
        }
        [Test] public void IsolatedSceneIsRegisteredAndExcludedFromProduction()
        {
            Assert.That(FeatureTestCatalog.CreateDefault().Cases.Any(c=>c.ScenePath==DevelopmentBalanceLab.ScenePath),Is.True);
            Assert.False(EditorBuildSettings.scenes.Any(s=>s.enabled&&s.path==DevelopmentBalanceLab.ScenePath));
            var scene=EditorSceneManager.OpenPreviewScene(DevelopmentBalanceLab.ScenePath);
            try {
                var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                Assert.That(all,Has.None.Null); Assert.That(all.OfType<BattleShowroomWindow>().Count(),Is.EqualTo(1));
                var so=new SerializedObject(all.OfType<DevelopmentBalanceLab>().Single());
                Assert.That(so.FindProperty("_slots").arraySize,Is.EqualTo(24)); Assert.NotNull(so.FindProperty("_monsterPrefab").objectReferenceValue);
            } finally {EditorSceneManager.ClosePreviewScene(scene);}
        }
    }

    public sealed class BalanceLabPlaySmokeTests
    {
        private const string Key="BalanceLabSmoke.PreviousScene";
        [UnitySetUp] public IEnumerator Enter()
        {
            if(Application.isPlaying) yield break;
            for(int i=0;i<SceneManager.sceneCount;i++) Assert.False(SceneManager.GetSceneAt(i).isDirty,"Save open scenes first");
            SessionState.SetString(Key,AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(DevelopmentBalanceLab.ScenePath);
            yield return new EnterPlayMode();
        }
        [UnityTest] public IEnumerator RealProjectilesDealDamageAcrossFreshRepeatedSessions()
        {
            yield return null;
            var lab=Object.FindFirstObjectByType<DevelopmentBalanceLab>(); Assert.NotNull(lab);
            lab.Settings.manualStats=true;lab.Settings.damage=100;lab.Settings.attackRate=3;lab.Settings.range=20;
            lab.Settings.monsterHp=1000;lab.Settings.monsterSpeed=0;lab.Settings.monsterCount=2;lab.Settings.seconds=10;lab.Settings.repeats=3;
            lab.Settings.previewVisual=0;lab.BeginExperiment();
            double firstDeadline=Time.realtimeSinceStartupAsDouble+10;
            while(Object.FindFirstObjectByType<MonsterStat>()==null&&lab.IsRunning&&Time.realtimeSinceStartupAsDouble<firstDeadline)yield return null;
            var dummy=Object.FindFirstObjectByType<MonsterStat>(); Assert.NotNull(dummy,lab.Status);
            Vector3 stationary=dummy.transform.position;
            yield return new WaitForSeconds(.2f);
            Assert.That(Vector3.Distance(stationary,dummy.transform.position),Is.LessThan(.001f),"Stationary fixture moved on its first network ticks");
            double deadline=Time.realtimeSinceStartupAsDouble+50;
            while(lab.IsRunning&&Time.realtimeSinceStartupAsDouble<deadline) yield return null;
            Assert.False(lab.IsRunning,lab.Status); Assert.That(lab.Results.Count,Is.EqualTo(3),lab.Status);
            foreach(var result in lab.Results) {Assert.True(result.completed);Assert.That(result.shots,Is.GreaterThan(0));Assert.That(result.effectiveDamage,Is.GreaterThan(0));Assert.That(result.actualDps,Is.GreaterThan(0));Assert.That(result.elapsedSeconds,Is.EqualTo(10));Assert.That(result.appliedSnapshot.Damage,Is.EqualTo(100));}
            Assert.That(Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None),Is.Empty);
            Assert.That(Object.FindObjectsByType<MonsterStat>(FindObjectsSortMode.None),Is.Empty);
            SessionState.SetString("BalanceLabSmoke.Results",string.Join("; ",lab.Results.Select(r=>$"run={r.run} DPS={r.actualDps} damage={r.effectiveDamage} shots={r.shots} complete={r.completed}")));
        }
        [UnityTearDown] public IEnumerator Exit()
        {
            if(Application.isPlaying) {
                var lab=Object.FindFirstObjectByType<DevelopmentBalanceLab>();if(lab!=null)lab.CancelExperiment();
                double until=Time.realtimeSinceStartupAsDouble+15;while(lab!=null&&lab.IsRunning&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                yield return new ExitPlayMode();
            }
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key,string.Empty));SessionState.EraseString(Key);
        }
    }
}
