using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MyDefense.Battle;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleBalanceShowroomPlayTests
    {
        private const string Previous = "BalanceV2.PlayStart";
        private const string Owns = "BalanceV2.OwnsPlayStart";
        [UnitySetUp] public IEnumerator Start()
        {
            if (Application.isPlaying) yield break;
            Assert.False(SessionState.GetBool(Owns, false));
            SessionState.SetString(Previous, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Owns, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BattleBalanceShowroom.ScenePath);
            Assert.NotNull(EditorSceneManager.playModeStartScene);
            yield return new EnterPlayMode();
        }
        private static AlienAttackSnapshot Snapshot(UnitAttack unit)
            => (AlienAttackSnapshot)typeof(UnitAttack).GetField("attackSnapshot", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(unit);

        [UnityTest] public IEnumerator CanonicalRolesHitDistinctTargetsSwitchToBossAndSplash()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            v.Settings.stationary = true;
            v.Settings.spawnInterval = 0;
            v.Settings.monsterHp = 10000;
            var hits = new System.Collections.Generic.List<DamagePayload>();

            IEnumerator Observe(string id, int count)
            {
                v.Settings.monsterId = id;
                v.Settings.monsterCount = count;
                int expected = v.AliveCount + count;
                v.SpawnEnemies();
                double timeout = Time.realtimeSinceStartupAsDouble + 5;
                while (v.AliveCount < expected && Time.realtimeSinceStartupAsDouble < timeout) yield return null;
                var targets = Object.FindObjectsByType<BattleMonsterNetworkState>(FindObjectsSortMode.None)
                    .Where(m => m.Object != null && m.Object.IsValid && m.Runner == v.Authority.Runner
                        && m.MonsterId.ToString() == id).ToArray();
                Assert.That(targets, Has.Length.EqualTo(count), id);
                foreach (var target in targets)
                    target.GetComponent<MonsterStat>().DevelopmentDamageApplied += hit => hits.Add(hit.Payload);
            }

            foreach (int id in new[] { 24, 27, 26 })
            {
                hits.Clear();
                v.Select(1, 0);
                yield return Observe("NORMAL_MONSTER", id == 27 ? 1 : 2);
                v.Settings.spawnId = id;
                Assert.True(v.SpawnUnit(), v.Status);
                end = Time.realtimeSinceStartupAsDouble + 6;
                while (hits.Count < (id == 24 ? 2 : 1) && Time.realtimeSinceStartupAsDouble < end) yield return null;
                Assert.IsNotEmpty(hits, $"ID {id}");
                if (id == 24)
                {
                    Assert.That(hits.Take(2).Select(h => h.TargetRuntimeId).Distinct().Count(), Is.EqualTo(2));
                    foreach (var hit in hits.Take(2)) Assert.That(hit.Amount, Is.EqualTo(6.4f).Within(.001f));
                }
                else if (id == 27)
                {
                    // A boss entering range must preempt a living, already locked normal target.
                    Assert.That(hits[0].Amount, Is.EqualTo(10.8f).Within(.001f));
                    yield return Observe("WAVE_BOSS", 1);
                    var boss = v.ExportSnapshot().enemies.Single(e => e.monsterId == "WAVE_BOSS").runtimeId;
                    end = Time.realtimeSinceStartupAsDouble + 5;
                    while (!hits.Any(h => h.TargetRuntimeId == boss) && Time.realtimeSinceStartupAsDouble < end) yield return null;
                    Assert.True(hits.Any(h => h.TargetRuntimeId == boss), "보스 등장 후에도 일반 적을 계속 공격함");
                }
                else
                {
                    Assert.That(hits[0].Amount, Is.EqualTo(9f).Within(.001f));
                    end = Time.realtimeSinceStartupAsDouble + 16;
                    while (!hits.Any(h => h.ObservationKind == DamageObservationKind.Splash)
                        && Time.realtimeSinceStartupAsDouble < end) yield return null;
                    Assert.True(hits.Any(h => h.ObservationKind == DamageObservationKind.Splash), "ID 26 주기 광역 피해 누락");
                    var splash = hits.First(h => h.ObservationKind == DamageObservationKind.Splash);
                    var direct = hits.Single(h => h.RuntimeProjectileId == splash.RuntimeProjectileId
                        && h.ObservationKind == DamageObservationKind.Direct);
                    Assert.AreNotEqual(direct.TargetRuntimeId, splash.TargetRuntimeId);
                    Assert.AreEqual(10f, direct.Amount);
                    Assert.AreEqual(10f, splash.Amount);
                }
                v.ClearEnemies();
                v.ClearBoard();
                yield return null;
            }
        }

        [UnityTest] public IEnumerator RecipeFxCanBeHiddenWithoutSuppressingSpecialDamage()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            Assert.True(v.Authority.Executor.TryGetCanonicalUnitSkill(1, 0, out var basic));
            var recipe = new ShowroomSkillRecipe { damageMultiplier = 2, cooldown = 1.5f, range = 10,
                freeze = true, freezeSeconds = .65f, splash = true, splashRadius = 2, splashMultiplier = .5f };
            Assert.True(v.TryApplyUnitDraft(1, 100, 1, .1f, basic, null, out var error, recipe), error);
            v.Settings.stationary = true; v.Settings.monsterCount = 2;
            v.Settings.spawnInterval = 0; v.Settings.monsterHp = 10000;
            for (int cast = 1; cast <= 2; cast++)
            {
                v.SkillFxVisible = cast == 2;
                if (cast == 1) v.SpawnEnemies();
                end = Time.realtimeSinceStartupAsDouble + 8;
                while (v.Metrics.Damage < cast * 300 && Time.realtimeSinceStartupAsDouble < end) yield return null;
                yield return null;
                Assert.AreEqual(cast * 300, v.Metrics.Damage);
                Assert.AreEqual(cast - 1, v.SkillFxCounts.impacts);
                Assert.AreEqual(cast - 1, v.SkillFxCounts.frozen);
                Assert.Zero(v.SkillFxCounts.arcs);
            }
            Assert.True(v.RemoveSelected());
            while (v.SkillFxCounts.lines > 0 && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.Zero(v.SkillFxCounts.lines);
            v.ClearEnemies();
            Assert.Zero(v.AliveCount);
        }

        [UnityTest] public IEnumerator RecipeFiresDistinctShotsWithBoundedChainAndStatusEffects()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            string previousKey = null;
            foreach (bool splash in new[] { false, true })
            {
                Assert.True(v.Authority.Executor.TryGetCanonicalUnitSkill(1, 0, out var basic));
                var recipe = new ShowroomSkillRecipe
                {
                    damageMultiplier = 2, cooldown = 2, range = 10, targets = 2,
                    poison = true, poisonTicks = 2, poisonInterval = .15f, poisonMultiplier = .1f,
                    freeze = true, freezeSeconds = 3, slowPercent = 60,
                    chain = true, chainJumps = 2, chainMultiplier = .5f, chainRadius = 4,
                    splash = splash, splashRadius = 3, splashMultiplier = .25f
                };
                // Only the special can reach the stationary cluster. Check each projectile separately.
                Assert.True(v.TryApplyUnitDraft(1, 100, 1, .1f, basic, null, out var reason, recipe), reason);
                Assert.True(v.SkillFxVisible);
                recipe.targets = 1;
                Assert.AreEqual(2, v.ExportSnapshot().customSkill.targets);
                v.Settings.stationary = true; v.Settings.monsterCount = 4;
                v.Settings.spawnInterval = 0; v.Settings.monsterHp = 10000;
                v.SpawnEnemies();
                end = Time.realtimeSinceStartupAsDouble + 10;
                while (v.AliveCount < 4 && Time.realtimeSinceStartupAsDouble < end) yield return null;
                var monsters = Object.FindObjectsByType<BattleMonsterNetworkState>(FindObjectsSortMode.None)
                    .Where(m => m.Object != null && m.Object.IsValid && m.Runner == v.Authority.Runner).ToArray();
                Assert.AreEqual(4, monsters.Length);
                var hits = new System.Collections.Generic.List<DamagePayload>();
                foreach (var monster in monsters)
                    monster.GetComponent<MonsterStat>().DevelopmentDamageApplied += observation => hits.Add(observation.Payload);
                int arcs = 0, poisoned = 0, impactsSeen = 0;
                while (v.Metrics.DotDamage < 80 && Time.realtimeSinceStartupAsDouble < end)
                {
                    yield return null;
                    var fx = v.SkillFxCounts;
                    arcs = Mathf.Max(arcs, fx.arcs);
                    impactsSeen = Mathf.Max(impactsSeen, fx.impacts);
                    poisoned = Mathf.Max(poisoned, fx.poisoned);
                }
                Assert.AreEqual(80, v.Metrics.DotDamage, v.Status);
                Assert.AreEqual(2, impactsSeen);
                Assert.AreEqual(2, poisoned);
                Assert.AreEqual(splash ? 0 : 4, arcs);
                yield return null;
                Assert.Zero(v.SkillFxCounts.poisoned);
                Assert.AreEqual(2, v.SkillFxCounts.frozen);
                v.SkillFxVisible = false;
                Assert.Zero(v.SkillFxCounts.lines);
                Assert.False(v.GetComponentsInChildren<LineRenderer>().Any(l => l.enabled && l.name == "Skill stroke"));
                v.SkillFxVisible = true;
                yield return null;
                Assert.AreEqual(2, v.SkillFxCounts.frozen);
                Assert.Zero(v.SkillFxCounts.impacts, "재표시해도 과거 명중은 재생하지 않는다.");
                var result = v.ExportSnapshot();
                string key = result.units.Single().label.Split("제작-").Last().TrimEnd(']');
                Assert.AreEqual(8, key.Length);
                Assert.AreNotEqual(previousKey, key);
                Assert.That(BattleBalanceShowroomMetrics.Csv(result), Does.Contain("제작-" + key));
                previousKey = key;
                Assert.AreEqual(2, monsters.Count(m => Mathf.Abs(m.CurrentMoveSpeedMultiplier - .4f) < .001f));
                var impacts = hits.Where(p => p.ObservationKind != DamageObservationKind.DamageOverTime).ToArray();
                Assert.AreEqual(2, impacts.Where(p => p.ObservationKind == DamageObservationKind.Direct)
                    .Select(p => p.TargetRuntimeId).Distinct().Count());
                var shots = impacts.GroupBy(p => p.RuntimeProjectileId).ToArray();
                Assert.AreEqual(2, shots.Length);
                foreach (var shot in shots)
                {
                    Assert.AreEqual(shot.Count(), shot.Select(p => p.TargetRuntimeId).Distinct().Count());
                    CollectionAssert.AreEquivalent(splash ? new[] { 200f, 50f, 50f, 50f } : new[] { 200f, 100f, 50f },
                        shot.Select(p => p.Amount).ToArray());
                }
                var reset = v.RebuildSession();
                end = Time.realtimeSinceStartupAsDouble + 20;
                while (!reset.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
                Assert.True(reset.IsCompletedSuccessfully && v.Free, v.Status);
                Assert.IsNull(v.ExportSnapshot().customSkill);
                Assert.False(v.SkillFxVisible);
                Assert.Zero(v.SkillFxCounts.lines);
                Assert.IsNull(v.transform.Find("Showroom skill effects"));
            }
        }

        [UnityTest] public IEnumerator UnitDraftFiresWithLocalSkillsAndResetsWithSession()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            var executor = v.Authority.Executor;
            const int controlId = 22; // Unmodified single-shot control with no native timed skill.
            Assert.True(executor.TryGetCanonicalUnitSkill(29, 0, out var basic));
            Assert.True(executor.TryGetCanonicalUnitSkill(30, 1, out var special));
            bool Apply() => v.TryApplyUnitDraft(controlId, 100, 5, 100, basic, special, out _);
            v.GrowthTrialActive = true; Assert.False(Apply()); v.GrowthTrialActive = false;
            Assert.False(v.TryApplyUnitDraft(controlId, 100, 5, 100, special, basic, out _));
            Assert.True(v.TryApplyUnitDraft(controlId, 100, 5, 100, basic, special, out string error), error);
            Assert.False(Apply());
            Assert.IsNull(v.SaveBoardPreset());
            Assert.That(v.ExportSnapshot().limitations, Does.Contain("MECHARON_MISSILES"));
            Assert.True(executor.TryGetCanonicalUnitSkill(controlId, 0, out var original));
            Assert.AreEqual("SKILL_BASIC", original.Skill.SkillId);
            Assert.False(executor.TryGetCanonicalUnitSkill(controlId, 1, out _));
            v.Settings.stationary = true; v.Settings.monsterCount = 1; v.Settings.monsterHp = 100;
            v.SpawnEnemies();
            end = Time.realtimeSinceStartupAsDouble + 10;
            while (v.Metrics.Kills == 0 && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.AreEqual(1, v.Metrics.Kills, v.Status);
            Assert.That(BattleBalanceShowroomMetrics.Csv(v.ExportSnapshot()), Does.Contain("DIAD_ALTERNATE / MECHARON_MISSILES"));
            var attack = v.Board.UnitAt(1, 0).GetComponent<UnitAttack>();
            Assert.AreEqual(100, Snapshot(attack).Damage);
            bool specialFired = false;
            void OnCast(BattleProjectileSpawner source, string session, ulong shot, long attacker, long species,
                bool isSpecial, byte pattern, int tick)
            {
                if (session == v.Metrics.Session && species == controlId && isSpecial) specialFired = true;
            }
            BattleProjectileSpawner.PresentationCastAccepted += OnCast;
            try
            {
                v.Settings.monsterHp = 100000;
                v.SpawnEnemies();
                end = Time.realtimeSinceStartupAsDouble + special.Skill.CooldownSeconds + 8;
                while (!specialFired && Time.realtimeSinceStartupAsDouble < end) yield return null;
                Assert.True(specialFired, "기본 공격만 있던 ID 22에서 특수기 발사 승인 누락");
            }
            finally { BattleProjectileSpawner.PresentationCastAccepted -= OnCast; }
            v.Settings.spawnPlayer = 2;
            Assert.True(v.SpawnUnit());
            yield return null;
            Assert.AreEqual(100, Snapshot(v.Board.UnitAt(2, 0).GetComponent<UnitAttack>()).Damage);
            var reset = v.RebuildSession();
            end = Time.realtimeSinceStartupAsDouble + 20;
            while (!reset.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(reset.IsCompletedSuccessfully && v.Free, v.Status);
            Assert.That(v.ExportSnapshot().limitations, Does.Not.Contain("초안"));
            Assert.True(v.SpawnUnit());
            yield return null;
            Assert.False(v.ExportSnapshot().board.Single().manual);
            Assert.False(Apply());
        }

        [UnityTest] public IEnumerator ProgressUsesIndependentWalletsAndRejectsInvalidCommands()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Free, v.Status);
            v.Settings.startingGold = BattleWaveStateAuthority.DefaultInitialInGameGold;
            var task = v.RebuildSession();
            while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(task.IsCompletedSuccessfully && v.Free, v.Status);
            var a = v.Authority;
            Assert.False(a.TryProgressKidnap(0));
            Assert.False(a.TryProgressKidnap(3));
            Assert.False(a.TryProgressMerge(2,0,1));
            Assert.False(a.TryProgressChoice(2,0));
            Assert.False(a.TryProgressInjector(1,0,1));
            Assert.False(a.TryProgressResonance(2,CanonicalResonanceTrack.MYTHIC));
            for (int player = 1; player <= 2; player++)
            {
                Assert.AreEqual(500,a.GetInGameGoldForPlayerSlot(player));
                for (int slot = 0; slot < 6; slot++)
                {
                    Assert.True(a.TryProgressKidnap(player));
                    Assert.True(a.IsBoardOccupied(player,slot));
                }
                Assert.False(a.TryProgressKidnap(player));
                Assert.False(a.IsBoardOccupied(player,6));
                Assert.AreEqual(6,a.GetKidnapCount(player));
                Assert.AreEqual(450,a.GetInGameGoldSpentForPlayerSlot(player));
                Assert.AreEqual(50,a.GetInGameGoldForPlayerSlot(player));
            }
        }

        [UnityTest] public IEnumerator GradeFootlightsTrackBothBoardsDragMergeAndSale()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Footlight rendering needs a graphics device.");
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Free, v.Status);
            var a = v.Authority;
            var hints = v.Board.Interaction;
            v.enabled = false;
            v.Board.GetComponent<BattleDevelopmentArtOverride>().enabled = true;
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.TryBalanceShowroomSpawn(1, 7, 22, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 9, 22, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 10, 0, "SWIFT", true));
            Assert.True(a.TryBalanceShowroomSpawn(2, 7, 30, "NONE"));
            yield return null;
            yield return null;
            var camera = Camera.main;
            camera.pixelRect = new Rect(0, 0, 390, 844);
            camera.orthographic = true;
            camera.orthographicSize = 16;
            Vector3 center = (v.Board.TileAt(1, 7).position + v.Board.TileAt(2, 7).position) * .5f;
            camera.transform.position = center - camera.transform.forward * 30;
            var redraw = typeof(BattleBoardInteractionPresentation).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            var lights = hints.transform.Find("Grade footlights").GetComponent<MeshRenderer>();
            Assert.False(ShaderUtil.ShaderHasError(lights.sharedMaterial.shader));
            Assert.IsNull(lights.GetComponent<Collider>());
            var mesh = lights.GetComponent<MeshFilter>().sharedMesh;
            void Check(int count)
            {
                redraw.Invoke(hints, null);
                Assert.AreEqual(count != 0, lights.enabled);
                if (count == 0) return;
                Assert.AreSame(mesh, lights.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreEqual(4 * count, mesh.vertexCount);
                Assert.AreEqual(6 * count, mesh.GetIndexCount(0));
                Assert.False(hints.GetComponentsInChildren<BattleHudGraphic>().Any(x => x.name == "Grade aura"));
            }
            void At(int player, int slot, int grade, Vector3 offset = default)
            {
                var art = v.Board.UnitAt(player, slot).GetComponent<BattleUnitArtView>();
                var expected = art.Foot + offset + new Vector3(0, .005f, .061f);
                var vertices = mesh.vertices;
                var grades = mesh.uv2;
                var match = Enumerable.Range(0, mesh.vertexCount / 4).Single(i =>
                    Vector3.Distance(expected, lights.transform.TransformPoint(vertices[i * 4])
                        - new Vector3(-.52f, 0, -.29f)) < .001f);
                Assert.AreEqual(grade, grades[match * 4].x);
            }

            Check(3);
            At(2, 7, 4);
            At(1, 7, 0);
            var drag = v.Board.UnitAt(1, 7).GetComponent<FusionKidnapUnitDrag>();
            Assert.True(hints.BeginPreview(drag));
            Vector3 step = Vector3.right * .73f;
            hints.MovePreview(drag, drag.transform.position + step);
            Check(3);
            At(1, 7, 0, step);
            hints.CancelPreview(drag);
            Check(3);
            At(1, 7, 0);

            a.RequestMergeOrSwap(7, 9);
            yield return null;
            Check(2);
            At(1, 9, 1);
            a.RequestSale(9, a.GetBoardAlienId(1, 9), 1, a.GetSaleRevision(1));
            yield return null;
            Check(1);
            At(2, 7, 4);
            hints.enabled = false;
            Assert.False(lights.enabled);
            hints.enabled = true;
            Check(1);
            Assert.True(a.TryBalanceShowroomRemove(2, 7));
            yield return null;
            Check(0);
        }

        [UnityTest] public IEnumerator UnitDropChecksTheFinalPointerForMoveSwapMergeAndInjector()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Free, v.Status);
            var a = v.Authority;
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.TryBalanceShowroomSpawn(1, 7, 22, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 9, 23, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 10, 22, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 14, 0, "SWIFT", true));
            yield return null;

            void Drop(int from, int to, float preview, float release)
            {
                Physics.SyncTransforms();
                var unit = v.Board.UnitAt(1, from);
                var drag = unit.GetComponent<FusionKidnapUnitDrag>();
                var camera = Camera.main;
                // The editor lab can reserve nearly the whole Game view for its control panels.
                // Exercise the actual 12 px drag threshold in the portrait battle viewport.
                camera.pixelRect = new Rect(0, 0, 390, 844);
                Vector3 origin = unit.position;
                Vector3 delta = v.Board.TileAt(1, to).position - v.Board.TileAt(1, from).position;
                // Grab away from the center. Only the travel of the unit itself should count.
                Vector3 grab = origin + delta * .08f;
                Vector2 ScreenPoint(float t) => camera.WorldToScreenPoint(grab + delta * t);
                var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    { position = ScreenPoint(0) };
                drag.OnPointerDown(pointer);
                pointer.position = ScreenPoint(preview);
                drag.OnDrag(pointer);
                Assert.True(drag.IsDragging, $"Drag {from} to {to} did not start at {preview} / {Vector2.Distance(ScreenPoint(0), pointer.position)} px");
                Assert.That(Vector3.Distance(v.Board.Interaction.PreviewPosition, origin + delta * preview), Is.LessThan(.001f));
                Assert.AreEqual(origin, unit.position);
                pointer.position = ScreenPoint(release);
                drag.OnPointerUp(pointer);
                Assert.False(drag.IsDragging);
                Assert.False(v.Board.Interaction.HasPending);
            }

            Drop(7, 8, 1f, .699f);
            Assert.AreEqual(22, a.GetBoardAlienId(1, 7));
            Assert.False(a.IsBoardOccupied(1, 8));
            Drop(7, 8, .65f, .70f);
            Assert.AreEqual(22, a.GetBoardAlienId(1, 8));
            yield return null;
            Drop(8, 9, 1f, .699f);
            Assert.AreEqual(23, a.GetBoardAlienId(1, 9));
            Drop(8, 9, .65f, .70f);
            Assert.AreEqual(23, a.GetBoardAlienId(1, 8));
            Assert.AreEqual(22, a.GetBoardAlienId(1, 9));
            yield return null;
            Drop(9, 10, 1f, .699f);
            Assert.AreEqual(22, a.GetBoardAlienId(1, 9));
            Assert.AreEqual(0, a.GetBoardGrade(1, 10));
            Drop(9, 10, .65f, .70f);
            Assert.False(a.IsBoardOccupied(1, 9));
            Assert.AreEqual(1, a.GetBoardGrade(1, 10));
            yield return null;
            Drop(14, 8, 1f, .699f);
            Assert.True(a.IsBoardInjector(1, 14));
            Drop(14, 8, .65f, .70f);
            Assert.False(a.IsBoardOccupied(1, 14));
            Assert.AreEqual("SWIFT", a.GetBoardMutationType(1, 8));
        }

        [UnityTest] public IEnumerator UnitSaleValidatesQuoteAndCreditsOnlyTheSeller()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Free, v.Status);
            var a = v.Authority;
            Assert.True(a.InitializeInGameGold(500, 500));
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.TryProgressKidnap(1));
            Assert.AreEqual(1, a.GetKidnapCount(1));
            Assert.True(a.TryBalanceShowroomSpawn(1, 1, 22, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 2, 0, "SWIFT", true));
            Assert.True(a.TryBalanceShowroomSpawn(2, 1, 22, "NONE"));
            int otherRevision = a.GetSaleRevision(2);
            int original = a.GetSaleRevision(1);
            a.RequestSale(1, 23, 0, original);
            a.RequestSale(1, 22, 4, original);
            a.RequestSale(2, 0, byte.MaxValue, original);
            a.RequestSale(3, 22, 0, original);
            Assert.AreEqual(original, a.GetSaleRevision(1));
            Assert.True(a.IsBoardInjector(1, 2));
            a.RequestUseInjector(2, 1);
            Assert.AreEqual("SWIFT", a.GetBoardMutationType(1, 1));
            a.RequestSale(1, 22, 0, original);
            Assert.True(a.IsBoardOccupied(1, 1));
            Assert.AreEqual(450, a.GetInGameGoldForPlayerSlot(1));
            yield return null;
            var sold = v.Board.UnitAt(1,1).GetComponent<UnitAttack>();
            var applied = Snapshot(sold);
            Assert.True(a.TryGetBoardDisplayStats(1, 1, 22, out var shown));
            Assert.AreEqual(new Vector3(applied.Damage, applied.AttackRate, applied.Range), shown);
            Assert.False(a.TryGetBoardDisplayStats(1, 1, 23, out _));
            Assert.False(a.TryGetBoardDisplayStats(1, 2, 22, out _));
            var occupies = typeof(UnitAttack).GetMethod("OccupiesCurrentSlot", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.True((bool)occupies.Invoke(sold, null));
            int quote = a.GetSaleRevision(1);
            a.RequestSale(1, 22, 0, quote);
            Assert.False((bool)occupies.Invoke(sold, null), "Sold attackers must stop before the view is destroyed.");
            Assert.False(a.TryGetBoardDisplayStats(1, 1, 22, out _));
            Assert.True(a.TryGetBoardDisplayStats(2, 1, 22, out _));
            a.RequestSale(1, 22, 0, quote);
            Assert.False(a.IsBoardOccupied(1, 1));
            Assert.AreEqual(0, a.GetBoardAlienId(1, 1));
            Assert.AreEqual(0, a.GetBoardGrade(1, 1));
            Assert.IsEmpty(a.GetBoardMutationType(1, 1));
            Assert.AreEqual(0, a.GetBoardMutationState(1, 1));
            Assert.AreEqual(0, a.GetBoardMutationRerollCount(1, 1));
            for(int frame = 0; frame < 15 && sold != null; ++frame) yield return null;
            Assert.True(sold == null);
            Assert.True(a.TryBalanceShowroomSpawn(1, 1, 22, "SWIFT"));
            a.RequestSale(1, 22, 0, quote);
            Assert.True(a.IsBoardOccupied(1, 1));
            Assert.AreEqual(1, a.GetKidnapCount(1));
            Assert.AreEqual(500, a.GetInGameGoldForPlayerSlot(2));
            Assert.AreEqual(otherRevision, a.GetSaleRevision(2));
            Assert.True(a.IsBoardOccupied(2, 1));
            Assert.True(a.TryCreatePlayerSummarySeed(1, false, null, out var seed));
            Assert.AreEqual(25, seed.InGameGoldEarned);
            Assert.AreEqual(50, seed.InGameGoldSpent);
            Assert.AreEqual(475, seed.FinalInGameGold);
            Assert.AreEqual(seed.InitialInGameGold + seed.InGameGoldEarned - seed.InGameGoldSpent, seed.FinalInGameGold);

            int current = a.GetSaleRevision(1);
            foreach (var ended in new[] { MatchState.CLEARED, MatchState.FAILED })
            {
                typeof(BattleWaveStateAuthority).GetProperty("MatchStateValue").SetValue(a, (int)ended);
                a.RequestSale(1, 22, 0, current);
            }
            typeof(BattleWaveStateAuthority).GetProperty("MatchStateValue").SetValue(a, (int)MatchState.RUNNING);
            Assert.True(a.InitializeInGameGold(int.MaxValue, 500));
            a.RequestSale(1, 22, 0, current);
            Assert.AreEqual(current, a.GetSaleRevision(1));
            Assert.True(a.IsBoardOccupied(1, 1));
            Assert.AreEqual(0, a.GetInGameGoldEarnedForPlayerSlot(1));
        }

        [UnityTest] public IEnumerator EntryOwnershipGuardsLegendaryMaterialsAndRerollCosts()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Ready, v.Status);
            var a = v.Authority;
            Assert.True(a.InitializeInGameGold(500, 500));
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.SetPlayerConnectionState(2, "balance-lab-p2", default, false));
            var session = a.Executor.RuntimeSession;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            // Disable the isolated showroom's full-pool override to exercise the real authority.
            void ResetPools() => typeof(BattleWaveStateAuthority).GetMethod("ResetMythicPools", flags).Invoke(a, null);
            long[] validAttacks = Enumerable.Range(29, 18).Select(id => (long)id).ToArray();
            bool Bind(BattleSessionContext entry, int slot, string player, params long[] ids) =>
                (bool)typeof(BattleWaveStateAuthority).GetMethod("BindMythicUnlocks", flags).Invoke(a, new object[] { entry, slot, player, ids, validAttacks });
            ResetPools();
            Assert.False(Bind(new BattleSessionContext("stale", session.CanonicalBalanceVersion, session.CanonicalContentHash,
                session.BattleContentVersion, session.BattleContentHash, 0), 1, "balance-lab-p1", 29, 30, 31));
            Assert.False(Bind(session, 1, "balance-lab-p2", 29, 30, 31));
            Assert.True(Bind(session, 2, "balance-lab-p2", 32, 33, 34, 35, 36, 37));
            Assert.True(a.TryBalanceShowroomSpawn(1, 0, 1, "SWIFT"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 1, 1, "TOXIC"));
            int gold = a.GetInGameGoldForPlayerSlot(1);
            void AssertRejected()
            {
                a.RequestMergeOrSwap(0, 1);
                Assert.False(a.IsMythicChoiceActive(1));
                Assert.That(a.GetBoardAlienId(1, 0), Is.EqualTo(1));
                Assert.That(a.GetBoardAlienId(1, 1), Is.EqualTo(1));
                Assert.That(a.GetBoardMutationType(1, 0), Is.EqualTo("SWIFT"));
                Assert.That(a.GetBoardMutationType(1, 1), Is.EqualTo("TOXIC"));
                Assert.That(a.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold));
                Assert.IsNotEmpty(a.LocalMythicNotice);
            }
            AssertRejected();
            Assert.False(Bind(session, 1, "balance-lab-p1", null));
            Assert.True(Bind(session, 1, "balance-lab-p1", 29, 30, 47, 48));
            Assert.AreEqual(3, a.MythicChoicesForHint(1));
            a.RequestMergeOrSwap(0, 1);
            Assert.True(a.IsMythicChoiceActive(1));
            a.RequestSale(1, 1, 3, a.GetSaleRevision(1));
            Assert.True(a.IsBoardOccupied(1, 1));
            Assert.AreEqual(gold, a.GetInGameGoldForPlayerSlot(1));
            Assert.True(a.HasMythicRerollPool(1));
            long[] Choices()
            {
                var ids = Enumerable.Range(0, 3).Select(i => a.GetMythicChoiceCandidate(1, i)).ToArray();
                Assert.AreEqual(3, ids.Distinct().Count());
                Assert.True(ids.All(id => id >= 29 && id <= 46));
                for (int i = 0; i < ids.Length; i++)
                    Assert.AreEqual(ids[i] > 30, a.IsMythicCandidateLocked(1, i));
                return ids;
            }
            var initial = Choices();
            var replacement = new BattleSessionContext("replacement", session.CanonicalBalanceVersion, session.CanonicalContentHash,
                session.BattleContentVersion, session.BattleContentHash, 0, session.MapId);
            Assert.False(a.InitializeSession(replacement, new BattlePlayerIdentityMap("balance-lab-p1", "balance-lab-p2")));
            Assert.That(a.Executor.RuntimeSession, Is.SameAs(session));
            Assert.True(a.IsMythicChoiceActive(1));
            Assert.That(Choices(), Is.EqualTo(initial));
            a.RequestMythicReroll();
            var free = Choices();
            Assert.False(initial.Intersect(free).Any());
            Assert.AreEqual(1, a.GetMythicFreeRerolls(1));
            Assert.That(a.GetMythicPaidRerolls(1), Is.Zero);
            Assert.That(a.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold));
            a.RequestMythicReroll();
            var paid = Choices();
            Assert.False(free.Intersect(paid).Any());
            Assert.AreEqual(1, a.GetMythicPaidRerolls(1));
            Assert.AreEqual(gold - 100, a.GetInGameGoldForPlayerSlot(1));
            a.RequestMythicReroll();
            CollectionAssert.AreEqual(paid, Choices());
            Assert.AreEqual(gold - 100, a.GetInGameGoldForPlayerSlot(1));
            // Reconnecting with more unlocks must not change this match's permissions.
            Assert.True(Bind(session, 1, "balance-lab-p1", paid));
            var choice = BattleReconnectSnapshotBuilder.Capture(session, a, a.Executor).mythicChoices.Single();
            CollectionAssert.AreEqual(paid, choice.candidateAlienIds);
            int locked = System.Array.FindIndex(paid, id => id > 30);
            string inherited = a.GetBoardMutationType(1, 1);
            Assert.True(inherited == "SWIFT" || inherited == "TOXIC");
            a.RequestMythicChoice(locked);
            Assert.AreEqual(paid[locked], a.GetBoardAlienId(1, 1));
            Assert.True(a.IsBoardMutationSealed(1, 1));
            yield return null;
            var attack = v.Board.UnitAt(1, 1).GetComponent<UnitAttack>();
            Assert.True(attack.enabled);
            Assert.AreEqual("NONE", Snapshot(attack).ActiveMutationType);
            Assert.Positive(Snapshot(attack).Damage);
            a.RequestMove(1, 3);
            Assert.True(a.IsBoardMutationSealed(1, 3));
            var unit = BattleReconnectSnapshotBuilder.Capture(session, a, a.Executor).boardObjects.Single();
            Assert.AreEqual(BattleMutationState.SEALED, unit.mutationState);
            Assert.AreEqual(inherited, unit.pendingMutationType);
            Assert.IsNull(unit.activeMutationType);
            Assert.True(a.TryBalanceShowroomSpawn(1, 2, 0, "FROZEN", injector: true));
            Assert.False(a.TryGetMutationAction(1, 3, out _, out _));
            bool rejected = false;
            a.LocalMythicMergeRejected += (p, from, to) => rejected = p == 1 && from == 2 && to == 3;
            a.RequestUseInjector(2, 3);
            Assert.True(rejected, "A rejected drop must release the pending drag.");
            Assert.AreEqual("FROZEN", a.GetBoardMutationType(1, 2));
            a.RequestMutation(3);
            Assert.True(a.IsBoardInjector(1, 2));
            Assert.AreEqual(inherited, a.GetBoardMutationType(1, 3));
            Assert.True(a.IsBoardMutationSealed(1, 3));
            Assert.Zero(a.GetBoardMutationRerollCount(1, 3));
            Assert.AreEqual(gold - 100, a.GetInGameGoldForPlayerSlot(1));

            // A received empty list is valid. Auto-selection must also lock a pure Mythic.
            ResetPools();
            Assert.True(Bind(session, 1, "balance-lab-p1"));
            Assert.AreEqual(3, a.MythicChoicesForHint(1));
            Assert.True(a.TryBalanceShowroomSpawn(1, 0, 1, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 1, 1, "NONE"));
            a.RequestMergeOrSwap(0, 1);
            Assert.True(a.IsMythicChoiceActive(1));
            a.RequestMythicReroll();
            Assert.AreEqual(1, a.GetMythicFreeRerolls(1));
            for (int i = 0; i < 3; i++) Assert.True(a.IsMythicCandidateLocked(1, i));
            long first = a.GetMythicChoiceCandidate(1, 0);
            deadline = Time.realtimeSinceStartupAsDouble + a.GetMythicChoiceRemainingSeconds(1) + 5;
            while (a.IsMythicChoiceActive(1) && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.False(a.IsMythicChoiceActive(1));
            Assert.AreEqual(first, a.GetBoardAlienId(1, 1));
            Assert.True(a.IsBoardMutationSealed(1, 1));
            Assert.False(a.TryGetMutationAction(1, 1, out _, out _));
            Assert.GreaterOrEqual(a.GetInGameGoldForPlayerSlot(1), 300);
            a.RequestUseInjector(2, 1);
            a.RequestMutation(1);
            Assert.True(a.IsBoardInjector(1, 2));
            Assert.AreEqual(gold - 100, a.GetInGameGoldForPlayerSlot(1));
            var pure = BattleReconnectSnapshotBuilder.Capture(session, a, a.Executor).boardObjects.Single(x => x.gridX * 6 + x.gridY == 1);
            Assert.AreEqual(BattleMutationState.SEALED, pure.mutationState);
            Assert.IsNull(pure.pendingMutationType);
            Assert.IsNull(pure.activeMutationType);

            // The same species can be sealed for one player and available to the other.
            ResetPools();
            Assert.True(Bind(session, 1, "balance-lab-p1", 32));
            Assert.True(Bind(session, 2, "balance-lab-p2"));
            Assert.True(a.TryBalanceShowroomSpawn(1,4,32,"NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(2,4,32,"NONE"));
            Assert.False(a.IsBoardMutationSealed(1,4));
            Assert.True(a.IsBoardMutationSealed(2,4));
            Assert.True(a.TryBalanceShowroomSpawn(1,5,34,"NONE"));
            a.RequestMergeOrSwap(4,5);
            Assert.True(a.IsBoardMutationSealed(1,4));
            Assert.False(a.IsBoardMutationSealed(1,5));
            Assert.AreEqual(32, a.GetBoardAlienId(1,5));
            a.RequestMove(5,6);
            a.RequestUseInjector(2,6);
            Assert.False(a.IsBoardOccupied(1,2));
            Assert.AreEqual("FROZEN", a.GetBoardMutationType(1,6));
        }

        [UnityTest] public IEnumerator ReserveChoicesCanFightButKeepUnownedDnaSealed()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Ready, v.Status);
            var a = v.Authority;
            Assert.True(a.InitializeInGameGold(500, 500));
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.SetPlayerConnectionState(2, "balance-lab-p2", default, false));
            var session = a.Executor.RuntimeSession;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(BattleWaveStateAuthority);
            type.GetMethod("ResetMythicPools",flags).Invoke(a,null);
            long[] owned = { 29 };
            long[] attacks = Enumerable.Range(29,18).Select(n=>(long)n).ToArray();
            Assert.True((bool)type.GetMethod("BindMythicUnlocks",flags).Invoke(a,
                new object[]{session,1,"balance-lab-p1",owned,attacks}));
            Assert.True(a.TryBalanceShowroomSpawn(1, 12, 0, "FROZEN", injector:true));
            for (int i = 0; i < 2; ++i)
            {
                int target = i * 2 + 1;
                Assert.True(a.TryBalanceShowroomSpawn(1,target-1,1,"TOXIC"));
                Assert.True(a.TryBalanceShowroomSpawn(1,target,1,"NONE"));
                yield return null;
                a.RequestMergeOrSwap(target-1,target);
                Assert.True(a.IsMythicChoiceActive(1));
                // Pin only the draw so both reserve identities are exercised on every run.
                long[] draw = { 45, 46, 29 };
                type.GetMethod("WriteMythicCandidates",flags).Invoke(a,new object[]{1,draw,owned});
                Assert.True(a.IsMythicCandidateLocked(1,i));
                Assert.False(a.IsMythicCandidateLocked(1,2));
                a.RequestMythicChoice(i);
                yield return null;
                Assert.AreEqual(draw[i], a.GetBoardAlienId(1,target));
                Assert.True(a.IsBoardMutationSealed(1,target));
                a.RequestUseInjector(12,target);
                a.RequestMutation(target);
                Assert.True(a.IsBoardInjector(1,12));
                Assert.AreEqual(500, a.GetInGameGoldForPlayerSlot(1));
                var attack = v.Board.UnitAt(1,target).GetComponent<UnitAttack>();
                Assert.True(attack.enabled);
                Assert.Positive(Snapshot(attack).Damage);
                Assert.AreEqual("NONE",Snapshot(attack).ActiveMutationType);
                var saved = BattleReconnectSnapshotBuilder.Capture(session,a,a.Executor)
                    .boardObjects.Single(unit => unit.alienSpecId == draw[i]);
                Assert.AreEqual(BattleMutationState.SEALED,saved.mutationState);
                Assert.AreEqual("TOXIC",saved.pendingMutationType);
                Assert.IsNull(saved.activeMutationType);
            }
        }

        [UnityTest] public IEnumerator MythicChoiceKeepsInjectedDnaInReconnectAndFirstBasicHit()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            var a = v.Authority;
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.SetPlayerConnectionState(2, "balance-lab-p2", default, false));
            Assert.True(a.TryBalanceShowroomSpawn(1, 0, 1, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 1, 1, "NONE"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 2, 0, "TOXIC", injector: true));
            yield return null;
            int gold = a.GetInGameGoldForPlayerSlot(1);
            a.RequestUseInjector(2, 0);
            Assert.False(a.IsBoardOccupied(1, 2));
            Assert.AreEqual("TOXIC", Snapshot(v.Board.UnitAt(1, 0).GetComponent<UnitAttack>()).ActiveMutationType);
            Assert.AreEqual(gold, a.GetInGameGoldForPlayerSlot(1));

            // Only the consumed source carries DNA. Both snapshots must preserve it on the target.
            BattleSessionSnapshot Capture(long species, string grade)
            {
                var state = BattleReconnectSnapshotBuilder.Capture(a.Executor.RuntimeSession, a, a.Executor);
                Assert.AreEqual(gold, state.players.Single(p => p.playerSlot == 1).inGameGold);
                var unit = state.boardObjects.Single();
                Assert.AreEqual(1, unit.ownerPlayerSlot);
                Assert.AreEqual(1, unit.gridX * 6 + unit.gridY);
                Assert.AreEqual(species, unit.alienSpecId);
                Assert.AreEqual(grade, unit.grade);
                Assert.AreEqual(BattleMutationState.ACTIVE, unit.mutationState);
                Assert.AreEqual("TOXIC", unit.activeMutationType);
                Assert.IsNull(unit.pendingMutationType);
                Assert.Zero(unit.mutationRerollCount);
                return state;
            }

            a.RequestMergeOrSwap(0, 1);
            var choice = Capture(1, "LEGEND").mythicChoices.Single();
            for (int i = 0; i < 3; i++) Assert.False(a.IsMythicCandidateLocked(1, i));
            Assert.AreEqual(1, choice.playerSlot);
            Assert.AreEqual(1, choice.targetBoardSlot);
            CollectionAssert.AreEqual(Enumerable.Range(0, 3).Select(i => a.GetMythicChoiceCandidate(1, i)), choice.candidateAlienIds);
            yield return null;
            long selected = choice.candidateAlienIds[1];
            a.RequestMythicChoice(1);
            var result = Capture(selected, "MYTHIC");
            Assert.IsEmpty(result.mythicChoices);
            var attack = v.Board.UnitAt(1, 1).GetComponent<UnitAttack>();
            var stats = Snapshot(attack);
            Assert.AreEqual("TOXIC", stats.ActiveMutationType);
            Assert.True(a.Executor.TryGetCanonicalMutationSpec("TOXIC", out var toxic));
            Assert.That(stats.Damage, Is.EqualTo(v.ExportSnapshot().board.Single().baseDamage * toxic.AttackMultiplier).Within(.001f));

            // Do not reapply stats. Observe just the first basic shot and isolate its poison from refreshes.
            var spawner = a.GetComponent<BattleProjectileSpawner>();
            ulong firstId = 0;
            long firstSpecies = 0;
            string firstDna = null;
            float firstPoison = 0;
            HitEvent? firstHit = null;
            void OnSpawn(BattleProjectileNetworkState shot)
            {
                if (shot.IsUnitSpecial || firstId != 0) return;
                firstId = shot.RuntimeProjectileId;
                firstSpecies = shot.AttackerAlienSpecId;
                firstDna = shot.ActiveMutationType.ToString();
                firstPoison = shot.DotDamagePerTick;
                shot.AuthoritativeHit += hit => firstHit ??= hit;
                attack.enabled = false;
            }

            spawner.DevelopmentProjectileSpawned += OnSpawn;
            try
            {
                v.Select(1, 1);
                v.Settings.stationary = true;
                v.Settings.monsterCount = 1;
                v.Settings.monsterHp = 100000;
                v.SpawnEnemies();
                end = Time.realtimeSinceStartupAsDouble + 10;
                while ((!firstHit.HasValue || v.Metrics.DotDamage <= 0) && Time.realtimeSinceStartupAsDouble < end)
                    yield return null;
                Assert.AreEqual(selected, firstSpecies, "첫 기본탄은 합성된 신화의 공격이어야 한다.");
                Assert.AreEqual("TOXIC", firstDna);
                Assert.That(firstPoison, Is.EqualTo(stats.Damage * toxic.DotDamageMultiplier).Within(.001f));
                Assert.True(firstHit.HasValue, "첫 기본탄의 권위 명중 누락");
                Assert.AreEqual(firstId, firstHit.Value.RuntimeProjectileId);
                Assert.AreEqual(result.boardObjects.Single().objectId, firstHit.Value.AttackerId);
                Assert.AreEqual("TOXIC", firstHit.Value.Payload.ActiveMutationType);
                Assert.That(v.Metrics.DotDamage, Is.GreaterThanOrEqualTo(firstPoison - .01f));
            }
            finally
            {
                spawner.DevelopmentProjectileSpawned -= OnSpawn;
                if (attack != null) attack.enabled = true;
            }
        }

        [UnityTest] public IEnumerator SeparateGrowthProfilesFreezeLevelsAndMythicOwnershipForBothBoards()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            var data = v.ExportSnapshot();
            var cache = (System.Collections.Generic.Dictionary<(int, int), BalanceLabPreview>)typeof(BattleBalanceShowroom)
                .GetField("_levelCatalogs", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(v);
            var rapid = new BalanceLabAlien { alienId = 23, grade = "NORMAL", level = 2,
                damage = 11, attackRate = 1.3065f, range = 3 };
            cache[(v.Settings.serverPort, 2)] = new BalanceLabPreview { contentHash = data.contentHash,
                balanceVersion = data.balanceVersion, aliens = new[] { rapid, new BalanceLabAlien { alienId = 29,
                    grade = "MYTHIC", level = 2, damage = 111, attackRate = 1, range = 4 } } };
            v.Settings.useGrowthProfiles = true;
            v.Settings.Growth(1).SetPreset(2, new long[] { 29 }, 0);
            v.Settings.Growth(2).SetPreset(2, new long[] { 29 }, 1);
            Assert.True(v.GrowthReady(out string error), error);
            var old = v.Authority;
            var reset = v.RebuildSession();
            end = Time.realtimeSinceStartupAsDouble + 20;
            while (!reset.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(reset.IsCompleted && v.Free, v.Status);
            Assert.That(v.Authority, Is.Not.SameAs(old));
            Assert.False(v.SessionChangesPending);
            v.Settings.Growth(1).SetOwned(29, true);
            Assert.True(v.SessionChangesPending);
            var a = v.Authority;
            Assert.True(a.TryBalanceShowroomSpawn(1, 0, 29, "TOXIC"));
            Assert.True(a.TryBalanceShowroomSpawn(2, 0, 29, "TOXIC"));
            var board = v.ExportSnapshot().board;
            Assert.That(board[0].level, Is.EqualTo(1));
            Assert.True(a.IsBoardMutationSealed(1, 0));
            Assert.That(board[1].level, Is.EqualTo(2));
            Assert.That(board[1].baseDamage, Is.EqualTo(111));
            Assert.False(a.IsBoardMutationSealed(2, 0));
            Assert.True(a.TryBalanceShowroomSpawn(1, 1, 0, "FROZEN", true));
            Assert.True(a.TryBalanceShowroomSpawn(2, 1, 0, "FROZEN", true));
            Assert.False(a.TryTrialInjector(1, 1, 0));
            Assert.True(a.IsBoardOccupied(1, 1));
            Assert.True(a.TryTrialInjector(2, 1, 0));
            Assert.That(a.GetBoardMutationType(2, 0), Is.EqualTo("FROZEN"));
            Assert.True(a.TryBalanceShowroomSpawn(1, 2, rapid.alienId, "NONE"));
            yield return null;
            var upgraded = v.ExportSnapshot().board.Single(row => row.alienId == rapid.alienId);
            Assert.AreEqual(2, upgraded.level);
            Assert.True(a.Executor.TryGetCanonicalUnitSkill(rapid.alienId, 0, out var basic));
            var shot = basic.ForProjectile(Snapshot(v.Board.UnitAt(1, 2).GetComponent<UnitAttack>()));
            Assert.That(shot.Damage, Is.EqualTo(8.8f).Within(.001f));
            Assert.That(shot.AttackRate, Is.EqualTo(rapid.attackRate).Within(.0001f));
            Assert.That(shot.Range, Is.EqualTo(rapid.range));
        }

        [UnityTest] public IEnumerator BoardPresetRequiresConfirmationAndRestoresBothBoardsInANewFreeSession()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Ready, v.Status);
            var old = v.Authority;
            Assert.True(old.TryBalanceShowroomSpawn(1, 0, 29, "TOXIC"));
            v.Select(1, 0); v.Settings.damage = 123; v.Settings.range = 77; v.ApplySelected(false);
            Assert.True(old.TryBalanceShowroomSpawn(2, 23, 0, "SWIFT", true));
            Assert.True(old.TryBalanceShowroomSpawn(2, 6, 22, "NONE"));
            string file = v.SaveBoardPreset();
            Assert.NotNull(file, v.Status);
            string path = Path.Combine(Application.persistentDataPath, "BalanceShowroom", "Boards", file);
            try
            {
                string good = File.ReadAllText(path);
                var data = ShowroomBoardPreset.Decode(good);
                v.ClearBoard(); yield return null;
                Assert.False(v.PrepareBoardPreset("../" + file));
                Assert.True(v.PrepareBoardPreset(file), v.Status);
                data.slots[0].player = 2; data.slots[0].slot = 6;
                File.WriteAllText(path, data.Encode());
                var rejected = v.RestoreBoardPreset();
                Assert.True(rejected.IsCompleted && !rejected.Result);
                Assert.That(v.Authority, Is.SameAs(old));
                data = ShowroomBoardPreset.Decode(good);
                data.slots[1].statsSource = ShowroomUnitTuning.Server;
                data.slots[1].level = 2;
                File.WriteAllText(path, data.Encode());
                Assert.False(v.PrepareBoardPreset(file));
                Assert.That(v.Authority, Is.SameAs(old));
                var cache = (System.Collections.Generic.Dictionary<(int, int), BalanceLabPreview>)typeof(BattleBalanceShowroom)
                    .GetField("_levelCatalogs", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(v);
                var stats = new BalanceLabAlien { alienId = 22, grade = "NORMAL", level = 2, damage = 11,
                    attackRate = data.slots[1].baseAttackRate, range = data.slots[1].baseRange };
                cache[(v.Settings.serverPort, 2)] = new BalanceLabPreview { contentHash = data.contentHash,
                    balanceVersion = data.balanceVersion, aliens = new[] { stats } };
                Assert.False(v.PrepareBoardPreset(file), "서버 수치가 다르면 거절");
                data.slots[1].baseDamage = stats.damage;
                File.WriteAllText(path, data.Encode());
                v.Settings.serverPort++;
                Assert.False(v.PrepareBoardPreset(file), "다른 포트의 캐시로 대체 금지");
                v.Settings.serverPort--;
                Assert.True(v.PrepareBoardPreset(file), v.Status);
                Assert.That(v.ExportSnapshot().board, Is.Empty);
                var restored = v.RestoreBoardPreset();
                end = Time.realtimeSinceStartupAsDouble + 20;
                while (!restored.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
                Assert.True(restored.IsCompleted && restored.Result, v.Status);
                Assert.True(v.Free); Assert.That(v.Authority, Is.Not.SameAs(old));
                var board = v.ExportSnapshot().board;
                Assert.That(board.Length, Is.EqualTo(3)); Assert.That(board[0].dna, Is.EqualTo("TOXIC"));
                Assert.True(board[0].manual); Assert.That(board[0].baseDamage, Is.EqualTo(123));
                Assert.That(board[1].statsSource, Is.EqualTo(ShowroomUnitTuning.Server));
                Assert.That(board[1].level, Is.EqualTo(2)); Assert.That(board[1].baseDamage, Is.EqualTo(11));
                Assert.That(Snapshot(v.Board.UnitAt(2, 6).GetComponent<UnitAttack>()).Damage, Is.EqualTo(11));
                Assert.That(board[2].slot, Is.EqualTo(23)); Assert.True(board[2].injector);
                Assert.That(board[2].dna, Is.EqualTo("SWIFT"));
                Assert.That(v.Metrics.Rows.Count, Is.EqualTo(2)); Assert.That(v.Metrics.Damage, Is.Zero);
            }
            finally { File.Delete(path); }
        }

        [UnityTest] public IEnumerator PlayerTwoAloneCanShootTheSharedBossAtTheUpperPortal()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            const float range = 4.5f;
            foreach (int slot in new[] { 0, 18 })
            {
                Assert.True(v.Authority.TryBalanceShowroomSpawn(2, slot, 22, "NONE"));
                v.Select(2, slot);
                v.Settings.damage = 12;
                v.Settings.range = range;
                v.Settings.attackRate = 2;
                v.ApplySelected(false);
            }
            Assert.True(v.ConfigureWaves(80, false));
            v.StartWaves();
            end = Time.realtimeSinceStartupAsDouble + 6;
            while (v.Metrics.Damage <= 0 && Time.realtimeSinceStartupAsDouble < end) yield return null;
            yield return null;
            var boss = Object.FindObjectsByType<BattleMonsterNetworkState>(FindObjectsSortMode.None)
                .Single(m => m.IsBoss && m.Runner == v.Authority.Runner);
            // The only attackers are beyond reach of the lower, authoritative transform.
            foreach (int slot in new[] { 0, 18 })
                Assert.Greater(Vector3.Distance(v.Board.UnitAt(2, slot).position, boss.transform.position), range);
            Assert.Greater(v.Metrics.Damage, 0, "P2 must be able to hit the upper boss with real projectiles.");
            Assert.Less(boss.CurrentHp, boss.MaxHp);
        }

        [UnityTest] public IEnumerator FreeWavePlansMatchPreviewAndResetBetweenSessions()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free,v.Status);
            var bundle = CanonicalBalanceLoader.Load(new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping()).Bundle;
            foreach (bool compact in new[] { false, true })
            {
                v.Settings.mapId = "SUN";
                var rebuild = v.RebuildSession();
                end = Time.realtimeSinceStartupAsDouble + 20;
                while (!rebuild.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
                Assert.That(rebuild.Status,Is.EqualTo(TaskStatus.RanToCompletion));
                Assert.True(v.Free,v.Status);
                Assert.AreEqual("NONE",v.ExportSnapshot().wavePlanVersion);
                Assert.True(v.ConfigureWaves(80,compact));
                v.StartWaves();
                Assert.True(v.CanonicalWavesStarted,v.Status);
                Assert.False(v.ConfigureWaves(1,!compact));
                end = Time.realtimeSinceStartupAsDouble + 8;
                while (v.AliveCount == 0 && Time.realtimeSinceStartupAsDouble < end) yield return null;
                v.ResetMeasurement();
                var snapshot = v.ExportSnapshot();
                Assert.AreEqual("SUN",snapshot.mapId);
                Assert.AreEqual(80,snapshot.startingWave);
                Assert.AreEqual(compact ? "SHORT_V1" : "CANONICAL",snapshot.wavePlanVersion);
                StringAssert.Contains(snapshot.wavePlanVersion,BattleBalanceShowroomMetrics.Csv(snapshot));
                Assert.AreEqual(1,snapshot.enemies.Length);
                Assert.True(ShowroomWavePlan.TryPreview(bundle,"SUN",80,compact,out var preview));
                Assert.That(snapshot.enemies[0].currentHp,Is.EqualTo(preview.TeamHp).Within(.1f));
                Assert.AreEqual(preview.BossSeconds,v.Authority.Executor.ActiveBossTimeLimitSeconds);
            }
            v.Settings.mapId = "NEPTUNE";
            var reset = v.RebuildSession();
            end = Time.realtimeSinceStartupAsDouble + 20;
            while (!reset.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.That(reset.Status,Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.True(v.Free,v.Status);
            v.StartWaves();
            Assert.AreEqual(1,v.ExportSnapshot().startingWave);
            Assert.AreEqual("CANONICAL",v.ExportSnapshot().wavePlanVersion);
        }

        [UnityTest] public IEnumerator RosterAndRegisteredArtSurviveManualPreviewRoundTrip()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.True(v.Free, v.Status);
            var field = typeof(BattleBalanceShowroom).GetField("_profiles", BindingFlags.NonPublic | BindingFlags.Instance);
            var original = field.GetValue(v);
            var profile = ScriptableObject.CreateInstance<UnitPresentationProfile>();
            try
            {
                profile.alienSpecId = 22;
                profile.registeredGrade = "NORMAL";
                profile.presentationKey = "showroom-preview-test";
                profile.fallbackCatalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                profile.body = profile.fallbackCatalog.Unit(BattleUnitVisual.Diad);
                profile.useCustomBody = true;
                field.SetValue(v, new UnitPresentationRegistry(new[] { profile }));
                int[] ids = { 22, 23, 29, 40 };
                v.Settings.spawnPlayer = 1;
                for (int slot = 0; slot < ids.Length; slot++)
                {
                    v.Settings.spawnId = ids[slot];
                    v.Select(1, slot);
                    Assert.True(v.SpawnUnit(), v.Status);
                }
                // The Diad enum value is also the default of a front-only view.
                foreach (int preview in new[] { -1, (int)BattleUnitVisual.Diad, -1 })
                {
                    v.Settings.previewVisual = preview;
                    for (int frame = 0; frame < 12; frame++) yield return null;
                    for (int slot = 0; slot < ids.Length; slot++)
                    {
                        var unit = v.Board.UnitAt(1, slot);
                        var view = unit.GetComponents<BattleUnitArtView>().Single();
                        Assert.True(view.IsArtworkActive);
                        Assert.AreEqual(ids[slot], view.BoundSpecId);
                        Assert.AreSame(slot == 0 ? profile : null, view.Profile);
                        Assert.AreEqual(slot != 0 && preview < 0 && BattleRosterArt.UsesRoster(ids[slot]), view.IsRoster);
                        Assert.AreEqual(ids[slot], v.Authority.GetBoardAlienId(1, slot));
                        var picture = unit.transform.Find("Battle unit artwork/Unit");
                        float expectedAngle = slot == 0 || preview >= 0 ? 0f : 25f;
                        Assert.That(Quaternion.Angle(picture.rotation, Camera.main.transform.rotation),
                            Is.EqualTo(expectedAngle).Within(.1f), $"slot {slot}, preview {preview}");
                    }
                }
            }
            finally
            {
                field.SetValue(v, original);
                Object.Destroy(profile);
            }
        }

        [UnityTest] public IEnumerator ActualBoardMutationMergeMetricsAndTerminalKidnapStayConsistent()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>(); Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Ready, v.Status); var a = v.Authority;
            Assert.That(v.Board.TileAt(1, 0), Is.Not.Null); Assert.That(v.Board.TileAt(2, 23), Is.Not.Null);
            var errors = (System.Collections.Generic.Dictionary<string, string>)typeof(BattleBalanceShowroom)
                .GetField("_inputErrors", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(v);
            errors["id"] = "객체 ID 오류";
            Assert.False(v.SpawnUnit(), "잘못된 ID 입력 시 이전 ID 소환 금지");
            Assert.That(v.Status, Does.Contain("객체 ID"));
            v.StartWaves(); Assert.False(v.CanonicalWavesStarted);
            v.SpawnEnemies(); Assert.That(v.AliveCount, Is.Zero);
            var rejected = v.RebuildSession(); Assert.That(rejected.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(v.Authority, Is.SameAs(a));
            errors.Clear();
            var previousSettings = v.Settings.Copy();
            v.Settings.realRules = true;
            Assert.True(v.SessionChangesPending); Assert.True(v.Free);
            v.Settings.realRules = false;
            v.Settings.mapId = "MARS";
            Assert.True(v.SessionChangesPending); Assert.That(v.ExportSnapshot().mapId, Is.EqualTo(previousSettings.mapId));
            v.Settings.mapId = previousSettings.mapId;
            Assert.False(v.SessionChangesPending);
            v.Settings.monsterCount = 1;
            v.Settings.stationary = true;
            foreach (string id in new[] { "NORMAL_MONSTER", "ELITE_MONSTER", "WAVE_BOSS" })
            {
                v.Settings.monsterId = id; v.SpawnEnemies();
                yield return null; yield return null;
                var snapshot = v.ExportSnapshot();
                Assert.That(snapshot.alive, Is.EqualTo(1));
                Assert.That(snapshot.enemies.Single().monsterId, Is.EqualTo(id));
                var state = Object.FindObjectsByType<BattleMonsterNetworkState>(FindObjectsSortMode.None)
                    .Single(s => s.Object != null && s.Object.IsValid && s.Runner == a.Runner && s.RuntimeMonsterId == snapshot.enemies[0].runtimeId);
                bool boss = id == "WAVE_BOSS";
                Assert.That((bool)state.IsBoss, Is.EqualTo(boss));
                Assert.That(state.LanePolicy, Is.EqualTo(boss ? BattleMonsterLanePolicy.BOSS_SHARED : BattleMonsterLanePolicy.EACH_FIELD));
                var view = state.GetComponent<BattleMonsterArtView>();
                Assert.That(view != null && view.BodyRenderer != null && view.BodyRenderer.enabled, Is.True, id);
                Assert.That(view.BodyRenderer.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
                Assert.That(Quaternion.Angle(view.BodyRenderer.transform.rotation, Camera.main.transform.rotation), Is.LessThan(0.1f));
                Assert.False(state.GetComponent<Renderer>().enabled, "기본 모델이 그림과 중복되면 안 됨");
                v.ClearEnemies();
                Assert.That(v.AliveCount, Is.Zero); Assert.IsEmpty(v.ExportSnapshot().enemies);
                yield return null;
            }
            v.Settings.monsterId = previousSettings.monsterId;
            v.Settings.monsterCount = previousSettings.monsterCount;
            v.Settings.stationary = previousSettings.stationary;
            v.Settings.previewVisual = (int)BattleUnitVisual.Diad;
            v.Settings.spawnId = 29; v.Select(1, 0);
            Assert.True(v.SpawnUnit()); yield return null;
            var logical = v.Board.UnitAt(1, 0);
            Vector3 beforePosition = logical.position;
            var beforeStats = Snapshot(logical.GetComponent<UnitAttack>());
            yield return null; yield return null;
            var picture = logical.Find("Battle unit artwork/Unit");
            Assert.NotNull(picture);
            Assert.That(Quaternion.Angle(picture.rotation, Camera.main.transform.rotation), Is.LessThan(0.1f));
            var bounds = picture.GetComponent<Renderer>().bounds;
            Assert.That(bounds.size.z, Is.InRange(.1f, 1.03f));
            Assert.That(bounds.size.x, Is.InRange(.1f, 1.03f));
            Assert.That(bounds.center.z, Is.EqualTo(logical.position.z).Within(.01f));
            Assert.That(logical.position, Is.EqualTo(beforePosition));
            Assert.That(Snapshot(logical.GetComponent<UnitAttack>()).Damage, Is.EqualTo(beforeStats.Damage));
            var initial = v.ExportSnapshot();
            Assert.That(initial.board.Single().statsSource, Is.EqualTo(ShowroomUnitTuning.Local));
            Assert.That(initial.board.Single().level, Is.EqualTo(1));
            Assert.That(initial.board.Single().baseDamage, Is.EqualTo(beforeStats.Damage));
            Assert.That(initial.units.Single().shots, Is.Zero);
            v.ToggleMeasurement();
            float paused = v.ExportSnapshot().units.Single().activeSeconds;
            yield return null;
            Assert.That(v.ExportSnapshot().units.Single().activeSeconds, Is.EqualTo(paused));
            v.ToggleMeasurement();
            var badge = v.Board.Interaction.GetComponentsInChildren<BattleHudGraphic>(true).Single(x => x.name == "Grade badge");
            Assert.False(badge.enabled);
            Assert.True(v.RemoveSelected());
            Assert.False(a.IsBoardOccupied(1, 0));
            float removed = v.ExportSnapshot().units.Single().activeSeconds;
            v.Settings.previewVisual = previousSettings.previewVisual;
            yield return null;
            Assert.That(v.ExportSnapshot().units.Single().activeSeconds, Is.EqualTo(removed));
            v.ResetMeasurement();
            Assert.IsEmpty(v.ExportSnapshot().units);
            foreach (long id in new long[] { 1, 8, 15, 22, 29 })
            {
                v.ClearBoard(); yield return null;
                v.Settings.spawnId = id; v.Settings.dna = "NONE"; v.Select(1, 0); Assert.True(v.SpawnUnit());
                yield return null;
                var attack = v.Board.UnitAt(1, 0).GetComponent<UnitAttack>(); var unmutated = Snapshot(attack);
                Assert.True(a.Executor.TryGetCanonicalMutationSpec("SWIFT", out var swift));
                v.Settings.dna = "SWIFT"; v.Select(1, 1); Assert.True(v.SpawnUnit(true));
                int gold = a.GetInGameGoldForPlayerSlot(1); a.RequestUseInjector(1, 0); yield return null;
                Assert.That(a.GetBoardMutationState(1, 0), Is.EqualTo((byte)BattleMutationState.ACTIVE), "grade ID=" + id);
                Assert.That(a.GetBoardMutationType(1, 0), Is.EqualTo("SWIFT")); Assert.That(a.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold));
                Assert.False(a.IsBoardOccupied(1, 1));
                var first = Snapshot(attack);
                Assert.That(first.AttackRate, Is.EqualTo(unmutated.AttackRate * swift.AttackSpeedMultiplier).Within(.0001f));
                Assert.That(first.Damage, Is.EqualTo(unmutated.Damage * swift.AttackMultiplier).Within(.0001f));
                Assert.That(first.ActiveMutationType, Is.EqualTo("SWIFT"));
                v.Board.RefreshBalanceShowroomStats(); v.Board.RefreshBalanceShowroomStats();
                Assert.That(Snapshot(attack).AttackRate, Is.EqualTo(first.AttackRate));
                v.Settings.dna = "TOXIC"; v.Select(1, 1); Assert.True(v.SpawnUnit(true)); a.RequestUseInjector(1, 0); yield return null;
                Assert.That(a.GetBoardMutationType(1, 0), Is.EqualTo("TOXIC"));
            }
            foreach (long id in new long[] { 1, 8, 15, 22 })
            {
                v.ClearBoard(); yield return null;
                v.Settings.spawnId = id; v.Settings.dna = "SWIFT"; v.Select(1, 0); Assert.True(v.SpawnUnit());
                float baseDamage = v.ExportSnapshot().board.Single().baseDamage;
                v.Settings.damage = 98765; v.Settings.accountLevel = 8; v.ApplySelected(false);
                v.Settings.dna = "NONE"; v.Select(1, 1); Assert.True(v.SpawnUnit());
                var pair = v.ExportSnapshot().board;
                Assert.True(pair[0].manual); Assert.That(pair[0].baseDamage, Is.EqualTo(98765));
                Assert.False(pair[1].manual); Assert.That(pair[1].baseDamage, Is.EqualTo(baseDamage));
                Assert.That(pair[1].level, Is.EqualTo(1)); Assert.That(v.Settings.accountLevel, Is.EqualTo(8));
                v.Settings.accountLevel = 1;
                int gold = a.GetInGameGoldForPlayerSlot(1); a.RequestMergeOrSwap(0, 1);
                Assert.True(BattleWaveStateAuthority.TryBalanceShowroomGrade(id, out byte grade));
                if (grade == 3)
                {
                    Assert.True(a.IsMythicChoiceActive(1));
                    var generation = v.ExportSnapshot().board.Select(row => row.generation).ToArray();
                    var activity = v.ExportSnapshot().units.ToDictionary(row => row.generation, row => row.activeSeconds);
                    yield return null;
                    foreach (var row in v.ExportSnapshot().units)
                        Assert.That(row.activeSeconds, Is.EqualTo(activity[row.generation]), "신화 선택 대기는 공격 시간에서 제외");
                    var metrics = v.Metrics;
                    Assert.False(v.RemoveSelected());
                    v.ClearBoard();
                    Assert.That(v.Metrics, Is.SameAs(metrics));
                    Assert.That(v.ExportSnapshot().board.Select(row => row.generation), Is.EqualTo(generation));
                    Assert.True(a.IsMythicChoiceActive(1));
                    a.RequestMythicChoice(0);
                }
                yield return null;
                var merged = v.ExportSnapshot().board.Single();
                Assert.That(merged.statsSource, Is.EqualTo(ShowroomUnitTuning.Local)); Assert.False(merged.manual);
                Assert.That(merged.level, Is.EqualTo(1)); Assert.That(merged.baseDamage, Is.Not.EqualTo(98765));
                Assert.False(pair.Any(parent => parent.generation == merged.generation));
                Assert.That(a.GetBoardMutationState(1, 1), Is.EqualTo((byte)BattleMutationState.ACTIVE));
                Assert.That(a.GetBoardMutationType(1, 1), Is.EqualTo("SWIFT")); Assert.That(a.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold));
                Assert.False(a.IsBoardOccupied(1, 0));
            }
            v.ClearBoard(); yield return null; v.Settings.spawnId = 1; v.Settings.dna = "NONE"; v.Select(1, 0); Assert.True(v.SpawnUnit());
            v.Settings.damage = 100; v.Settings.attackRate = 5; v.Settings.range = 100; v.ApplySelected(false);
            long moved = v.ExportSnapshot().board.Single().generation;
            a.RequestMove(0, 4); yield return null;
            Assert.That(v.ExportSnapshot().board.Single().baseRange, Is.EqualTo(100));
            Assert.That(v.ExportSnapshot().units.Single().generation, Is.EqualTo(moved));
            v.Settings.stationary = true; v.Settings.monsterCount = 1; v.Settings.monsterHp = 100; v.SpawnEnemies();
            deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (v.Metrics.Kills == 0 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(v.Metrics.Damage, Is.EqualTo(100).Within(.001f)); Assert.That(v.Metrics.Kills, Is.EqualTo(1));
            Assert.That(v.AliveCount, Is.Zero, "사망 연출 중인 적을 생존으로 세면 안 됨");
            Assert.IsEmpty(v.ExportSnapshot().enemies);
            Assert.That(v.Metrics.Rows.Sum(r => r.damage), Is.EqualTo(v.Metrics.Damage));
            v.ClearEnemies(); v.ClearBoard(); yield return null;
            foreach (bool daily in new[] { false, true })
            {
                typeof(BattleWaveStateAuthority).GetField("_isDailyBattleSession", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(a, daily);
                foreach (var state in new[] { MatchState.CLEARED, MatchState.FAILED })
                {
                    typeof(BattleWaveStateAuthority).GetProperty("MatchStateValue").SetValue(a, (int)state);
                    int gold = a.GetInGameGoldForPlayerSlot(1), count = a.GetKidnapCount(1); a.RequestKidnap();
                    Assert.That(a.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold)); Assert.That(a.GetKidnapCount(1), Is.EqualTo(count));
                    Assert.That(Enumerable.Range(0, 24).Any(s => a.IsBoardOccupied(1, s)), Is.False);
                }
            }
            typeof(BattleWaveStateAuthority).GetField("_isDailyBattleSession", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(a, false);
            typeof(BattleWaveStateAuthority).GetProperty("MatchStateValue").SetValue(a, (int)MatchState.RUNNING);
            Assert.False(a.IsWaveRunning); int before = a.GetKidnapCount(1); a.RequestKidnap();
            Assert.That(a.GetKidnapCount(1), Is.EqualTo(before + 1), "Wave 사이 RUNNING 납치는 허용");
            v.ClearBoard(); yield return null;
            for (int p = 1; p <= 2; p++)
            {
                v.Settings.spawnPlayer = p; v.Settings.spawnId = 29; v.Settings.dna = "NONE"; v.Select(p, 0); Assert.True(v.SpawnUnit());
                v.Settings.damage = 1000000; v.Settings.attackRate = 50; v.Settings.range = 100; v.ApplySelected(false);
            }
            v.Settings.stationary = true; v.Settings.monsterCount = 1; v.Settings.monsterHp = 10000000; v.SpawnEnemies(); yield return null;
            Assert.That(v.ExportSnapshot().enemies.Length, Is.GreaterThan(0));
            v.StartWaves(); Assert.True(v.CanonicalWavesStarted); Assert.True(v.Free);
            Assert.That(v.ExportSnapshot().board.Length, Is.EqualTo(2));
            v.SpawnEnemies(); // Must not mix the configured free target into a canonical wave.
            yield return null;
            Assert.That(v.ExportSnapshot().enemies.All(x => x.runtimeId < 1000000000), Is.True);
            Time.timeScale = 10;
            deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (a.CurrentWave < 2 && a.MatchState == MatchState.RUNNING && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Time.timeScale = 1;
            Assert.That(a.CurrentWave, Is.GreaterThanOrEqualTo(2), "실제 canonical Wave 연속 실행");
            typeof(BattleWaveStateAuthority).GetProperty("MatchStateValue").SetValue(a, (int)MatchState.CLEARED);
            yield return null; yield return null;
            var final = v.Metrics;
            float frozen = v.Elapsed, damage = final.Damage;
            v.ToggleMeasurement(); v.ResetMeasurement(); v.ClearBoard();
            yield return null; yield return null;
            Assert.That(v.Metrics, Is.SameAs(final));
            Assert.That(v.Elapsed, Is.EqualTo(frozen));
            Assert.That(v.Metrics.Damage, Is.EqualTo(damage));
            Assert.That(v.ExportSnapshot().board.Length, Is.EqualTo(2));
        }
        [UnityTearDown] public IEnumerator Stop()
        {
            Time.timeScale = 1;
            if (Application.isPlaying)
            {
                var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
                if (v != null)
                {
                    var task = (Task)typeof(BattleBalanceShowroom).GetMethod("StopSession", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(v, null);
                    double end = Time.realtimeSinceStartupAsDouble + 10; while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < end) yield return null;
                }
                yield return new ExitPlayMode();
            }
            if (SessionState.GetBool(Owns, false))
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Previous, ""));
                SessionState.SetBool(Owns, false);
            }
        }
    }
}
