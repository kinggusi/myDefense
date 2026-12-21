using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MyDefense.Battle;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor
{
    public static partial class ShowroomGrowthTrial
    {
        const string SunMenu = "MyDefense/Balance Lab/태양 20·30 보스 (공명 vs 납치)";
        const int SunLevel = 50;

        [MenuItem(SunMenu, true)]
        static bool CanCompareSun() => Available();

        [MenuItem(SunMenu)]
        static void CompareSun()
        {
            if (EditorUtility.DisplayDialog("태양 Lv.50 · 단축안 비교",
                "기존 보드와 측정을 초기화합니다. 앞선 웨이브는 전원 처치 수입으로 가정하고 20·30 보스만 각 전략별 3회 전투합니다. Console [SunAB]에서 결과를 확인하세요.",
                "비교 시작","취소")) RunSunComparison(Current.Settings.serverPort);
        }

        public static void RunSunComparison(int port)
        {
            Check(Available() && port > 0 && port <= 65535, "자유 실험과 로컬 서버를 확인하세요.");
            owner = Current;
            owner.GrowthTrialActive = true;
            Results = "";
            owner.StartCoroutine(Guard(ComparePairs(owner, port), owner.Settings.Copy()));
        }

        public readonly struct Spending
        {
            public readonly int Draws, Resonance, Left;
            public Spending(int draws, int resonance, int left)
            {
                Draws = draws;
                Resonance = resonance;
                Left = left;
            }
        }

        // Look only at the current prefix. Saving for the next upgrade blocks further draws.
        public static Spending PlanSpending(CanonicalBalanceBundle data, int gold, int[] mythicsByDraw, bool defer)
        {
            Check(data != null && gold >= 0 && mythicsByDraw != null && mythicsByDraw.Length > 0
                && mythicsByDraw.All(n => n >= 0 && n <= 24), "성장 예산 또는 기록 오류");
            int draws = 0, level = 0;
            while (true)
            {
                int mythics = mythicsByDraw[draws];
                int target = ResonanceGoal(mythics,5,defer);
                if (level < target)
                {
                    Check(data.Resonance.TryGet(CanonicalResonanceTrack.MYTHIC, level+1, out var row)
                        && row.RequiredGold > 0, "신화 공명 비용 누락");
                    if (gold < row.RequiredGold) break;
                    gold -= row.RequiredGold;
                    level++;
                    continue;
                }
                if (draws == mythicsByDraw.Length-1) break;
                Check(data.Summon.TryGetCost(draws, out int cost) && cost > 0, "납치 비용 누락");
                if (gold < cost) break;
                gold -= cost;
                draws++;
            }
            return new Spending(draws,level,gold);
        }

        // A tape records the fully merged board after each paid draw. Both strategies
        // see the exact same rolls, candidates, DNA and placement up to their shared draw count.
        sealed class DrawTape
        {
            public readonly List<ShowroomBoardExport[]> Boards = new();
            public readonly List<int> Costs = new();

            public Spending Choose(CanonicalBalanceBundle data, int gold, bool defer) =>
                PlanSpending(data,gold,Boards.Select(rows => rows.Count(b => b.grade == 4)).ToArray(),defer);
        }

        static IEnumerator RecordTape(BattleBalanceShowroom v, CanonicalBalanceBundle data, int p, DrawTape tape)
        {
            var pilot = new Pilot(v,p,data);
            var a = v.Authority;
            while (true)
            {
                int actions = 0;
                while (pilot.Act(1,0,false))
                {
                    Check(++actions <= 24,"합성 반복 중단");
                    yield return null;
                }
                var rows = v.ExportSnapshot().board.Where(b => b.player == p).ToArray();
                Check(a.GetKidnapCount(p) == tape.Boards.Count && !a.IsMythicChoiceActive(p), "납치 기록 불일치");
                tape.Boards.Add(rows);
                tape.Costs.Add(a.GetInGameGoldSpentForPlayerSlot(p));
                if (rows.Length == 24) yield break;
                Check(data.Summon.TryGetCost(a.GetKidnapCount(p),out int cost) && cost > 0, "납치 비용 확인 실패");
                if (a.GetInGameGoldForPlayerSlot(p) < cost) yield break;
                Check(a.TryProgressKidnap(p),"납치 기록 생성 실패");
                yield return null;
            }
        }

        static string RestorePlan(BattleBalanceShowroom v, DrawTape tape, int player, Spending plan)
        {
            var a = v.Authority;
            var units = tape.Boards[plan.Draws];
            var lane = player == 1 ? LaneType.Player1Lane : LaneType.Player2Lane;
            int cost = tape.Costs[plan.Draws];
            Check(cost == 0 || a.TrySpendGold(lane,cost,out _),"납치 예산 차감 실패");
            foreach (var b in units)
                Check(a.TryBalanceShowroomSpawn(player,b.slot,b.alienId,b.dna,b.injector),"비교 보드 복원 실패");
            for (int i = 0; i < plan.Resonance; i++)
                Check(a.TryTrialResonance(player,CanonicalResonanceTrack.MYTHIC),"비교 공명 적용 실패");
            Check(a.GetInGameGoldForPlayerSlot(player) == plan.Left,"비교 잔액 불일치");
            return $"P{player}={plan.Draws}/{plan.Resonance}/{plan.Left}/{units.Length}/{units.Count(b=>b.grade==4)}";
        }

        static IEnumerator ComparePairs(BattleBalanceShowroom v, int port)
        {
            var loaded = CanonicalBalanceLoader.Load(new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping());
            Check(loaded.IsValid, "태양 비교 데이터 확인 실패");
            var data = loaded.Bundle;
            var rewards = KillRewards(data);
            int BudgetBefore(int w) => BattleWaveStateAuthority.DefaultInitialInGameGold + rewards.Take(w).Sum();

            for (int pair = 1; pair <= 3; pair++)
            {
                var setup = Prepare(v,port,"SUN",SunLevel,BudgetBefore(30));
                while (setup.MoveNext()) yield return setup.Current;
                var tapes = new[] {new DrawTape(), new DrawTape()};
                for (int p = 1; p <= 2; p++)
                {
                    var record = RecordTape(v,data,p,tapes[p-1]);
                    while (record.MoveNext()) yield return record.Current;
                }
                foreach (int wave in new[] {20,30})
                {
                    int budget = BudgetBefore(wave);
                    Check(ShowroomWavePlan.TryPreview(data,"SUN",wave,true,out var boss)
                        && boss.Count == 1 && boss.BossSeconds > 0, "태양 보스 누락");
                    for (int side = 0; side < 2; side++)
                    {
                        bool defer = (side + pair) % 2 == 0;
                        var plans = tapes.Select(t => t.Choose(data,budget,defer)).ToArray();
                        setup = Prepare(v,port,"SUN",SunLevel,budget);
                        while (setup.MoveNext()) yield return setup.Current;
                        var a = v.Authority;
                        string one = RestorePlan(v,tapes[0],1,plans[0]);
                        string two = RestorePlan(v,tapes[1],2,plans[1]);
                        v.Board.RefreshBalanceShowroomStats();
                        yield return null;
                        var before = v.ExportSnapshot();
                        var expected = tapes.SelectMany((t,i) => t.Boards[plans[i].Draws]).ToArray();
                        Check(before.mapId == "SUN" && before.board.Length == expected.Length
                            && before.board.Zip(expected, (b,e) => b.player == e.player && b.slot == e.slot
                                && b.alienId == e.alienId && b.dna == e.dna && b.mutationState == e.mutationState
                                && (b.injector || (!b.manual && b.statsSource == ShowroomUnitTuning.Server && b.level == SunLevel)))
                                .All(same => same), "태양 보드 또는 서버 레벨 불일치");
                        Check(v.ConfigureWaves(wave,true),"보스 시작 조건 불일치");
                        v.StartWaves();
                        Check(v.CanonicalWavesStarted,"보스 시작 실패");
                        var metrics = v.Metrics;
                        double deadline = Time.realtimeSinceStartupAsDouble + 75;
                        while (a.MatchState == MatchState.RUNNING && a.HighestClearedWave < wave)
                        {
                            Check(Time.realtimeSinceStartupAsDouble < deadline && Mathf.Approximately(Time.timeScale,1f),
                                "보스 시계 오류");
                            yield return null;
                        }
                        var end = v.ExportSnapshot();
                        bool win = a.HighestClearedWave == wave;
                        Check(end.session == before.session && end.wave == wave && end.startingWave == wave
                            && end.wavePlanVersion == "SHORT_V1" && metrics == v.Metrics
                            && (win ? end.kills == 1 : a.MatchState == MatchState.FAILED && end.kills == 0)
                            && end.board.Select(b => JsonUtility.ToJson(b)).SequenceEqual(before.board.Select(b => JsonUtility.ToJson(b))),
                            "보스 결과 또는 보드 변경 오류");
                        string line = $"pair={pair} W{wave} {(defer ? "B" : "A")} {(win ? "PASS" : "FAIL")} " +
                            $"sec={(win ? end.meanTtk : end.seconds):F2} damage={end.damage:F1} hp={boss.TeamHp:F1} {one} {two}";
                        Results += line + "\n";
                        Debug.Log("[SunAB] " + line);
                    }
                }
            }
            // Both checkpoints are non-terminal. Don't leave the next wave running.
            var rebuild = v.RebuildSession();
            while (!rebuild.IsCompleted) yield return null;
            Check(rebuild.IsCompletedSuccessfully && v.Free && !v.CanonicalWavesStarted, "실험 종료 후 재설정 실패");
        }
    }
}
