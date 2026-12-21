using System;
using System.Collections;
using System.Linq;
using System.IO;
using Fusion;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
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
        private static UnitPresentationProfile ArtworkFixture(long id, string grade, string key)
        {
            var p = ScriptableObject.CreateInstance<UnitPresentationProfile>();
            p.alienSpecId = id;
            p.registeredGrade = grade;
            p.presentationKey = key;
            p.fallbackCatalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            p.body = p.fallbackCatalog.Unit(BattleUnitVisual.Diad);
            p.useCustomBody = p.useInBattle = true;
            return p;
        }

        [Test]
        public void PreviewUsesMatchingProfileWithoutEnablingLiveSkinAndRejectsGradeMismatch()
        {
            var p = ArtworkFixture(22, "NORMAL", "registration-test");
            var unit = new GameObject("Preview", typeof(UnitData));
            try
            {
                p.useInBattle = false;
                var registry = new UnitPresentationRegistry(new[] { p });
                var data = unit.GetComponent<UnitData>();
                data.specId = 22;
                data.grade = "EPIC";
                Assert.False(BattleShowroomCharacter.TryPreviewArt(data, "NORMAL", registry, p.fallbackCatalog));
                Assert.IsNull(unit.GetComponent<BattleUnitArtView>());
                data.grade = "NORMAL";
                Assert.IsNull(registry.BindBattle(unit));
                Assert.True(BattleShowroomCharacter.TryPreviewArt(data, "NORMAL", registry, p.fallbackCatalog));
                Assert.AreSame(p, unit.GetComponent<BattleUnitArtView>().Profile);
                Assert.False(p.useInBattle);
            }
            finally { Object.DestroyImmediate(unit); Object.DestroyImmediate(p); }
        }

        [TestCase(29, "MYTHIC", true)]
        [TestCase(30, "MYTHIC", true)]
        [TestCase(22, "NORMAL", false)]
        public void PreviewWithoutProfilesUsesOnlyBuiltInSpecies(int id, string grade, bool expected)
        {
            var registry = new UnitPresentationRegistry(Array.Empty<UnitPresentationProfile>());
            var unit = new GameObject("Preview", typeof(UnitData));
            try
            {
                var data = unit.GetComponent<UnitData>();
                data.specId = id;
                data.grade = grade;
                var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                Assert.AreEqual(expected, BattleShowroomCharacter.TryPreviewArt(data, grade, registry, catalog));
                if (expected) Assert.AreEqual(id, unit.GetComponent<BattleUnitArtView>().BoundSpecId);
                else Assert.IsNull(unit.GetComponent<BattleUnitArtView>());
            }
            finally { Object.DestroyImmediate(unit); }
        }

        [Test]
        public void RuntimeQuarantinesBothSidesOfDuplicateIdsAndKeysWithoutLosingValidUnits()
        {
            var profiles = new[]
            {
                ArtworkFixture(1,"LEGEND","a"), ArtworkFixture(1,"LEGEND","b"),
                ArtworkFixture(2,"LEGEND","c"), ArtworkFixture(3,"LEGEND","C"),
                ArtworkFixture(4,"LEGEND","d"), ArtworkFixture(5,"LEGEND","good"), null
            };
            try
            {
                profiles[4].worldHeight = float.NaN;
                int warnings = 0;
                var registry = UnitPresentationRegistry.LoadAvailable(profiles, _ => warnings++);
                Assert.That(warnings, Is.EqualTo(6));
                Assert.That(registry.Profiles.Count, Is.EqualTo(1));
                Assert.True(registry.TryGet(5, "LEGEND", out var good));
                Assert.AreSame(profiles[5], good);
                Assert.False(registry.TryGet(5, "EPIC", out _));
                Assert.False(registry.TryGet(5, null, out _));
                Assert.That(UnitPresentationRegistry.LoadAvailable(Array.Empty<UnitPresentationProfile>(), null).Profiles, Is.Empty);
            }
            finally { foreach (var p in profiles) if (p != null) Object.DestroyImmediate(p); }
        }

        [Test]
        public void ReusedBoardUnitChangesRegisteredArtAndRestoresFallbackWithoutAffectingStats()
        {
            var normal = ArtworkFixture(22, "NORMAL", "base");
            var epic = ArtworkFixture(15, "EPIC", "result");
            var unit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                var label = new GameObject("GradeLabel");
                label.transform.SetParent(unit.transform, false);
                var data = unit.AddComponent<UnitData>();
                data.serverId = 100;
                data.specId = 22; data.grade = "NORMAL"; data.activeMutationType = "SWIFT";
                var registry = new UnitPresentationRegistry(new[] { normal, epic });
                var art = registry.BindBattle(unit);
                Assert.That(art.Profile, Is.SameAs(normal));
                Assert.That(registry.BindBattle(unit), Is.SameAs(art));
                Assert.False(unit.GetComponent<MeshRenderer>().enabled);
                Assert.False(label.activeSelf);
                var shot = art.CaptureShot(9);
                Assert.True(shot.Matches(art));
                data.specId = 15; data.grade = "EPIC";
                Assert.That(registry.BindBattle(unit), Is.SameAs(art));
                Assert.That(art.Profile, Is.SameAs(epic));
                Assert.False(shot.Matches(art));
                Assert.That(shot.Profile, Is.SameAs(normal));
                data.specId = 8; data.grade = "UNIQUE";
                Assert.IsNull(registry.BindBattle(unit));
                Assert.True(unit.GetComponent<MeshRenderer>().enabled);
                Assert.True(label.activeSelf);
                Assert.False(art.IsArtworkActive);
                data.specId = 15;
                Assert.IsNull(registry.BindBattle(unit), "Wrong grade should not reuse a registered species");
                data.grade = "EPIC";
                Assert.That(registry.BindBattle(unit), Is.SameAs(art));
                Assert.True(art.enabled && art.IsArtworkActive);
                Assert.That(unit.GetComponents<BattleUnitArtView>().Length, Is.EqualTo(1));
                Assert.That(data.serverId, Is.EqualTo(100));
                Assert.That(data.activeMutationType, Is.EqualTo("SWIFT"));
                epic.useInBattle = false;
                Assert.IsNull(registry.BindBattle(unit));
            }
            finally { Object.DestroyImmediate(unit); Object.DestroyImmediate(normal); Object.DestroyImmediate(epic); }
        }

        [Test]
        public void DevelopmentOverrideRoundTripSharesOneViewBeforeUpdateAndRestoresMergedArt()
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var owner = new GameObject("Artwork switch test");
            var unit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var normal = ArtworkFixture(22, "NORMAL", "base");
            var epic = ArtworkFixture(15, "EPIC", "result");
            try
            {
                var board = owner.AddComponent<FusionKidnapBoardView>();
                var controller = owner.AddComponent<BattleDevelopmentArtOverride>();
                var registry = new UnitPresentationRegistry(new[] { normal, epic });
                typeof(FusionKidnapBoardView).GetField("_artRegistry", flags).SetValue(board, registry);
                typeof(FusionKidnapBoardView).GetField("_artOverride", flags).SetValue(board, controller);
                typeof(BattleDevelopmentArtOverride).GetField("_catalog", flags).SetValue(controller, normal.fallbackCatalog);
                typeof(BattleDevelopmentArtOverride).GetField("_board", flags).SetValue(controller, board);
                var ensure = typeof(BattleDevelopmentArtOverride).GetMethod("EnsureView", flags);
                unit.name = "FusionKidnapUnit";
                var data = unit.AddComponent<UnitData>();
                data.specId = 22; data.grade = "NORMAL";
                ((System.Collections.Generic.List<GameObject>)board.VisibleUnits).Add(unit);
                var original = registry.BindBattle(unit);
                var originalShot = original.CaptureShot(5);

                // No Update between selection and the first shot, merger, or return to live art.
                controller.SetSelection(BattleDevelopmentArtOverride.Selection.Mecharon);
                var alias = (BattleUnitArtView)ensure.Invoke(controller, new object[] { data });
                Assert.AreSame(original, alias);
                Assert.IsNull(alias.Profile);
                Assert.False(originalShot.Matches(alias));
                var aliasShot = alias.CaptureShot(6);
                Assert.True(aliasShot.Matches(alias));
                data.specId = 15; data.grade = "EPIC";
                Assert.AreSame(alias, ensure.Invoke(controller, new object[] { data }));
                Assert.False(aliasShot.Matches(alias));
                controller.SetSelection(BattleDevelopmentArtOverride.Selection.Off);
                Assert.True(original.IsArtworkActive && original.enabled);
                Assert.AreSame(epic, original.Profile);
                Assert.That(unit.GetComponents<BattleUnitArtView>().Length, Is.EqualTo(1));
                Assert.False(unit.GetComponent<MeshRenderer>().enabled);
                controller.SetSelection(BattleDevelopmentArtOverride.Selection.Diad);
                Assert.AreSame(original, ensure.Invoke(controller, new object[] { data }));
                data.specId = 8; data.grade = "UNIQUE";
                controller.SetSelection(BattleDevelopmentArtOverride.Selection.Off);
                Assert.True(unit.GetComponent<MeshRenderer>().enabled);
                Assert.False(original.IsArtworkActive);
            }
            finally
            {
                Object.DestroyImmediate(owner); Object.DestroyImmediate(unit);
                Object.DestroyImmediate(normal); Object.DestroyImmediate(epic);
            }
        }

        [Test]
        public void PortraitCannotBeReimportedAsPoseVariantOrEffect()
        {
            var book = Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath);
            var png = book.Find(1, "LEGEND").texture;
            var empty = Array.Empty<Texture2D>();
            var sheet = new[] { png };
            Assert.Throws<ArgumentException>(() => UnitPresentationRegistrationWindow.CheckPortraitSeparation(book.entries, sheet, empty, null));
            Assert.Throws<ArgumentException>(() => UnitPresentationRegistrationWindow.CheckPortraitSeparation(book.entries, empty, sheet, null));
            Assert.Throws<ArgumentException>(() => UnitPresentationRegistrationWindow.CheckPortraitSeparation(book.entries, empty, empty, png));
        }

        [Test]
        public void RecipeIsOptionalForOldDraftsAndValidatesOnlySelectedEffects()
        {
            var catalog = UnitPresentationRegistrationWindow.ReadBattleBalance().Catalog;
            var draft = JsonUtility.FromJson<UnitCombatDraftWindow.Draft>(
                "{\"version\":1,\"id\":1,\"damage\":15,\"attackRate\":2,\"range\":4,\"basic\":\"SKILL_BASIC\",\"active\":\"DIAD_SEVER\"}");
            bool Valid() => UnitCombatDraftWindow.TryResolve(draft, 1, catalog, out _, out _, out _);
            Assert.True(Valid());
            draft.custom = true; draft.recipe = null;
            Assert.False(Valid());
            draft.active = "REMOVED";
            draft.recipe = new ShowroomSkillRecipe { targets = 3, poison = true, chain = true };
            draft = JsonUtility.FromJson<UnitCombatDraftWindow.Draft>(JsonUtility.ToJson(draft));
            Assert.True(UnitCombatDraftWindow.TryResolve(draft, 1, catalog, out _, out var active, out var error), error);
            Assert.IsNull(active);
            var r = draft.recipe;
            Assert.True(r.poison && r.chain); Assert.AreEqual(3, r.targets);
            r.cooldown = float.NaN; Assert.False(Valid());
            r.cooldown = 2; r.targets = 6; Assert.False(Valid());
            r.targets = 1; r.chainMultiplier = 1.1f; Assert.False(Valid());
            r.chain = false; Assert.True(Valid());
            r.poisonInterval = 0; Assert.False(Valid());
            r.poison = false; r.freeze = true; r.slowPercent = 100; Assert.False(Valid());
            r.freeze = false; r.splash = true; r.splashRadius = float.PositiveInfinity; Assert.False(Valid());
        }

        [Test]
        public void UnitDraftRejectsStaleIdsInvalidStatsAndWrongSkillSlots()
        {
            var catalog = UnitPresentationRegistrationWindow.ReadBattleBalance().Catalog;
            var draft = new UnitCombatDraftWindow.Draft { id = 1, damage = 25, attackRate = 2,
                range = 8, basic = "DIAD_ALTERNATE", active = "MECHARON_MISSILES" };
            bool Valid() => UnitCombatDraftWindow.TryResolve(draft, 1, catalog, out _, out _, out _);
            Assert.True(Valid());
            draft = JsonUtility.FromJson<UnitCombatDraftWindow.Draft>(JsonUtility.ToJson(draft));
            Assert.True(Valid());
            draft.active = "DIAD_ALTERNATE"; Assert.False(Valid());
            draft.active = "REMOVED"; Assert.False(Valid());
            draft.active = ""; Assert.True(Valid());
            draft.id = 2; Assert.False(Valid());
            draft.id = 1; draft.range = float.NaN; Assert.False(Valid());
            draft.range = 8; draft.attackRate = 51; Assert.False(Valid());
            draft.attackRate = 2; draft.damage = -1; Assert.False(Valid());
            draft.damage = 25; draft.version = 2; Assert.False(Valid());
            draft.version = 1; draft.basic = "DIAD_SEVER"; Assert.False(Valid());
        }

        [Test]
        public void RegistrationShowsRuntimeSkillsAndRefusesUnknownPortraitIds()
        {
            Assert.True(CanonicalBattleAlienIdProvider.TryCreate(out var ids, out var error), error);
            Assert.True(ids.TryGetGrade(29, out var grade));
            Assert.AreEqual("MYTHIC", grade);
            var data = CanonicalCompositeBattleBalanceProvider.LoadProduction(new ExistingMonsterPrefabRuntimeMapping(), ids);
            Assert.True(data.IsValid, string.Join("\n", data.ValidationErrors));
            Assert.AreEqual("DIAD_ALTERNATE", UnitPresentationRegistrationWindow.SkillLabel(data.Catalog, 29, 0));
            Assert.AreEqual("DIAD_SEVER", UnitPresentationRegistrationWindow.SkillLabel(data.Catalog, 29, 1));
            Assert.AreEqual("연결 확인 필요", UnitPresentationRegistrationWindow.SkillLabel(data.Catalog, long.MaxValue, 0));
            Assert.Throws<ArgumentException>(() => UnitPresentationRegistrationWindow.RegisterPortrait(long.MaxValue, null));
            Assert.Throws<ArgumentException>(() => UnitPresentationRegistrationWindow.RegisterPortrait(29, null));
        }

        [Test]
        public void TemplateCannotBePromotedToLiveAndPortraitAppendDoesNotOverwriteAnotherEntry()
        {
            var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.RegisterFixture(22,
                "__template-not-live", BattleUnitVisual.Diad, catalog, new Texture2D[4], new Texture2D[4], null, useInBattle:true));
            var lobby = ScriptableObject.CreateInstance<LobbyUnitPortraitCatalog>();
            try
            {
                var sprite = Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath).Find(1,"LEGEND");
                var original = new[] { new LobbyUnitPortraitCatalog.Entry { alienId=1, grade="LEGEND", sprite=sprite } };
                var appended = UnitPresentationRegistrationWindow.WithPortrait(original,22,"NORMAL",sprite);
                Assert.That(original.Length, Is.EqualTo(1));
                Assert.AreSame(appended[0],original[0]);
                lobby.entries = appended;
                Assert.AreSame(sprite, lobby.Find(22, "NORMAL"));
                Assert.IsNull(lobby.Find(22, "EPIC"));
                Assert.AreSame(appended,UnitPresentationRegistrationWindow.WithPortrait(appended,22,"NORMAL",sprite));
                Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.WithPortrait(appended,22,"EPIC",sprite));
            }
            finally { Object.DestroyImmediate(lobby); }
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
            const string folder=UnitPresentationRegistrationWindow.FixtureFolder;
            string path=folder+"/"+key+".asset";
            Assert.False(Directory.Exists(folder));
            var before=Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder);
            try {
                var catalog=Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                UnitPresentationRegistrationWindow.RegisterFixture(1,key,BattleUnitVisual.Diad,catalog,new Texture2D[4],new Texture2D[4],null);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
                var loaded=AssetDatabase.LoadAssetAtPath<UnitPresentationProfile>(path); Assert.True(loaded.IsValid(false,out string reason),reason);
                Assert.That(loaded.registeredGrade, Is.EqualTo("LEGEND"));
                Assert.False(loaded.useInBattle);
                Assert.True(new UnitPresentationRegistry(new[]{loaded}).TryGet(1,out var registered)); Assert.AreEqual(key,registered.presentationKey);
                Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.RegisterFixture(1,key+"-duplicate",
                    BattleUnitVisual.Diad,catalog,new Texture2D[4],new Texture2D[4],null));
                CollectionAssert.AreEquivalent(before,Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder));
            } finally {if(AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);}
        }
        [Test] public void RegistrationPreflightFailureDoesNotChangeSourceImporter()
        {
            string path="Assets/Art/Battle/ShowroomConcepts/DiadBoardViews.png";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);Assert.NotNull(texture);
            string before=EditorJsonUtility.ToJson(AssetImporter.GetAtPath(path));
            var invalid=ScriptableObject.CreateInstance<BattleUnitArtCatalog>();
            try {
                Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.RegisterFixture(1,"__invalid-profile",BattleUnitVisual.Diad,invalid,
                    new[]{texture,texture,texture,texture},new Texture2D[4],null));
                Assert.That(EditorJsonUtility.ToJson(AssetImporter.GetAtPath(path)),Is.EqualTo(before));
                Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.RegisterFixture(1,"__invalid-dark",BattleUnitVisual.Diad,invalid,
                    new Texture2D[4],new[]{texture,null,null,null},null));
            } finally {Object.DestroyImmediate(invalid);}
        }
        [Test] public void RegistrationAcceptsNativePngLargerThanCurrentImportSize()
        {
            const string folder=UnitPresentationRegistrationWindow.FixtureFolder;
            const string key="__balance-lab-native-png-test";
            string profilePath=folder+"/"+key+".asset";
            Assert.False(Directory.Exists(folder));Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(profilePath));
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
                    Assert.Throws<ArgumentException>(()=>UnitPresentationRegistrationWindow.RegisterFixture(1,key,BattleUnitVisual.Diad,invalid,
                        new[]{texture,texture,texture,texture},new Texture2D[4],null));
                    Assert.That(EditorJsonUtility.ToJson(AssetImporter.GetAtPath(png)),Is.EqualTo(originalImporter),"Importer settings must roll back after final validation failure");
                    Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(png).width,Is.LessThan(3072));
                } finally {Object.DestroyImmediate(invalid);}
                var profile=UnitPresentationRegistrationWindow.RegisterFixture(1,key,BattleUnitVisual.Diad,catalog,
                    new[]{texture,texture,texture,texture},new Texture2D[4],texture);
                Assert.True(profile.IsValid(false,out string reason),reason); Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(png).width,Is.EqualTo(3072));
                Resources.UnloadAsset(profile);
                var restored=AssetDatabase.LoadAssetAtPath<UnitPresentationProfile>(profilePath);
                Assert.True(restored.useCustomBody);Assert.True(restored.useCustomEffects);
                Assert.True(restored.Body.HasValidBounds);Assert.True(restored.Effects.HasValidBounds);
                var sprite=restored.Body.Pose(BattleArtPose.Attack).Create(BattleArtFacing.Front,1.44f,false);
                var effect=restored.Effects.Create(4);
                try {Assert.NotNull(sprite);Assert.NotNull(effect);}finally{Object.DestroyImmediate(sprite);Object.DestroyImmediate(effect);}
            } finally {Object.DestroyImmediate(raw);AssetDatabase.DeleteAsset(folder);}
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
        private const string OwnsPlayEntry = "BalanceLabSmoke.OwnsPlayEntry";
        [UnitySetUp] public IEnumerator Enter()
        {
            if (Application.isPlaying)
            {
                Assert.True(SessionState.GetBool(OwnsPlayEntry, false));
                yield break;
            }
            Assert.False(SessionState.GetBool(OwnsPlayEntry, false), "A previous Balance Lab run did not restore its Play start scene.");
            // Batch suites can inherit temporary dirty scenes from earlier EditMode tests.
            if (!Application.isBatchMode)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    Assert.False(SceneManager.GetSceneAt(i).isDirty, "Save open scenes first");
            }
            var start = AssetDatabase.LoadAssetAtPath<SceneAsset>(DevelopmentBalanceLab.ScenePath);
            Assert.NotNull(start);
            SessionState.SetString(Key, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(OwnsPlayEntry, true);
            EditorSceneManager.playModeStartScene = start;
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
            if (!SessionState.GetBool(OwnsPlayEntry, false)) yield break;
            if(Application.isPlaying) {
                var lab=Object.FindFirstObjectByType<DevelopmentBalanceLab>();if(lab!=null)lab.CancelExperiment();
                double until=Time.realtimeSinceStartupAsDouble+15;while(lab!=null&&lab.IsRunning&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                yield return new ExitPlayMode();
            }
            if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == DevelopmentBalanceLab.ScenePath)
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key, string.Empty));
            SessionState.EraseBool(OwnsPlayEntry);
            SessionState.EraseString(Key);
        }
    }
}
