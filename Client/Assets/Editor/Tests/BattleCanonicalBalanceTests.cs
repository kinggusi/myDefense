using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MyDefense.Battle.Tests
{
    public sealed class BattleCanonicalBalanceTests
    {
        private const string MonsterPrefabPath = "Assets/Prefabs/Monsters/Monster.prefab";

        [Test]
        public void AndroidPackagePreservesCanonicalBytesAndManifestValidation()
        {
            var path = Path.GetTempFileName();
            try
            {
                string root = Path.Combine(Application.streamingAssetsPath, "Balance", "generated");
                using (var file = File.Create(path))
                using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    foreach (string json in Directory.GetFiles(root, "*.json"))
                    {
                        using var writer = archive.CreateEntry("assets/Balance/generated/" + Path.GetFileName(json)).Open();
                        var bytes = File.ReadAllBytes(json);
                        writer.Write(bytes, 0, bytes.Length);
                    }
                    archive.CreateEntry("assets/Balance/generated/sub/unexpected.json");
                }
                var source = StreamingAssetsCanonicalBalanceFileSource.ReadAndroidPackage(path);
                Assert.False(source.TryReadAllBytes("sub/unexpected.json", out _));
                Assert.True(source.TryReadAllBytes(CanonicalBalanceContract.ManifestFileName, out var manifest));
                Assert.That(manifest, Is.EqualTo(File.ReadAllBytes(Path.Combine(root, CanonicalBalanceContract.ManifestFileName))));
                var result = CanonicalBalanceLoader.Load(source, new ExistingMonsterPrefabRuntimeMapping());
                Assert.True(result.IsValid, JoinErrors(result.Errors));
                File.WriteAllText(path, "not a package");
                Assert.False(StreamingAssetsCanonicalBalanceFileSource.ReadAndroidPackage(path)
                    .TryReadAllBytes(CanonicalBalanceContract.ManifestFileName, out _));
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void CanonicalBundle_LoadsManifestRegistriesAndMappings()
        {
            CanonicalBalanceLoadResult result = LoadProduction();

            Assert.That(result.IsValid, Is.True, JoinErrors(result.Errors));
            Assert.That(result.Bundle.Manifest.SchemaVersion, Is.EqualTo(1));
            Assert.That(result.Bundle.Manifest.BalanceVersion, Is.EqualTo("1-9d2550120f193b02"));
            Assert.That(result.Bundle.Manifest.ContentHash, Is.EqualTo("9d2550120f193b02d1dc3ee8cc599ea6f04fee36c9130c4fa9484e8d8058978b"));

            AssertMonster(result.Bundle.MonsterDefinitions, "NORMAL_MONSTER", "NORMAL", 30f, 5f, 20, true);
            AssertMonster(result.Bundle.MonsterDefinitions, "ELITE_MONSTER", "ELITE", 60f, 4f, 40, true);
            AssertMonster(result.Bundle.MonsterDefinitions, "WAVE_BOSS", "WAVE_BOSS", 300f, 2f, 200, false);
            Assert.That(result.Bundle.MonsterDefinitions.TryGet("UNKNOWN", out _), Is.False);

            Assert.That(result.Bundle.FieldLimits.TryGet("COOP_STANDARD", 2, out CanonicalFieldLimit limit), Is.True);
            Assert.That(limit.MaxAliveMonsterCountPerField, Is.EqualTo(100));
            Assert.That(limit.WarningThreshold, Is.EqualTo(80));
            Assert.That(limit.DangerThreshold, Is.EqualTo(90));
            Assert.That(result.Bundle.Waves.All.Count, Is.EqualTo(80));
            Assert.That(result.Bundle.WaveSpawns.GetByGroup("WAVE_10_BOSS").Single().LanePolicy, Is.EqualTo(CanonicalLanePolicy.BOSS_SHARED));
            Assert.That(result.Bundle.PlanetBattles.All, Has.Count.EqualTo(9));
            Assert.That(result.Bundle.PlanetBattles.TryGet("EARTH", out CanonicalPlanetBattle earth), Is.True);
            Assert.That(earth.HpMultiplier, Is.EqualTo(4.3f).Within(0.001f));
            Assert.That(earth.SpeedMultiplier, Is.EqualTo(1.15f).Within(0.001f));
            foreach (var planet in result.Bundle.PlanetBattles.All)
                Assert.That(planet.BossHpMultiplier, Is.EqualTo(planet.MapId == "SUN" ? 2.7f : 3f).Within(.0001f), planet.MapId);
            Assert.That(result.Bundle.PlanetBattles.TryGet("SUN", out CanonicalPlanetBattle sun), Is.True);
            Assert.That(sun.HpMultiplier, Is.EqualTo(11f));
            Assert.That(sun.SpeedMultiplier, Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(result.Bundle.Summon, Is.Not.Null);
            Assert.That(result.Bundle.Summon.TryGetCost(0, out int firstCost), Is.True);
            Assert.That(firstCost, Is.EqualTo(50));
            Assert.That(result.Bundle.Summon.TryGetCost(1, out int secondCost), Is.True);
            Assert.That(secondCost, Is.EqualTo(60));
            Assert.That(result.Bundle.SummonPools.TryGetValue("STANDARD_SUMMON_POOL", out CanonicalSummonPool pool), Is.True);
            Assert.That(pool.Entries, Has.Count.EqualTo(1));
            Assert.That(pool.Entries[0].Grade, Is.EqualTo("NORMAL"));
            Assert.That(pool.Entries[0].Weight, Is.EqualTo(10000));
            Assert.That(pool.Entries[0].AlienIds, Is.EqualTo(new long[] { 22, 23, 24, 25, 26, 27, 28 }));

            Assert.That(result.Bundle.DailyBattleStages.TryGet("CULTIVATION_ZONE", 5,
                out IReadOnlyList<CanonicalDailyBattleStage> cultivationStage5), Is.True);
            Assert.That(cultivationStage5, Has.Count.EqualTo(7));
            Assert.That(cultivationStage5.All(row =>
                row.MapId == "DAILY_CULTIVATION_ZONE" && !row.Boss
                && row.LanePolicy == CanonicalDailyBattleLanePolicy.PLAYER_ONE_ONLY), Is.True);

            Assert.That(result.Bundle.DailyBattleStages.TryGet("MUTATION_LAB", 5,
                out IReadOnlyList<CanonicalDailyBattleStage> mutationStage5), Is.True);
            Assert.That(mutationStage5, Has.Count.EqualTo(7));
            Assert.That(mutationStage5.Last().Boss, Is.True);
            Assert.That(mutationStage5.Last().MonsterSpecId, Is.EqualTo("WAVE_BOSS"));
            Assert.That(mutationStage5.Last().StatusEffectType,
                Is.EqualTo(CanonicalDailyBattleStatusEffect.ATTACK_SPEED_DOWN));
        }

        [Test]
        public void CompositeProvider_UsesCanonicalWavesAndSkipsLegacyWaveResources()
        {
            CanonicalBalanceLoadResult canonical = LoadProduction();
            var source = new RecordingBattleTextSource(new ResourcesBattleBalanceTextSource());

            Assert.That(CanonicalBattleAlienIdProvider.TryCreate(out CanonicalBattleAlienIdProvider alienIds, out string alienError), Is.True, alienError);
            CanonicalCompositeBattleBalanceProvider provider = CanonicalCompositeBattleBalanceProvider.Load(
                canonical,
                source,
                alienIds);

            Assert.That(provider.IsValid, Is.True, JoinErrors(provider.ValidationErrors));
            Assert.That(source.Requested, Does.Not.Contain(BattleBalanceResourcePaths.WaveSpec));
            Assert.That(source.Requested, Does.Not.Contain(BattleBalanceResourcePaths.WaveSpawnSpec));
            Assert.That(provider.Catalog.Waves.TryGetByRound(1, out WaveSpecData wave), Is.True);
            Assert.That(wave.WaveId, Is.EqualTo("COOP_STANDARD:1"));
            Assert.That(wave.NextWaveDelaySeconds, Is.EqualTo(3f));
            WaveSpawnSpecData spawn = provider.Catalog.Waves.GetSpawns(wave.WaveId).Single();
            Assert.That(spawn.SpawnGroupId, Is.EqualTo("WAVE_01"));
            Assert.That(spawn.MonsterId, Is.EqualTo("NORMAL_MONSTER"));
            Assert.That(spawn.SpawnCount, Is.EqualTo(12));
            Assert.That(spawn.HpMultiplier, Is.EqualTo(1f));
            Assert.That(provider.Catalog.BossPatterns.GetByWave("COOP_STANDARD:10"), Has.Count.EqualTo(2));
            Assert.That(provider.Catalog.BossPatterns.GetByWave("COOP_STANDARD:80"), Has.Count.EqualTo(2));
            Assert.That(provider.Catalog.BossPatterns.GetByWave("WAVE_010"), Is.Empty);
        }

        [Test]
        public void CanonicalNonMythicRoles_LoadAllBasicAndTimedAttacks()
        {
            var canonical = LoadProduction();
            Assert.That(canonical.IsValid, Is.True, JoinErrors(canonical.Errors));
            Assert.True(CanonicalBattleAlienIdProvider.TryCreate(out var ids, out string error), error);
            var provider = CanonicalCompositeBattleBalanceProvider.Load(canonical, new ResourcesBattleBalanceTextSource(), ids);
            Assert.That(provider.IsValid, Is.True, JoinErrors(provider.ValidationErrors));
            Assert.True(new StreamingAssetsCanonicalBalanceFileSource().TryReadAllBytes("alien-spec.json", out byte[] bytes));
            var specs = JsonUtility.FromJson<AlienSpecs>("{\"items\":" + Encoding.UTF8.GetString(bytes) + "}").items
                .ToDictionary(row => row.alienId);

            // docs/BALANCE_ROLES_28.md. A timed shot without a splash radius is a boss-priority snipe.
            var roles = new (int id, float range, float rate, float basic, int targets, bool bossFirst,
                int cooldown, float timed, float radius)[]
            {
                ( 1, 3.0f, 1.0f, 0.85f, 1, false, 8, 1.20f, 1.15f),
                ( 2, 2.9f, 1.5f, 0.72f, 1, false, 0, 0f, 0f),
                ( 3, 3.1f, 0.65f, 1.65f, 1, false, 0, 0f, 0f),
                ( 4, 4.5f, 0.75f, 1.20f, 1, true, 0, 0f, 0f),
                ( 5, 3.6f, 1.0f, 0.66f, 2, false, 0, 0f, 0f),
                ( 6, 4.1f, 1.0f, 0.80f, 1, false, 10, 1.50f, 0f),
                ( 7, 2.8f, 0.8f, 1.00f, 2, false, 0, 0f, 0f),
                ( 8, 3.4f, 1.0f, 0.82f, 1, false, 10, 1.50f, 1.0f),
                ( 9, 4.1f, 0.6f, 1.50f, 1, true, 0, 0f, 0f),
                (10, 2.9f, 1.4f, 0.76f, 1, false, 0, 0f, 0f),
                (11, 3.7f, 0.9f, 0.90f, 1, false, 12, 1.50f, 1.4f),
                (12, 3.4f, 0.9f, 0.76f, 2, false, 0, 0f, 0f),
                (13, 3.9f, 1.25f, 0.75f, 1, false, 0, 0f, 0f),
                (14, 3.2f, 1.0f, 0.90f, 1, false, 8, 1.40f, 0f),
                (15, 3.0f, 1.0f, 0.90f, 1, false, 10, 1.20f, 0.9f),
                (16, 3.6f, 1.0f, 0.62f, 2, false, 0, 0f, 0f),
                (17, 3.7f, 1.2f, 0.80f, 1, true, 0, 0f, 0f),
                (18, 4.2f, 0.8f, 1.12f, 1, false, 0, 0f, 0f),
                (19, 3.5f, 1.0f, 0.84f, 1, false, 12, 1.80f, 0f),
                (20, 2.9f, 0.8f, 0.92f, 2, false, 0, 0f, 0f),
                (21, 3.1f, 1.35f, 0.78f, 1, false, 0, 0f, 0f),
                (22, 3.5f, 1.0f, 1.00f, 1, false, 0, 0f, 0f),
                (23, 3.0f, 1.3f, 0.80f, 1, false, 0, 0f, 0f),
                (24, 3.3f, 1.0f, 0.64f, 2, false, 0, 0f, 0f),
                (25, 3.1f, 0.7f, 1.50f, 1, false, 0, 0f, 0f),
                (26, 3.2f, 1.0f, 0.90f, 1, false, 10, 1.00f, 0.8f),
                (27, 3.6f, 0.9f, 1.08f, 1, true, 0, 0f, 0f),
                (28, 4.1f, 1.0f, 0.90f, 1, false, 0, 0f, 0f),
            };
            CollectionAssert.AreEqual(Enumerable.Range(1, 28), roles.Select(r => r.id));
            foreach (var role in roles)
            {
                string label = $"ID {role.id}";
                var spec = specs[role.id];
                Assert.That(spec.attackRange, Is.EqualTo(role.range).Within(.0001f), label);
                Assert.That(spec.attackSpeed, Is.EqualTo(role.rate).Within(.0001f), label);
                var source = AlienAttackSnapshot.FromCalculatedStats(role.id, spec.baseAttack, spec.attackSpeed, spec.attackRange, "NONE");
                Assert.True(BattleUnitSkillCast.TryLoad(provider.Catalog, role.id, 0, out var basic), label);
                Assert.That(basic.Skill.MaxTargetCount, Is.EqualTo(role.targets), label);
                Assert.That(basic.Skill.TargetPolicy, Is.EqualTo(role.bossFirst
                    ? BattleTargetPolicy.BOSS_FIRST : BattleTargetPolicy.DEFAULT_PROGRESS), label);
                Assert.That(basic.TargetRange(source), Is.EqualTo(spec.attackRange), label);
                var shot = basic.ForProjectile(source);
                Assert.That(shot.AttackRate, Is.EqualTo(spec.attackSpeed), label);
                Assert.That(shot.Damage, Is.EqualTo(spec.baseAttack * role.basic).Within(.001f), label);
                Assert.That(shot.BossDamageMultiplier, Is.EqualTo(1f), label);
                Assert.That(shot.SplashRadius, Is.Zero, label);

                Assert.That(provider.Catalog.AlienSkills.GetByAlien(role.id), Has.Count.EqualTo(role.cooldown > 0 ? 2 : 1), label);
                bool hasTimed = BattleUnitSkillCast.TryLoad(provider.Catalog, role.id, 1, out var timed);
                Assert.That(hasTimed, Is.EqualTo(role.cooldown > 0), label);
                if (!hasTimed) continue;
                Assert.That(timed.Skill.MaxTargetCount, Is.EqualTo(1), label);
                Assert.That(timed.Skill.TargetPolicy, Is.EqualTo(role.radius > 0f
                    ? BattleTargetPolicy.DEFAULT_PROGRESS : BattleTargetPolicy.BOSS_FIRST), label);
                Assert.That(timed.Skill.CooldownSeconds, Is.EqualTo(role.cooldown), label);
                Assert.That(timed.TargetRange(source), Is.EqualTo(spec.attackRange), label);
                var burst = timed.ForProjectile(source);
                Assert.That(burst.Damage, Is.EqualTo(spec.baseAttack * role.timed).Within(.001f), label);
                Assert.That(burst.BossDamageMultiplier, Is.EqualTo(1f), label);
                Assert.That(burst.SplashRadius, Is.EqualTo(role.radius).Within(.0001f), label);
                Assert.That(burst.SplashDamageMultiplier, Is.EqualTo(role.radius > 0f ? 1f : 0f), label);
            }
        }

        [Serializable] private sealed class AlienSpecs { public AlienSpec[] items; }
        [Serializable] private sealed class AlienSpec { public long alienId; public float baseAttack, attackSpeed, attackRange; }

        [Test]
        public void KidnapPoolResolver_IsDeterministicAndUsesCanonicalIds()
        {
            CanonicalBalanceLoadResult result = LoadProduction();
            Assert.That(result.IsValid, Is.True, JoinErrors(result.Errors));

            bool first = BattleKidnapPoolResolver.TrySelect(
                result.Bundle.SummonPools,
                "STANDARD_SUMMON_POOL",
                12345UL,
                out long firstAlienId,
                out byte firstGrade);
            bool second = BattleKidnapPoolResolver.TrySelect(
                result.Bundle.SummonPools,
                "STANDARD_SUMMON_POOL",
                12345UL,
                out long secondAlienId,
                out byte secondGrade);

            Assert.That(first, Is.True);
            Assert.That(second, Is.True);
            Assert.That(secondAlienId, Is.EqualTo(firstAlienId));
            Assert.That(firstGrade, Is.EqualTo(0));
            Assert.That(secondGrade, Is.EqualTo(firstGrade));
            Assert.That(firstAlienId, Is.InRange(22L, 28L));
        }

        [Test]
        public void Kidnap_OnlySelectsNormalAliensAndKeepsTheSeparateInjectorRoll()
        {
            var pools = new Dictionary<string, CanonicalSummonPool>();
            var normal = new CanonicalSummonPoolEntry("NORMAL", 1, new long[] { 22, 28 });
            var higher = new CanonicalSummonPoolEntry("MYTHIC", 9999, new long[] { 29 });
            pools["test"] = new CanonicalSummonPool("test", "test", true, new[] { higher, normal });
            var injectors = LoadProduction().Bundle.InjectorPool;
            for (ulong seed = 1; seed <= 64; seed++)
            {
                Assert.True(BattleKidnapPoolResolver.TrySelect(pools, "test", seed, out long id, out byte grade));
                Assert.That(id, Is.EqualTo(22L).Or.EqualTo(28L));
                Assert.AreEqual(0, grade);
                Assert.True(BattleKidnapPoolResolver.TrySelect(pools, "test", injectors, seed, out var result));
                Assert.True(result.IsValidKidnap);
                if (!result.IsInjector) Assert.That(result.AlienId, Is.EqualTo(22L).Or.EqualTo(28L));
            }
            // Seed zero lands in the separate item branch of the production resolver.
            Assert.True(BattleKidnapPoolResolver.TrySelect(pools, "test", injectors, 0, out var injector));
            Assert.True(injector.IsInjector && injector.IsValidKidnap);
            Assert.False(new BattleKidnapPoolResolver.KidnapResult(29, 4, null).IsValidKidnap);
            Assert.False(new BattleKidnapPoolResolver.KidnapResult(29, 4, "GIANT").IsValidKidnap);
        }

        [TestCase("MYTHIC", 29)]
        [TestCase("NORMAL", 1)]
        [TestCase("NORMAL", 999999)]
        public void Kidnap_RejectsHigherGradesAndMislabeledIds(string grade, long id)
        {
            var entry = new CanonicalSummonPoolEntry(grade, 10000, new[] { id });
            var pools = new Dictionary<string, CanonicalSummonPool>
            {
                ["test"] = new CanonicalSummonPool("test", "test", true, new[] { entry })
            };
            Assert.False(BattleKidnapPoolResolver.TrySelect(pools, "test", 12345UL, out long selected, out _));
            Assert.AreEqual(0L, selected);
        }

        [Test]
        public void ManifestHashMismatch_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            byte[] bytes = files[CanonicalBalanceContract.MonsterFileName];
            bytes[bytes.Length - 2] ^= 1;

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "SHA-256 mismatch");
        }

        [Test]
        public void ManifestSizeMismatch_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            ManifestJson manifest = ParseManifest(files);
            manifest.files.Single(entry => entry.name == CanonicalBalanceContract.MonsterFileName).size++;
            files[CanonicalBalanceContract.ManifestFileName] = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest, true));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "size mismatch");
        }

        [Test]
        public void ExpectedBalanceVersionMismatch_IsRejected()
        {
            CanonicalBalanceLoadResult result = CanonicalBalanceLoader.Load(
                new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping(),
                "wrong-version");

            AssertInvalidContaining(result, "expected session version");
        }

        [Test]
        public void SchemaVersionMismatch_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            ManifestJson manifest = ParseManifest(files);
            manifest.schemaVersion = 2;
            files[CanonicalBalanceContract.ManifestFileName] = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest, true));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "schemaVersion");
        }

        [Test]
        public void MissingManifestRegistration_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            ManifestJson manifest = ParseManifest(files);
            manifest.files = manifest.files
                .Where(entry => entry.name != CanonicalBalanceContract.FieldLimitFileName)
                .ToArray();
            files[CanonicalBalanceContract.ManifestFileName] = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest, true));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "missing required file");
        }

        [Test]
        public void MissingCanonicalFile_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            files.Remove(CanonicalBalanceContract.FieldLimitFileName);

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "file is missing");
        }

        [Test]
        public void MergeValidation_RequiresSameAlienAndGradeBelowMythic()
        {
            Assert.That(BattleWaveStateAuthority.CanMerge(0, 1, true, true, 22, 22, 0, 0), Is.True);
            Assert.That(BattleWaveStateAuthority.CanMerge(0, 1, true, true, 22, 23, 0, 0), Is.False);
            Assert.That(BattleWaveStateAuthority.CanMerge(0, 1, true, true, 22, 22, 0, 1), Is.False);
            Assert.That(BattleWaveStateAuthority.CanMerge(0, 1, true, true, 22, 22, 4, 4), Is.False);
            Assert.That(BattleWaveStateAuthority.CanMerge(0, 1, true, false, 22, 22, 0, 0), Is.False);
        }

        [Test]
        public void MergeResultResolver_UsesCanonicalNextGradePool()
        {
            Assert.That(BattleMergeResultResolver.TryResolveRandomNextGrade(0, 0UL, out long alienId, out byte grade), Is.True);
            Assert.That(alienId, Is.InRange(15L, 21L));
            Assert.That(grade, Is.EqualTo(1));
            Assert.That(BattleMergeResultResolver.TryResolveRandomNextGrade(3, 0UL, out _, out _), Is.False);
        }

        [Test]
        public void MissingSummonBalance_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            files.Remove(CanonicalBalanceContract.SummonFileName);

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "summon-balance.json");
        }

        [Test]
        public void DailyBattleRegularWave_RequiresPositiveSpawnInterval()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.DailyBattleStageFileName,
                json => ReplaceFirst(json, "\"spawnIntervalSeconds\" : 0.8", "\"spawnIntervalSeconds\" : 0.0"));

            AssertInvalidContaining(Load(files), "Boss/content policy mismatch");
        }

        [Test]
        public void DailyBattleBoss_RequiresBossMonsterType()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.MonsterFileName,
                json => ReplaceFirst(json, "\"monsterType\" : \"WAVE_BOSS\"", "\"monsterType\" : \"ELITE\""));

            AssertInvalidContaining(Load(files), "Boss/content policy mismatch");
        }

        [TestCase("\"lanePolicy\" : \"PLAYER_ONE_ONLY\"", "\"lanePolicy\" : \"0\"")]
        [TestCase("\"statusEffectType\" : \"NONE\"", "\"statusEffectType\" : \"0\"")]
        public void DailyBattleNumericEnumText_IsRejected(string source, string replacement)
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.DailyBattleStageFileName,
                json => ReplaceFirst(json, source, replacement));

            AssertInvalidContaining(Load(files), "policy/effect");
        }

        [Test]
        public void UnknownMonsterId_IsRejectedAfterIntegrityValidation()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.WaveSpawnFileName,
                json => json.Replace("NORMAL_MONSTER", "UNKNOWN_MONSTER"));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "unknown monsterId");
        }

        [Test]
        public void DisabledMonsterSpawn_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.MonsterFileName,
                json => json.Replace("\"enabled\" : true", "\"enabled\" : false"));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "disabled monsterId");
        }

        [Test]
        public void InvalidLanePolicy_IsRejected()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.WaveSpawnFileName,
                json => json.Replace("EACH_FIELD", "PLAYER1_ONLY"));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "lanePolicy");
        }

        [Test]
        public void BossSharedSpawn_MustBeExactlyOne()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.WaveSpawnFileName,
                json => json.Replace("\"spawnCountPerField\" : 1,", "\"spawnCountPerField\" : 2,"));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "exactly one BOSS_SHARED");
        }

        [Test]
        public void StandardWaveCatalog_MustContainContinuousOneThroughEighty()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.WaveFileName,
                json => json.Replace("\"wave\" : 80,", "\"wave\" : 79,"));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "continuous from 1 through 80");
        }

        [Test]
        public void StandardWaveCatalog_RequiresBossExactlyEveryTenthWave()
        {
            Dictionary<string, byte[]> files = LoadProductionFiles();
            MutateAndRebuild(files, CanonicalBalanceContract.WaveFileName,
                json => json.Replace("\"isBossWave\" : true", "\"isBossWave\" : false"));

            CanonicalBalanceLoadResult result = Load(files);

            AssertInvalidContaining(result, "Boss waves must be exactly every tenth wave");
        }

        [Test]
        public void ProductionExecutor_UsesCanonicalProviderAndFieldLimit()
        {
            var gameObject = new GameObject("Canonical Executor Test");
            try
            {
                BattleWaveExecutor executor = gameObject.AddComponent<BattleWaveExecutor>();
                SetField(executor, "_monsterPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath));

                bool initialized = (bool)Invoke(executor, "EnsureBalanceInitialized");

                Assert.That(initialized, Is.True);
                object provider = GetField(executor, "_battleBalanceProvider");
                object monsters = GetField(executor, "_monsterDefinitionProvider");
                Assert.That(provider, Is.TypeOf<CanonicalCompositeBattleBalanceProvider>());
                Assert.That(monsters, Is.TypeOf<CanonicalMonsterDefinitionProvider>());
                Assert.That(monsters, Is.Not.TypeOf<TemporaryBattleMonsterDefinitionProvider>());
                Assert.That(executor.MonsterLimit, Is.EqualTo(100));
                Assert.That(executor.MonsterWarningThreshold, Is.EqualTo(80));
                Assert.That(executor.MonsterDangerThreshold, Is.EqualTo(90));
                CanonicalBalanceLoadResult production = LoadProduction();
                Assert.That(production.IsValid, Is.True, JoinErrors(production.Errors));
                Assert.That(executor.CanonicalBalanceVersion, Is.EqualTo(production.Bundle.Manifest.BalanceVersion));
                Assert.That(executor.BattleContentVersion, Is.EqualTo("battle-v1"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [TestCase("P1VAL-EARTH-W009-0123456789ab", 9, WaveType.REGULAR)]
        [TestCase("P1VAL-SUN-W080-abcdef0123456789", 80, WaveType.BOSS)]
        public void P1ValidationExecutor_PausesAutoStartAndConsumesCanonicalTargetOnce(
            string sessionName,
            int expectedWave,
            WaveType expectedType)
        {
            var gameObject = new GameObject("P1 Validation Executor Test");
            try
            {
                Assert.That(BattleP1ValidationSessionProfile.Parse(
                    sessionName,
                    out BattleP1ValidationSessionProfile profile,
                    out string parseReason), Is.EqualTo(BattleP1ValidationParseState.Valid), parseReason);

                BattleWaveExecutor executor = gameObject.AddComponent<BattleWaveExecutor>();
                SetField(executor, "_monsterPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath));
                Assert.That((bool)Invoke(executor, "EnsureBalanceInitialized"), Is.True);
                executor.InitializeSession(
                    new BattleSessionContext(
                        sessionName,
                        executor.CanonicalBalanceVersion,
                        executor.CanonicalContentHash,
                        executor.BattleContentVersion,
                        executor.BattleContentHash,
                        1,
                        profile.MapId),
                    new BattlePlayerIdentityMap("validation-p1", "validation-p2"));

                Assert.That(executor.TryArmP1ValidationInitialWave(profile, out string armReason), Is.True, armReason);
                Assert.That(executor.CurrentRound, Is.Zero, "Arming must not publish a synthetic previous round.");
                executor.StartConfiguredWavesIfReady();
                Assert.That((bool)GetField(executor, "_configuredWaveExecutionStarted"), Is.True);
                Assert.That(executor.IsWaveRunning, Is.False, "Automatic Wave execution must remain paused.");

                SetField(executor, "_isWaveRunning", true);
                Assert.That((bool)Invoke(executor, "TryBeginNextWave"), Is.False);
                Assert.That(executor.IsP1ValidationStartConsumed, Is.False,
                    "A readiness failure must not consume the one allowed validation Wave start.");
                Assert.That(executor.CurrentRound, Is.Zero);
                SetField(executor, "_isWaveRunning", false);

                Assert.That((bool)Invoke(executor, "TryBeginNextWave"), Is.True);
                Assert.That(executor.CurrentRound, Is.EqualTo(expectedWave));
                Assert.That(executor.IsCurrentWaveBoss, Is.EqualTo(expectedType == WaveType.BOSS));
                Assert.That(executor.IsP1ValidationStartConsumed, Is.True);

                Assert.That((bool)Invoke(executor, "TryBeginNextWave"), Is.False);
                Assert.That(executor.CurrentRound, Is.EqualTo(expectedWave));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }
#endif

        [Test]
        public void SyncedBundle_MatchesManifestBytes()
        {
            CanonicalBalanceLoadResult result = LoadProduction();

            Assert.That(result.IsValid, Is.True, JoinErrors(result.Errors));
            string root = Path.Combine(Application.streamingAssetsPath, "Balance", "generated");
            foreach (CanonicalManifestFileEntry entry in result.Bundle.Manifest.Files)
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(root, entry.Name));
                Assert.That(bytes.LongLength, Is.EqualTo(entry.Size), entry.Name);
                Assert.That(Sha256(bytes), Is.EqualTo(entry.Sha256), entry.Name);
            }
        }

        private static CanonicalBalanceLoadResult LoadProduction()
        {
            return CanonicalBalanceLoader.Load(
                new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping());
        }

        private static CanonicalBalanceLoadResult Load(Dictionary<string, byte[]> files)
        {
            return CanonicalBalanceLoader.Load(
                new InMemoryCanonicalBalanceFileSource(files),
                new ExistingMonsterPrefabRuntimeMapping());
        }

        private static Dictionary<string, byte[]> LoadProductionFiles()
        {
            string root = Path.Combine(Application.streamingAssetsPath, "Balance", "generated");
            byte[] manifestBytes = File.ReadAllBytes(Path.Combine(root, CanonicalBalanceContract.ManifestFileName));
            var result = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                { CanonicalBalanceContract.ManifestFileName, manifestBytes }
            };
            ManifestJson manifest = JsonUtility.FromJson<ManifestJson>(Encoding.UTF8.GetString(manifestBytes));
            foreach (ManifestFileJson entry in manifest.files)
                result.Add(entry.name, File.ReadAllBytes(Path.Combine(root, entry.name)));
            return result;
        }

        private static void MutateAndRebuild(Dictionary<string, byte[]> files, string fileName, Func<string, string> mutate)
        {
            files[fileName] = Encoding.UTF8.GetBytes(mutate(Encoding.UTF8.GetString(files[fileName])));
            ManifestJson manifest = ParseManifest(files);
            foreach (ManifestFileJson entry in manifest.files)
            {
                byte[] bytes = files[entry.name];
                entry.size = bytes.LongLength;
                entry.sha256 = Sha256(bytes);
            }
            var canonical = new StringBuilder();
            foreach (ManifestFileJson entry in manifest.files)
                canonical.Append(entry.name).Append('\0').Append(entry.sha256).Append('\0').Append(entry.size).Append('\n');
            manifest.contentHash = Sha256(Encoding.UTF8.GetBytes(canonical.ToString()));
            manifest.balanceVersion = manifest.schemaVersion + "-" + manifest.contentHash.Substring(0, 16);
            files[CanonicalBalanceContract.ManifestFileName] = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest, true));
        }

        private static string ReplaceFirst(string source, string oldValue, string newValue)
        {
            int index = source.IndexOf(oldValue, StringComparison.Ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), oldValue);
            return source.Substring(0, index) + newValue + source.Substring(index + oldValue.Length);
        }

        private static ManifestJson ParseManifest(Dictionary<string, byte[]> files)
        {
            return JsonUtility.FromJson<ManifestJson>(Encoding.UTF8.GetString(files[CanonicalBalanceContract.ManifestFileName]));
        }

        private static void AssertMonster(IMonsterDefinitionProvider provider, string id, string type, float hp, float speed, int killGold, bool counts)
        {
            Assert.That(provider.TryGet(id, out BattleMonsterDefinition monster), Is.True, id);
            Assert.That(monster.MonsterType, Is.EqualTo(type));
            Assert.That(monster.BaseMaxHp, Is.EqualTo(hp));
            Assert.That(monster.MoveSpeed, Is.EqualTo(speed));
            Assert.That(monster.KillGold, Is.EqualTo(killGold));
            Assert.That(monster.PrefabKey, Is.EqualTo(ExistingMonsterPrefabRuntimeMapping.ExistingPrefabKey));
            Assert.That(monster.CountsTowardLaneLimit, Is.EqualTo(counts));
        }

        private static void AssertInvalidContaining(CanonicalBalanceLoadResult result, string text)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors.Any(error => error.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0),
                Is.True,
                JoinErrors(result.Errors));
        }

        private static string Sha256(byte[] bytes)
        {
            using (SHA256 algorithm = SHA256.Create())
                return string.Concat(algorithm.ComputeHash(bytes).Select(value => value.ToString("x2")));
        }

        private static string JoinErrors(IReadOnlyList<string> errors)
        {
            return string.Join(Environment.NewLine, errors);
        }

        private static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        private static object GetField(object target, string name)
        {
            return target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        }

        private static object Invoke(object target, string name)
        {
            return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        }

        [Serializable]
        private sealed class ManifestJson
        {
            public int schemaVersion;
            public string balanceVersion;
            public string contentHash;
            public ManifestFileJson[] files;
        }

        [Serializable]
        private sealed class ManifestFileJson
        {
            public string name;
            public string sha256;
            public long size;
        }

        private sealed class RecordingBattleTextSource : IBattleBalanceTextSource
        {
            private readonly IBattleBalanceTextSource _inner;
            public List<string> Requested { get; } = new List<string>();

            public RecordingBattleTextSource(IBattleBalanceTextSource inner)
            {
                _inner = inner;
            }

            public bool TryLoad(string resourcePath, out string json)
            {
                Requested.Add(resourcePath);
                return _inner.TryLoad(resourcePath, out json);
            }
        }
    }
}
