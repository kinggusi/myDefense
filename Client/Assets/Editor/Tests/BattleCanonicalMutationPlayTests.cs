#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using MyDefense.Battle;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Runtime;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyDefenseGame.Editor.Tests
{
    // Exercise mutation effects through the canonical projectile and live Fusion monster components.
    public sealed partial class BattleShowroomCombatPlaySmokeTests
    {
        private BattleWaveStateAuthority effectAuthority;
        private BattleMonsterNetworkState[] effectTargets;

        [UnityTest]
        public IEnumerator FirstSpawnPresentationExposesTheConfiguredMaximumHealth()
        {
            new BattleShowroomLaunch("NEPTUNE", 10).OpenCombat();
            yield return null;
            var combat = Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(combat.IsReady, Is.True);
            var authority = Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(authority.HasStateAuthority, Is.True);
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Monsters/Monster.prefab");
            Assert.That(prefab, Is.Not.Null);
            float prefabHealth = prefab.GetComponent<MonsterStat>().hp;
            float firstHealth = 0f;
            BattleMonsterNetworkState capturedBoss = null;
            void Capture(BattleMonsterNetworkState monster)
            {
                if (capturedBoss != null || monster.Runner != authority.Runner || !monster.IsBoss) return;
                capturedBoss = monster;
                firstHealth = monster.MaxHp;
            }

            BattleMonsterNetworkState.PresentationReady += Capture;
            try
            {
                authority.Executor.StartNextWave();
                Assert.That(authority.Executor.CurrentRound, Is.EqualTo(10));
                deadline = Time.realtimeSinceStartupAsDouble + 15;
                while (capturedBoss == null && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(capturedBoss, Is.Not.Null);
                float configuredHealth = capturedBoss.GetComponent<MonsterStat>().MaxHp;
                Assert.That(configuredHealth, Is.GreaterThan(prefabHealth), "This Boss must expose the initialization order.");
                Assert.That(firstHealth, Is.EqualTo(configuredHealth), "First callback must already carry the resolved Boss HP.");
                Assert.That(capturedBoss.MaxHp, Is.EqualTo(configuredHealth));
            }
            finally { BattleMonsterNetworkState.PresentationReady -= Capture; }
        }

        private IEnumerator SpawnMutationTargets()
        {
            var combat = Object.FindFirstObjectByType<BattleShowroomCombat>();
            Assert.That(combat, Is.Not.Null);
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!combat.IsReady && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(combat.IsReady, Is.True);
            effectAuthority = Object.FindFirstObjectByType<BattleWaveStateAuthority>();
            Assert.That(effectAuthority.Runner.GameMode, Is.EqualTo(GameMode.Single));
            Assert.That(effectAuthority.HasStateAuthority, Is.True);
            effectAuthority.Executor.StartNextWave();
            deadline = Time.realtimeSinceStartupAsDouble + 20;
            do
            {
                yield return null;
                effectTargets = Object.FindObjectsByType<BattleMonsterNetworkState>(FindObjectsSortMode.None)
                    .Where(m => m.Object != null && m.Object.IsValid && m.Runner == effectAuthority.Runner
                        && m.IsInitialized && !m.IsDead && m.MonsterId.ToString() == "NORMAL_MONSTER")
                    .OrderBy(m => m.RuntimeMonsterId).ToArray();
            } while (effectTargets.Length < 4 && Time.realtimeSinceStartupAsDouble < deadline);
            Assert.That(effectTargets.Length, Is.GreaterThanOrEqualTo(4));
        }

        private AlienAttackSnapshot MutationSnapshot(string dna)
        {
            Assert.That(effectAuthority.Executor.TryGetCanonicalMutationSpec(dna, out var spec), Is.True);
            // This suite injects small base damage and deterministic first contact; all special values are canonical.
            var source = AlienAttackSnapshot.FromCalculatedStats((1L << 32) | 1, 5f, 1f, 10f, dna);
            return MutationAttackSnapshotCalculator.Apply(source, spec);
        }

        private void FireMutationProjectile(AlienAttackSnapshot snapshot, BattleMonsterNetworkState primary)
        {
            const long alienId = 1;
            Assert.That(effectAuthority.Executor.TryGetCanonicalBasicProjectile(alienId, out var spec), Is.True);
            var spawner = effectAuthority.GetComponent<BattleProjectileSpawner>();
            Assert.That(spawner.TrySpawnFromAttackSnapshot(spec, snapshot, effectAuthority.Executor.RuntimeSession.BattleSessionId,
                primary.transform.position - Vector3.right, Vector3.right, primary.Object.Id, out var shot, alienId), Is.True);
            ulong hitTarget = 0;
            shot.AuthoritativeHit += e => hitTarget = e.TargetRuntimeId;
            Assert.That(shot.TryApplyAuthoritativeHit(primary.GetComponent<MonsterStat>(), primary.Object.Id), Is.True);
            Assert.That(hitTarget, Is.EqualTo(primary.RuntimeMonsterId));
        }

        [UnityTest]
        public IEnumerator ToxicTargetsOnlyTheInitialMonsterForEveryScheduledTick()
        {
            yield return SpawnMutationTargets();
            var snapshot = MutationSnapshot("TOXIC");
            Assert.That(snapshot.DotTickCount, Is.GreaterThan(0));
            var primary = effectTargets[0];
            var hp = effectTargets.Select(m => m.CurrentHp).ToArray();
            Assert.That(hp[0], Is.GreaterThan(snapshot.Damage + snapshot.DotDamagePerTick * snapshot.DotTickCount));
            var changes = new List<float>();
            var ticks = new List<int>();
            primary.GetComponent<MonsterStat>().OnHpChanged += (current, _) =>
            {
                if (changes.Count > 0 && Mathf.Approximately(current, changes[changes.Count - 1])) return;
                changes.Add(current);
                ticks.Add((int)effectAuthority.Runner.Tick);
            };
            FireMutationProjectile(snapshot, primary);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(primary.CurrentHp, Is.EqualTo(hp[0] - snapshot.Damage).Within(.01f));
            int startTick = (int)effectAuthority.Runner.Tick;
            float tickDelta = effectAuthority.Runner.DeltaTime;
            int observeTicks = Mathf.CeilToInt(snapshot.DotTickIntervalSeconds / tickDelta) * (snapshot.DotTickCount + 1) + 4;
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while ((int)effectAuthority.Runner.Tick - startTick < observeTicks && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That((int)effectAuthority.Runner.Tick - startTick, Is.GreaterThanOrEqualTo(observeTicks));
            Assert.That(changes.Count, Is.EqualTo(1 + snapshot.DotTickCount));
            for (int i = 1; i < changes.Count; i++)
            {
                Assert.That(changes[i - 1] - changes[i], Is.EqualTo(snapshot.DotDamagePerTick).Within(.01f));
                Assert.That((ticks[i] - ticks[i - 1]) * tickDelta, Is.EqualTo(snapshot.DotTickIntervalSeconds).Within(2 * tickDelta));
            }
            Assert.That(effectTargets.Skip(1).Select(m => m.CurrentHp), Is.EqualTo(hp.Skip(1)));
            TestContext.WriteLine($"TOXIC target={primary.RuntimeMonsterId} before={hp[0]} hp={string.Join(",", changes)} ticks={string.Join(",",ticks)} unhitNeighbors={effectTargets.Length-1}");
        }

        [UnityTest]
        public IEnumerator GiantHitsOnlyPrimaryAndInRadiusNeighborWithoutChaining()
        {
            yield return SpawnMutationTargets();
            var snapshot = MutationSnapshot("GIANT");
            float radius = snapshot.SplashRadius;
            Assert.That(radius, Is.GreaterThan(0));
            var primary = effectTargets[0];
            var near = effectTargets[1];
            var beyond = effectTargets[2];
            var remote = effectTargets[3];
            // Position actual canonical prefabs for one synchronous physics query. Beyond is inside near's
            // radius but outside primary's, so secondary propagation would change its HP.
            var origin = new Vector3(50, 1, 50);
            primary.transform.position = origin;
            near.transform.position = origin + Vector3.right * (radius * .8f);
            beyond.transform.position = origin + Vector3.right * (radius * 1.6f);
            remote.transform.position = origin + Vector3.back * (radius * 3);
            Physics.SyncTransforms();
            var inside = Physics.OverlapSphere(origin, radius);
            Assert.That(inside.Any(c => c.GetComponentInParent<BattleMonsterNetworkState>() == near), Is.True);
            Assert.That(inside.Any(c => c.GetComponentInParent<BattleMonsterNetworkState>() == beyond), Is.False);
            Assert.That(Physics.OverlapSphere(near.transform.position, radius).Any(c => c.GetComponentInParent<BattleMonsterNetworkState>() == beyond), Is.True);
            var hp = effectTargets.Select(m => m.CurrentHp).ToArray();
            FireMutationProjectile(snapshot, primary);
            Assert.That(primary.CurrentHp, Is.EqualTo(hp[0] - snapshot.Damage).Within(.01f));
            Assert.That(near.CurrentHp, Is.EqualTo(hp[1] - snapshot.Damage * snapshot.SplashDamageMultiplier).Within(.01f));
            Assert.That(beyond.CurrentHp, Is.EqualTo(hp[2]).Within(.01f));
            Assert.That(remote.CurrentHp, Is.EqualTo(hp[3]).Within(.01f));
            TestContext.WriteLine($"GIANT radius={radius} primary loss={hp[0]-primary.CurrentHp} near d={radius*.8f} loss={hp[1]-near.CurrentHp} outside d={radius*1.6f} loss={hp[2]-beyond.CurrentHp} far loss={hp[3]-remote.CurrentHp}");
        }

        [UnityTest]
        public IEnumerator FrozenSlowsRealWaypointTravelThenNormalSpeedReturns()
        {
            yield return SpawnMutationTargets();
            var snapshot = MutationSnapshot("FROZEN");
            var primary = effectTargets[0];
            var control = effectTargets.Skip(1).First(m => m.FieldOwnerPlayerId == primary.FieldOwnerPlayerId);
            var movement = primary.GetComponent<BattleMonsterMovement>();
            Assert.That(movement.Speed, Is.EqualTo(control.GetComponent<BattleMonsterMovement>().Speed));
            Assert.That(primary.CurrentMoveSpeedMultiplier, Is.EqualTo(1f));
            FireMutationProjectile(snapshot, primary);
            Assert.That(primary.CurrentMoveSpeedMultiplier, Is.EqualTo(snapshot.SlowMultiplier).Within(.001f));
            var runner = effectAuthority.Runner;
            int startTick = (int)runner.Tick;
            float tickDelta = runner.DeltaTime;
            int slowTicks = Mathf.RoundToInt(snapshot.SlowDurationSeconds * .45f / tickDelta);
            int recoveryTicks = Mathf.RoundToInt(.6f / tickDelta);
            var observer = runner.gameObject.AddComponent<MutationTravelTickObserver>();
            var samples = new List<(int Tick, float Multiplier, float Primary, float Control)>();
            Vector3 lastPrimary = primary.transform.position;
            Vector3 lastControl = control.transform.position;
            int recoveryStart = -1;
            observer.Sample = () =>
            {
                int tick = (int)runner.Tick;
                Vector3 currentPrimary = primary.transform.position;
                Vector3 currentControl = control.transform.position;
                float multiplier = primary.CurrentMoveSpeedMultiplier;
                samples.Add((tick, multiplier, Vector3.Distance(lastPrimary, currentPrimary), Vector3.Distance(lastControl, currentControl)));
                lastPrimary = currentPrimary;
                lastControl = currentControl;
                if (recoveryStart < 0 && multiplier == 1f) recoveryStart = tick;
            };
            runner.AddGlobal(observer);
            try
            {
                double deadline = Time.realtimeSinceStartupAsDouble + 10;
                while ((recoveryStart < 0 || samples[samples.Count - 1].Tick < recoveryStart + recoveryTicks)
                    && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            }
            finally
            {
                runner.RemoveGlobal(observer);
                Object.Destroy(observer);
            }

            Assert.That(recoveryStart, Is.GreaterThan(startTick));
            Assert.That((recoveryStart - startTick) * tickDelta, Is.EqualTo(snapshot.SlowDurationSeconds).Within(.2f));
            // Measure every simulation step separately, including steps on either side of a corner.
            // The first fully recovered movement step follows the tick that expired the slow.
            var slowed = samples.Where(s => s.Tick > startTick && s.Tick <= startTick + slowTicks).ToArray();
            var recovered = samples.Where(s => s.Tick > recoveryStart && s.Tick <= recoveryStart + recoveryTicks).ToArray();
            Assert.That(slowed.Select(s => s.Tick), Is.EqualTo(Enumerable.Range(startTick + 1, slowTicks)));
            Assert.That(recovered.Select(s => s.Tick), Is.EqualTo(Enumerable.Range(recoveryStart + 1, recoveryTicks)));
            Assert.That(slowed.Select(s => s.Multiplier), Is.All.EqualTo(snapshot.SlowMultiplier).Within(.001f));
            Assert.That(recovered.Select(s => s.Multiplier), Is.All.EqualTo(1f));
            float slowDistance = slowed.Sum(s => s.Primary), slowControl = slowed.Sum(s => s.Control);
            float recoveryDistance = recovered.Sum(s => s.Primary), recoveryControl = recovered.Sum(s => s.Control);
            Assert.That(slowControl, Is.GreaterThan(.01f));
            Assert.That(recoveryControl, Is.GreaterThan(.01f));
            Assert.That(slowDistance / slowControl, Is.EqualTo(snapshot.SlowMultiplier).Within(.07f));
            Assert.That(recoveryDistance / recoveryControl, Is.EqualTo(1f).Within(.07f));
            TestContext.WriteLine($"FROZEN during={slowDistance:F3}/{slowControl:F3}, recovered={recoveryDistance:F3}/{recoveryControl:F3}");
        }
    }

    public sealed class MutationTravelTickObserver : SimulationBehaviour, IAfterTick
    {
        public System.Action Sample;
        public void AfterTick() => Sample?.Invoke();
    }
}
#endif
