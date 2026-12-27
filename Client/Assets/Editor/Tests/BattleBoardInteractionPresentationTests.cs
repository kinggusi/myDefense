using System;
using System.Reflection;
using MyDefense.Battle;
using MyDefense.Battle.Presentation;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleBoardInteractionPresentationTests
    {
        private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        private Scene _scene;
        private GameObject _host;
        private FusionKidnapBoardView _board;
        private BattleBoardInteractionPresentation _interaction;
        private Camera _camera;
        private Transform _grid;
        [SetUp] public void SetUp()
        {
            _scene=EditorSceneManager.NewPreviewScene();_host=Create("Presentation host");
            _board=_host.AddComponent<FusionKidnapBoardView>();_interaction=_host.AddComponent<BattleBoardInteractionPresentation>();_interaction.Initialize(_board,null);
            Set(_board,"<Interaction>k__BackingField",_interaction);
            _grid=Create("GridManager").transform;Set(_board,"_player1Grid",_grid);
            for(int row=0;row<4;row++)for(int col=0;col<6;col++)
            {var tile=Create($"Tile_{col}_{row}").transform;tile.SetParent(_grid,false);tile.localPosition=new Vector3(col*1.1f,0,row*1.1f);}
            _camera=Create("Main Camera",typeof(Camera)).GetComponent<Camera>();_camera.tag="MainCamera";_camera.orthographic=true;_camera.transform.SetPositionAndRotation(new Vector3(3,12,0),Quaternion.Euler(60,0,0));
        }
        [TearDown] public void TearDown()
        {
            if(_interaction!=null){_interaction.CancelAll();Invoke(_interaction,"OnDestroy");}
            foreach(GameObject root in _scene.GetRootGameObjects())foreach(BattleUnitArtView view in root.GetComponentsInChildren<BattleUnitArtView>(true))view.ReleaseArtwork();
            EditorSceneManager.ClosePreviewScene(_scene);
        }
        private GameObject Create(string name,params Type[] types){var go=new GameObject(name,types);SceneManager.MoveGameObjectToScene(go,_scene);return go;}
        private GameObject Unit(int slot,bool artwork=false,BattleUnitVisual visual=BattleUnitVisual.Diad)
        {
            var unit=Create("FusionKidnapUnit",typeof(MeshFilter),typeof(MeshRenderer),typeof(CapsuleCollider),typeof(UnitData));
            unit.transform.SetParent(_board.TileAt(1,slot),false);unit.transform.localPosition=Vector3.up*.8f;unit.transform.localScale=Vector3.one*.55f;
            UnitData data=unit.GetComponent<UnitData>();data.serverId=(1L<<32)|(uint)(slot+1);data.specId=1;data.grade="NORMAL";
            var drag=unit.AddComponent<FusionKidnapUnitDrag>();drag.Initialize(_board,null,1,slot);
            if(artwork){var catalog=Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);Assert.That(catalog,Is.Not.Null);Assert.That(unit.AddComponent<BattleUnitArtView>().Configure(catalog,visual,true),Is.True);}
            return unit;
        }
        private object Preview(GameObject unit,uint generation=0)
        {
            Type type=typeof(BattleBoardInteractionPresentation).GetNestedType("RenderPreview",BindingFlags.NonPublic);
            object preview=Activator.CreateInstance(type,new object[]{unit.GetComponent<FusionKidnapUnitDrag>(),generation});
            Set(_interaction,"_preview",preview);Set(_interaction,"_generation",generation);return preview;
        }
        private static void Set(object target,string field,object value)=>target.GetType().GetField(field,Hidden).SetValue(target,value);
        private static object Invoke(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);

        [TestCase(1L,1L,0,0,true)]
        [TestCase(1L,5L,0,0,false)]
        [TestCase(1L,1L,0,1,false)]
        [TestCase(29L,29L,4,4,false)]
        public void MergeHintsUseActualSpeciesAndGradeRegardlessOfDevelopmentArtwork(long source,long target,int sg,int tg,bool expected)
        {
            Assert.That(BattleBoardInteractionPresentation.IsMergePartner(0,1,true,true,source,target,(byte)sg,(byte)tg,true,false,false,false),Is.EqualTo(expected));
            Assert.That(BattleBoardInteractionPresentation.IsMergePartner(0,1,true,true,source,target,(byte)sg,(byte)tg,false,false,false,false),Is.False);
            Assert.That(BattleBoardInteractionPresentation.IsMergePartner(0,1,true,true,source,target,(byte)sg,(byte)tg,true,true,false,false),Is.False);
            Assert.That(BattleBoardInteractionPresentation.IsMergePartner(0,1,true,true,source,target,(byte)sg,(byte)tg,true,false,true,false),Is.False);
            Assert.That(BattleBoardInteractionPresentation.IsMergePartner(0,1,true,true,source,target,(byte)sg,(byte)tg,true,false,false,true),Is.False);
        }

        [TestCase(0, 1, .12f, false)]
        [TestCase(0, 1, .51f, false)]
        [TestCase(0, 1, .699f, false)]
        [TestCase(0, 1, .70f, true)]
        [TestCase(1, 0, .70f, true)]
        [TestCase(6, 0, .699f, false)]
        [TestCase(6, 0, .70f, true)]
        [TestCase(4, 10, .70f, true)]
        [TestCase(7, 14, .699f, false)]
        [TestCase(7, 14, .70f, true)]
        [TestCase(23, 16, .70f, true)]
        [TestCase(1, 21, 1f, true)]
        public void DropUsesCenterProgressForBothFieldOrientations(int from, int to, float fraction, bool accepted)
        {
            foreach (int player in new[] { 1, 2 })
            {
                Set(_board, "_player1Grid", player == 1 ? _grid : null);
                Set(_board, "_player2Grid", player == 2 ? _grid : null);
                _grid.rotation = Quaternion.Euler(0, player == 1 ? 0 : 180, 0);
                _grid.localScale = new Vector3(1.25f, 1f, .86f);
                var source = _board.TileAt(player, from).position;
                var target = _board.TileAt(player, to).position;
                var released = Vector3.Lerp(source, target, fraction) + .8f * Vector3.up;
                Assert.AreEqual(accepted, _board.TryFindNearestSlot(player, released, from, out int slot));
                Assert.AreEqual(accepted ? to : -1, slot);
            }
        }

        [Test]
        public void SidewaysMotionAndReleasesOutsideTheGridDoNotCountAsProgress()
        {
            Vector3 source = _board.TileAt(1, 0).position;
            Vector3 step = _board.TileAt(1, 1).position - source;
            Vector3 down = _board.TileAt(1, 6).position - source;
            // Longer than 70% overall, but only 65% along the axis of the nearest tile.
            Assert.False(_board.TryFindNearestSlot(1, source + step * .65f + down * .4f, 0, out int miss));
            Assert.AreEqual(-1, miss);
            Assert.True(_board.TryFindNearestSlot(1, source + step * .70f + down * .4f, 0, out int hit));
            Assert.AreEqual(1, hit);
            Assert.False(_board.TryFindNearestSlot(1, source - step * .6f, 1, out _));
            Assert.False(_board.TryFindNearestSlot(1, source - down * .6f, 6, out _));
            Assert.False(_board.TryFindNearestSlot(1, source, -1, out _));
        }

        [Test]
        public void RenderOnlyDropAwaitKeepsRootDataColliderAndProjectileEmissionAtAuthoritativeOrigin()
        {
            GameObject unit=Unit(0,true);var drag=unit.GetComponent<FusionKidnapUnitDrag>();var art=unit.GetComponent<BattleUnitArtView>();
            Vector3 original=unit.transform.position,emission=art.EmissionPoint,foot=art.Foot;Transform parent=unit.transform.parent;
            string identity=JsonUtility.ToJson(unit.GetComponent<UnitData>());Bounds collider=unit.GetComponent<Collider>().bounds;
            Preview(unit);_interaction.MovePreview(drag,original+Vector3.right*2);_interaction.Await(drag,1);
            Assert.That(_interaction.HasPending,Is.True);Assert.That(_interaction.PreviewPosition.x,Is.Not.EqualTo(original.x));
            Assert.That(unit.transform.position,Is.EqualTo(original));Assert.That(unit.transform.parent,Is.SameAs(parent));
            Assert.That(art.Foot,Is.EqualTo(foot));Assert.That(art.EmissionPoint,Is.EqualTo(emission));Assert.That(unit.GetComponent<Collider>().bounds,Is.EqualTo(collider));
            Assert.That(JsonUtility.ToJson(unit.GetComponent<UnitData>()),Is.EqualTo(identity));
            Invoke(_interaction,"TickPreview",Time.unscaledTime+2);
            Assert.That(_interaction.HasPending,Is.False);Assert.That(unit.transform.position,Is.EqualTo(original));
        }

        [Test]
        public void HostImmediateAcknowledgementDoesNotSnapTheAcceptedVisualBackToSource()
        {
            GameObject unit=Unit(0);Preview(unit);var drag=unit.GetComponent<FusionKidnapUnitDrag>();_interaction.Await(drag,1);
            Assert.That(_interaction.HasPending,Is.True);
            _board.SnapUnitToSlot(unit,1,1);drag.UpdateSlotIndex(1);Vector3 accepted=unit.transform.position;
            _interaction.Acknowledge(unit,1,0,1);
            Assert.That(_interaction.HasPending,Is.False);Assert.That(unit.transform.position,Is.EqualTo(accepted));Assert.That(_interaction.SelectedSlot,Is.EqualTo(1));
        }

        [Test]
        public void MythicRejectionOnlyClearsTheMatchingPendingDrop()
        {
            var unit = Unit(0);
            var origin = unit.transform.position;
            Preview(unit);
            _interaction.Await(unit.GetComponent<FusionKidnapUnitDrag>(), 1);
            Invoke(_interaction, "RejectMythic", 2, 0, 1);
            Invoke(_interaction, "RejectMythic", 1, 0, 3);
            Invoke(_interaction, "RejectMythic", 1, 2, 1);
            Assert.That(_interaction.HasPending, Is.True);
            Invoke(_interaction, "RejectMythic", 1, 0, 1);
            Assert.That(_interaction.HasPending, Is.False);
            Assert.That(unit.transform.position, Is.EqualTo(origin));
        }

        [TestCase(3, 2, -1, "신화 정보 수신 중")]
        [TestCase(3, 1, 0, "전투 후보 부족  0/3")]
        [TestCase(3, 1, 2, "전투 후보 부족  2/3")]
        [TestCase(3, 2, 3, "합성 가능  2")]
        [TestCase(0, 2, -1, "합성 가능  2")]
        [TestCase(4, 0, 3, "최고 등급")]
        public void SelectionDistinguishesSpeciesPairsFromAvailableMythicChoices(int grade, int partners, int available, string expected)
            => Assert.That(BattleBoardInteractionPresentation.MergeHint((byte)grade, partners, available), Is.EqualTo(expected));

        [Test]
        public void DnaSelectionUsesTheLocalNameWithoutInternalCodes()
        {
            foreach (string type in new[] { "GIANT","BERSERK","SWIFT","TOXIC","GREEDY","OBESE","FROZEN","BLANK" })
                Assert.That(BattleBoardInteractionPresentation.DnaCaption(type), Does.Match("^[가-힣]+ DNA$"));
            Assert.That(BattleBoardInteractionPresentation.DnaCaption("OBESE"), Is.EqualTo("비만 DNA"));
            Assert.That(BattleBoardInteractionPresentation.DnaCaption(null), Is.EqualTo("DNA 없음"));
            Assert.That(BattleBoardInteractionPresentation.DnaCaption("NONE"), Is.EqualTo("DNA 없음"));
        }

        [Test]
        public void PendingDropIgnoresSameOrOtherUnitPressAndDoesNotQueueHeldInputAfterAcknowledgement()
        {
            GameObject unit=Unit(0),other=Unit(2);var drag=unit.GetComponent<FusionKidnapUnitDrag>();
            Preview(unit);_interaction.Await(drag,1);Vector3 pendingPosition=_interaction.PreviewPosition;
            Assert.That(_interaction.BeginPreview(drag),Is.False);Assert.That(_interaction.BeginPreview(other.GetComponent<FusionKidnapUnitDrag>()),Is.False);
            Set(drag,"_pointerPressed",true);Set(other.GetComponent<FusionKidnapUnitDrag>(),"_pointerPressed",true);
            Invoke(drag,"BeginPointerPress",_camera.pixelRect.center);
            Invoke(other.GetComponent<FusionKidnapUnitDrag>(),"BeginPointerPress",_camera.pixelRect.center);
            Assert.That(_interaction.HasPending,Is.True);Assert.That(_interaction.PreviewPosition,Is.EqualTo(pendingPosition));
            _interaction.Acknowledge(unit,1,0,1);
            Assert.That((bool)drag.GetType().GetField("_pointerPressed",Hidden).GetValue(drag),Is.False);
            Assert.That((bool)drag.GetType().GetField("_dragging",Hidden).GetValue(drag),Is.False);
            Assert.That((bool)other.GetComponent<FusionKidnapUnitDrag>().GetType().GetField("_pointerPressed",Hidden).GetValue(other.GetComponent<FusionKidnapUnitDrag>()),Is.False);
        }

        [Test]
        public void SessionCancelClearsHeldInputAndOldAcknowledgementCannotClearNewSlotInstance()
        {
            GameObject old=Unit(0);var oldDrag=old.GetComponent<FusionKidnapUnitDrag>();Preview(old);Set(oldDrag,"_dragging",true);Set(oldDrag,"_pointerPressed",true);
            _interaction.CancelAll();
            Assert.That(oldDrag.IsDragging,Is.False);Assert.That((bool)oldDrag.GetType().GetField("_pointerPressed",Hidden).GetValue(oldDrag),Is.False);
            oldDrag.OnPointerUp(new PointerEventData(EventSystem.current){position=Vector2.zero});
            GameObject next=Unit(0);Preview(next,1);_interaction.Await(next.GetComponent<FusionKidnapUnitDrag>(),1);
            _interaction.Acknowledge(old,1,0,1);Assert.That(_interaction.HasPending,Is.True);
            _interaction.CancelAll();Assert.That(_interaction.HasPending,Is.False);
        }

        [Test]
        public void ReplacedSpeciesDuringAwaitCancelsOnlyRenderPreviewAndPreservesLatestUnitData()
        {
            GameObject unit=Unit(0);Preview(unit);_interaction.Await(unit.GetComponent<FusionKidnapUnitDrag>(),1);
            unit.GetComponent<UnitData>().specId=8;unit.GetComponent<UnitData>().grade="EPIC";
            var latest=new MaterialPropertyBlock();latest.SetColor("_Color",Color.green);unit.GetComponent<Renderer>().SetPropertyBlock(latest);
            Invoke(_interaction,"TickPreview",Time.unscaledTime);
            Assert.That(_interaction.HasPending,Is.False);Assert.That(unit.GetComponent<UnitData>().specId,Is.EqualTo(8));Assert.That(unit.GetComponent<UnitData>().grade,Is.EqualTo("EPIC"));
            var actual=new MaterialPropertyBlock();unit.GetComponent<Renderer>().GetPropertyBlock(actual);Assert.That(actual.GetColor("_Color"),Is.EqualTo(Color.green));
        }

        [TestCase(BattleUnitVisual.Puppeteer1)]
        [TestCase(BattleUnitVisual.Puppeteer2)]
        public void PuppetGhostControlStringsAndDollsMoveTogetherWithoutMovingOriginalWorldLines(BattleUnitVisual visual)
        {
            GameObject unit=Unit(0,true,visual);var art=unit.GetComponent<BattleUnitArtView>();
            LineRenderer original=unit.GetComponentInChildren<LineRenderer>();Vector3 old=original.GetPosition(0);
            GameObject ghost=art.CreateRenderGhost();
            try
            {
                LineRenderer line=ghost.GetComponentInChildren<LineRenderer>();Assert.That(line.useWorldSpace,Is.False);
                Vector3 before=line.transform.TransformPoint(line.GetPosition(0));Vector3 delta=new(1,.2f,2);ghost.transform.position+=delta;
                Assert.That(Vector3.Distance(line.transform.TransformPoint(line.GetPosition(0)),before+delta),Is.LessThan(.0001));
                Assert.That(original.useWorldSpace,Is.True);Assert.That(original.GetPosition(0),Is.EqualTo(old));
                Assert.That(ghost.GetComponentInChildren<UnitData>(),Is.Null);Assert.That(ghost.GetComponentInChildren<UnitAttack>(),Is.Null);Assert.That(ghost.GetComponentInChildren<Collider>(),Is.Null);
            }
            finally{ghost.GetComponent<BattleRenderGhostLease>().ReleaseResources();Object.DestroyImmediate(ghost);}
        }

        [Test]
        public void OverhangingWingCannotClaimTheNextEmptyTileOnArtFallback()
        {
            var unit = Unit(8);
            var art = unit.AddComponent<BattleUnitArtView>();
            Assert.That(art.ConfigureRoster(Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath), 41), Is.True);
            unit.GetComponent<Collider>().enabled = false;
            ((System.Collections.Generic.List<GameObject>)_board.VisibleUnits).Add(unit);
            var tile = _board.TileAt(1, 8).position;
            _camera.transform.SetPositionAndRotation(tile + Vector3.up * 10f, Quaternion.Euler(90f, 0f, 0f));
            _camera.orthographicSize = 2f;
            _camera.pixelRect = new Rect(0, 0, 400, 400);
            Assert.That(art.TryGetBodyBounds(out Bounds body), Is.True);
            var point = new Vector3(tile.x + .6f, body.center.y, Mathf.Clamp(body.center.z, tile.z - .3f, tile.z + .3f));
            Assert.That(body.Contains(point), Is.True, "The test must hit the overhanging artwork.");
            Assert.That(Invoke(_interaction, "ResolvePick", _camera, (Vector2)_camera.WorldToScreenPoint(point), 1), Is.Null);
            point.x = tile.x;
            Assert.That(Invoke(_interaction, "ResolvePick", _camera, (Vector2)_camera.WorldToScreenPoint(point), 1),
                Is.SameAs(unit.GetComponent<FusionKidnapUnitDrag>()));
        }

        [Test]
        public void EvolutionSizesStayOrderedAndPuppeteersKeepTheirAdvantage()
        {
            var unit = Unit(8);
            var art = unit.AddComponent<BattleUnitArtView>();
            var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            float Height(int id)
            {
                var data = unit.GetComponent<UnitData>();
                data.specId = id;
                bool loaded = BattleRosterArt.UsesRoster(id) ? art.ConfigureRoster(catalog, id)
                    : art.Configure(catalog, (BattleUnitVisual)(id - 29), false);
                Assert.IsTrue(loaded);
                float size = (float)typeof(BattleUnitArtView).GetProperty("BodyHeight", Hidden).GetValue(art);
                return size;
            }
            float largestLegend = 0;
            for (int family = 1; family <= 7; family++)
            {
                float previous = 0;
                for (int id = family + 21; id >= family; id -= 7)
                {
                    float size = Height(id);
                    Assert.Greater(size, previous, "Visual slot " + id);
                    previous = size;
                }
                largestLegend = Mathf.Max(largestLegend, previous);
            }
            // Catalogue ratios are independent of the camera, the owner's side and the unit pose.
            float[] original = { 108,112,114,114,105,109,108,106,116,111,107,112,118,109,106,112 };
            for (int i = 0; i < original.Length; i++)
                Assert.That(Height(29+i), Is.EqualTo(1.10f / .88f * original[i] * .0105f).Within(.0001f));
            foreach (int id in new[] {31,32})
                Assert.Greater(Height(id), largestLegend * 1.15f, "Puppeteer " + id);
        }

        [TestCase(31)]
        [TestCase(32)]
        [TestCase(37)]
        [TestCase(28)]
        public void OppositeBoardKeepsTheSameRenderedSizeAndHitbox(int id)
        {
            var unit = Unit(8);
            unit.GetComponent<UnitData>().specId = id;
            var art = unit.AddComponent<BattleUnitArtView>();
            var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            Assert.True(BattleRosterArt.UsesRoster(id) ? art.ConfigureRoster(catalog, id)
                : art.Configure(catalog, (BattleUnitVisual)(id - 29), false));
            var collider = unit.GetComponent<CapsuleCollider>();
            float radius = collider.radius;
            Assert.True(art.TryGetBodyBounds(out Bounds local));
            unit.transform.parent.Rotate(Vector3.up, 180f);
            Invoke(art, "LateUpdate");
            Assert.True(art.TryGetBodyBounds(out Bounds remote));
            Assert.That(Vector3.Distance(local.size, remote.size), Is.LessThan(.0001f));
            var body = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
            foreach (var mutation in new[] { "GIANT", "OBESE" })
            {
                Invoke(art, "ApplyMutationAppearance", mutation);
                Invoke(art, "LateUpdate");
                Assert.AreEqual(Vector3.one, body.transform.localScale, "DNA changes the mesh in the shader only.");
            }
            Assert.That(collider.radius, Is.EqualTo(radius));
        }

        [TestCase(22)]
        [TestCase(1)]
        [TestCase(29)]
        [TestCase(30)]
        [TestCase(31)]
        [TestCase(32)]
        [TestCase(41)]
        public void RestingUnitsAnimateAtTheSameFootWithoutFakingAnAttack(int id)
        {
            var unit = Unit(8);
            unit.GetComponent<UnitData>().specId = id;
            var art = unit.AddComponent<BattleUnitArtView>();
            var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            Assert.True(BattleRosterArt.UsesRoster(id) ? art.ConfigureRoster(catalog, id)
                : art.Configure(catalog, (BattleUnitVisual)(id - 29), false));
            var body = unit.transform.Find("Battle unit artwork/Unit").GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            Vector3 foot = art.Foot;
            float Sample(float phase)
            {
                Set(art, "_idlePhase", phase - Time.unscaledTime * (2.5f + .17f * (id % 5)));
                Invoke(art, "LateUpdate");
                body.GetPropertyBlock(block);
                var motion = block.GetVector("_PoseMotion");
                Assert.AreEqual(0f, motion.x);
                Assert.AreEqual(0f, motion.w);
                Assert.AreEqual(0f, block.GetFloat("_PreviousWeight"));
                Assert.AreEqual(foot, body.transform.position);
                return motion.y;
            }
            Assert.Greater(Sample(Mathf.PI * .5f) - Sample(-Mathf.PI * .5f), .03f);
        }

        [Test]
        public void SamePointerFrameAcrossManyUnitsUsesOnlyOnePhysicalPick()
        {
            Vector2 point=_camera.pixelRect.center;int before=_interaction.PhysicsPickCount;
            for(int i=0;i<48;i++)Invoke(_interaction,"ResolvePick",_camera,point,1);
            Assert.That(_interaction.PhysicsPickCount-before,Is.EqualTo(1));
        }

        [Test]
        public void ProductHudClickDoesNotRunWorldPickingOrSelectBehindTheControls()
        {
            var hud=_host.AddComponent<BattleHudPresentation>();hud.Initialize(null);
            try
            {
                int before=_interaction.PhysicsPickCount;
                Assert.That(Invoke(_interaction,"ResolvePick",_camera,hud.Layout.Footer.center,1),Is.Null);
                Assert.That(_interaction.PhysicsPickCount,Is.EqualTo(before));
            }
            finally{Invoke(hud,"OnDestroy");}
        }

        [Test]
        public void DestroyedPendingSourceDisposesGhostWithoutRecreatingOrRestoringAnOldUnit()
        {
            GameObject unit=Unit(0);Preview(unit);_interaction.Await(unit.GetComponent<FusionKidnapUnitDrag>(),1);
            Object.DestroyImmediate(unit);Invoke(_interaction,"TickPreview",Time.unscaledTime);
            Assert.That(_interaction.HasPending,Is.False);
            foreach(GameObject root in _scene.GetRootGameObjects())Assert.That(root.name,Is.Not.EqualTo("Unit render-only drag preview"));
        }

        [Test]
        public void SharedPoseCacheRetainsOtherUnitsAndGhostUntilTheirLastLeaseIsReleased()
        {
            GameObject first=Unit(0,true);int created=BattleUnitPoseCache.CreatedCount;
            GameObject second=Unit(1,true);Assert.That(BattleUnitPoseCache.CreatedCount,Is.EqualTo(created));
            var art=first.GetComponent<BattleUnitArtView>();GameObject ghost=art.CreateRenderGhost();Mesh mesh=ghost.GetComponentInChildren<MeshFilter>().sharedMesh;
            art.ReleaseArtwork();second.GetComponent<BattleUnitArtView>().ReleaseArtwork();Assert.That(mesh!=null,Is.True);
            ghost.GetComponent<BattleRenderGhostLease>().ReleaseResources();Object.DestroyImmediate(ghost);Assert.That(mesh==null,Is.True);
        }

        [Test]
        public void DisabledOrUnavailableAuthorityCannotLeaveAnOwnedGradeCanvasVisible()
        {
            Canvas canvas=_host.GetComponentInChildren<Canvas>(true);Assert.That(canvas,Is.Not.Null);
            canvas.gameObject.SetActive(true);Invoke(_interaction,"OnDisable");Assert.That(canvas.gameObject.activeSelf,Is.False);
            canvas.gameObject.SetActive(true);Invoke(_interaction,"LateUpdate");Assert.That(canvas.gameObject.activeSelf,Is.False);
        }

        [Test]
        public void FallbackGradeAndMergeBadgesReuseOneNonInteractiveMarkerWithinTheTile()
        {
            Canvas canvas=_host.GetComponentInChildren<Canvas>(true);canvas.gameObject.SetActive(true);
            Type type=typeof(BattleBoardInteractionPresentation).GetNestedType("Badge",BindingFlags.NonPublic);
            GameObject unit=Unit(0);Vector3 original=unit.transform.position;
            var data = unit.GetComponent<UnitData>();
            object badge=Activator.CreateInstance(type,new object[]{canvas.transform,data,null});
            Vector3 position=_camera.ViewportToWorldPoint(new Vector3(.5f,.5f,12))+Vector3.up*.735f;
            bool Draw(byte g, bool selected, bool partner, bool activeDna=false) =>
                (bool)type.GetMethod("Draw").Invoke(badge,new object[]{_camera,position,g,selected,partner,activeDna});
            var grade=((BattleHudGraphic)type.GetField("_aura",Hidden).GetValue(badge)).rectTransform;
            BattleHudGraphic Focus() => (BattleHudGraphic)type.GetField("_focus",Hidden).GetValue(badge);
            BattleHudGraphic marker = null;
            try
            {
                Assert.False(Draw(0,false,false));
                Assert.IsNull(Focus(),"Unselected units do not need a marker.");
                Assert.False(Draw(0,false,true),"A merge target must not acquire the selected floor light.");
                marker=Focus();
                Assert.True(marker.isActiveAndEnabled);
                Assert.False(marker.raycastTarget);
                Assert.IsEmpty(canvas.GetComponentsInChildren<Text>(true));
                var aura = grade.GetComponent<BattleHudGraphic>();
                var icon = (BattleHudGraphic)type.GetField("_icon", Hidden).GetValue(badge);
                Assert.False(aura.raycastTarget || icon.raycastTarget);
                Assert.False(icon.enabled);
                Assert.True(aura.isActiveAndEnabled);
                Assert.AreEqual(marker.rectTransform.sizeDelta,grade.sizeDelta);
                Assert.AreEqual(new Color32(220,229,232,255),(Color32)aura.color);
                data.activeMutationType = "GIANT";
                Assert.True(Draw(3,true,false,true));
                Assert.AreSame(marker,Focus());
                Assert.True(icon.isActiveAndEnabled);
                Assert.AreEqual(new Color32(66,232,135,255),(Color32)aura.color);
                Assert.Greater(icon.rectTransform.anchoredPosition.y,grade.anchoredPosition.y+grade.sizeDelta.y*.5f);
                Assert.AreEqual(grade.anchoredPosition.x,icon.rectTransform.anchoredPosition.x);
                var before = grade.anchoredPosition;
                position += Vector3.right;
                Draw(3,true,false,true);
                Assert.AreNotEqual(before,grade.anchoredPosition);
                Assert.AreEqual(grade.anchoredPosition.x,icon.rectTransform.anchoredPosition.x);
                Assert.False(Draw(3,false,false));
                Assert.False(icon.enabled,"Inactive DNA clears the icon even before the local body refreshes.");
                Assert.AreEqual(new Color32(66,232,135,255),(Color32)aura.color);
                Assert.False(Draw(byte.MaxValue,true,false,true),"Injector selection keeps its own DNA artwork.");
                Assert.False(icon.enabled || aura.isActiveAndEnabled);
                Assert.False(Draw(0,false,false));
                Assert.False(marker.gameObject.activeSelf);
                Assert.True(Draw(0,true,false));
                position=_camera.ViewportToWorldPoint(new Vector3(1.5f,.5f,12))+Vector3.up*.735f;
                Assert.False(Draw(0,true,false));
                Assert.False(marker.gameObject.activeSelf || grade.gameObject.activeSelf);
                Assert.That(unit.transform.position,Is.EqualTo(original));
            }
            finally{type.GetMethod("Dispose").Invoke(badge,null);}
            Assert.True(marker==null&&grade==null);
        }

        [Test]
        public void MutationGlyphsDifferAndDoNotPaintOverTheGradeRim()
        {
            var graphic = Create("Board indicator",typeof(RectTransform),typeof(CanvasRenderer),typeof(BattleHudGraphic))
                .GetComponent<BattleHudGraphic>();
            graphic.rectTransform.sizeDelta = new Vector2(12,12);
            var populate = typeof(BattleHudGraphic).GetMethod("OnPopulateMesh",Hidden,null,new[]{typeof(VertexHelper)},null);
            var silhouettes = new System.Collections.Generic.HashSet<int>();
            foreach (string type in new[]{"GIANT","BERSERK","SWIFT","TOXIC","GREEDY","OBESE","FROZEN","BLANK"})
            {
                Assert.True((bool)Invoke(graphic,"SetMutationIcon",type));
                Assert.False(graphic.raycastTarget);
                using var mesh = new VertexHelper();
                populate.Invoke(graphic,new object[]{mesh});
                Assert.Greater(mesh.currentVertCount,44);
                var v=UIVertex.simpleVert;
                int hash = 17;
                for (int i=0; i<mesh.currentVertCount; ++i)
                {
                    mesh.PopulateUIVertex(ref v,i);
                    Assert.That(v.position.x,Is.InRange(-6.01f,6.01f));
                    Assert.That(v.position.y,Is.InRange(-6.01f,6.01f));
                    hash = unchecked(hash*31+v.position.GetHashCode());
                }
                Assert.True(silhouettes.Add(hash),type);
            }
            foreach (string type in new[]{null,"NONE","OTHER"})
                Assert.False((bool)Invoke(graphic,"SetMutationIcon",type));
        }

        [Test]
        public void AllFiveFallbackGradeGlowsAreTranslucentAndFollowTheRaisedFootOnSmallTiles()
        {
            var graphic = Create("Grade light",typeof(RectTransform),typeof(CanvasRenderer),typeof(BattleHudGraphic))
                .GetComponent<BattleHudGraphic>();
            graphic.rectTransform.sizeDelta = new Vector2(32,29);
            var populate = typeof(BattleHudGraphic).GetMethod("OnPopulateMesh",Hidden,null,new[]{typeof(VertexHelper)},null);
            string[] inks = { "DCE5E8", "BD65F2", "F5C451", "42E887", "FF4F83" };
            for (byte grade=0; grade<inks.Length; grade++)
            {
                var tint = BattleBoardInteractionPresentation.GradeColor(grade);
                Assert.AreEqual(inks[grade],ColorUtility.ToHtmlStringRGB(tint));
                Invoke(graphic,"SetGradeAura",tint);
                Assert.False(graphic.raycastTarget);
                using var mesh = new VertexHelper();
                populate.Invoke(graphic,new object[]{mesh});
                var rect = graphic.GetPixelAdjustedRect();
                var v = UIVertex.simpleVert;
                int maxAlpha = 0;
                for (int i=0; i<mesh.currentVertCount; ++i)
                {
                    mesh.PopulateUIVertex(ref v,i);
                    Assert.That(v.position.x,Is.InRange(rect.xMin,rect.xMax));
                    float height = (v.position.y - rect.yMin) / rect.height;
                    Assert.That(height, Is.InRange(.23f, .42f));
                    if (v.color.a > 130) Assert.That(height, Is.InRange(.30f, .32f));
                    Assert.AreEqual(tint.r, v.color.r);
                    Assert.AreEqual(tint.g, v.color.g);
                    Assert.AreEqual(tint.b, v.color.b);
                    maxAlpha = Mathf.Max(maxAlpha, v.color.a);
                }
                Assert.That(maxAlpha, Is.InRange(135,190));
            }
        }

        [TestCase(32, 29)]
        [TestCase(39, 38)]
        [TestCase(78, 76)]
        public void FocusMeshKeepsTheMutationCornerClearAndShowsDistinctActionColors(int width, int height)
        {
            var graphic = Create("Focus graphic", typeof(RectTransform),typeof(CanvasRenderer),typeof(BattleHudGraphic))
                .GetComponent<BattleHudGraphic>();
            graphic.rectTransform.sizeDelta = new Vector2(width,height);
            var populate = typeof(BattleHudGraphic).GetMethod("OnPopulateMesh",Hidden,null,new[]{typeof(VertexHelper)},null);
            foreach (bool partner in new[]{false,true,false})
            {
                Invoke(graphic,"SetTileFocus",partner,1.1f);
                using var vh = new VertexHelper();
                populate.Invoke(graphic,new object[]{vh});
                Rect rect=graphic.GetPixelAdjustedRect();
                var v=UIVertex.simpleVert;
                bool top=false, left=false, right=false;
                for(int i=0;i<vh.currentVertCount;i++)
                {
                    vh.PopulateUIVertex(ref v,i);
                    float x=(v.position.x-rect.xMin)/rect.width, y=(v.position.y-rect.yMin)/rect.height;
                    Assert.That(x,Is.InRange(0f,1f));
                    Assert.That(y,Is.InRange(0f,1f));
                    Assert.False(x<.32f && y>.68f,"Reserved for the mutation icon");
                    if(!v.color.Equals(partner?new Color32(128,255,156,255):new Color32(80,244,255,255))) continue;
                    top |= y>.72f && (partner ? x>.60f : x>.33f && x<.67f);
                    left |= x<.2f && y<.25f;
                    right |= x>.8f && y<.25f;
                }
                Assert.True(top && left && right);
                Assert.False(graphic.raycastTarget);
            }
        }

        [Test]
        public void BothFullBoardsShareOneFootlightMeshAndReleaseItOnTeardown()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Footlight rendering needs a graphics device.");
            var batch = typeof(BattleBoardInteractionPresentation).GetField("_footlights", Hidden).GetValue(_interaction);
            Assert.NotNull(batch);
            var renderer = _host.transform.Find("Grade footlights").GetComponent<MeshRenderer>();
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var material = renderer.sharedMaterial;
            Assert.False(renderer.enabled);
            Assert.True(material.shader.isSupported);
            Assert.False(UnityEditor.ShaderUtil.ShaderHasError(material.shader));
            Assert.AreSame(Resources.Load<Shader>("Battle/Presentation/GradeFootlight"), material.shader);
            Assert.IsNull(renderer.GetComponent<Collider>());
            var type = batch.GetType();
            void Fill(int count, int shift)
            {
                type.GetMethod("Begin").Invoke(batch, null);
                for (int i = 0; i < count; i++)
                    type.GetMethod("Add").Invoke(batch, new object[] {
                        new Vector3(i % 6, 0, i / 6), Vector3.zero, (byte)((i + shift) % 5) });
                type.GetMethod("End").Invoke(batch, null);
            }
            Fill(48, 0);
            Assert.True(renderer.enabled);
            Assert.AreEqual(192, mesh.vertexCount);
            Assert.AreEqual(288, mesh.GetIndexCount(0));
            var colors = mesh.colors;
            var grades = mesh.uv2;
            var distinct = new System.Collections.Generic.HashSet<Color>();
            for (int i = 0; i < 48; ++i)
            {
                Assert.AreEqual(i % 5, grades[4 * i].x);
                distinct.Add(colors[4 * i]);
            }
            Assert.AreEqual(5, distinct.Count);
            Fill(48, 1);
            Assert.AreEqual(colors[1 * 4], mesh.colors[0]);
            Fill(1, 0);
            Assert.AreEqual(4, mesh.vertexCount);
            Assert.AreEqual(6, mesh.GetIndexCount(0));
            Fill(0, 0);
            Assert.False(renderer.enabled);
            Fill(48, 0);
            Assert.AreSame(mesh, renderer.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreSame(material, renderer.sharedMaterial);
            Assert.True(renderer.enabled);
            Invoke(_interaction, "LateUpdate");
            Assert.False(renderer.enabled, "No active authority");
            Invoke(_interaction, "OnDestroy");
            Assert.True(mesh == null && renderer == null && material == null);
        }

        [Test]
        public void OneFloorLightTracksThePreviewDimsForDnaAndReleasesItsResources()
        {
            Type type=typeof(BattleBoardInteractionPresentation).GetNestedType("SelectionLight",BindingFlags.NonPublic);
            var light=Activator.CreateInstance(type,new object[]{_host.transform});
            Set(_interaction,"_light",light);
            var renderer=_host.transform.Find("Selected tile light").GetComponent<MeshRenderer>();
            Assert.NotNull(renderer);
            var material=renderer.sharedMaterial;
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            Assert.False(renderer.enabled);
            Assert.True(material.shader.isSupported);
            Assert.False(UnityEditor.ShaderUtil.ShaderHasError(material.shader));
            Assert.IsNull(renderer.GetComponent<Collider>());
            Vector3 center=new(2,.065f,3);
            type.GetMethod("Show").Invoke(light,new object[]{center,false});
            Assert.True(renderer.enabled);
            Assert.That(renderer.transform.position.x,Is.EqualTo(center.x));
            Assert.That(renderer.transform.position.y,Is.GreaterThan(.06f));
            float intensity=material.GetFloat("_AuraStrength");
            Assert.Greater(intensity,0);
            type.GetMethod("Show").Invoke(light,new object[]{center+Vector3.forward,true});
            Assert.AreSame(material,renderer.sharedMaterial);
            Assert.That(renderer.transform.position.z,Is.EqualTo(center.z+1));
            Assert.That(material.GetFloat("_AuraStrength"),Is.InRange(.01f,intensity-.01f));
            _interaction.CancelAll();
            Assert.False(renderer.enabled);
            type.GetMethod("Show").Invoke(light,new object[]{center,false});
            Assert.AreEqual(intensity,material.GetFloat("_AuraStrength"));
            Invoke(_interaction,"LateUpdate");
            Assert.False(renderer.enabled,"No active session");
            Invoke(_interaction,"OnDestroy");
            Assert.True(mesh==null && renderer==null && material==null);
        }
    }
}
