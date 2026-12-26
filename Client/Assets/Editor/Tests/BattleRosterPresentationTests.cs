using System.Collections.Generic;
using System.Reflection;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Showroom;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class BattleRosterPresentationTests
{
    [TestCase("Android", TextureImporterFormat.ETC2_RGBA8)]
    [TestCase("iPhone", TextureImporterFormat.ASTC_6x6)]
    public void RosterSheetsRetainAlphaAndNativeSizeWithMobileCompression(string platform, TextureImporterFormat format)
    {
        foreach (var grade in new[] { "Normal", "Epic", "Unique", "Legend", "Mythic",
            "NormalStrike", "LegendStrike", "Frost", "FrostStrike", "Plump", "PlumpStrike", "Grafts", "Special", "AugmentPortraits", "Ready" })
        foreach (var suffix in new[] { "", "Side", "Rear" })
        {
            if (suffix != "" && (grade is "Frost" or "FrostStrike" or "Plump" or "PlumpStrike" or "Grafts" or "AugmentPortraits" or "Ready")) continue;
            string path = $"Assets/Resources/Battle/Roster/{grade}{suffix}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.That(importer, Is.Not.Null, path);
            Assert.That(importer.alphaSource, Is.EqualTo(TextureImporterAlphaSource.FromInput), path);
            Assert.That(importer.alphaIsTransparency, Is.True, path);
            Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
            Assert.That(importer.GetPlatformTextureSettings("Standalone").overridden, Is.False, path);
            var settings = importer.GetPlatformTextureSettings(platform);
            Assert.That(settings.overridden, Is.True, path);
            Assert.That(settings.format, Is.EqualTo(format), path);
            Assert.That(settings.maxTextureSize, Is.EqualTo(2048), path);
            Assert.That(settings.allowsAlphaSplitting, Is.False, path);
        }
    }

    [Test]
    public void AllFortyFourSlotsResolveToDistinctFramesExceptTheTwoPuppetKits()
    {
        var frames = new HashSet<(Texture2D, Rect)>();
        var labels = new HashSet<string>();
        for (int id = 1; id <= BattleRosterArt.Count; id++)
        {
            string label = BattleRosterArt.Label(id);
            Assert.That(label, Is.Not.Null.And.Not.Empty);
            if (id is >= 8 and <= 28)
                Assert.That(label, Is.EqualTo(BattleRosterArt.Label(id - 7)));
            else Assert.That(labels.Add(label), Is.True, label);
            var sprite = BattleRosterArt.CreatePreview(id);
            Assert.That(sprite, Is.Not.Null, label);
            try
            {
                var r = sprite.rect;
                Assert.That(r.xMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(r.yMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(r.xMax, Is.LessThanOrEqualTo((float)sprite.texture.width));
                Assert.That(r.yMax, Is.LessThanOrEqualTo((float)sprite.texture.height));
                Assert.That(frames.Add((sprite.texture, r)), Is.EqualTo(id != 32), label);
                if (BattleRosterArt.UsesRoster(id))
                {
                    int cols = id >= 33 ? 4 : 3;
                    Assert.That(sprite.texture.width, Is.EqualTo(418 * cols), label);
                    Assert.That(sprite.texture.mipmapCount, Is.GreaterThan(1), label);
                    var sheet = id <= 7 ? "Legend" : id <= 14 ? "Unique" : id <= 21 ? "Epic" : id <= 28 ? "Normal" : "Mythic";
                    Assert.That(sprite.texture.name, Is.EqualTo(sheet), label);
                    int cell = id >= 33 ? id - 33 : (id - 1) % 7;
                    Assert.That(r.x, Is.EqualTo(418 * (cell % cols)), label);
                    Assert.That(r.y, Is.EqualTo(418 * (2 - cell / cols)), label);
                    Assert.That(r.size, Is.EqualTo(Vector2.one * 418f), label);
                }
            }
            finally { Object.DestroyImmediate(sprite); }
        }
        Assert.That(frames.Count, Is.EqualTo(43));
        Assert.That(labels.Count, Is.EqualTo(23));
    }

    [TestCase(-1)] [TestCase(0)] [TestCase(45)] [TestCase(48)] [TestCase(500)]
    public void NoArbitraryMappingForOtherIds(int id)
    {
        Assert.That(BattleRosterArt.CreatePreview(id), Is.Null);
        Assert.That(BattleRosterArt.Label(id), Is.Null);
    }

    [Test]
    public void FortyTurnaroundsUseTheMatchingSheetsAndSixteenHavePaintedAttacks()
    {
        var frames = new HashSet<(Texture2D, Rect)>();
        for (int id = 1; id <= 44; id++)
        {
            if (id is >= 29 and <= 32)
            {
                Assert.That(BattleRosterArt.TryGet(id, out _), Is.False);
                continue;
            }
            Assert.That(BattleRosterArt.TryGet(id, out var art), Is.True, $"Alien {id}");
            Assert.That(art.Available(false), Is.False);
            if (id is <= 7 or >= 22 and <= 28 or 41 or 44)
                Assert.That(art.Pose(BattleArtPose.Attack).HasValidBounds, Is.True);
            else Assert.That(art.Pose(BattleArtPose.Attack), Is.Null);
            Assert.That(art.Pose(BattleArtPose.Idle).HasValidBounds, Is.True);
            Assert.That(BattleRosterArt.CreatePreview(id, (BattleArtFacing)99), Is.Null);
            string sheet = id <= 7 ? "Legend" : id <= 14 ? "Unique" : id <= 21 ? "Epic" : id <= 28 ? "Normal" : "Mythic";
            int cell = id >= 33 ? id - 33 : (id - 1) % 7;
            int cols = id >= 33 ? 4 : 3;
            foreach (var facing in new[] { BattleArtFacing.Front, BattleArtFacing.Side, BattleArtFacing.Rear })
            {
                var sprite = BattleRosterArt.CreatePreview(id, facing);
                Assert.That(sprite, Is.Not.Null, $"Alien {id} / {facing}");
                try
                {
                    Assert.That(sprite.texture.name, Is.EqualTo(facing == BattleArtFacing.Front ? sheet : sheet + facing));
                    Assert.That(sprite.texture.mipmapCount, Is.GreaterThan(1));
                    Assert.That(frames.Add((sprite.texture, sprite.rect)), Is.True);
                    Assert.That(sprite.rect.center.x / sprite.texture.width, Is.EqualTo((cell % cols + .5f) / cols).Within(.02f));
                    Assert.That(sprite.rect.center.y / sprite.texture.height, Is.EqualTo((2 - cell / cols + .5f) / 3f).Within(.02f));
                }
                finally { Object.DestroyImmediate(sprite); }
            }
        }
        Assert.That(frames.Count, Is.EqualTo(120));
    }

    [TestCase(5, 6, BattleArtFacing.Rear, 836)]
    [TestCase(14, 11, BattleArtFacing.Rear, 418)]
    [TestCase(38, 34, BattleArtFacing.Rear, 836)]
    [TestCase(43, 39, BattleArtFacing.Rear, 418)]
    [TestCase(44, 40, BattleArtFacing.Rear, 418)]
    [TestCase(14, 11, BattleArtFacing.Side, 418)]
    [TestCase(43, 39, BattleArtFacing.Side, 418)]
    [TestCase(44, 40, BattleArtFacing.Side, 418)]
    [TestCase(44, 40, BattleArtFacing.Front, 418)]
    public void RepackedArtworkKeepsProtectionInsideItsOwnCell(int first, int second, BattleArtFacing facing, int divider)
    {
        var a = BattleRosterArt.CreatePreview(first, facing);
        var b = BattleRosterArt.CreatePreview(second, facing);
        try
        {
            Assert.That(a.texture, Is.SameAs(b.texture));
            Assert.That(first == 5 ? a.rect.xMax : a.rect.yMax, Is.EqualTo(divider));
            Assert.That(first == 5 ? b.rect.xMin : b.rect.yMin, Is.EqualTo(divider));
        }
        finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
    }

    [Test]
    public void AugmentPortraitsCoverAllSixteenIdsIncludingDistinctPuppetFormations()
    {
        Assert.That(BattleRosterArt.Label(26), Is.EqualTo("봄비"));
        Assert.That(BattleRosterArt.CreateAugmentPortrait(28), Is.Null);
        Assert.That(BattleRosterArt.CreateAugmentPortrait(45), Is.Null);
        var frames = new HashSet<Rect>();
        for (int id = 29; id <= 44; ++id)
        {
            var card = BattleRosterArt.CreateAugmentPortrait(id);
            try
            {
                Assert.That(card.texture.name, Is.EqualTo("AugmentPortraits"));
                Assert.That(frames.Add(card.rect), Is.True);
                int cell = id - 29;
                Assert.That(card.rect, Is.EqualTo(new Rect(cell % 4 * 320, (3 - cell / 4) * 320, 320, 320)));
            }
            finally { Object.DestroyImmediate(card); }
        }
    }

    [Test]
    public void FeaturedArtUsesTheNewBodyAcrossDirectionsAndTheFourthColumnForFlyingDolls()
    {
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        for (int id = 29; id <= 32; id++)
        {
            Assert.That(BattleUnitArtCatalog.TryGetCanonicalVisual(id, out var visual), Is.True);
            foreach (BattleArtFacing facing in System.Enum.GetValues(typeof(BattleArtFacing)))
            {
                var preview = BattleRosterArt.CreatePreview(id, facing);
                try
                {
                    Assert.That(preview.texture.name, Is.EqualTo(facing == BattleArtFacing.Front ? "Special" : "Special" + facing));
                    Assert.That(preview.rect, Is.EqualTo(new Rect(Mathf.Min(id - 29, 2) * 336, 1008, 336, 336)));
                }
                finally { Object.DestroyImmediate(preview); }
            }
            if (id < 31) continue;
            var doll = new BattleUnitArtShot(catalog, visual, true, id, default, default, 1, 0).CreateProjectileSprite();
            try
            {
                Assert.That(doll.texture.name, Is.EqualTo("SpecialSide"));
                Assert.That(doll.rect, Is.EqualTo(new Rect(1008, 336, 336, 336)));
            }
            finally { Object.DestroyImmediate(doll); }
        }
    }

    [Test]
    public void EachFamilyGrowsAtTheSameFootWithoutMovingTheSlot()
    {
        var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "Tile_3_2";
        var unit = new GameObject("FusionKidnapUnit", typeof(UnitData), typeof(BoxCollider));
        unit.transform.SetParent(root.transform, false);
        var view = unit.AddComponent<BattleUnitArtView>();
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        string[] families = { "버블리", "트윈블레이드", "섀도우", "볼타", "봄비", "프로스", "윈디" };
        try
        {
            for (int i = 0; i < families.Length; i++)
            {
                float previous = 0;
                Vector3 foot = default;
                for (int id = 22 + i; id >= 1; id -= 7)
                {
                    unit.GetComponent<UnitData>().specId = id;
                    Assert.That(BattleRosterArt.Label(id), Is.EqualTo(families[i]));
                    Assert.True(view.ConfigureRoster(catalog, id));
                    if (previous > 0) Assert.That(view.Foot, Is.EqualTo(foot));
                    foot = view.Foot;
                    var mesh = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(mesh.bounds.size.x, Is.GreaterThan(previous));
                    previous = mesh.bounds.size.x;
                    Assert.That(unit.transform.localPosition, Is.EqualTo(Vector3.zero));
                    Assert.That(unit.GetComponent<BoxCollider>().size, Is.EqualTo(Vector3.one));
                }
            }
        }
        finally { Object.DestroyImmediate(root); }
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestCase(1, "Legend")]
    [TestCase(2, "Legend")]
    [TestCase(30, "Special")]
    public void BoardGuardFacesMovementWithoutReplacingPortraitOrConfirmedShot(int id, string sheet)
    {
        int before = BattleUnitPoseCache.PoseCount;
        var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tile.name = "Tile_1_0";
        var unit = new GameObject("FusionKidnapUnit", typeof(UnitData));
        unit.transform.SetParent(tile.transform, false);
        unit.GetComponent<UnitData>().specId = id;
        var view = unit.AddComponent<BattleUnitArtView>();
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        var render = typeof(BattleUnitArtView).GetMethod("LateUpdate", Private);
        var watch = typeof(BattleUnitArtView).GetMethod("Watch", Private);
        var properties = new MaterialPropertyBlock();
        var portrait = BattleRosterArt.CreatePreview(id);
        try
        {
            Assert.True(id == 30 ? view.Configure(catalog, BattleUnitVisual.Mecharon, true)
                : view.ConfigureRoster(catalog, id));
            Assert.That(portrait.texture.name, Is.EqualTo(sheet));
            var body = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
            var foot = view.Foot;
            var socket = view.EmissionPoint;
            void Check(string texture, float scale)
            {
                render.Invoke(view, null);
                body.GetPropertyBlock(properties);
                Assert.That(properties.GetTexture("_MainTex").name, Is.EqualTo(texture));
                Assert.That(body.transform.localScale.x, Is.EqualTo(scale));
                Assert.That(body.transform.position, Is.EqualTo(foot));
            }
            Check("Ready", 1);
            watch.Invoke(view, new object[] { new Vector3(.6f, 0, -1) });
            Check("Ready", -1);
            watch.Invoke(view, new object[] { Vector3.left });
            Check(sheet + "Side", -1);
            watch.Invoke(view, new object[] { Vector3.forward });
            Check(sheet + "Rear", 1);
            Assert.That(view.ObservedShotOrdinal, Is.Zero);
            Assert.That(view.EmissionPoint, Is.EqualTo(socket));
            typeof(BattleUnitArtView).GetMethod("AnimateShot", Private)
                .Invoke(view, new object[] { 1UL, foot + Vector3.back, false, 0, false });
            Check(sheet, 1);
            view.ResetShotHistory();
            Check("Ready", 1);
        }
        finally
        {
            view.ReleaseArtwork();
            Object.DestroyImmediate(portrait);
            Object.DestroyImmediate(tile);
        }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before));
    }

    [Test]
    public void RealShotSelectsDirectionsMirrorsOnlyLeftAndReleasesPoseCache()
    {
        int before = BattleUnitPoseCache.PoseCount;
        var unit = new GameObject("FusionKidnapUnit", typeof(UnitData));
        var view = unit.AddComponent<BattleUnitArtView>();
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        var animate = typeof(BattleUnitArtView).GetMethod("AnimateShot", Private);
        var render = typeof(BattleUnitArtView).GetMethod("LateUpdate", Private);
        var shotTime = typeof(BattleUnitArtView).GetField("_shotTime", Private);
        var properties = new MaterialPropertyBlock();
        try
        {
            for (int id = 1; id <= 44; ++id)
            {
                if (!BattleRosterArt.UsesRoster(id)) continue;
                unit.GetComponent<UnitData>().specId = id;
                Assert.That(view.ConfigureRoster(catalog, id), Is.True);
                var body = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
                var foot = view.Foot;
                Vector4 closer = default;
                foreach (var delta in new[] { Vector3.back, Vector3.right, Vector3.left, Vector3.forward })
                {
                    animate.Invoke(view, new object[] { 1UL, foot + delta, false, 0, false });
                    shotTime.SetValue(view, Time.time - .12f);
                    render.Invoke(view, null);
                    body.GetPropertyBlock(properties);
                    string sheet = properties.GetTexture("_MainTex").name;
                    if (id is <= 7 or >= 22 and <= 28 or 41 or 44)
                    {
                        Assert.That(properties.GetFloat("_PreviousWeight"), Is.GreaterThan(.9f));
                        Assert.That(properties.GetTexture("_PreviousTex").name,
                            Is.EqualTo(sheet.Replace("Normal", "NormalStrike").Replace("Legend", "LegendStrike").Replace("Mythic", "LegendStrike")));
                    }
                    if (delta.z > 0) Assert.That(sheet, Does.EndWith("Rear"));
                    else if (delta.z < 0) Assert.That(sheet, Does.Not.EndWith("Side").And.Not.EndWith("Rear"));
                    else Assert.That(sheet, Does.EndWith("Side"));
                    Assert.That(body.transform.localScale.x, Is.EqualTo(delta.x < 0 ? -1f : 1f));
                    Assert.That(body.transform.position, Is.EqualTo(foot));
                    Vector4 motion = properties.GetVector("_PoseMotion");
                    Assert.That(motion.w, Is.GreaterThan(0f));
                    if (delta.z < 0) closer = motion;
                    if (delta.z > 0) Assert.That(motion.y, Is.GreaterThan(closer.y));
                    if (delta.x != 0f) Assert.That(Mathf.Abs(motion.x), Is.GreaterThan(0f));
                }
                int created = BattleUnitPoseCache.CreatedCount;
                view.ResetShotHistory();
                render.Invoke(view, null);
                body.GetPropertyBlock(properties);
                Assert.That(properties.GetVector("_PoseMotion").w, Is.Zero);
                Assert.That(properties.GetFloat("_PreviousWeight"), Is.Zero);
                Assert.That(properties.GetVector("_PoseMotion").x, Is.Zero);
                Assert.That(BattleUnitPoseCache.CreatedCount, Is.EqualTo(created));
            }
        }
        finally { view.ReleaseArtwork(); Object.DestroyImmediate(unit); }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before));
    }

    [Test]
    public void ActiveDnaChangesRealBodyAndClearsAcrossDirectionsAndRebinds()
    {
        int before = BattleUnitPoseCache.PoseCount;
        var unit = new GameObject("FusionKidnapUnit", typeof(UnitData));
        var data = unit.GetComponent<UnitData>();
        var aura = unit.AddComponent<MutationAuraView>();
        var view = unit.AddComponent<BattleUnitArtView>();
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        var animate = typeof(BattleUnitArtView).GetMethod("AnimateShot", Private);
        var render = typeof(BattleUnitArtView).GetMethod("LateUpdate", Private);
        var shotTime = typeof(BattleUnitArtView).GetField("_shotTime", Private);
        var props = new MaterialPropertyBlock();
        try
        {
            foreach (int id in new[] { 22,23,24,25,26,27,28,1,2,3,4,5,6,7 })
            {
                data.specId = id;
                aura.Apply("GIANT");
                Assert.That(view.ConfigureRoster(catalog, id), Is.True);
                var body = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
                body.GetPropertyBlock(props);
                Assert.That(props.GetVector("_DnaForm").x, Is.Positive, "DNA restored before binding");
                var mesh = body.GetComponent<MeshFilter>();
                foreach (var delta in new[] { Vector3.back, Vector3.right, Vector3.left, Vector3.forward })
                {
                    aura.Apply(null);
                    animate.Invoke(view, new object[] { 3UL, view.Foot + delta, false, 0, false });
                    shotTime.SetValue(view, Time.time - .12f);
                    render.Invoke(view, null);
                    var original = mesh.sharedMesh;
                    foreach (var dna in new[] { "GIANT", "TOXIC", "FROZEN", "SWIFT", "BERSERK", "GREEDY", "OBESE", "BLANK" })
                    {
                        aura.Apply(dna);
                        render.Invoke(view, null);
                        body.GetPropertyBlock(props);
                        Assert.That(props.GetFloat("_PreviousWeight"), Is.Positive);
                        if (dna != "OBESE") Assert.That(props.GetFloat("_DnaBelly"), Is.Zero, dna);
                        if (dna == "GIANT")
                            Assert.That(props.GetVector("_DnaForm").y, Is.GreaterThan(.10f), "Giant grows taller");
                        Assert.That(mesh.sharedMesh, Is.SameAs(original), "Do not replace a revised unit with a retired skin");
                        if (dna == "GIANT") Assert.That(props.GetVector("_DnaForm").x, Is.GreaterThan(.25f));
                        else if (dna == "OBESE")
                        {
                            Assert.That(props.GetFloat("_DnaBelly"), Is.GreaterThan(.35f));
                            Assert.That(props.GetVector("_DnaForm"), Is.EqualTo(Vector4.zero), "Do not stretch the entire head");
                            Assert.That(props.GetVector("_GraftLeft"), Is.EqualTo(Vector4.zero), "No die over the face");
                            Assert.That(props.GetVector("_GraftRight"), Is.EqualTo(Vector4.zero));
                        }
                        else
                        {
                            Assert.That(props.GetVector("_GraftLeft").w, Is.Not.Zero, dna);
                            Assert.That(props.GetTexture("_GraftTex").name, Is.EqualTo("Grafts"));
                            if (dna == "SWIFT" && delta.x != 0)
                            {
                                Assert.That(props.GetVector("_DnaForm").w, Is.Zero, "Near wing in front of shell");
                                Assert.That(props.GetVector("_GraftRight").w, Is.Zero);
                            }
                        }
                        Assert.That(body.transform.localScale.x, Is.EqualTo(delta.x < 0 ? -1 : 1));
                        Assert.That(unit.transform.localScale, Is.EqualTo(Vector3.one));
                    }
                    aura.Apply(null);
                    render.Invoke(view, null);
                    body.GetPropertyBlock(props);
                    Assert.That(mesh.sharedMesh, Is.SameAs(original));
                    Assert.That(props.GetFloat("_DnaBelly"), Is.Zero);
                    foreach (var key in new[] { "_GraftLeft", "_GraftRight", "_DnaForm" })
                        Assert.That(props.GetVector(key), Is.EqualTo(Vector4.zero));
                }
            }
        }
        finally { view.ReleaseArtwork(); Object.DestroyImmediate(unit); }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before));
    }

    [TestCase(22)] [TestCase(16)] [TestCase(8)] [TestCase(3)] [TestCase(29)]
    public void RestoredBellyReachesTheBodyAndResetsWhenSealed(int id)
    {
        int before = BattleUnitPoseCache.PoseCount;
        var unit = new GameObject("FusionKidnapUnit", typeof(UnitData));
        var data = unit.GetComponent<UnitData>();
        data.specId = id;
        var restore = typeof(FusionKidnapBoardView).GetMethod("ApplyInitialActiveMutationVisual",
            BindingFlags.NonPublic | BindingFlags.Static);
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        try
        {
            FusionKidnapBoardView.ApplyMutationState(data, 3, "OBESE");
            restore.Invoke(null, new object[] { unit });
            var view = unit.AddComponent<BattleUnitArtView>();
            Assert.That(id == 29 ? view.Configure(catalog, BattleUnitVisual.Diad, true) :
                view.ConfigureRoster(catalog, id), Is.True);
            var body = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
            var props = new MaterialPropertyBlock();
            body.GetPropertyBlock(props);
            Assert.That(props.GetFloat("_DnaBelly"), Is.Positive);
            var foot = view.Foot;
            FusionKidnapBoardView.ApplyMutationState(data, 4, "OBESE");
            restore.Invoke(null, new object[] { unit });
            typeof(BattleUnitArtView).GetMethod("LateUpdate", Private).Invoke(view, null);
            body.GetPropertyBlock(props);
            Assert.That(props.GetFloat("_DnaBelly"), Is.Zero);
            Assert.That(view.Foot, Is.EqualTo(foot));
        }
        finally
        {
            unit.GetComponent<BattleUnitArtView>()?.ReleaseArtwork();
            Object.DestroyImmediate(unit);
        }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before));
    }

    [Test]
    public void CharacterPreviewTurnsBothBodiesAndReplaysWithoutACombatRunner()
    {
        int before = BattleUnitPoseCache.PoseCount;
        var actor = new GameObject("Roster inspector", typeof(Camera));
        var window = actor.AddComponent<BattleShowroomCharacter>();
        var type = typeof(BattleShowroomCharacter);
        try
        {
            Assert.That(CanonicalBattleAlienIdProvider.TryCreate(out var ids, out var error), Is.True, error);
            type.GetField("_alienIds", Private).SetValue(window, ids);
            var settings = new BattleShowroomCharacter.Settings
                { alienId = "23", grade = 0, mutationState = 2, rosterFacing = 1, rosterLoop = true };
            type.GetField("_settings", Private).SetValue(window, settings);
            window.ConfigureForEditor(actor.GetComponent<Camera>(), Quaternion.identity, null, null, null);
            var apply = type.GetMethod("ApplyPreview", Private);
            Assert.That(apply.Invoke(window, null), Is.True);
            var views = actor.GetComponentsInChildren<BattleUnitArtView>();
            Assert.That(views.Length, Is.EqualTo(2));
            var render = typeof(BattleUnitArtView).GetMethod("LateUpdate", Private);
            foreach (var view in views)
            {
                render.Invoke(view, null);
                Assert.That(view.IsRoster, Is.True);
                Assert.That(view.ObservedShotOrdinal, Is.EqualTo(1));
                Assert.That(view.transform.Find("Battle unit artwork/Unit").localScale.x, Is.EqualTo(-1f));
            }
            settings.rosterFacing = 3;
            type.GetMethod("PoseRoster", Private).Invoke(window, new object[] { true });
            var properties = new MaterialPropertyBlock();
            foreach (var view in views)
            {
                render.Invoke(view, null);
                var unit = view.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
                unit.GetPropertyBlock(properties);
                Assert.That(properties.GetTexture("_MainTex").name, Is.EqualTo("NormalRear"));
                Assert.That(view.ObservedShotOrdinal, Is.EqualTo(2));
            }
            Assert.That(actor.GetComponentsInChildren<UnitAttack>(), Is.Empty);
            settings.alienId = "9999";
            Assert.That(apply.Invoke(window, null), Is.False);
            Assert.That(actor.GetComponentsInChildren<BattleUnitArtView>(true), Is.Empty);
            Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before), "Both owners must release before scene teardown");
            settings.alienId = "23";
            Assert.That(apply.Invoke(window, null), Is.True);
            var clear = type.GetMethod("ClearCanonicalPreview", Private);
            clear.Invoke(window, null);
            clear.Invoke(window, null);
            Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before), "Repeated cleanup must be safe");
        }
        finally { Object.DestroyImmediate(actor); }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before));
    }

    [Test]
    public void CharacterPreviewPreservesRegistrationAndRestoresDirectionalRoster()
    {
        int before = BattleUnitPoseCache.PoseCount;
        var actor = new GameObject("Profile preview", typeof(Camera));
        var window = actor.AddComponent<BattleShowroomCharacter>();
        var profile = ScriptableObject.CreateInstance<UnitPresentationProfile>();
        var type = typeof(BattleShowroomCharacter);
        try
        {
            Assert.That(CanonicalBattleAlienIdProvider.TryCreate(out var ids, out var error), Is.True, error);
            profile.alienSpecId = 22;
            profile.registeredGrade = "NORMAL";
            profile.presentationKey = "preview-only-22";
            profile.fallbackCatalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            profile.body = profile.fallbackCatalog.Unit(BattleUnitVisual.Diad);
            profile.useCustomBody = true;
            profile.useInBattle = false;
            type.GetField("_alienIds", Private).SetValue(window, ids);
            var settings = new BattleShowroomCharacter.Settings
                { alienId = "22", grade = 0, mutationState = 2, rosterFacing = 3, rosterLoop = true };
            type.GetField("_settings", Private).SetValue(window, settings);
            window.ConfigureForEditor(actor.GetComponent<Camera>(), Quaternion.identity, null, null, null);
            var apply = type.GetMethod("ApplyPreview", Private);
            foreach (bool registered in new[] { true, false, true })
            {
                var registry = new UnitPresentationRegistry(registered ? new[] { profile } : System.Array.Empty<UnitPresentationProfile>());
                type.GetField("_profiles", Private).SetValue(window, registry);
                Assert.That(apply.Invoke(window, null), Is.True);
                var views = actor.GetComponentsInChildren<BattleUnitArtView>();
                Assert.That(views.Length, Is.EqualTo(2));
                foreach (var view in views)
                {
                    Assert.That(view.Profile, Is.SameAs(registered ? profile : null));
                    Assert.That(view.IsRoster, Is.EqualTo(!registered));
                    Assert.That(view.ObservedShotOrdinal, Is.EqualTo(1));
                }
                Assert.That(profile.useInBattle, Is.False);
            }
            settings.grade = 1;
            Assert.That(apply.Invoke(window, null), Is.False, "No mesh configured for a different grade");
            Assert.That(actor.GetComponentsInChildren<BattleUnitArtView>(true), Is.Empty);
        }
        finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(profile); }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(before));
    }

    [Test]
    public void BoardArtFitsTheTileAndSculptsSeparateFacesWithoutMovingTheUnit()
    {
        var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tile.name = "Tile_0_0";
        var unit = new GameObject("Painted unit", typeof(UnitData));
        var view = unit.AddComponent<BattleUnitArtView>();
        var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        unit.transform.SetParent(tile.transform, false);
        var origin = new Vector3(0, .8f, 0);
        unit.transform.localPosition = origin;
        int active = BattleUnitPoseCache.PoseCount;
        try
        {
            foreach (int id in new[] { 22, 4, 18, 28, 30, 31, 32, 29 })
            {
                unit.GetComponent<UnitData>().specId = id;
                bool loaded = BattleRosterArt.UsesRoster(id)
                    ? view.ConfigureRoster(catalog, id)
                    : view.Configure(catalog, (BattleUnitVisual)(id - 29), false);
                Assert.True(loaded);
                var stage = unit.transform.Find("Battle unit artwork");
                var mesh = stage.Find("Unit").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(unit.transform.localPosition, Is.EqualTo(origin));
                Assert.That(view.Foot.z, Is.EqualTo(id == 31 || id == 32 ? -.185f : -.24f).Within(.001f));
                Assert.That(mesh.bounds.size.x * .88f, Is.InRange(.67f, 1.65f));
                Assert.That(mesh.bounds.size.z, Is.GreaterThan(.085f));
                Assert.That(stage.Find("Contact shadow").position.z, Is.GreaterThan(view.Foot.z));
                if (id == 31)
                {
                    for (int i = 0; i < 3; ++i)
                    {
                        var resting = stage.Find("Doll " + i).position;
                        var shot = view.CaptureShot((ulong)i + 1, pattern:i);
                        var launch = shot.ResolveEmissionPoint(Vector3.right);
                        Assert.Less(Vector3.Distance(launch, resting + Vector3.up * .165f), .0001f);
                    }
                }
                if (id == 29)
                {
                    var points = mesh.vertices;
                    int stride = Mathf.RoundToInt(Mathf.Sqrt(points.Length));
                    int centre = Mathf.RoundToInt(.6f * (stride - 1)) * stride + stride / 2;
                    int eye = Mathf.RoundToInt(.18f * (stride - 1));
                    Assert.Less(points[centre - eye].z, points[centre].z - .04f);
                    Assert.Less(points[centre + eye].z, points[centre].z - .04f);
                }
            }
        }
        finally { view.ReleaseArtwork(); Object.DestroyImmediate(tile); }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(active));
    }

    [Test]
    public void RealBoardPresenterRebindsAcrossGradesAndKeepsBothPuppetKits()
    {
        var board = new GameObject("Roster test board");
        var unit = new GameObject("FusionKidnapUnit", typeof(UnitData), typeof(MeshRenderer));
        int active = BattleUnitPoseCache.PoseCount;
        try
        {
            var presenter = board.AddComponent<BattleDevelopmentArtOverride>();
            typeof(BattleDevelopmentArtOverride).GetField("_catalog", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(presenter, Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath));
            var bind = typeof(BattleDevelopmentArtOverride).GetMethod("EnsureView", BindingFlags.Instance | BindingFlags.NonPublic);
            var data = unit.GetComponent<UnitData>();
            foreach (int id in new[] {22, 22, 16, 8, 1, 33, 31, 32, 29, 30, 40, 41, 42, 43, 44})
            {
                data.specId = id;
                var view = bind.Invoke(presenter, new object[] {data}) as BattleUnitArtView;
                Assert.That(view, Is.Not.Null, $"ID {id}");
                Assert.That(view.IsArtworkActive, Is.True);
                Assert.That(view.BoundSpecId, Is.EqualTo(id));
                Assert.That(view.IsRoster, Is.EqualTo(BattleRosterArt.UsesRoster(id)));
                if (id == 31) Assert.That(view.Visual, Is.EqualTo(BattleUnitVisual.Puppeteer1));
                if (id == 32) Assert.That(view.Visual, Is.EqualTo(BattleUnitVisual.Puppeteer2));
                Assert.That(view.TryGetBodyBounds(out _), Is.True);
                Assert.That(unit.GetComponent<MeshRenderer>().enabled, Is.False);
                Assert.That(unit.GetComponents<BattleUnitArtView>().Length, Is.EqualTo(1));
                if (id == 22)
                {
                    data.grade = "NORMAL";
                    FusionKidnapBoardView.ApplyMutationState(data, 3, "TOXIC");
                    Assert.That(bind.Invoke(presenter, new object[] {data}), Is.SameAs(view));
                    Assert.That(view.IsRoster && view.IsArtworkActive, Is.True);
                    Assert.That(unit.GetComponent<BattleMutationShellView>(), Is.Null);
                    Assert.That(data.activeMutationType, Is.EqualTo("TOXIC"));
                    var ghost = view.CreateRenderGhost();
                    Assert.That(ghost, Is.Not.Null);
                    ghost.GetComponent<BattleRenderGhostLease>().ReleaseResources();
                    Object.DestroyImmediate(ghost);
                    data.activeMutationType = null;
                }
            }
            data.specId = 45;
            Assert.That(bind.Invoke(presenter, new object[] {data}), Is.Null);
            Assert.That(unit.GetComponent<MeshRenderer>().enabled, Is.True);
        }
        finally
        {
            var remaining = unit.GetComponent<BattleUnitArtView>();
            if (remaining != null) remaining.ReleaseArtwork();
            Object.DestroyImmediate(unit);
            Object.DestroyImmediate(board);
        }
        Assert.That(BattleUnitPoseCache.PoseCount, Is.EqualTo(active));
    }
}
