#if UNITY_EDITOR
using System.Linq;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Showroom;
using NUnit.Framework;
using Control = MyDefenseGame.Editor.ShowroomGrowthTrial.W60Control;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class ShowroomWavePlanTests
    {
        private CanonicalBalanceBundle _bundle;

        [TestCase(1,1,0,true)]
        [TestCase(10,2,3,true)]
        [TestCase(50,4,4,true)]
        [TestCase(100,4,5,true)]
        [TestCase(100,8,5,false)]
        [TestCase(100,1,6,false)]
        [TestCase(0,1,0,false)]
        [TestCase(11,1,0,false)]
        public void BatchOnlyAcceptsSupportedSettings(int runs, int speed, int resonance, bool expected)
        {
            var options = new ShowroomBatchOptions { runs = runs, speed = speed, resonance = resonance };
            Assert.AreEqual(expected,options.Valid);
            options.Copy().speed = -1;
            Assert.AreEqual(speed,options.speed);
        }

        [Test] public void BatchRejectsFusionTicksRunningAtWallTimeDuringAcceleration()
        {
            Assert.True(ShowroomGrowthTrial.TrialClockMatches(20,1200,1f/60));
            Assert.False(ShowroomGrowthTrial.TrialClockMatches(20,300,1f/60));
            Assert.False(ShowroomGrowthTrial.TrialClockMatches(5,1200,1f/60));
            Assert.False(ShowroomGrowthTrial.TrialClockMatches(5,-1,1f/60));
        }

        [Test] public void BatchReplayRoundTripsBothPlayersAndRejectsStaleOrCorruptData()
        {
            var replay = new ShowroomBatchReplay
            {
                balanceVersion = "A", contentHash = "B", battleVersion = "C", battleHash = "D",
                wave = 80, settings = new BattleBalanceShowroomSettings { useGrowthProfiles = true },
                options = new ShowroomBatchOptions(), gold = new[] {0,301}, resonance = new[] {5,2},
                kidnaps = new[] {44,35}, board = new[]
                {
                    new ShowroomBoardExport { player = 1, slot = 23, alienId = 29, grade = 4, level = 1 },
                    new ShowroomBoardExport { player = 2, slot = 23, injector = true, dna = "SWIFT", grade = 255 }
                }
            };
            replay.settings.Growth(1).SetOwned(29,true);
            replay = UnityEngine.JsonUtility.FromJson<ShowroomBatchReplay>(UnityEngine.JsonUtility.ToJson(replay));
            bool Valid() => replay.Matches("A","B","C","D");
            Assert.True(Valid());
            Assert.True(replay.settings.Growth(1).Owns(29));
            Assert.False(replay.settings.Growth(2).Owns(29));
            Assert.False(replay.Matches("A","changed","C","D"));
            Assert.False(replay.Matches("A","B","C","changed"));
            replay.wave = 81;
            Assert.False(Valid());
            replay.wave = 80;
            replay.board[1].player = 1;
            Assert.False(Valid());
            replay.board = System.Array.Empty<ShowroomBoardExport>();
            Assert.True(Valid());
            replay.gold[0] = -1;
            Assert.False(Valid());
            replay.gold[0] = 0;
            replay.resonance = new[] {1};
            Assert.False(Valid());
        }

        [OneTimeSetUp] public void Load()
        {
            var loaded = CanonicalBalanceLoader.Load(new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping());
            Assert.True(loaded.IsValid, string.Join("; ",loaded.Errors));
            _bundle = loaded.Bundle;
        }

        [Test] public void RulesModeNeverSkipsWavesOrChangesPacing()
        {
            Assert.True(ShowroomWavePlan.CanStart(false,1,false));
            Assert.False(ShowroomWavePlan.CanStart(false,2,false));
            Assert.False(ShowroomWavePlan.CanStart(false,1,true));
            Assert.True(ShowroomWavePlan.CanStart(true,80,true));
            Assert.False(ShowroomWavePlan.CanStart(true,0,false));
            Assert.False(ShowroomWavePlan.CanStart(true,81,true));
            Assert.False(ShowroomWavePlan.TryPreview(_bundle,"UNKNOWN",1,false,out _));
        }

        [Test] public void GrowthRouteCoversAllPlanetsAndCostsFitTheFixture()
        {
            var route = ShowroomGrowthTrial.RouteCases;
            Assert.AreEqual(_bundle.PlanetBattles.All.Count,route.Length);
            for (int i=0;i<route.Length;i++)
            {
                var row=route[i];
                Assert.AreEqual(_bundle.PlanetBattles.All[i].MapId,row.Map);
                Assert.Zero(row.Injectors);
                if (i>0)
                {
                    Assert.GreaterOrEqual(row.Level,route[i-1].Level);
                    Assert.GreaterOrEqual(row.Count,route[i-1].Count);
                    Assert.GreaterOrEqual(row.Resonance,route[i-1].Resonance);
                }
            }
            foreach (var cases in new[] {route,ShowroomGrowthTrial.ComparisonCases,ShowroomGrowthTrial.BoundaryCases})
            foreach (var row in cases)
            {
                Assert.True(ShowroomWavePlan.TryPreview(_bundle,row.Map,80,true,out var wave));
                Assert.AreEqual(1,wave.Count);
                Assert.That(row.Count, Is.InRange(1,23));
                Assert.That(row.Level, Is.InRange(1,50));
                Assert.That(row.Injectors, Is.InRange(0,row.Count));
                int cost = 0;
                for (int level=1;level<=row.Resonance;level++)
                {
                    Assert.True(_bundle.Resonance.TryGet(CanonicalResonanceTrack.MYTHIC,level,out var upgrade));
                    cost+=upgrade.RequiredGold;
                }
                Assert.LessOrEqual(cost,ShowroomGrowthTrial.Gold);
            }
        }

        [Test] public void MixedRouteUsesCandidateLevelsWithoutChangingTheMythicRoute()
        {
            var mixed = ShowroomGrowthTrial.MixedRouteCases;
            var original = ShowroomGrowthTrial.RouteCases;
            var maps = _bundle.PlanetBattles.All.Select(p => p.MapId).ToArray();
            var resonance = new[] { 0, 0, 1, 2, 3, 3, 4, 5, 5 };
            CollectionAssert.AreEqual(maps, mixed.Select(r => r.Map));
            CollectionAssert.AreEqual(new[] { 1, 5, 10, 15, 20, 25, 30, 35, 40 }, mixed.Select(r => r.Level));
            CollectionAssert.AreEqual(resonance, mixed.Select(r => r.Resonance));
            CollectionAssert.AreEqual(maps, original.Select(r => r.Map));
            CollectionAssert.AreEqual(new[] { 1, 5, 10, 15, 20, 25, 35, 40, 50 }, original.Select(r => r.Level));
            CollectionAssert.AreEqual(resonance, original.Select(r => r.Resonance));
        }

        [TestCase("VENUS", 30, 4)]
        [TestCase("MERCURY", 35, 5)]
        [TestCase("SUN", 40, 5)]
        public void LatePlanetUsesMixedBoardLevelAndDeferredResonance(string map, int level, int cap)
        {
            var row = ShowroomGrowthTrial.LatePlanetCase(map);
            Assert.AreEqual((map, level, cap), row);
            Assert.AreEqual(2, ShowroomGrowthTrial.ResonanceGoal(1, row.Resonance, true));
            Assert.AreEqual(cap, ShowroomGrowthTrial.ResonanceGoal(2, row.Resonance, true));
        }

        [Test] public void SunInvestmentComparesOnlyTheLastMythicStep()
        {
            CollectionAssert.AreEqual(new[] { 5, 4 }, ShowroomGrowthTrial.InvestmentCaps);
            foreach (int cap in ShowroomGrowthTrial.InvestmentCaps)
            {
                Assert.Zero(ShowroomGrowthTrial.ResonanceGoal(0, cap, true));
                Assert.AreEqual(2, ShowroomGrowthTrial.ResonanceGoal(1, cap, true));
                Assert.AreEqual(cap, ShowroomGrowthTrial.ResonanceGoal(2, cap, true));
                Assert.AreEqual(cap, ShowroomGrowthTrial.ResonanceGoal(5, cap, true));
            }
            Assert.True(_bundle.Resonance.TryGet(CanonicalResonanceTrack.MYTHIC, 5, out var step));
            Assert.AreEqual(6500, step.RequiredGold);
        }

        [Test] public void InvestmentBoardPreservesPlayerSlotDnaAndUnusedInjectors()
        {
            var board = new[]
            {
                new ShowroomBoardExport { player = 2, slot = 23, alienId = 29, dna = "GIANT" },
                new ShowroomBoardExport { player = 1, slot = 23, injector = true, dna = "SWIFT" },
                new ShowroomBoardExport { player = 1, slot = 0, alienId = 3 }
            };
            string empty = string.Join(",", Enumerable.Repeat("0", 22));
            Assert.AreEqual($"P1=3,{empty},I:SWIFT P2=0,{empty},29:GIANT", ShowroomGrowthTrial.InvestmentBoard(board));
            board[2].slot = 23;
            Assert.Throws<System.InvalidOperationException>(() => ShowroomGrowthTrial.InvestmentBoard(board));
            board[2].slot = 24;
            Assert.Throws<System.InvalidOperationException>(() => ShowroomGrowthTrial.InvestmentBoard(board));
            board[2].slot = 0;
            board[1].dna = "";
            Assert.Throws<System.InvalidOperationException>(() => ShowroomGrowthTrial.InvestmentBoard(board));
        }

        [TestCase("EARTH")]
        [TestCase("UNKNOWN")]
        public void LatePlanetRejectsOtherMapsBeforeStarting(string map)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => ShowroomGrowthTrial.RunLatePlanet(8080, map));
        }

        [TestCase(10)]
        [TestCase(80)]
        public void MixedRouteBossHpIncreasesAtEveryPlanet(int wave)
        {
            float previousHp = 0f;
            foreach (var row in ShowroomGrowthTrial.MixedRouteCases)
            {
                string context = $"{row.Map} W{wave}";
                Assert.True(ShowroomWavePlan.TryPreview(_bundle, row.Map, wave, true, out var boss), context);
                Assert.AreEqual(1, boss.Count, context);
                Assert.Greater(boss.BossSeconds, 0f, context);
                Assert.Greater(boss.TeamHp, previousHp, context);
                previousHp = boss.TeamHp;
            }
        }

        [Test] public void ProgressBudgetCountsBothLanesButNeverCreditsTheFinalBossInAdvance()
        {
            int[] income = ShowroomGrowthTrial.KillRewards(_bundle);
            Assert.AreEqual(81, income.Length);
            Assert.Zero(income[0]);
            Assert.AreEqual(480, income[1]);
            Assert.AreEqual(200, income[10]);
            Assert.AreEqual(200, income[80]);
            int gold = MyDefense.Battle.BattleWaveStateAuthority.DefaultInitialInGameGold;
            for (int wave = 1; wave < 80; wave++) gold += income[wave];
            Assert.AreEqual(126340, gold);
            for (int stage = 1; stage <= 5; stage++)
            {
                Assert.True(_bundle.Resonance.TryGet(CanonicalResonanceTrack.MYTHIC, stage, out var spec));
                gold -= spec.RequiredGold;
            }
            for (int i = 0; i < 144; i++)
            {
                Assert.True(_bundle.Summon.TryGetCost(i, out int cost));
                gold -= cost;
            }
            Assert.AreEqual(80, gold);
            Assert.True(_bundle.Summon.TryGetCost(144, out int next));
            Assert.Greater(next, gold);
        }

        [Test] public void CsvWithoutUnitsPreservesSessionWithoutInventingAnAttacker()
        {
            var snapshot = new ShowroomMetricsExport { startingWave = 79, wavePlanVersion = "SHORT_V1" };
            var lines = BattleBalanceShowroomMetrics.Csv(snapshot).TrimEnd().Split('\n');
            var headers = lines[0].Split(',');
            var cells = lines[1].Split(',');
            Assert.AreEqual(headers.Length,cells.Length);
            foreach (var name in new[] { "alienId", "player", "dps", "damage" })
                Assert.IsEmpty(cells[System.Array.IndexOf(headers,name)]);
            Assert.AreEqual("79",cells[System.Array.IndexOf(headers,"startingWave")]);
            Assert.AreEqual("\"SHORT_V1\"",cells[System.Array.IndexOf(headers,"wavePlanVersion")]);
        }

        private int BeforeWaveGold(int wave)
        {
            int[] rewards = ShowroomGrowthTrial.KillRewards(_bundle);
            int gold = MyDefense.Battle.BattleWaveStateAuthority.DefaultInitialInGameGold;
            for (int completed = 1; completed < wave; completed++) gold += rewards[completed];
            return gold;
        }

        // Index = completed Kidnap count, including the initial board at index zero.
        // The final index is the hard draw limit (full board or fixture limit).
        private static int[] MythicsAfterDraw(int maximum, int first = int.MaxValue, int second = int.MaxValue)
        {
            var values = new int[maximum + 1];
            for (int draw = 0; draw <= maximum; draw++) values[draw] = draw >= second ? 2 : draw >= first ? 1 : 0;
            return values;
        }

        private void SpendingEquals(int gold, int[] path, bool defer, int draws, int resonance, int left)
        {
            var actual = ShowroomGrowthTrial.PlanSpending(_bundle, gold, path, defer);
            Assert.AreEqual(draws, actual.Draws, "납치 횟수");
            Assert.AreEqual(resonance, actual.Resonance, "신화 공명 단계");
            Assert.AreEqual(left, actual.Left, "남은 Gold");
            int spent = 0;
            for (int draw = 0; draw < actual.Draws; draw++)
            {
                Assert.True(_bundle.Summon.TryGetCost(draw, out int cost));
                spent += cost;
            }
            for (int stage = 1; stage <= actual.Resonance; stage++)
            {
                Assert.True(_bundle.Resonance.TryGet(CanonicalResonanceTrack.MYTHIC, stage, out var spec));
                spent += spec.RequiredGold;
            }
            Assert.AreEqual(gold, spent + actual.Left, "원본 비용 기준 Gold 보존");
            Assert.That(actual.Draws, Is.InRange(0, path.Length - 1));
            Assert.GreaterOrEqual(actual.Left, 0);
        }

        [TestCase(20, 13460, 40, 2, 1260, 42, 2, 350)]
        [TestCase(30, 24140, 40, 4, 4740, 61, 2, 390)]
        public void SunPairedStrategiesUseOnlyIncomeBeforeTheSelectedBoss(int wave, int budget,
            int firstDraws, int firstResonance, int firstLeft, int deferredDraws, int deferredResonance, int deferredLeft)
        {
            Assert.True(ShowroomWavePlan.TryPreview(_bundle, "SUN", wave, true, out var boss));
            Assert.AreEqual(1, boss.Count);
            Assert.AreEqual(budget, BeforeWaveGold(wave));
            int[] path = MythicsAfterDraw(100, 40);
            SpendingEquals(budget, path, false, firstDraws, firstResonance, firstLeft);
            SpendingEquals(budget, path, true, deferredDraws, deferredResonance, deferredLeft);
        }

        [TestCase(41, 41, 4, 4290)]
        [TestCase(50, 50, 3, 4190)]
        public void DeferredStrategyPrioritizesFiveStagesAsSoonAsSecondMythicArrives(int second, int draws, int resonance, int left)
        {
            int[] path = MythicsAfterDraw(100, 40, second);
            SpendingEquals(BeforeWaveGold(30), path, false, 40, 4, 4740);
            SpendingEquals(BeforeWaveGold(30), path, true, draws, resonance, left);
        }

        [TestCase(20, 47, 300)]
        [TestCase(30, 65, 90)]
        public void BoardWithoutMythicsNeverBuysAnIneffectiveMythicResonance(int wave, int draws, int left)
        {
            int[] path = MythicsAfterDraw(100);
            SpendingEquals(BeforeWaveGold(wave), path, false, draws, 0, left);
            SpendingEquals(BeforeWaveGold(wave), path, true, draws, 0, left);
        }

        [Test] public void FullBoardStopsDrawsButStillProcessesEligibleResonance()
        {
            SpendingEquals(24140, MythicsAfterDraw(10), false, 10, 0, 23190);
            SpendingEquals(24140, MythicsAfterDraw(10), true, 10, 0, 23190);
            // First Mythic appears on the last available draw, so growth is checked at that index too.
            SpendingEquals(24140, MythicsAfterDraw(40, 40), false, 40, 4, 4740);
            SpendingEquals(16100, new[] { 2 }, true, 0, 5, 0);
            SpendingEquals(500, new[] { 0 }, true, 0, 0, 500);
        }

        [TestCase(0, 0, 0)]
        [TestCase(49, 0, 49)]
        [TestCase(50, 1, 0)]
        [TestCase(109, 1, 59)]
        [TestCase(110, 2, 0)]
        public void KidnapBudgetBoundaryNeverBorrowsGold(int gold, int draws, int left)
        {
            SpendingEquals(gold, MythicsAfterDraw(10), false, draws, 0, left);
            SpendingEquals(gold, MythicsAfterDraw(10), true, draws, 0, left);
        }

        [TestCase(799, 0, 799)]
        [TestCase(800, 1, 0)]
        [TestCase(2399, 1, 1599)]
        [TestCase(2400, 2, 0)]
        [TestCase(5199, 2, 2799)]
        [TestCase(5200, 3, 0)]
        [TestCase(16099, 4, 6499)]
        [TestCase(16100, 5, 0)]
        public void PriorityResonanceWaitsForItsFullCostInsteadOfBuyingCheaperKidnaps(int gold, int resonance, int left)
        {
            SpendingEquals(gold, MythicsAfterDraw(10, 0), false, 0, resonance, left);
            SpendingEquals(gold, MythicsAfterDraw(10, 0, 0), true, 0, resonance, left);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(24)]
        public void ResonanceGoalHonorsMythicCountAndEverySupportedCap(int mythics)
        {
            for (int cap = 0; cap <= 5; cap++)
            {
                string context = $"신화 {mythics}기 / 공명 상한 {cap}";
                int immediate = mythics == 0 ? 0 : cap;
                int deferred = mythics == 0 ? 0 : mythics == 1 ? System.Math.Min(2, cap) : cap;
                Assert.AreEqual(immediate, ShowroomGrowthTrial.ResonanceGoal(mythics, cap, false), "A · " + context);
                Assert.AreEqual(deferred, ShowroomGrowthTrial.ResonanceGoal(mythics, cap, true), "B · " + context);
            }
        }

        [Test] public void ExactlyOneMythicDefersOnlyAfterStageTwoAndStageFiveResumesKidnap()
        {
            SpendingEquals(2450, MythicsAfterDraw(10, 0), false, 0, 2, 50);
            SpendingEquals(2450, MythicsAfterDraw(10, 0), true, 1, 2, 0);
            SpendingEquals(2450, MythicsAfterDraw(10, 0, 0), true, 0, 2, 50);
            SpendingEquals(16150, MythicsAfterDraw(10, 0), false, 1, 5, 0);
            SpendingEquals(16150, MythicsAfterDraw(10, 0, 0), true, 1, 5, 0);
        }

        [TestCase(10, 11, 11, 0, 0)]
        [TestCase(60, 13, 18, 4, 2)]
        [TestCase(70, 21, 19, 4, 4)]
        [TestCase(80, 24, 18, 5, 6)]
        public void FixedSunTrialsPreserveBothBoardsAndCoverEveryLevel(int wave, int p1, int p2, int m1, int m2)
        {
            var levels = ShowroomGrowthTrial.FixedSunLevels(wave);
            CollectionAssert.AreEquivalent(new[] { 30, 35, 40, 50 }, levels);
            Assert.AreNotSame(levels, ShowroomGrowthTrial.FixedSunLevels(wave));
            var board = ShowroomGrowthTrial.FixedSunBoard(wave);
            var copy = ShowroomGrowthTrial.FixedSunBoard(wave);
            Assert.AreNotSame(board, copy);
            Assert.AreEqual(p1 + p2, board.Length);
            Assert.AreEqual(board.Length, copy.Length);
            CollectionAssert.AllItemsAreUnique(board.Select(b => (b.player, b.slot)).ToArray());
            for (int i = 0; i < board.Length; i++)
            {
                var b = board[i];
                var c = copy[i];
                Assert.AreNotSame(b, c);
                Assert.AreEqual((b.player, b.slot, b.alienId, b.dna), (c.player, c.slot, c.alienId, c.dna));
                Assert.That(b.slot, Is.InRange(0, 23));
                Assert.That(b.alienId, Is.InRange(1L, 48L));
                Assert.False(b.injector);
            }
            Assert.AreEqual(p1, board.Count(b => b.player == 1));
            Assert.AreEqual(p2, board.Count(b => b.player == 2));
            Assert.AreEqual(m1, board.Count(b => b.player == 1 && b.alienId >= 29));
            Assert.AreEqual(m2, board.Count(b => b.player == 2 && b.alienId >= 29));
            var mutations = board.Where(b => !string.IsNullOrEmpty(b.dna))
                .Select(b => (b.player, b.slot, b.alienId, b.dna)).ToArray();
            CollectionAssert.AreEquivalent(wave == 10
                ? new[] { (2, 7, 7L, "GIANT") }
                : new[] { (2, 12, 6L, "SWIFT"), (2, 15, 29L, "GIANT") }, mutations);
        }

        [Test] public void W60PairsCompareBothPlansOnEveryPlanetAndAddOnlySunControls()
        {
            var rows = ShowroomGrowthTrial.W60Cases().ToArray();
            Assert.AreEqual(22, rows.Length);
            CollectionAssert.AreEqual(ShowroomGrowthTrial.MixedRouteCases, rows
                .Where(r => !r.compact && r.control == Control.Baseline)
                .Select(r => (r.map, r.level, r.resonance)));
            for (int i = 0; i < rows.Length; i += 2)
            {
                var row = rows[i];
                Assert.AreEqual(60, row.wave);
                Assert.False(row.compact);
                Assert.AreEqual((row.map, 60, row.level, row.resonance, true, row.control), rows[i + 1]);
                Assert.True(ShowroomWavePlan.TryPreview(_bundle, row.map, 60, false, out var original));
                Assert.True(ShowroomWavePlan.TryPreview(_bundle, row.map, 60, true, out var compact));
                Assert.AreEqual(1, original.Count);
                Assert.AreEqual(1, compact.Count);
                Assert.AreEqual(original.BossSeconds, compact.BossSeconds);
                Assert.Greater(compact.TeamHp, original.TeamHp);
            }
            Assert.AreEqual(("SUN", 60, 40, 5, false, Control.TwoMythicsEach), rows[18]);
            Assert.AreEqual(("SUN", 60, 40, 4, false, Control.LowerResonance), rows[20]);
        }

        [Test] public void W60CompositionChangesOnlyTwoUnmutatedMythicsToLegends()
        {
            var baseline = ShowroomGrowthTrial.FixedSunBoard(60);
            var fewer = ShowroomGrowthTrial.TrialBoard(60, Control.TwoMythicsEach);
            var lower = ShowroomGrowthTrial.TrialBoard(60, Control.LowerResonance);
            var fresh = ShowroomGrowthTrial.TrialBoard(60, Control.Baseline);
            foreach (var board in new[] { fresh, lower, fewer })
                CollectionAssert.AreEqual(baseline.Select(b => (b.player, b.slot, b.dna)),
                    board.Select(b => (b.player, b.slot, b.dna)));
            CollectionAssert.AreEqual(baseline.Select(b => b.alienId), fresh.Select(b => b.alienId));
            CollectionAssert.AreEqual(baseline.Select(b => b.alienId), lower.Select(b => b.alienId));
            var edits = baseline.Zip(fewer, (a, b) => (a, b)).Where(pair => pair.a.alienId != pair.b.alienId).ToArray();
            CollectionAssert.AreEqual(new[] { (1, 2, 36L, 1L), (1, 8, 37L, 2L) },
                edits.Select(e => (e.a.player, e.a.slot, e.a.alienId, e.b.alienId)));
            foreach (var (a, b) in edits)
            {
                Assert.IsEmpty(a.dna);
                Assert.True(MyDefense.Battle.BattleWaveStateAuthority.TryBalanceShowroomGrade(a.alienId, out byte oldGrade));
                Assert.True(MyDefense.Battle.BattleWaveStateAuthority.TryBalanceShowroomGrade(b.alienId, out byte newGrade));
                Assert.AreEqual(4, oldGrade);
                Assert.AreEqual(3, newGrade);
            }
        }

        [Test] public void W60ActualDamageUsesGenerationAndSeparatesUnattributedHits()
        {
            var snapshot = new ShowroomMetricsExport
            {
                damage = 80,
                board = new[]
                {
                    new ShowroomBoardExport { player = 1, generation = 7, alienId = 2, grade = 3 },
                    new ShowroomBoardExport { player = 2, generation = 8, alienId = 29, grade = 4 }
                },
                units = new[]
                {
                    new ShowroomDamageRow { player = 2, generation = 8, alienId = 29, damage = 50, overkill = 4, dotDamage = 3 },
                    new ShowroomDamageRow { generation = 0, damage = 5 },
                    new ShowroomDamageRow { player = 1, generation = 7, alienId = 2, damage = 25 }
                }
            };
            Assert.AreEqual((50d, 25d, 5d), ShowroomGrowthTrial.SplitBossDamage(snapshot));
            snapshot.damage++;
            Assert.Throws<System.InvalidOperationException>(() => ShowroomGrowthTrial.SplitBossDamage(snapshot));
            snapshot.damage--;
            snapshot.units[0].generation = 7;
            Assert.Throws<System.InvalidOperationException>(() => ShowroomGrowthTrial.SplitBossDamage(snapshot));
        }

        [Test] public void TwoLaneTeamTotalsIncludeBossMultiplierExactlyOnce()
        {
            Assert.True(ShowroomWavePlan.TryPreview(_bundle,"NEPTUNE",79,false,out var pack));
            Assert.AreEqual(120,pack.Count);
            Assert.That(pack.TeamHp,Is.EqualTo(42768).Within(.01f));
            Assert.That(pack.SpawnSeconds,Is.EqualTo(62));
            Assert.That(pack.MinimumSeconds,Is.EqualTo(2898));
            Assert.True(ShowroomWavePlan.TryPreview(_bundle,"SUN",80,true,out var adjusted));
            Assert.That(adjusted.TeamHp,Is.EqualTo(8010*2.05*10.5).Within(.1));
            Assert.True(ShowroomWavePlan.TryPreview(_bundle,"SUN",80,false,out var boss));
            Assert.AreEqual(1,boss.Count);
            Assert.That(boss.TeamHp,Is.EqualTo(2670 * 11 * 2.7).Within(.01));
            Assert.AreEqual(30,boss.BossSeconds);
        }

        [Test] public void ShortTrialPreservesSpawnCountsAndBossBudgetAcrossAllPlanets()
        {
            var previousMap = new float[81];
            foreach (var planet in _bundle.PlanetBattles.All)
            {
                float lastPressure = 0;
                for (int wave=1; wave<=80; wave++)
                {
                    string label = planet.MapId + " / " + wave;
                    Assert.True(ShowroomWavePlan.TryPreview(_bundle,planet.MapId,wave,false,out var original), label);
                    Assert.True(ShowroomWavePlan.TryPreview(_bundle,planet.MapId,wave,true,out var row), label);
                    Assert.AreEqual(original.Count,row.Count,label);
                    Assert.AreEqual(original.BossSeconds,row.BossSeconds,label);
                    Assert.That(row.MinimumSeconds,Is.EqualTo(874.5).Within(.01),label);
                    Assert.Greater(row.TeamHp,previousMap[wave],label);
                    previousMap[wave] = row.TeamHp;
                    if (wave % 10 == 0)
                    {
                        Assert.AreEqual(1,row.Count,label);
                        Assert.That(row.TeamHp / lastPressure / row.BossSeconds,Is.InRange(.7f,.85f),label);
                        continue;
                    }
                    Assert.Less(row.SpawnSeconds,original.SpawnSeconds,label);
                    float pressure = row.TeamHp / (row.SpawnSeconds + 4f);
                    Assert.Greater(pressure,lastPressure,label);
                    lastPressure = pressure;
                }
            }
        }
    }
}
#endif
