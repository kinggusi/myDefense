using System;
using System.Collections;
using MyDefense.Battle.Showroom;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class ShowroomBatchPlayTests
    {
        readonly BattleBalanceShowroomPlayTests fixture = new();
        [UnitySetUp] public IEnumerator Start() => fixture.Start();
        [UnityTearDown] public IEnumerator Stop()
        {
            if (ShowroomGrowthTrial.BatchRunning)
            {
                ShowroomGrowthTrial.StopBatch();
                yield return null;
            }
            var cleanup = fixture.Stop();
            while (cleanup.MoveNext()) yield return cleanup.Current;
        }

        [UnityTest] public IEnumerator AcceleratedPilotsCancelAndRebuildBossBoard()
        {
            var v = Object.FindFirstObjectByType<BattleBalanceShowroom>();
            Assert.NotNull(v);
            double until = Time.realtimeSinceStartupAsDouble + 25;
            while (!v.Ready && Time.realtimeSinceStartupAsDouble < until) yield return null;
            Assert.True(v.Free,v.Status);
            Assert.False(v.Authority.Executor.TrySetTrialDrawIndex(-1));
            Assert.False(v.Authority.Executor.TrySetTrialDrawIndex(100));
            Assert.True(v.Authority.Executor.TrySetTrialDrawIndex(99));
            v.Settings.useGrowthProfiles = true;
            v.Settings.Growth(1).SetOwned(29,true);
            v.Settings.startingGold = 123;
            var options = new ShowroomBatchOptions { speed=4,runs=10 };
            int completed = 0;
            ShowroomGrowthTrial.StartBatch(options, _ => completed++);
            until = Time.realtimeSinceStartupAsDouble + 35;
            while (ShowroomGrowthTrial.BatchRunning && (!v.CanonicalWavesStarted || v.Elapsed < 6)
                && Time.realtimeSinceStartupAsDouble < until) yield return null;
            Assert.True(ShowroomGrowthTrial.BatchRunning,ShowroomGrowthTrial.BatchStatus);
            Assert.True(v.CanonicalWavesStarted);
            Assert.False(v.Authority.Executor.TrySetTrialDrawIndex(1));
            Assert.AreEqual(4,Time.timeScale);
            Assert.GreaterOrEqual(v.Elapsed,6);
            for (int p=1;p<=2;p++) Assert.Greater(v.Authority.GetKidnapCount(p),0);
            ShowroomGrowthTrial.StopBatch();
            yield return null;
            yield return null;
            Assert.False(ShowroomGrowthTrial.BatchRunning);
            Assert.AreEqual(1,Time.timeScale);
            Assert.AreEqual(123,v.Settings.startingGold);
            Assert.AreEqual(0,completed);
            var a = v.Authority;
            var replay = new ShowroomBatchReplay {
                wave=80, settings=v.Settings.Copy(), options=options,
                balanceVersion=a.Executor.CanonicalBalanceVersion, contentHash=a.Executor.CanonicalContentHash,
                battleVersion=a.Executor.BattleContentVersion, battleHash=a.Executor.BattleContentHash,
                gold=new[]{0,0}, kidnaps=new[]{11,13}, resonance=new[]{0,0},
                board=new[] { new ShowroomBoardExport { player=2,slot=8,alienId=29,grade=4,dna="TOXIC",mutationState=4 } }
            };
            ShowroomBatchResult last = null;
            ShowroomGrowthTrial.StartBatch(options, r => { completed++; last=r; },replay);
            until = Time.realtimeSinceStartupAsDouble + 60;
            while (ShowroomGrowthTrial.BatchRunning && Time.realtimeSinceStartupAsDouble < until) yield return null;
            Assert.IsNotNull(last,ShowroomGrowthTrial.BatchStatus);
            Assert.AreEqual(1,completed);
            Assert.AreEqual(1,Time.timeScale);
            Assert.AreEqual(80,last.snapshot.startingWave);
            Assert.AreEqual(80,last.reachedWave);
            Assert.False(last.cleared);
            Assert.True(v.Authority.IsBoardMutationSealed(2,8));
            Assert.AreEqual("TOXIC",v.Authority.GetBoardMutationType(2,8));
            CollectionAssert.AreEqual(new[]{11,13},last.kidnaps);
            Assert.AreEqual(0,v.Authority.GetInGameGoldForPlayerSlot(2));
        }
    }
}
