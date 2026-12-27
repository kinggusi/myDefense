using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Fusion;
using MyDefense.Battle;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using MyDefense.Battle.Showroom;
using MyDefenseGame.Editor.FeatureTesting;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;
using MatchState = MyDefense.Shared.Contracts.MatchState;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleShowroomTests
    {
        [TestCase(BattleShowroomScenes.CharacterId, BattleShowroomScenes.Character, typeof(BattleShowroomCharacter))]
        [TestCase(BattleShowroomScenes.CombatId, BattleShowroomScenes.Combat, typeof(BattleShowroomCombat))]
        [TestCase(BattleShowroomScenes.ContentId, BattleShowroomScenes.Content, typeof(BattleShowroomContent))]
        public void EachShowroomHasItsOwnHubSceneAndRemainsOutsideProductionSettings(
            string taskId, string path, Type controllerType)
        {
            FeatureTestCase entry = FeatureTestCatalog.CreateDefault().Cases.Single(item => item.TaskId == taskId);
            Assert.That(entry.ScenePath, Is.EqualTo(path));
            Assert.That(BattleShowroomScenes.IsShowroomScene(path), Is.True);
            Assert.That(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path), Is.False);
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), Is.Not.Null);

            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var components = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                Assert.That(components, Has.None.Null, "Showroom scenes must not contain missing scripts.");
                Assert.That(components.Count(component => component.GetType() == controllerType), Is.EqualTo(1));
                Assert.That(components.OfType<BattleShowroomWindow>().Count(), Is.EqualTo(1));
                Assert.That(components.OfType<BattleAutoSessionStarter>(), Is.Empty);
                Assert.That(components.OfType<BattleSceneSessionAdapter>(), Is.Empty);
                Assert.That(components.OfType<MyDefense.Battle.Presentation.FusionKidnapBoardView>(), Is.Empty);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void CombatTemplateHasOneRealAuthorityExecutorAndProjectilePipeline()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattleShowroomScenes.Combat);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                var executor = roots.SelectMany(root => root.GetComponentsInChildren<BattleWaveExecutor>(true)).Single();
                var path = roots.SelectMany(root => root.GetComponentsInChildren<WaypointGroup>(true)).ToArray();
                Assert.That(executor.gameObject.activeSelf, Is.False);
                Assert.That(executor.GetComponent<NetworkObject>(), Is.Not.Null);
                Assert.That(executor.GetComponent<BattleWaveStateAuthority>(), Is.Not.Null);
                Assert.That(executor.GetComponent<BattleProjectileSpawner>().ProjectilePrefab, Is.Not.Null);
                var serialized = new SerializedObject(executor);
                Assert.That(serialized.FindProperty("_autoStartOnPlay").boolValue, Is.False);
                var spawn = (Transform)serialized.FindProperty("_spawnPoint").objectReferenceValue;
                Assert.That(spawn, Is.Not.Null);
                Assert.That(spawn.gameObject.scene, Is.EqualTo(scene));
                Assert.That(path.Select(item => item.Lane), Is.EquivalentTo(Enum.GetValues(typeof(LaneType))));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void SceneScopedPreferencesReloadAndResetIndependently()
        {
            string character = "CharacterTest-" + Guid.NewGuid().ToString("N");
            string other = "ContentTest-" + Guid.NewGuid().ToString("N");
            try
            {
                var original = new BattleShowroomCharacter.Settings();
                var chosen = new BattleShowroomCharacter.Settings { alienId = "33", rotation = 20f, battleAngle = true };
                BattleShowroomPreferences.Save(character, chosen);
                var restored = BattleShowroomPreferences.Load<BattleShowroomCharacter.Settings>(character);
                Assert.That(restored.alienId, Is.EqualTo(chosen.alienId));
                Assert.That(restored.rotation, Is.EqualTo(chosen.rotation));
                Assert.That(restored.battleAngle, Is.True);
                BattleShowroomPreferences.Save(other, new BattleShowroomContent.Settings { stage = 5 });
                BattleShowroomPreferences.Clear(character);
                Assert.That(BattleShowroomPreferences.Load<BattleShowroomCharacter.Settings>(character).alienId,
                    Is.EqualTo(original.alienId));
                Assert.That(BattleShowroomPreferences.Load<BattleShowroomContent.Settings>(other).stage, Is.EqualTo(5));
            }
            finally
            {
                BattleShowroomPreferences.Clear(character);
                BattleShowroomPreferences.Clear(other);
            }
        }
    }

    public sealed partial class BattleShowroomCombatPlaySmokeTests
    {
        private const string TestOwnsPlayEntry = "BattleShowroomCombatPlaySmokeTests.OwnsPlayEntry";
        private const string PreviousPlayEntry = "BattleShowroomCombatPlaySmokeTests.PreviousPlayEntry";
        private const string PreviousPreference = "BattleShowroomCombatPlaySmokeTests.PreviousPreference";
        private const string HadPreviousPreference = "BattleShowroomCombatPlaySmokeTests.HadPreviousPreference";
        private const string CombatPreference = "MyDefense.BattleShowroom.v1.Combat";

        [UnitySetUp]
        public IEnumerator StartInIsolatedCombatScene()
        {
            if (Application.isPlaying)
            {
                Assert.That(SessionState.GetBool(TestOwnsPlayEntry, false), Is.True);
                yield break;
            }
            Assert.That(SessionState.GetBool(TestOwnsPlayEntry, false), Is.False,
                "A prior smoke run has an unrestored editor Play start setting.");
            if (!Application.isBatchMode)
            {
                for (int index = 0; index < SceneManager.sceneCount; index++)
                    Assert.That(SceneManager.GetSceneAt(index).isDirty, Is.False, "Save the open Scene before running this Play smoke.");
            }

            string method = TestContext.CurrentContext.Test.MethodName;
            bool selectWave = method == nameof(LateWaveEliteCrowdMovesTakesHitsAndReleasesAllBodies)
                || method == nameof(FirstSpawnPresentationExposesTheConfiguredMaximumHealth)
                || method == nameof(FinalBossMovesTakesHitsAndReleasesItsBody)
                || method == nameof(DailyTerminalRejectsBoardCommands)
                || method == nameof(DailyTerminalKeepsPendingMythicChoice);
            var startScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                selectWave ? BattleShowroomScenes.Content : BattleShowroomScenes.Combat);
            Assert.That(startScene, Is.Not.Null);
            SessionState.SetString(PreviousPlayEntry, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(HadPreviousPreference, PlayerPrefs.HasKey(CombatPreference));
            SessionState.SetString(PreviousPreference, PlayerPrefs.GetString(CombatPreference));
            SessionState.SetBool(TestOwnsPlayEntry, true);
            var settings = new BattleShowroomCombat.Settings();
            if (TestContext.CurrentContext.Test.MethodName == nameof(LocalBoardPracticeRequiresAcceptedKidnapMoveAndMerge))
                settings.preset = BattleShowroomCombat.BoardPracticePreset;
            BattleShowroomPreferences.Save("Combat", settings);
            EditorSceneManager.playModeStartScene = startScene;
            yield return new EnterPlayMode();
        }

        [UnityTest]
        public IEnumerator LateWaveEliteCrowdMovesTakesHitsAndReleasesAllBodies()
        {
            // Both fields finish spawning in real time before the first hit.
            return VerifyMonsterWave(79, regular: 78, elite: 42, bosses: 0);
        }

        [UnityTest]
        public IEnumerator FinalBossMovesTakesHitsAndReleasesItsBody()
        {
            return VerifyMonsterWave(80, regular: 0, elite: 0, bosses: 1);
        }

        private static IEnumerator VerifyMonsterWave(int wave, int regular, int elite, int bosses)
        {
            new BattleShowroomLaunch("NEPTUNE", wave).OpenCombat();
            yield return null;
            var combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(combat.IsReady, Is.True, "The selected Wave requires a fresh offline session.");
            var authority = UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            var runner = authority.Runner;
            Assert.That(runner.GameMode, Is.EqualTo(GameMode.Single));
            Assert.That(authority.HasStateAuthority, Is.True);
            var lifecycle = authority.GetComponent<BattleRunnerLifecycle>();
            Assert.That(lifecycle.PlayerRoster.TryGet(runner.LocalPlayer, out BattlePlayerIdentity owner), Is.True);
            Assert.That(owner.PlayerSlot, Is.EqualTo(1));
            Assert.That(authority.Player1UserId.ToString(), Is.EqualTo(owner.UserId));
            Assert.That(authority.Player1Ref, Is.EqualTo(runner.LocalPlayer));
            Assert.That(authority.Player2UserId.ToString(), Is.Empty);
            var executor = authority.Executor;
            Assert.That(executor.SpawnAuditRecords, Is.Empty);
            int previousFrames = BattlePresentationFrameCache.Count;
            var presentation = authority.gameObject.AddComponent<BattleMonsterPresentationCoordinator>();
            presentation.Initialize(lifecycle, null);

            int expected = regular + elite + bosses;
            executor.StartNextWave();
            Assert.That(executor.CurrentRound, Is.EqualTo(wave));
            deadline = Time.realtimeSinceStartupAsDouble + 100;
            while (executor.SpawnAuditRecords.Count < expected && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(executor.SpawnAuditRecords.Count, Is.EqualTo(expected), "Canonical spawns must complete without an attack.");
            yield return null;
            var monsters = UnityEngine.Object.FindObjectsByType<BattleMonsterNetworkState>(FindObjectsSortMode.None)
                .Where(m => m.Object != null && m.Object.IsValid && m.Runner == runner).ToArray();
            Assert.That(monsters.Length, Is.EqualTo(expected));
            Assert.That(monsters.Count(m => m.MonsterId.ToString() == "NORMAL_MONSTER"), Is.EqualTo(regular));
            Assert.That(monsters.Count(m => m.MonsterId.ToString() == "ELITE_MONSTER"), Is.EqualTo(elite));
            Assert.That(monsters.Count(m => m.IsBoss && m.MonsterId.ToString() == "WAVE_BOSS"), Is.EqualTo(bosses));
            Assert.That(monsters.Select(m => m.RuntimeMonsterId), Is.EquivalentTo(executor.SpawnAuditRecords.Select(a => a.RuntimeMonsterId)));
            Assert.That(executor.Player1AliveMonsterCount, Is.EqualTo((regular + elite) / 2));
            Assert.That(executor.Player2AliveMonsterCount, Is.EqualTo((regular + elite) / 2));

            NetworkId[] ids = monsters.Select(m => m.Object.Id).ToArray();
            var positions = monsters.Select(m => m.transform.position).ToArray();
            var bodies = monsters.Select(m => m.GetComponent<BattleMonsterArtView>()).ToArray();
            Assert.That(bodies.All(v => v != null && v.BodyRenderer != null), Is.True);
            BattleMonsterArtView upper = null;
            if (bosses > 0)
            {
                var boss = monsters.Single();
                var path = PathManager.Instance.GetPath(LaneType.Player1Lane);
                var remote = PathManager.Instance.GetPath(LaneType.Player2Lane);
                Assert.That(Vector3.Distance(boss.transform.position, path[0].position), Is.LessThan(1f));
                var views = boss.GetComponentsInChildren<BattleMonsterArtView>();
                Assert.AreEqual(2, views.Length);
                upper = views.Single(body => body != bodies[0]);
                Assert.AreEqual(1, boss.GetComponentsInChildren<BattleMonsterNetworkState>().Length);
                Assert.AreEqual(1, boss.GetComponentsInChildren<MonsterStat>().Length);
                var aim = typeof(BattleMonsterNetworkState).GetMethod("AttackRoot",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var remotePosition = (Vector3)aim.Invoke(boss, new object[] { (2L << 32) | 1 });
                Assert.Less(Vector3.Distance(remotePosition, remote[0].position), 1f);
                Assert.Greater(Vector3.Distance(remotePosition, boss.transform.position), 5f);
                Assert.Greater(upper.BodyRenderer.transform.position.z, bodies[0].BodyRenderer.transform.position.z);
            }
            int frames = 0;
            double start = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - start < 1)
            {
                frames++;
                yield return null;
            }
            Assert.That(monsters.Where((m, i) => Vector3.Distance(m.transform.position, positions[i]) > .01f).Count(), Is.EqualTo(expected));
            TestContext.WriteLine($"W{wave:D3} | {expected} moving painted Fusion objects | {frames} Editor frames in {Time.realtimeSinceStartupAsDouble - start:F2}s");

            // Inject deterministic damage at the real Battle hit boundary. Target search and flight have separate smoke tests.
            for (int i = 0; i < monsters.Length; i++)
            {
                var m = monsters[i];
                var stat = m.GetComponent<MonsterStat>();
                float before = m.CurrentHp;
                var hit = new MyDefense.Shared.Contracts.DamagePayload
                {
                    BattleSessionId = executor.RuntimeSession.BattleSessionId,
                    TargetRuntimeId = m.RuntimeMonsterId,
                    AttackerId = (1L << 32) | 1,
                    Amount = 1
                };
                stat.ApplyDamage(hit);
                Assert.That(m.CurrentHp, Is.EqualTo(before - 1).Within(.01f));
                Assert.That(bodies[i].HitFlashCount, Is.EqualTo(1));
                if (bosses > 0) Assert.AreEqual(1,upper.HitFlashCount);
                hit.Amount = m.CurrentHp;
                stat.ApplyDamage(hit);
            }
            Assert.That(authority.KillAuditRecords.Select(k => k.RuntimeMonsterId),
                Is.EquivalentTo(executor.SpawnAuditRecords.Select(s => s.RuntimeMonsterId)));
            Assert.That(authority.KillAuditRecords.All(k => k.KillerPlayerId == owner.UserId), Is.True);
            deadline = Time.realtimeSinceStartupAsDouble + 8;
            while (monsters.Any(m => m != null) && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(executor.SpawnedMonsterCount, Is.Zero);
            Assert.That(executor.IsBossActive, Is.False);
            Assert.That(ids.Any(id => runner.TryFindObject(id, out NetworkObject obj) && obj != null), Is.False,
                "Dead monsters must leave the Fusion registry.");
            Assert.That(bodies.All(v => v == null), Is.True, "Painted bodies must disappear with their owners.");
            Assert.True(upper == null);
            presentation.Suspend();
            Assert.That(BattlePresentationFrameCache.Count, Is.EqualTo(previousFrames), "Artwork leases must return to the pre-session baseline.");
            TestContext.WriteLine($"W{wave:D3} verified | spawned={expected} kills={authority.KillAuditRecords.Count} remaining={executor.SpawnedMonsterCount}");
        }

        [UnityTest]
        public IEnumerator ActualCombatSceneStartsSingleAndKidnapUpdatesRealAuthority()
        {
            yield return VerifyKidnapAcrossTerminalTransition(MyDefense.Shared.Contracts.MatchState.CLEARED);
        }

        [UnityTest]
        public IEnumerator FailedMatchRejectsKidnapWithoutSpendingOrChangingTheBoard()
        {
            yield return VerifyKidnapAcrossTerminalTransition(MyDefense.Shared.Contracts.MatchState.FAILED);
        }

        private static IEnumerator VerifyKidnapAcrossTerminalTransition(MyDefense.Shared.Contracts.MatchState terminal)
        {
            BattleShowroomCombat combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(combat.IsReady, Is.True, "Offline Battle Showroom startup timed out.");
            var authority = UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(authority, Is.Not.Null);
            Assert.That(authority.Runner.GameMode, Is.EqualTo(GameMode.Single));
            Assert.That(authority.HasStateAuthority, Is.True);
            Assert.That(authority.GetKidnapCount(1), Is.Zero);
            Assert.That(authority.IsBoardOccupied(1, 0), Is.False);
            Assert.That((bool)authority.IsWaveRunning, Is.False);
            Assert.That(authority.Executor.TryGetCanonicalSummonCost(0, out int cost), Is.True);
            int before = authority.GetInGameGoldForPlayerSlot(1);

            authority.RequestKidnap();

            Assert.That(authority.GetKidnapCount(1), Is.EqualTo(1));
            Assert.That(authority.GetInGameGoldForPlayerSlot(1), Is.EqualTo(before - cost));
            Assert.That(authority.IsBoardOccupied(1, 0), Is.True);
            Assert.That(authority.GetBoardAlienId(1, 0), Is.GreaterThan(0));

            var transition = typeof(BattleWaveExecutor).GetMethod("TryTransitionMatchState",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(transition, Is.Not.Null);
            Assert.That(transition.Invoke(authority.Executor, new object[] { terminal }), Is.EqualTo(true));
            Assert.That(authority.MatchState, Is.EqualTo(terminal));
            var board = CaptureBoard(authority);
            int spent = authority.GetInGameGoldSpentForPlayerSlot(1);
            for (int i = 0; i < 3; i++)
            {
                authority.RequestKidnap();
                yield return null;
            }
            Assert.That(CaptureBoard(authority), Is.EqualTo(board));
            Assert.That(authority.GetKidnapCount(1), Is.EqualTo(1));
            Assert.That(authority.GetInGameGoldForPlayerSlot(1), Is.EqualTo(before - cost));
            Assert.That(authority.GetInGameGoldSpentForPlayerSlot(1), Is.EqualTo(spent));
        }

        private static (bool, long, byte, string, byte, int)[] CaptureBoard(BattleWaveStateAuthority authority)
            => Enumerable.Range(0, BattleShowroomPlacement.SlotCount).Select(slot =>
                (authority.IsBoardOccupied(1, slot), authority.GetBoardAlienId(1, slot),
                 authority.GetBoardGrade(1, slot), authority.GetBoardMutationType(1, slot),
                 authority.GetBoardMutationState(1, slot), authority.GetBoardMutationRerollCount(1, slot))).ToArray();

        private static readonly MatchState[] TerminalStates = { MatchState.CLEARED, MatchState.FAILED };

        [UnityTest]
        public IEnumerator PlanetTerminalRejectsBoardCommands([ValueSource(nameof(TerminalStates))] MatchState terminal)
            => VerifyTerminalCommands(terminal, daily: false, pendingChoice: false);

        [UnityTest]
        public IEnumerator DailyTerminalRejectsBoardCommands([ValueSource(nameof(TerminalStates))] MatchState terminal)
            => VerifyTerminalCommands(terminal, daily: true, pendingChoice: false);

        [UnityTest]
        public IEnumerator PlanetTerminalKeepsPendingMythicChoice([ValueSource(nameof(TerminalStates))] MatchState terminal)
            => VerifyTerminalCommands(terminal, daily: false, pendingChoice: true);

        [UnityTest]
        public IEnumerator DailyTerminalKeepsPendingMythicChoice([ValueSource(nameof(TerminalStates))] MatchState terminal)
            => VerifyTerminalCommands(terminal, daily: true, pendingChoice: true);

        [UnityTest]
        public IEnumerator EliminatedPlayerCannotResolveOrRerollPendingChoiceWhilePartnerContinues()
            => VerifyTerminalCommands(MatchState.RUNNING, daily: false, pendingChoice: true, eliminatePlayer: true);

        [UnityTest]
        public IEnumerator ExplicitSpectatingStateRejectsAuthorityCommandsWhilePartnerRemainsActive()
        {
            var combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            var authority = UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(authority.IsSpawnedForAccess && authority.HasStateAuthority, Is.True);
            var stateChanged = typeof(BattleWaveStateAuthority).GetMethod("HandlePlayerBattleStateChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            stateChanged.Invoke(authority, new object[] { LaneType.Player1Lane, MyDefense.Shared.Contracts.PlayerBattleState.SPECTATING });
            int spent = authority.GetInGameGoldSpentForPlayerSlot(1), kidnaps = authority.GetKidnapCount(1);
            var board = CaptureBoard(authority);
            Assert.That(authority.IsPlayerActionAllowed(LaneType.Player1Lane), Is.False);
            Assert.That(authority.IsPlayerActionAllowed(LaneType.Player2Lane), Is.True);
            authority.RequestKidnap();
            authority.RequestResonanceUpgrade(CanonicalResonanceTrack.NORMAL);
            Assert.That(authority.GetInGameGoldSpentForPlayerSlot(1), Is.EqualTo(spent));
            Assert.That(authority.GetKidnapCount(1), Is.EqualTo(kidnaps));
            Assert.That(CaptureBoard(authority), Is.EqualTo(board));
        }

        private static IEnumerator VerifyTerminalCommands(MatchState terminal, bool daily, bool pendingChoice,
            bool eliminatePlayer = false)
        {
            if (daily)
            {
                new BattleShowroomLaunch(DailyBattleExecutionPlanBuilder.CultivationMapId, 1,
                    DailyBattleExecutionPlanBuilder.CultivationContentType, 1).OpenCombat();
                yield return null;
            }
            var combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(combat.IsReady, Is.True);
            var authority = UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(authority.HasStateAuthority, Is.True);
            Assert.That(authority.Executor.IsDailyBattle, Is.EqualTo(daily));
            Assert.That(authority.MatchState, Is.EqualTo(MatchState.RUNNING));
            Assert.That((bool)authority.IsWaveRunning, Is.False);

            if (pendingChoice)
            {
                Assert.That(BattleMergeResultResolver.TryResolveRandomNextGrade(2, 0, out long legend, out byte grade), Is.True);
                SeedMatchingAliensForCommandTest(authority, legend, grade);
                authority.RequestMerge(2, 3);
                Assert.That(authority.IsMythicChoiceActive(1), Is.True);
                int freeRerolls = authority.GetMythicFreeRerollsRemaining(1);
                if (!eliminatePlayer)
                {
                    for (int i = 0; i < freeRerolls; i++) authority.RequestMythicReroll();
                    Assert.That(authority.GetMythicFreeRerollsRemaining(1), Is.Zero);
                }
                Assert.That(authority.GetMythicPaidRerollsRemaining(1), Is.Positive);
                Assert.That(authority.GetMythicChoiceRemainingSeconds(1), Is.Positive);
            }
            else
            {
                authority.RequestTestInjectorKidnap();
                authority.RequestDevelopmentMythicFixture(29, "NONE");
                SeedMatchingAliensForCommandTest(authority, 22, 0);
                Assert.That(authority.IsBoardInjector(1, 0), Is.True);
                Assert.That(authority.TryGetMutationAction(1, 1, out bool initial, out int cost) && initial, Is.True);
                Assert.That(authority.GetInGameGoldForPlayerSlot(1), Is.GreaterThanOrEqualTo(cost));
                authority.RequestMove(2, 23);
                Assert.That(authority.GetBoardAlienId(1, 23), Is.EqualTo(22));
                authority.RequestMove(23, 2);
                authority.RequestResonanceUpgrade(CanonicalResonanceTrack.NORMAL);
                Assert.That(authority.Player1NormalResonanceLevel, Is.EqualTo(1));
            }

            if (eliminatePlayer)
            {
                typeof(BattleWaveExecutor).GetMethod("EliminatePlayer", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(authority.Executor, new object[] { LaneType.Player1Lane });
                Assert.That(authority.IsPlayerActionAllowed(LaneType.Player1Lane), Is.False);
                Assert.That(authority.IsPlayerActionAllowed(LaneType.Player2Lane), Is.True);
            }
            else
            {
                var transition = typeof(BattleWaveExecutor).GetMethod("TryTransitionMatchState",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(transition.Invoke(authority.Executor, new object[] { terminal }), Is.EqualTo(true));
            }
            Assert.That(authority.MatchState, Is.EqualTo(terminal));
            var board = CaptureBoard(authority);
            int gold = authority.Player1InGameGold;
            int spent = authority.Player1InGameGoldSpent;
            int kidnaps = authority.Player1KidnapCount;
            var candidates = Enumerable.Range(0, 3).Select(i => authority.GetMythicChoiceCandidate(1, i)).ToArray();
            if (pendingChoice)
            {
                int remainingFreeRerolls = authority.GetMythicFreeRerollsRemaining(1);
                authority.RequestMythicReroll();
                authority.RequestMythicChoice(0);
                deadline = Time.realtimeSinceStartupAsDouble + authority.GetMythicChoiceRemainingSeconds(1) + 5;
                while (authority.GetMythicChoiceRemainingSeconds(1) > 0 && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                yield return null;
                Assert.That(authority.GetMythicChoiceRemainingSeconds(1), Is.Zero);
                Assert.That(authority.IsMythicChoiceActive(1), Is.True, "Manual and expired-timer selection must leave the terminal board intact.");
                Assert.That(authority.GetMythicPaidRerolls(1), Is.Zero);
                Assert.That(authority.GetMythicFreeRerollsRemaining(1), Is.EqualTo(remainingFreeRerolls));
                Assert.That(Enumerable.Range(0, 3).Select(i => authority.GetMythicChoiceCandidate(1, i)), Is.EqualTo(candidates));
            }
            else
            {
                for (int i = 0; i < 2; i++)
                {
                    authority.RequestKidnap();
                    authority.RequestMove(2, 23);
                    authority.RequestMergeOrSwap(1, 2);
                    authority.RequestMerge(2, 3);
                    authority.RequestUseInjector(0, 1);
                    authority.RequestMutation(1);
                    authority.RequestResonanceUpgrade(CanonicalResonanceTrack.NORMAL);
                    authority.RequestResonanceUpgrade(CanonicalResonanceTrack.MYTHIC);
                    Assert.That(CaptureBoard(authority), Is.EqualTo(board));
                    yield return null;
                }
                Assert.That(authority.Player1NormalResonanceLevel, Is.EqualTo(1));
                Assert.That(authority.Player1MythicResonanceLevel, Is.Zero);
            }
            Assert.That(CaptureBoard(authority), Is.EqualTo(board));
            Assert.That(authority.Player1KidnapCount, Is.EqualTo(kidnaps));
            Assert.That(authority.Player1InGameGold, Is.EqualTo(gold));
            Assert.That(authority.Player1InGameGoldSpent, Is.EqualTo(spent));
            TestContext.WriteLine($"{(daily ? "Daily" : "Planet")} {terminal} | pending choice={pendingChoice} | board, commands and wallet verified");
        }

        // Seed only the two materials so the request exercises a valid Merge deterministically.
        private static void SeedMatchingAliensForCommandTest(BattleWaveStateAuthority authority, long alienId, byte grade)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var occupied = (NetworkArray<NetworkBool>)typeof(BattleWaveStateAuthority).GetProperty("Player1BoardOccupied", flags).GetValue(authority);
            var ids = (NetworkArray<long>)typeof(BattleWaveStateAuthority).GetProperty("Player1BoardAlienIds", flags).GetValue(authority);
            var grades = (NetworkArray<byte>)typeof(BattleWaveStateAuthority).GetProperty("Player1BoardGrades", flags).GetValue(authority);
            foreach (int slot in new[] { 2, 3 })
            {
                occupied.Set(slot, true);
                ids.Set(slot, alienId);
                grades.Set(slot, grade);
            }
        }

        [UnityTest]
        public IEnumerator NormalInjectorAndMergedEpicFireWithInheritedDnaOnTheAuthority()
        {
            var combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(combat.IsReady, Is.True);
            var authority = UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(authority.HasStateAuthority, Is.True);
            Assert.That(authority.Runner.GameMode, Is.EqualTo(GameMode.Single));

            authority.RequestTestInjectorKidnap();
            Assert.That(authority.IsBoardInjector(1, 0), Is.True);
            string dna = authority.GetBoardMutationType(1, 0);
            var normalSlots = new System.Collections.Generic.Dictionary<long, int>();
            int source = -1;
            int target = -1;
            for (int slot = 1; slot < BattleShowroomPlacement.SlotCount; slot++)
            {
                authority.RequestKidnap();
                if (!authority.IsBoardOccupied(1, slot) || authority.IsBoardInjector(1, slot)
                    || authority.GetBoardGrade(1, slot) != 0) continue;
                long id = authority.GetBoardAlienId(1, slot);
                if (normalSlots.TryGetValue(id, out int first))
                {
                    source = first;
                    target = slot;
                    break;
                }
                normalSlots.Add(id, slot);
            }
            Assert.That(source, Is.GreaterThan(0), "The canonical Kidnap pool must provide a matching Normal pair.");
            int gold = authority.GetInGameGoldForPlayerSlot(1);
            authority.RequestUseInjector(0, source);
            Assert.That(authority.IsBoardOccupied(1, 0), Is.False);
            Assert.That(authority.GetBoardMutationType(1, source), Is.EqualTo(dna));
            Assert.That(authority.GetBoardMutationState(1, source), Is.EqualTo((byte)MyDefense.Shared.Contracts.BattleMutationState.ACTIVE));
            Assert.That(authority.GetInGameGoldForPlayerSlot(1), Is.EqualTo(gold));

            // The probe supplies base fixture stats to the authored Alien prefab. Its UnitAttack,
            // projectile and hit all run through the standard Fusion State Authority.
            var probe = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombatProbe>();
            var applyUnit = typeof(BattleShowroomCombatProbe).GetMethod("ApplyUnit", BindingFlags.NonPublic | BindingFlags.Instance);
            var settings = typeof(BattleShowroomCombatProbe).GetField("_settings", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(probe, Is.Not.Null);
            const string preference = "MyDefense.BattleShowroom.v1.CombatAttack";
            bool hadPreference = PlayerPrefs.HasKey(preference);
            string previousPreference = PlayerPrefs.GetString(preference);
            settings.SetValue(probe, new BattleShowroomCombatProbe.Settings { damage = "10", range = "100", rate = "4" });
            var spawner = authority.GetComponent<BattleProjectileSpawner>();
            var hitDna = new System.Collections.Generic.Dictionary<long, string>();
            void ObserveProjectile(BattleProjectileNetworkState projectile)
            {
                projectile.AuthoritativeHit += hit => hitDna[hit.AttackerId] = hit.Payload.ActiveMutationType;
            }

            spawner.DevelopmentProjectileSpawned += ObserveProjectile;
            try
            {
                applyUnit.Invoke(probe, new object[] { source });
                authority.Executor.StartNextWave();
                long sourceId = (1L << 32) | (uint)(source + 1);
                deadline = Time.realtimeSinceStartupAsDouble + 15;
                while (!hitDna.ContainsKey(sourceId) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.That(hitDna.TryGetValue(sourceId, out string normalDna), Is.True, "Normal Alien did not land an authoritative hit.");
                Assert.That(normalDna, Is.EqualTo(dna));

                authority.RequestMerge(source, target);
                Assert.That(authority.IsBoardOccupied(1, source), Is.False);
                Assert.That(authority.GetBoardGrade(1, target), Is.EqualTo(1));
                Assert.That(authority.GetBoardMutationState(1, target), Is.EqualTo((byte)MyDefense.Shared.Contracts.BattleMutationState.ACTIVE));
                Assert.That(authority.GetBoardMutationType(1, target), Is.EqualTo(dna));
                applyUnit.Invoke(probe, new object[] { target });
                long targetId = (1L << 32) | (uint)(target + 1);
                deadline = Time.realtimeSinceStartupAsDouble + 15;
                while (!hitDna.ContainsKey(targetId) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.That(hitDna.TryGetValue(targetId, out string epicDna), Is.True, "Merged Epic did not land an authoritative hit.");
                Assert.That(epicDna, Is.EqualTo(dna));
            }
            finally
            {
                spawner.DevelopmentProjectileSpawned -= ObserveProjectile;
                if (hadPreference) PlayerPrefs.SetString(preference, previousPreference);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator LocalBoardPracticeRequiresAcceptedKidnapMoveAndMerge()
        {
            var combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(combat.IsReady, Is.True);
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Kidnap));
            var authority = UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(authority.Runner.GameMode, Is.EqualTo(GameMode.Single));
            Assert.That(authority.HasStateAuthority, Is.True);

            // A fixture spawn also raises KidnapApplied, but does not count as a Kidnap command.
            authority.RequestTestInjectorKidnap();
            authority.RequestDevelopmentMythicFixture(29, "NONE");
            Assert.That(authority.GetKidnapCount(1), Is.EqualTo(1));
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Kidnap));
            int freshSlot = -1;
            for (int slot = 2; slot < 23 && combat.PracticeStep == BattleShowroomCombat.BoardPracticeStep.Kidnap; slot++)
            {
                authority.RequestKidnap();
                if (!authority.IsBoardInjector(1, slot) && authority.GetBoardAlienId(1, slot) > 0)
                    freshSlot = slot;
            }
            Assert.That(freshSlot, Is.GreaterThanOrEqualTo(2));
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Move));
            long firstAlien = authority.GetBoardAlienId(1, freshSlot);
            authority.RequestMove(freshSlot, 0); // Occupied, so no accepted move.
            authority.RequestMove(1, 22);        // Moving another Alien does not satisfy the instruction.
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Move));
            authority.RequestMove(freshSlot, 23);
            Assert.That(authority.IsBoardOccupied(1, freshSlot), Is.False);
            Assert.That(authority.GetBoardAlienId(1, 23), Is.EqualTo(firstAlien));
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Merge));

            // Source/target order follows the guide's first available canonical matching pair.
            var slots = Enumerable.Range(0, BattleShowroomPlacement.SlotCount);
            var pairs = from source in slots
                        from target in slots
                        where source < target && BattleWaveStateAuthority.CanMerge(source, target,
                            authority.IsBoardOccupied(1, source), authority.IsBoardOccupied(1, target),
                            authority.GetBoardAlienId(1, source), authority.GetBoardAlienId(1, target),
                            authority.GetBoardGrade(1, source), authority.GetBoardGrade(1, target))
                        select (source, target);
            for (int count = 0; !pairs.Any() && count < BattleShowroomPlacement.SlotCount; count++)
                authority.RequestKidnap();
            Assert.That(pairs.Any(), Is.True, "The canonical fixture draw did not produce a matching pair.");
            var pair = pairs.First();
            byte previousGrade = authority.GetBoardGrade(1, pair.target);
            authority.RequestMergeOrSwap(pair.source, pair.source);
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Merge));
            authority.RequestMergeOrSwap(pair.source, pair.target);
            if (authority.IsMythicChoiceActive(1))
                authority.RequestMythicChoice(0);
            Assert.That(authority.IsBoardOccupied(1, pair.source), Is.False);
            Assert.That(authority.GetBoardGrade(1, pair.target), Is.EqualTo(previousGrade + 1));
            Assert.That(combat.PracticeStep, Is.EqualTo(BattleShowroomCombat.BoardPracticeStep.Finished));
        }

        [UnityTearDown]
        public IEnumerator RestorePlaySettings()
        {
            if (!SessionState.GetBool(TestOwnsPlayEntry, false))
                yield break;
            if (Application.isPlaying)
            {
                BattleShowroomCombat combat = UnityEngine.Object.FindFirstObjectByType<BattleShowroomCombat>();
                if (combat != null)
                {
                    var stop = typeof(BattleShowroomCombat).GetMethod("StopSession", BindingFlags.Instance | BindingFlags.NonPublic);
                    var shutdown = (Task)stop.Invoke(combat, null);
                    double deadline = Time.realtimeSinceStartupAsDouble + 10;
                    while (!shutdown.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                }
                yield return new ExitPlayMode();
            }

            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                SessionState.GetString(PreviousPlayEntry, string.Empty));
            if (SessionState.GetBool(HadPreviousPreference, false))
                PlayerPrefs.SetString(CombatPreference, SessionState.GetString(PreviousPreference, string.Empty));
            else
                PlayerPrefs.DeleteKey(CombatPreference);
            PlayerPrefs.Save();
            SessionState.EraseBool(TestOwnsPlayEntry);
            SessionState.EraseBool(HadPreviousPreference);
            SessionState.EraseString(PreviousPlayEntry);
            SessionState.EraseString(PreviousPreference);
        }
    }
}
