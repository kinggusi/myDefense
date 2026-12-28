using System;
using System.Globalization;
using System.Linq;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleBalanceShowroomTests
    {
        [Test] public void GrowthProfilesAreIndependentAndAccountSnapshotsRemainReadOnly()
        {
            var settings = new BattleBalanceShowroomSettings { useGrowthProfiles = true };
            long[] ids = { 31, 29, 30 };
            settings.Growth(1).SetPreset(10, ids, 2);
            settings.Growth(2).SetPreset(40, ids, 0);
            settings.Growth(2).SetOwned(31, true);
            var frozen = settings.Copy();
            settings.Growth(1).SetOwned(29, false);
            settings.Growth(2).level = 5;
            Assert.That(frozen.Growth(1).unlockedMythicIds, Is.EqualTo(new long[] { 29, 30 }));
            Assert.That(frozen.Growth(2).unlockedMythicIds, Is.EqualTo(new long[] { 31 }));
            Assert.That(frozen.Growth(2).level, Is.EqualTo(40));
            Assert.True(frozen.Growth(1).Valid(40, ids));
            Assert.False(frozen.Growth(2).Valid(39, ids));
            Assert.Throws<ArgumentOutOfRangeException>(() => settings.Growth(0));
            var profile = settings.Growth(1);
            profile.level = 1;
            profile.accountDigest = Hash128.Compute("fixture").ToString();
            profile.SetOwned(29, true);
            Assert.True(profile.IsAccount && profile.Valid(40, ids));
            Assert.False(profile.Owns(29));
            profile.unlockedMythicIds = new long[] { 29, 29 };
            Assert.False(profile.Valid(40, ids));
            profile.unlockedMythicIds = new long[] { 1 };
            Assert.False(profile.Valid(40, ids));
        }

        [Test] public void PreGrowthBoardChecksumIsValidatedBeforeApplyingNewDefaults()
        {
            const string original = "{\"schema\":1,\"checksum\":\"\",\"settings\":{\"accountLevel\":5},\"slots\":[]}";
            string json = original.Replace("\"\"", "\"" + Hash128.Compute(original) + "\"");
            var settings = ShowroomBoardPreset.Decode(json).settings;
            Assert.False(settings.useGrowthProfiles);
            Assert.That(settings.accountLevel, Is.EqualTo(5));
            Assert.Throws<FormatException>(() => ShowroomBoardPreset.Decode(json.Replace(":5", ":6")));
        }

        [Test]
        public void RealRulesUseStandardGoldWithoutOverwritingFreeExperiment()
        {
            var settings = new BattleBalanceShowroomSettings { startingGold = 731 };
            Assert.That(settings.EffectiveStartingGold, Is.EqualTo(731));
            settings.realRules = true;
            Assert.That(settings.EffectiveStartingGold, Is.EqualTo(500));
            settings.realRules = false;
            Assert.That(settings.EffectiveStartingGold, Is.EqualTo(731));
        }

        [TestCase("WAVE_BOSS", true)]
        [TestCase("boss", true)]
        [TestCase("ELITE_MONSTER", false)]
        [TestCase("NORMAL_MONSTER", false)]
        public void BothLabsRecognizeCanonicalAndLegacyBossTypes(string type, bool boss)
            => Assert.That(BattleBalanceShowroomSettings.IsBossType(type), Is.EqualTo(boss));

        [TestCase("", true, false)]
        [TestCase("적", false, false)]
        [TestCase("29.5", true, false)]
        [TestCase("0", true, false)]
        [TestCase("101", false, false)]
        [TestCase("NaN", false, false)]
        [TestCase("Infinity", false, false)]
        [TestCase("1", true, true)]
        [TestCase("100", false, true)]
        [TestCase("29.5", false, true)]
        public void InputsNeverRoundAnIdOrAcceptInvalidNumbers(string input, bool integer, bool valid)
        {
            Assert.That(BattleBalanceShowroom.TryParseInput(input, 1, 100, integer, out float value), Is.EqualTo(valid));
            if (valid) Assert.That(value, Is.EqualTo(float.Parse(input, CultureInfo.InvariantCulture)));
        }

        [Test] public void ActualLevelResponseMustContainEachCanonicalIdExactlyOnce()
        {
            long[] expected = { 1, 8, 15, 22, 29 };
            Assert.True(BattleBalanceShowroom.HasExactAlienIds(expected.Reverse(), expected));
            Assert.False(BattleBalanceShowroom.HasExactAlienIds(new long[] { 1, 8, 15, 22 }, expected));
            Assert.False(BattleBalanceShowroom.HasExactAlienIds(new long[] { 1, 8, 15, 22, 22 }, expected));
            Assert.False(BattleBalanceShowroom.HasExactAlienIds(new long[] { 1, 8, 15, 22, 99 }, expected));
        }
        private static AppliedDamageObservation Hit(ulong projectile = 7, ulong target = 1, float amount = 20, float effective = 20, bool killed = false, string session = "s")
            => new(new DamagePayload { BattleSessionId = session, AttackerId = 4294967297, TargetRuntimeId = target, RuntimeProjectileId = projectile, Amount = amount }, effective, killed);

        [TestCase(640, 480)] [TestCase(1000, 700)] [TestCase(1920, 1080)]
        public void ViewportKeepsBoardOutOfPanels(int width, int height)
        {
            var r = BattleBalanceShowroom.BattleRect(width, height);
            Assert.That(r.xMin, Is.GreaterThanOrEqualTo(230)); Assert.That(r.xMax, Is.LessThan(width));
            Assert.That(r.yMin, Is.GreaterThanOrEqualTo(100)); Assert.That(r.yMax, Is.LessThan(height - 140));
            Assert.That(r.width, Is.GreaterThanOrEqualTo(100)); Assert.That(r.height, Is.GreaterThanOrEqualTo(100));
        }
        [Test] public void SettingsRoundTripRetainsMaximumRangeAndExplicitPreview()
        {
            var s = new BattleBalanceShowroomSettings { range = 100, previewVisual = 2, spawnPlayer = 2, dna = "TOXIC", accountLevel = 50 };
            Assert.True(s.Validate(out var error), error); var copy = s.Copy();
            Assert.That(copy.range, Is.EqualTo(100)); Assert.That(copy.previewVisual, Is.EqualTo(2)); Assert.That(copy.dna, Is.EqualTo("TOXIC"));
            copy.range = float.NaN; Assert.False(copy.Validate(out _)); copy.range = 100; copy.monsterHp = float.PositiveInfinity; Assert.False(copy.Validate(out _));
        }
        [Test] public void BoardFilesAreVersionedAndNotInterchangeableWithSettings()
        {
            var preset = new ShowroomBoardPreset { settings = new BattleBalanceShowroomSettings { mapId = "MARS" },
                slots = new[] { new ShowroomBoardExport { player = 2, slot = 23, dna = "TOXIC", injector = true } } };
            string json = preset.Encode();
            Assert.That(ShowroomBoardPreset.Decode(json).slots.Single().slot, Is.EqualTo(23));
            Assert.Throws<FormatException>(() => ShowroomBoardPreset.Decode(json.Replace("MARS", "EARTH")));
            Assert.Throws<FormatException>(() => ShowroomBoardPreset.Decode(JsonUtility.ToJson(preset.settings)));
            preset.schema = 2;
            Assert.Throws<FormatException>(() => ShowroomBoardPreset.Decode(preset.Encode()));
        }
        [Test] public void ResetRejectsPriorProjectilesAndPoisonEvenAfterMultipleResetsButNotNewSessions()
        {
            var first = new BattleBalanceShowroomMetrics("s");
            first.RegisterShot(6, 1, "unit"); first.RegisterShot(7, 1, "paused", false);
            var next = new BattleBalanceShowroomMetrics("s", new BattleBalanceShowroomMetrics("s", first));
            next.RegisterTarget(1, 0);
            var poison = Hit(7).Payload; poison.ObservationKind = DamageObservationKind.DamageOverTime;
            Assert.False(next.Record(Hit(6, killed: true), 1));
            Assert.False(next.Record(new AppliedDamageObservation(poison, 20, false), 1));
            Assert.That(next.Damage, Is.Zero); Assert.That(next.Kills, Is.Zero);
            next.RegisterShot(8, 2, "new"); Assert.True(next.Record(Hit(8), 2));
            var fresh = new BattleBalanceShowroomMetrics("new", next);
            fresh.RegisterShot(1, 1, "fresh"); fresh.RegisterTarget(1, 0);
            Assert.True(fresh.Record(Hit(1, session: "new"), 1));
        }
        [Test] public void TuningFreezesSourceAndNeverChangesTheCanonicalRecord()
        {
            var spec = new BalanceLabAlien { alienId = 22, level = 1, damage = 10, attackRate = 1, range = 3.5f };
            var first = new ShowroomUnitTuning { alienId = 22 };
            first.Apply(spec, ShowroomUnitTuning.Local);
            first.Override(999, 30, 100);
            var second = new ShowroomUnitTuning { alienId = 22 };
            second.Apply(spec, ShowroomUnitTuning.Local);
            Assert.True(first.manual); Assert.False(second.manual);
            Assert.That(second.damage, Is.EqualTo(10)); Assert.That(second.range, Is.EqualTo(3.5f));
            spec.level = 5; spec.damage = 15;
            Assert.Throws<ArgumentException>(() => first.Apply(spec, ShowroomUnitTuning.Local));
            first.Apply(spec, ShowroomUnitTuning.Server);
            Assert.False(first.manual); Assert.That(first.level, Is.EqualTo(5)); Assert.That(first.damage, Is.EqualTo(15));
            Assert.That(second.level, Is.EqualTo(1)); Assert.That(second.damage, Is.EqualTo(10));
        }
        [Test] public void DeploymentUsesMeasurementTimeAndLatePoisonKeepsOriginalContribution()
        {
            var m = new BattleBalanceShowroomMetrics("s");
            var tune = new ShowroomUnitTuning { generation = 1, alienId = 22, statsSource = ShowroomUnitTuning.Local };
            m.Deploy(1, tune, "first", 2);
            m.Deploy(1, tune, "moved", 4);
            m.RegisterTarget(1, 0);
            m.RegisterShot(7, 1, "first"); m.Retire(1, 6); m.Retire(1, 8);
            m.Deploy(2, new ShowroomUnitTuning { generation = 2, alienId = 1 }, "idle", 6);
            Assert.True(m.Record(Hit(), 7));
            var poison = Hit().Payload; poison.ObservationKind = DamageObservationKind.DamageOverTime;
            Assert.True(m.Record(new AppliedDamageObservation(poison, 10, false), 8));
            Assert.True(m.Record(Hit(0, amount: 10, effective: 10), 9));
            var first = m.Rows.Single(r => r.generation == 1).Snapshot(10, m.Damage);
            Assert.That(first.activeSeconds, Is.EqualTo(4)); Assert.That(first.activeDps, Is.EqualTo(7.5f));
            Assert.That(first.intervalDps, Is.EqualTo(3)); Assert.That(first.sharePercent, Is.EqualTo(75));
            Assert.That(first.dotDamage, Is.EqualTo(10)); Assert.That(m.DotDamage, Is.EqualTo(10)); Assert.That(m.Damage, Is.EqualTo(40));
            var idle = m.Rows.Single(r => r.generation == 2).Snapshot(10, m.Damage);
            Assert.That(idle.activeSeconds, Is.EqualTo(4)); Assert.That(idle.shots, Is.Zero); Assert.That(idle.activeDps, Is.Zero);
            Assert.That(m.Rows.Sum(r => r.IntervalDps(10)), Is.EqualTo(4));
            string csv = BattleBalanceShowroomMetrics.Csv(new ShowroomMetricsExport { seconds = 10, damage = m.Damage, units = new[] { first } });
            Assert.That(csv, Does.Contain("activeSeconds,activeDps,intervalDps,sharePercent,dotDamage"));
            Assert.That(csv, Does.Contain(",4,7.5,3,75,10,1,22,1,\"LOCAL_LV1\""));
        }
        [Test] public void PausedClockNeverDividesByZeroOrCountsShotsWhilePaused()
        {
            var m = new BattleBalanceShowroomMetrics("s");
            m.Deploy(1, new ShowroomUnitTuning { generation = 1 }, "paused", 2);
            m.RegisterShot(7, 1, "paused", false); m.Retire(1, 2);
            m.RegisterTarget(1, 0); m.Record(Hit(), 3);
            var row = m.Rows.Single().Snapshot(4, m.Damage);
            Assert.That(row.shots, Is.Zero); Assert.That(row.activeSeconds, Is.Zero);
            Assert.That(row.activeDps, Is.Zero); Assert.That(row.intervalDps, Is.EqualTo(5));
            Assert.That(row.IntervalDps(0), Is.Zero); Assert.That(row.SharePercent(0), Is.Zero);
        }
        [Test] public void OverkillDoesNotInflateDamageOrKills()
        {
            var m = new BattleBalanceShowroomMetrics("s"); m.RegisterTarget(1, 2); m.RegisterShot(7, 5, "first");
            Assert.True(m.Record(Hit(amount: 100, effective: 30, killed: true), 5)); Assert.False(m.Record(Hit(killed: true), 6));
            Assert.That(m.Damage, Is.EqualTo(30)); Assert.That(m.Overkill, Is.EqualTo(70)); Assert.That(m.Kills, Is.EqualTo(1)); Assert.That(m.TtkSum, Is.EqualTo(3));
        }
        [Test] public void ProjectileGenerationSurvivesSlotReuseAndMerge()
        {
            var m = new BattleBalanceShowroomMetrics("s"); m.RegisterTarget(1, 0);
            m.RegisterShot(7, 1, "old unit"); m.RegisterShot(8, 2, "new unit same slot");
            m.Record(Hit(8), 1); m.Record(Hit(7), 2);
            Assert.That(m.Rows.Single(x => x.generation == 1).damage, Is.EqualTo(20));
            Assert.That(m.Rows.Single(x => x.generation == 2).damage, Is.EqualTo(20));
        }
        [Test] public void UnknownDotIsSeparateAndMatchesTeamTotal()
        {
            var m = new BattleBalanceShowroomMetrics("s"); m.RegisterTarget(1, 0); m.RegisterShot(7, 3, "unit");
            m.Record(Hit(), 1); m.Record(Hit(0), 2);
            Assert.That(m.Rows.Single(x => x.generation == 0).damage, Is.EqualTo(20));
            Assert.That(m.Rows.Sum(x => x.damage), Is.EqualTo(m.Damage));
        }
        [Test] public void InvalidTimeSessionTargetAndDamageAreRejected()
        {
            var m = new BattleBalanceShowroomMetrics("s"); m.RegisterTarget(1, 0);
            Assert.False(m.Record(Hit(session: "other"), 1)); Assert.False(m.Record(Hit(target: 2), 1));
            Assert.False(m.Record(Hit(), float.NaN)); Assert.False(m.Record(Hit(), -1)); Assert.False(m.Record(Hit(amount: float.NaN), 1));
        }
        [Test] public void ExportRoundTripRetainsBoardTuningAndCsvEscapesLabels()
        {
            var export = new ShowroomMetricsExport { session = "s", seconds = 2, currentControlsJson = "{}",
                board = new[] { new ShowroomBoardExport { player = 1, slot = 3, alienId = 29, baseRange = 100, dna = "SWIFT", generation = 4 } },
                units = new[] { new ShowroomDamageRow { generation = 4, label = "유닛,\"A\"", damage = 12.5f } } };
            var copy = JsonUtility.FromJson<ShowroomMetricsExport>(JsonUtility.ToJson(export));
            Assert.That(copy.board[0].baseRange, Is.EqualTo(100)); Assert.That(copy.board[0].dna, Is.EqualTo("SWIFT"));
            var culture = CultureInfo.CurrentCulture;
            try { CultureInfo.CurrentCulture = new CultureInfo("fr-FR"); string csv = BattleBalanceShowroomMetrics.Csv(copy);
                Assert.That(csv, Does.Contain("\"유닛,\"\"A\"\"\"")); Assert.That(csv, Does.Contain("12.5,6.25")); }
            finally { CultureInfo.CurrentCulture = culture; }
        }
    }
}
