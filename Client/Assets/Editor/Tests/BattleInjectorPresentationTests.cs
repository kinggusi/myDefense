using System.Reflection;
using MyDefense.Battle.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace MyDefense.Battle.Editor.Tests
{
    public sealed class BattleInjectorPresentationTests
    {
        private const BindingFlags InstanceMember = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void CartridgeAndDragGhostShareTheImportedArtworkWithoutCloningCombatOrCollision()
        {
            GameObject first = new GameObject("cartridge one");
            GameObject second = new GameObject("cartridge two");
            GameObject ghost = null;
            try
            {
                var art = first.AddComponent<BattleInjectorCartridgeView>();
                art.Bind("TOXIC");
                second.AddComponent<BattleInjectorCartridgeView>().Bind("FROZEN");
                var image = first.GetComponentInChildren<SpriteRenderer>();
                Assert.That(image.sprite, Is.Not.Null, "Artwork missing at " + BattleInjectorCartridgeView.ResourcePath);
                Assert.That(image.sprite, Is.SameAs(second.GetComponentInChildren<SpriteRenderer>().sprite));
                Assert.That(image.sprite.texture, Is.SameAs(Resources.Load<Texture2D>(BattleInjectorCartridgeView.ResourcePath)));
                ghost = art.CreateDragGhost();
                Assert.That(ghost.GetComponent<SpriteRenderer>().sprite, Is.SameAs(image.sprite));
                Assert.That(ghost.GetComponentInChildren<Collider>(), Is.Null);
                Assert.That(ghost.GetComponentInChildren<UnitAttack>(), Is.Null);
                art.SetPreviewDim(.38f);
                Assert.That(image.color.a, Is.EqualTo(.38f).Within(.001f));
                Assert.That(ghost.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(1f));
                art.SetPreviewDim(1f);
                Assert.That(image.color.a, Is.EqualTo(1f));
            }
            finally
            {
                if (ghost != null) Object.DestroyImmediate(ghost);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        public void ConfirmedTransferTravelsBetweenTheActualViewedSlotsAndExpires(int player, bool mirrored)
        {
            GameObject scene = new GameObject("board presentation");
            scene.SetActive(false);
            try
            {
                var board = scene.AddComponent<FusionKidnapBoardView>();
                Transform grid = new GameObject("grid").transform;
                grid.SetParent(scene.transform, false);
                grid.rotation = Quaternion.Euler(0f, mirrored ? 180f : 0f, 0f);
                Transform source = new GameObject(mirrored ? "Tile_5_3" : "Tile_0_3").transform;
                Transform target = new GameObject(mirrored ? "Tile_4_3" : "Tile_1_3").transform;
                source.SetParent(grid, false);
                target.SetParent(grid, false);
                source.localPosition = Vector3.left;
                target.localPosition = Vector3.right;
                typeof(FusionKidnapBoardView).GetField(player == 1 ? "_player1Grid" : "_player2Grid", InstanceMember)
                    .SetValue(board, grid);
                typeof(FusionKidnapBoardView).GetMethod("ApplyMutation", InstanceMember)
                    .Invoke(board, new object[] { player, 0, 1, "TOXIC" });

                var transfers = scene.GetComponentsInChildren<BattleDnaTransfer>(true);
                Assert.That(transfers, Has.Length.EqualTo(1));
                var transfer = transfers[0];
                var strands = transfer.GetComponentsInChildren<LineRenderer>(true);
                Assert.That(strands.Length, Is.GreaterThanOrEqualTo(2));
                Assert.That(strands[0].GetPosition(0), Is.EqualTo(source.position + Vector3.up * .8f));
                typeof(BattleDnaTransfer).GetMethod("Draw", InstanceMember).Invoke(transfer, new object[] { .5f });
                Assert.That(Vector3.Distance(strands[0].GetPosition(7), strands[1].GetPosition(7)), Is.GreaterThan(.05f));
                typeof(BattleDnaTransfer).GetMethod("Draw", InstanceMember).Invoke(transfer, new object[] { 1f });
                Assert.That(Vector3.Distance(strands[0].GetPosition(strands[0].positionCount - 1),
                    target.position + Vector3.up * .8f), Is.LessThan(.001f));
                typeof(BattleDnaTransfer).GetField("_elapsed", InstanceMember).SetValue(transfer, 2f);
                typeof(BattleDnaTransfer).GetMethod("LateUpdate", InstanceMember).Invoke(transfer, null);
                Assert.That(scene.GetComponentsInChildren<BattleDnaTransfer>(true), Is.Empty);
            }
            finally { Object.DestroyImmediate(scene); }
        }

        [Test]
        public void RestoredUnregisteredSpeciesUsesTintedShellUntilAnOverrideOrMythicMergeProvidesCharacterArt()
        {
            var owner = new GameObject("board art controller");
            GameObject unit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            GameObject ghost = null;
            try
            {
                unit.name = "FusionKidnapUnit";
                var data = unit.AddComponent<UnitData>();
                // The first forty-four IDs now have art. Exercise the existing unillustrated fallback.
                data.specId = 45;
                data.grade = "MYTHIC";
                var controller = owner.AddComponent<BattleDevelopmentArtOverride>();
                var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                Assert.That(catalog, Is.Not.Null);
                typeof(BattleDevelopmentArtOverride).GetField("_catalog", InstanceMember).SetValue(controller, catalog);
                var resolve = typeof(BattleDevelopmentArtOverride).GetMethod("EnsureView", InstanceMember);
                object[] args = { data };
                var primitive = unit.GetComponent<MeshRenderer>();

                resolve.Invoke(controller, args);
                Assert.That(unit.GetComponent<BattleMutationShellView>(), Is.Null);
                FusionKidnapBoardView.ApplyMutationState(data, 3, "TOXIC");
                resolve.Invoke(controller, args);
                var shell = unit.GetComponent<BattleMutationShellView>();
                Assert.That(shell.ArtworkVisible, Is.True);
                Assert.That(primitive.forceRenderingOff, Is.True);
                Assert.That(primitive.enabled, Is.True);
                Assert.That(data.grade, Is.EqualTo("MYTHIC"));
                Assert.That(data.specId, Is.EqualTo(45));
                var image = unit.GetComponentInChildren<SpriteRenderer>();
                Assert.That(image.sprite.texture, Is.SameAs(Resources.Load<Texture2D>(BattleMutationShellView.ResourcePath)));
                Color toxic = image.color;
                ghost = shell.CreateDragGhost();
                Assert.That(ghost.GetComponent<SpriteRenderer>().sprite, Is.SameAs(image.sprite));
                shell.SetPreviewDim(.38f);
                resolve.Invoke(controller, args);
                Assert.That(image.color.a, Is.EqualTo(.38f).Within(.01f));
                shell.SetPreviewDim(1f);
                data.activeMutationType = "FROZEN";
                resolve.Invoke(controller, args);
                Assert.That(image.color, Is.Not.EqualTo(toxic));

                controller.SetSelection(BattleDevelopmentArtOverride.Selection.Mecharon);
                var development = (BattleUnitArtView)resolve.Invoke(controller, args);
                Assert.That(development.Visual, Is.EqualTo(BattleUnitVisual.Mecharon));
                Assert.That(shell.ArtworkVisible, Is.False);
                Assert.That(primitive.forceRenderingOff, Is.False);
                Assert.That(primitive.enabled, Is.False);
                controller.SetSelection(BattleDevelopmentArtOverride.Selection.Off);
                resolve.Invoke(controller, args);
                Assert.That(shell.ArtworkVisible, Is.True);
                data.specId = 29;
                data.grade = "MYTHIC";
                var canonical = (BattleUnitArtView)resolve.Invoke(controller, args);
                Assert.That(canonical.Visual, Is.EqualTo(BattleUnitVisual.Diad));
                Assert.That(shell.ArtworkVisible, Is.False);
                Assert.That(primitive.forceRenderingOff, Is.False);
                Assert.That(primitive.enabled, Is.False);
                data.specId = 45;
                data.activeMutationType = null;
                resolve.Invoke(controller, args);
                Assert.That(primitive.enabled, Is.True);
                Assert.That(primitive.forceRenderingOff, Is.False);
                Assert.That(shell.ArtworkVisible, Is.False);
                var registered = unit.AddComponent<BattleUnitArtView>();
                Assert.That(registered.Configure(catalog, BattleUnitVisual.Puppeteer2, true), Is.True);
                data.activeMutationType = "TOXIC";
                Assert.That(resolve.Invoke(controller, args), Is.SameAs(registered));
                Assert.That(shell.ArtworkVisible, Is.False);
                Assert.That(primitive.enabled, Is.False);
            }
            finally
            {
                if (ghost != null) Object.DestroyImmediate(ghost);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(unit);
            }
        }

        [Test]
        public void ActiveDnaOrbitFollowsThePaintedFootAndClearsWhenSealed()
        {
            var unit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                unit.transform.localScale = Vector3.one * .55f;
                var data = unit.AddComponent<UnitData>();
                data.specId = 22;
                var art = unit.AddComponent<BattleUnitArtView>();
                var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                Assert.That(art.ConfigureRoster(catalog, data.specId), Is.True);
                var restore = typeof(FusionKidnapBoardView).GetMethod("ApplyInitialActiveMutationVisual",
                    BindingFlags.NonPublic | BindingFlags.Static);
                FusionKidnapBoardView.ApplyMutationState(data, 3, "GIANT");
                restore.Invoke(null, new object[] { unit });
                var aura = unit.GetComponent<MutationAuraView>();
                var root = unit.transform.Find("MutationAura");
                var visible = root.GetComponentsInChildren<Renderer>();
                Assert.That(visible, Has.Length.EqualTo(1));
                var ink = visible[0].sharedMaterial;
                Assert.That(ink.shader.name, Is.EqualTo("MyDefense/Battle/DNA orbit"));
                Assert.That(ink.GetColor("_Tint").r, Is.EqualTo(1f).Within(.01f));
                Assert.That(unit.GetComponent<MeshRenderer>().enabled, Is.False);
                unit.transform.position = new Vector3(2f, .8f, 1f);
                typeof(MutationAuraView).GetMethod("Update", InstanceMember).Invoke(aura, null);
                Assert.That(Vector3.Distance(root.position, art.Foot), Is.LessThan(.001f));
                FusionKidnapBoardView.ApplyMutationState(data, 3, "SWIFT");
                restore.Invoke(null, new object[] { unit });
                Assert.That(root.GetComponentsInChildren<Renderer>(), Has.Length.EqualTo(1));
                Assert.That(root.GetComponentInChildren<Renderer>().sharedMaterial, Is.SameAs(ink));
                Assert.That(ink.GetColor("_Tint").b, Is.GreaterThan(.9f));
                foreach (byte state in new byte[] { 4, 2, 0 })
                {
                    FusionKidnapBoardView.ApplyMutationState(data, state, "TOXIC");
                    restore.Invoke(null, new object[] { unit });
                    Assert.That(root.gameObject.activeSelf, Is.False);
                }
            }
            finally { Object.DestroyImmediate(unit); }
        }

        [Test]
        public void RestoringTheSameMutationKeepsItsFootprintAndDoesNotReplayTransfer()
        {
            var unit = new GameObject("reconnected unit");
            try
            {
                UnitData data = unit.AddComponent<UnitData>();
                FusionKidnapBoardView.ApplyMutationState(data, 3, "OBESE");
                MethodInfo restore = typeof(FusionKidnapBoardView).GetMethod("ApplyInitialActiveMutationVisual",
                    BindingFlags.NonPublic | BindingFlags.Static);
                for (int i = 0; i < 3; i++) restore.Invoke(null, new object[] { unit });
                var aura = unit.GetComponent<MutationAuraView>();
                typeof(MutationAuraView).GetField("_elapsed", InstanceMember).SetValue(aura, .65f);
                typeof(MutationAuraView).GetMethod("Update", InstanceMember).Invoke(aura, null);
                Assert.That(unit.transform.Find("MutationAura").localScale, Is.EqualTo(Vector3.one));
                Assert.That(unit.GetComponentsInChildren<BattleDnaTransfer>(true), Is.Empty);
                Assert.That(aura.ActiveMutationType, Is.EqualTo("OBESE"));
            }
            finally { Object.DestroyImmediate(unit); }
        }
    }
}
