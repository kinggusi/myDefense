using System;
using System.Linq;
using System.IO;
using MyDefense.Battle.Showroom;
using NUnit.Framework;
using UnityEngine;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class ShowroomTrialReportTests
    {
        static ShowroomTrialReport Series(int level, int count, int clears, int resonance = 5)
        {
            var s = new BattleBalanceShowroomSettings { useGrowthProfiles = true };
            for (int p = 1; p <= 2; p++) s.Growth(p).level = level;
            var r = ShowroomTrialReport.Begin(s, new ShowroomBatchOptions { resonance = resonance });
            for (int i = 0; i < count; i++) r.Append(End(i < clears));
            return r;
        }

        static ShowroomBatchResult End(bool clear) => new() {
            cleared = clear, reachedWave = clear ? 80 : 21, battleHash = "B",
            mythics = new[]{1,0}, earned = new[]{100,100}, spent = new[]{400,300},
            upgradeGold = new[]{100,0}, kidnaps = new[]{5,4}, merges = new[]{4,2},
            injectors = new[]{1,0}, mutations = new[]{0,0},
            snapshot = new ShowroomMetricsExport {
                mapId = "NEPTUNE", contentHash = "C", balanceVersion = "V", wavePlanVersion = "SHORT_V1",
                startingWave = 1, damage = 100, seconds = 60, session = "not-a-report-field",
                units = new[] {
                    new ShowroomDamageRow { player=1, alienId=1, damage=30, activeSeconds=2 },
                    new ShowroomDamageRow { player=1, alienId=1, damage=50, activeSeconds=8 },
                    new ShowroomDamageRow { player=2, alienId=1, damage=20, activeSeconds=1 }
                }
            }
        };

        [Test] public void WeightedUnitDpsAndWalletSurviveReload()
        {
            var json = JsonUtility.ToJson(Series(10,2,1));
            Assert.False(json.Contains("not-a-report-field"));
            var report = JsonUtility.FromJson<ShowroomTrialReport>(json);
            Assert.AreEqual(.5f,report.Rate);
            Assert.AreEqual(300,report.Average(r=>r.spent,1));
            Assert.AreEqual(2,report.Roster().Length);
            Assert.AreEqual(8f,report.Roster()[0].Dps);
            Assert.AreEqual(.8f,report.Roster()[0].damage/report.Damage);
            Assert.AreEqual(20f,report.Roster()[1].Dps);
            Assert.AreEqual(5,report.Csv().Split('\n',StringSplitOptions.RemoveEmptyEntries).Length);
        }

        [Test] public void LevelRequiresEnoughComparablePlaysAndWeightsRoundsNotBatches()
        {
            var a = Series(10,1,1);
            var b = Series(10,9,5);
            var c = Series(20,10,7);
            var d = Series(30,10,10);
            var all = new[]{a,b,c,d};
            Assert.AreEqual(0,a.SuggestedLevel(new[]{a},70));
            Assert.AreEqual(20,a.SuggestedLevel(all,70));
            Assert.AreEqual(30,a.SuggestedLevel(all,90));
            Assert.AreEqual(20,a.SuggestedLevel(all,60), "1+9 only covers draw indices 0..8");
            var full = Series(10,10,6);
            Assert.AreEqual(10,a.SuggestedLevel(all.Append(full),60));
            Assert.AreEqual(20,a.SuggestedLevel(all.Append(full),70));
            full.variedDraws = false;
            Assert.Zero(full.SuggestedLevel(new[]{full},50));
            a.levels[0] = 0;
            Assert.AreEqual(0,a.SuggestedLevel(all,70));
        }

        [Test] public void DoNotMixOwnershipPlanSpeedOrBalance()
        {
            var a = Series(10,1,1);
            var b = Series(10,10,10);
            var all = new[]{a,b};
            Assert.True(a.variedDraws);
            b.variedDraws = false;
            Assert.AreEqual(0,a.SuggestedLevel(all,70));
            b.variedDraws = true;
            b.ownership[1] = "29";
            Assert.AreEqual(0,a.SuggestedLevel(all,70));
            b.ownership[1] = "";
            b.options.speed = 2;
            Assert.AreEqual(0,a.SuggestedLevel(all,70));
            b.options.speed = 1;
            b.battleHash = "changed";
            Assert.AreEqual(0,a.SuggestedLevel(all,70));
            b.battleHash = "B";
            b.options.resonance = 3;
            Assert.AreEqual(0,a.SuggestedLevel(all,70));
            Assert.AreEqual(2,a.Upgrades(all).Count());
            b.plan = "ORIGINAL";
            Assert.AreEqual(1,a.Upgrades(all).Count());
        }

        [Test] public void ReplacingProgressKeepsCompletedRoundsAndRejectsWrongBoard()
        {
            var report = Series(1,0,0);
            Assert.False(Directory.Exists(report.Folder));
            try
            {
                var end = End(false);
                end.replay = new ShowroomBatchReplay {
                    settings = new BattleBalanceShowroomSettings { mapId=report.map },
                    wave=21, balanceVersion="V", contentHash="C", battleHash="B", options=report.options.Copy()
                };
                report.Record(end);
                report.Record(end);
                var saved = ShowroomTrialReport.History().Single(h => h.id == report.id);
                Assert.AreEqual(2,saved.rounds.Count);
                Assert.AreEqual(21,saved.LoadReplay(0).wave);
                saved.options.autoFreeReroll = true;
                Assert.Throws<InvalidDataException>(()=>saved.LoadReplay(0));
                saved.options.autoFreeReroll = false;
                saved.options.preserveEarlyDamage = true;
                Assert.Throws<InvalidDataException>(()=>saved.LoadReplay(0));
                saved.options.preserveEarlyDamage = false;
                File.Copy(Path.Combine(report.Folder,"wave-001.json"),Path.Combine(report.Folder,"wave-002.json"),true);
                Assert.Throws<InvalidDataException>(()=>saved.LoadReplay(1));
            }
            finally
            {
                if (Directory.Exists(report.Folder))
                {
                    foreach (string file in Directory.GetFiles(report.Folder)) File.Delete(file);
                    Directory.Delete(report.Folder);
                }
            }
        }

        [Test] public void FreeRerollsAreOptInAndComparedAsSeparateStrategies()
        {
            var original = Series(10,1,1);
            Assert.False(original.options.autoFreeReroll);
            var retry = Series(10,0,0);
            retry.options.autoFreeReroll = true;
            for (int i=0;i<10;i++)
            {
                var end = End(true);
                end.freeRerolls = new[]{1,2};
                retry.Append(end);
            }
            var history = new[] {original,retry};
            Assert.AreEqual(0,original.SuggestedLevel(history,70));
            Assert.AreEqual(10,retry.SuggestedLevel(history,70));
            Assert.AreEqual(1,original.Upgrades(history).Single().Count());
            var reloaded = JsonUtility.FromJson<ShowroomTrialReport>(JsonUtility.ToJson(retry));
            Assert.True(reloaded.options.Copy().autoFreeReroll);
            Assert.AreEqual(2,reloaded.Average(r=>r.freeRerolls,1));
            var lines = reloaded.Csv().Split('\n');
            StringAssert.EndsWith(",autoFreeReroll,freeRerolls,preserveEarlyDamage",lines[0].TrimEnd());
            StringAssert.EndsWith(",1,1,0",lines[1].TrimEnd());
            StringAssert.EndsWith(",1,2,0",lines[2].TrimEnd());
            var bad = End(true);
            bad.freeRerolls = new[]{0,1};
            Assert.Throws<InvalidDataException>(()=>original.Append(bad));
            bad.freeRerolls = new[]{-1,0};
            Assert.Throws<InvalidDataException>(()=>retry.Append(bad));
        }

        [Test] public void EarlyDamagePolicyOnlyDefersNormalAndEpicOnNonFullBoardsThroughWaveTen()
        {
            var options = new ShowroomBatchOptions();
            Assert.False(options.DeferEarlyMerge(1,0,true));
            options.preserveEarlyDamage = true;
            foreach (int grade in new[] {0,1})
            {
                Assert.False(options.DeferEarlyMerge(0,grade,true));
                Assert.True(options.DeferEarlyMerge(1,grade,true));
                Assert.True(options.DeferEarlyMerge(10,grade,true));
                Assert.False(options.DeferEarlyMerge(10,grade,false));
                Assert.False(options.DeferEarlyMerge(11,grade,true));
            }
            foreach (int grade in new[] {2,3,4}) Assert.False(options.DeferEarlyMerge(5,grade,true));
        }

        [Test] public void EarlyDamagePolicySurvivesReloadAndSeparatesComparisons()
        {
            var original = Series(10,1,1);
            var delayed = Series(10,10,10);
            delayed.options.preserveEarlyDamage = true;
            delayed = JsonUtility.FromJson<ShowroomTrialReport>(JsonUtility.ToJson(delayed));
            Assert.True(delayed.options.Copy().preserveEarlyDamage);
            StringAssert.EndsWith(",0,0,1",delayed.Csv().TrimEnd());
            var history = new[]{original,delayed};
            Assert.AreEqual(0,original.SuggestedLevel(history,70));
            Assert.AreEqual(10,delayed.SuggestedLevel(history,70));
            Assert.AreEqual(1,original.Upgrades(history).Single().Count());
        }

        [Test] public void LegacyGrowthHistoryLoadsWithZeroRerolls()
        {
            var original = Series(1,1,1);
            Assert.False(Directory.Exists(original.Folder));
            string file = Path.Combine(original.Folder,"report.json");
            try
            {
                Directory.CreateDirectory(original.Folder);
                var legacy = JsonUtility.ToJson(original)
                    .Replace(",\"autoFreeReroll\":false","")
                    .Replace(",\"preserveEarlyDamage\":false","")
                    .Replace(",\"freeRerolls\":[0,0]","");
                StringAssert.DoesNotContain("Reroll",legacy);
                StringAssert.DoesNotContain("preserveEarlyDamage",legacy);
                File.WriteAllText(file,legacy);
                var saved = ShowroomTrialReport.History().Single(h=>h.id == original.id);
                Assert.False(saved.options.autoFreeReroll);
                Assert.False(saved.options.preserveEarlyDamage);
                CollectionAssert.AreEqual(new[]{0,0},saved.rounds.Single().freeRerolls);
                StringAssert.EndsWith(",0,0,0",saved.Csv().TrimEnd());
            }
            finally
            {
                File.Delete(file);
                if (Directory.Exists(original.Folder)) Directory.Delete(original.Folder);
            }
        }

        [Test] public void ReplayCannotEnterClearRate()
        {
            var report = Series(1,1,1);
            var replay = End(false);
            replay.snapshot.startingWave = 21;
            Assert.Throws<InvalidOperationException>(()=>report.Append(replay));
            Assert.AreEqual(1,report.rounds.Count);
        }
    }
}
