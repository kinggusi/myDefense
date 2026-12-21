using System.Collections.Generic;
using System.Reflection;
using MyDefense.Battle.Presentation;
using NUnit.Framework;
using UnityEngine;

public sealed class BattleRosterPresentationTests
{
    [Test]
    public void AllFortySlotsResolveToDistinctFramesExceptTheTwoPuppetKits()
    {
        var frames = new HashSet<(Texture2D, Rect)>();
        var labels = new HashSet<string>();
        for (int id = 1; id <= BattleRosterArt.Count; id++)
        {
            string label = BattleRosterArt.Label(id);
            Assert.That(label, Is.Not.Null.And.Not.Empty);
            Assert.That(labels.Add(label), Is.True, label);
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
                if (BattleRosterArt.UsesFront(id))
                {
                    Assert.That(sprite.texture.width, Is.EqualTo(1254), label);
                    Assert.That(sprite.texture.mipmapCount, Is.GreaterThan(1), label);
                    var sheet = id <= 7 ? "Legend" : id <= 14 ? "Unique" : id <= 21 ? "Epic" : id <= 28 ? "Normal" : "Mythic";
                    Assert.That(sprite.texture.name, Is.EqualTo(sheet), label);
                    int cell = id >= 33 ? id - 33 : (id - 1) % 7;
                    Assert.That(r.x, Is.EqualTo(418 * (cell % 3)), label);
                    Assert.That(r.y, Is.EqualTo(418 * (2 - cell / 3)), label);
                }
            }
            finally { Object.DestroyImmediate(sprite); }
        }
        Assert.That(frames.Count, Is.EqualTo(39));
    }

    [TestCase(-1)] [TestCase(0)] [TestCase(41)] [TestCase(48)] [TestCase(500)]
    public void NoArbitraryMappingForOtherIds(int id)
    {
        Assert.That(BattleRosterArt.CreatePreview(id), Is.Null);
        Assert.That(BattleRosterArt.Label(id), Is.Null);
    }

    [Test]
    public void FrontDoesNotClaimFullTurnaroundOrAnAttackSheet()
    {
        Assert.That(BattleRosterArt.TryFront(40, out var art), Is.True);
        Assert.That(art.Available(false), Is.False);
        Assert.That(art.Pose(BattleArtPose.Attack), Is.Null);
        Assert.That(art.Pose(BattleArtPose.Idle).Create(BattleArtFacing.Rear, 1, false), Is.Null);
        Assert.That(BattleRosterArt.TryFront(29, out _), Is.False);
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
            foreach (int id in new[] {22, 22, 16, 8, 1, 33, 31, 32, 29, 30, 40})
            {
                data.specId = id;
                var view = bind.Invoke(presenter, new object[] {data}) as BattleUnitArtView;
                Assert.That(view, Is.Not.Null, $"ID {id}");
                Assert.That(view.IsArtworkActive, Is.True);
                Assert.That(view.BoundSpecId, Is.EqualTo(id));
                Assert.That(view.IsFrontOnly, Is.EqualTo(BattleRosterArt.UsesFront(id)));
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
                    Assert.That(view.IsFrontOnly && view.IsArtworkActive, Is.True);
                    Assert.That(unit.GetComponent<BattleMutationShellView>(), Is.Null);
                    Assert.That(data.activeMutationType, Is.EqualTo("TOXIC"));
                    var ghost = view.CreateRenderGhost();
                    Assert.That(ghost, Is.Not.Null);
                    ghost.GetComponent<BattleRenderGhostLease>().ReleaseResources();
                    Object.DestroyImmediate(ghost);
                    data.activeMutationType = null;
                }
            }
            data.specId = 41;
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
