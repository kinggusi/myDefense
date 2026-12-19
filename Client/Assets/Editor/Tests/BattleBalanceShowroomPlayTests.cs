using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MyDefense.Battle;
using MyDefense.Battle.Balance.Canonical;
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

        [UnityTest] public IEnumerator EntryOwnershipGuardsLegendaryMaterialsAndRerollCosts()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.True(v.Ready, v.Status);
            var a = v.Authority;
            Assert.True(a.SetPlayerConnectionState(1, "balance-lab-p1", a.Runner.LocalPlayer, true));
            Assert.True(a.SetPlayerConnectionState(2, "balance-lab-p2", default, false));
            var session = a.Executor.RuntimeSession;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            // Disable the isolated showroom's full-pool override to exercise the real authority.
            void ResetPools() => typeof(BattleWaveStateAuthority).GetMethod("ResetMythicPools", flags).Invoke(a, null);
            bool Bind(BattleSessionContext entry, int slot, string player, params long[] ids) =>
                (bool)typeof(BattleWaveStateAuthority).GetMethod("BindMythicUnlocks", flags).Invoke(a, new object[] { entry, slot, player, ids });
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
            Assert.True(Bind(session, 1, "balance-lab-p1", 29, 30, 47, 48));
            AssertRejected();
            ResetPools();
            Assert.True(Bind(session, 1, "balance-lab-p1", 29, 30, 31, 32, 33));
            a.RequestMergeOrSwap(0, 1);
            Assert.True(a.IsMythicChoiceActive(1));
            Assert.False(a.HasMythicRerollPool(1));
            long[] Choices() => Enumerable.Range(0, 3).Select(i => a.GetMythicChoiceCandidate(1, i)).ToArray();
            var initial = Choices();
            Assert.That(initial.Distinct().Count(), Is.EqualTo(3));
            Assert.True(initial.All(id => id >= 29 && id <= 33));
            var replacement = new BattleSessionContext("replacement", session.CanonicalBalanceVersion, session.CanonicalContentHash,
                session.BattleContentVersion, session.BattleContentHash, 0, session.MapId);
            Assert.False(a.InitializeSession(replacement, new BattlePlayerIdentityMap("balance-lab-p1", "balance-lab-p2")));
            Assert.That(a.Executor.RuntimeSession, Is.SameAs(session));
            Assert.True(a.IsMythicChoiceActive(1));
            Assert.That(Choices(), Is.EqualTo(initial));
            a.RequestMythicReroll();
            Assert.That(Choices(), Is.EqualTo(initial));
            Assert.That(a.GetMythicFreeRerolls(1), Is.Zero);
            Assert.That(a.GetMythicPaidRerolls(1), Is.Zero);
            Assert.That(a.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold));
            a.RequestMythicChoice(0);
            Assert.That(a.GetBoardAlienId(1, 1), Is.EqualTo(initial[0]));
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
