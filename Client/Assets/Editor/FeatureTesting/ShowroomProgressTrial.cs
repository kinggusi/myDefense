using System;
using System.Collections;
using System.Linq;
using MyDefense.Battle;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Runtime;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor
{
    public static partial class ShowroomGrowthTrial
    {
        const string Full = "MyDefense/Balance Lab/자동 성장 (단축안 1~80 실전 진행)";
        const string Deferred30 = "MyDefense/Balance Lab/태양 Lv.30 (단축안 1~80 납치 우선)";
        const string Deferred40 = "MyDefense/Balance Lab/태양 Lv.40 (단축안 1~80 납치 우선)";
        const string Deferred = "MyDefense/Balance Lab/태양 Lv.50 (단축안 1~80 납치 우선)";
        const string Late = "MyDefense/Balance Lab/후반 3행성 (단축안 1~80 납치 우선)/";
        const string Budget = "MyDefense/Balance Lab/자동 성장 (전원 처치 가정 후 W80 전투)";
        const string Investment = "MyDefense/Balance Lab/태양 W1~80 투자 비교 (공명 5 vs 4)";

        [MenuItem(Investment, true)]
        [MenuItem(Full, true)]
        [MenuItem(Deferred30, true)]
        [MenuItem(Deferred40, true)]
        [MenuItem(Deferred, true)]
        [MenuItem(Late + "금성", true)]
        [MenuItem(Late + "수성", true)]
        [MenuItem(Late + "태양", true)]
        [MenuItem(Budget, true)]
        static bool ProgressAvailable() => Available();

        [MenuItem(Full)]
        static void FullMenu() => ConfirmProgress(false);

        [MenuItem(Deferred30)]
        static void Deferred30Menu() => ConfirmDeferred(30);

        [MenuItem(Deferred40)]
        static void Deferred40Menu() => ConfirmDeferred(40);

        [MenuItem(Deferred)]
        static void DeferredMenu() => ConfirmDeferred(SunLevel);

        [MenuItem(Late + "금성")]
        static void VenusMenu() => ConfirmLatePlanet("VENUS", "금성");

        [MenuItem(Late + "수성")]
        static void MercuryMenu() => ConfirmLatePlanet("MERCURY", "수성");

        [MenuItem(Late + "태양")]
        static void LateSunMenu() => ConfirmLatePlanet("SUN", "태양");

        [MenuItem(Investment)]
        static void InvestmentMenu()
        {
            if (EditorUtility.DisplayDialog("태양 Lv.40 · 단축안 연속 성장 2전",
                "임시 보드와 측정을 초기화합니다. 첫 신화는 공명 2, 두 번째부터 공명 5 또는 4까지 올린 뒤 납치합니다. 각 판은 독립 추첨이며 1배속으로 패배 또는 W80까지 진행합니다. Console [Progress]·[ProgressBoard], 중단은 Play 종료입니다.",
                "비교 시작", "취소")) RunSunInvestmentComparison(Current.Settings.serverPort);
        }

        static void ConfirmLatePlanet(string map, string name)
        {
            var row = LatePlanetCase(map);
            if (EditorUtility.DisplayDialog($"{name} Lv.{row.Level} · 납치 우선",
                $"임시 보드와 측정을 초기화하고 1웨이브부터 1배속으로 진행합니다. 신화 1기일 때 공명 2단계 후 납치, 2기부터 공명 {row.Resonance}단계를 우선합니다. Console [Progress] LIVE_B, 중단은 Play 종료입니다.",
                "시작", "취소")) RunLatePlanet(Current.Settings.serverPort, map);
        }

        static void ConfirmDeferred(int level)
        {
            if (EditorUtility.DisplayDialog($"태양 Lv.{level} · 납치 우선",
                "현재 임시 보드와 측정을 초기화하고 1배속으로 진행합니다. 신화 1기일 때 공명 2단계 후 납치, 2기부터 공명 5단계를 우선합니다. Console [Progress] LIVE_B, 중단은 Play 종료입니다.",
                "시작","취소")) RunSunDeferred(Current.Settings.serverPort,level);
        }

        [MenuItem(Budget)]
        static void BudgetMenu() => ConfirmProgress(true);

        static void ConfirmProgress(bool budget)
        {
            var v = Current;
            string mode = budget ? "1~79는 전원 처치 골드만 지급하고 80부터 전투합니다."
                : "1웨이브부터 패배 또는 클리어까지 1배속으로 전투합니다.";
            if (!EditorUtility.DisplayDialog("자동 성장", $"{v.Settings.mapId} Lv.{v.Settings.accountLevel} · {mode}\n보드와 측정이 초기화됩니다. 결과는 Console [Progress], 중단은 Play 종료입니다.", "시작", "취소")) return;
            RunProgress(v.Settings.serverPort, v.Settings.mapId, v.Settings.accountLevel, budget);
        }

        public static void RunProgress(int port, string map, int level, bool budget)
            => StartProgress(port,map,level,budget,false);

        public static void RunSunDeferred(int port) => RunSunDeferred(port,SunLevel);

        public static void RunSunDeferred(int port, int level) => StartProgress(port,"SUN",level,false,true);

        public static (string Map, int Level, int Resonance) LatePlanetCase(string map)
        {
            if (map != "VENUS" && map != "MERCURY" && map != "SUN")
                throw new ArgumentOutOfRangeException(nameof(map), map, "금성·수성·태양만 선택할 수 있습니다.");
            var row = MixedRouteCases.Single(c => c.Map == map);
            Check(row.Resonance == RouteCases.Single(c => c.Map == map).Resonance, "고정 보드와 연속 진행 공명 상한 불일치");
            return row;
        }

        public static void RunLatePlanet(int port, string map)
            => StartProgress(port, map, LatePlanetCase(map).Level, budget: false, defer: true);

        public static void RunSunInvestmentComparison(int port)
            => StartProgress(port, "SUN", LatePlanetCase("SUN").Level, budget: false, defer: true, compare: true);

        static void StartProgress(int port, string map, int level, bool budget, bool defer, bool compare = false)
        {
            Check(Available() && port > 0 && port <= 65535 && level >= 1 && level <= 50
                && PlanetContentCatalog.CanonicalMapIds.Contains(map), "실전형 쇼룸 자유 실험, 서버와 행성·레벨을 확인하세요.");
            owner = Current;
            owner.GrowthTrialActive = true;
            Results = "";
            var trial = compare ? CompareInvestments(owner, port, map, level) : Progress(owner,port,map,level,budget,defer);
            owner.StartCoroutine(Guard(trial, owner.Settings.Copy()));
        }

        public static int[] InvestmentCaps => new[] { 5, 4 };

        static IEnumerator CompareInvestments(BattleBalanceShowroom v, int port, string map, int level)
        {
            foreach (int cap in InvestmentCaps)
            {
                var trial = Progress(v, port, map, level, budget: false, defer: true, investmentCap: cap);
                while (trial.MoveNext()) yield return trial.Current;
            }
            var reset = v.RebuildSession();
            while (!reset.IsCompleted) yield return null;
            Check(reset.IsCompletedSuccessfully && v.Free && !v.CanonicalWavesStarted, "투자 비교 후 초기화 실패");
        }

        // Snapshot by slot, not by the pilot's preferred attack order. Preserve empty tiles and injectors.
        public static string InvestmentBoard(ShowroomBoardExport[] board)
        {
            var slots = new string[48];
            foreach (var unit in board)
            {
                Check(unit.player >= 1 && unit.player <= 2 && unit.slot >= 0 && unit.slot < 24, "보드 위치 오류");
                int index = (unit.player - 1) * 24 + unit.slot;
                Check(slots[index] == null && (unit.injector ? unit.alienId == 0 && !string.IsNullOrEmpty(unit.dna)
                    : unit.alienId > 0), "중복 슬롯 또는 유닛 오류");
                slots[index] = (unit.injector ? "I" : unit.alienId.ToString())
                    + (string.IsNullOrEmpty(unit.dna) ? "" : ":" + unit.dna);
            }
            string Row(int start) => string.Join(",", slots.Skip(start).Take(24).Select(s => s ?? "0"));
            return $"P1={Row(0)} P2={Row(24)}";
        }

        public static int ResonanceGoal(int mythics, int cap, bool defer)
            => mythics == 0 ? 0 : defer && mythics == 1 ? Math.Min(2,cap) : cap;

        // Project income only. No boss rewards before that boss dies, no extra income from traits.
        public static int[] KillRewards(CanonicalBalanceBundle bundle)
        {
            var rewards = new int[ShowroomWavePlan.LastWave + 1];
            foreach (var wave in bundle.Waves.All.Where(w => w.Enabled))
            {
                int index = wave.Wave;
                Check(index > 0 && index < rewards.Length && rewards[index] == 0, "중복/범위 밖 웨이브");
                foreach (var row in bundle.WaveSpawns.GetByGroup(wave.SpawnGroupId))
                {
                    Check(bundle.Monsters.TryGet(row.MonsterId, out var spec) && spec.Enabled, "몬스터 데이터 누락");
                    int lanes = row.LanePolicy == CanonicalLanePolicy.BOSS_SHARED ? 1 : 2;
                    rewards[index] = checked(rewards[index] + spec.KillGold * lanes * row.SpawnCountPerField);
                }
            }
            Check(rewards.Skip(1).All(g => g > 0), "웨이브 수입 누락");
            return rewards;
        }

        sealed class Pilot
        {
            readonly BattleWaveStateAuthority a;
            readonly int p;
            readonly int[] slots;
            readonly CanonicalBalanceBundle data;
            readonly ShowroomBatchOptions options;
            int firstMythic;
            public int Merges { get; private set; }
            public int Injectors { get; private set; }
            public int Mutations { get; private set; }
            public int Mythics { get; private set; }
            public int FreeRerolls { get; private set; }
            public int UpgradeGold { get; private set; }
            public Pilot(BattleBalanceShowroom v, int player, CanonicalBalanceBundle bundle, ShowroomBatchOptions batch = null)
            {
                a = v.Authority;
                p = player;
                slots = Slots(v,p);
                data = bundle;
                options = batch;
            }

            int Grade(int slot) => a.GetBoardGrade(p,slot);
            long Alien(int slot) => a.GetBoardAlienId(p,slot);
            int GoldLeft => a.GetInGameGoldForPlayerSlot(p);
            int Resonance => a.GetResonanceLevel(p,CanonicalResonanceTrack.MYTHIC);
            bool Eliminated => p == 1 ? a.Player1Eliminated : a.Player2Eliminated;

            public bool Act(int wave, int target, bool allowKidnap = true, bool defer = false)
            {
                if (Eliminated) return false;
                if (a.IsMythicChoiceActive(p))
                {
                    if (options?.autoFreeReroll == true && a.CanProgressFreeReroll(p))
                    {
                        Check(a.TryProgressFreeReroll(p), "무료 신화 리롤 또는 잔액 검증 실패");
                        FreeRerolls++;
                        return true;
                    }
                    int choice = Enumerable.Range(0,3).OrderBy(i => a.IsMythicCandidateLocked(p,i))
                        .ThenBy(i => a.GetMythicChoiceCandidate(p,i)).First();
                    Check(a.TryProgressChoice(p,choice), "신화 선택 실패");
                    Mythics++;
                    if (firstMythic == 0) firstMythic = wave;
                    return true;
                }

                int injector = options?.autoInject == false ? -1 : Array.FindIndex(slots, i => a.IsBoardInjector(p,i));
                if (injector >= 0)
                {
                    int to = slots.Where(i => Alien(i) > 0 && !a.IsBoardMutationSealed(p,i))
                        .OrderBy(i => !string.IsNullOrEmpty(a.GetBoardMutationType(p,i)))
                        .ThenByDescending(Grade).DefaultIfEmpty(-1).First();
                    if (to >= 0)
                    {
                        Check(a.TryProgressInjector(p,slots[injector],to), "인젝터 사용 실패");
                        Injectors++;
                        return true;
                    }
                }

                // Prefer the tile nearer the shared lane. Do not discard units to make space.
                bool hasSpace = slots.Any(i => !a.IsBoardOccupied(p,i));
                for (int i = 0; i < slots.Length; i++)
                {
                    int to = slots[i];
                    long id = Alien(to);
                    if (id <= 0 || Grade(to) >= 4) continue;
                    if (options?.DeferEarlyMerge(wave,Grade(to),hasSpace) == true) continue;
                    for (int j = i+1; j < slots.Length; j++)
                    {
                        int from = slots[j];
                        if (Alien(from) != id || Grade(from) != Grade(to)) continue;
                        Check(a.TryProgressMerge(p,from,to), "합성 실패");
                        Merges++;
                        return true;
                    }
                }

                int mythics = slots.Count(i => Grade(i) == 4 && Alien(i) > 0);
                if (options?.autoMutate == true && mythics > 0)
                {
                    foreach (int i in slots)
                    {
                        if (Grade(i) != 4 || !a.TryGetMutationAction(p,i,out bool initial,out int mutationCost) || !initial) continue;
                        if (GoldLeft < mutationCost) return false;
                        Check(a.TryProgressMutation(p,i), "신화 변이 실패");
                        Mutations++;
                        return true;
                    }
                }
                if (Resonance < ResonanceGoal(mythics,target,defer))
                {
                    Check(data.Resonance.TryGet(CanonicalResonanceTrack.MYTHIC,Resonance+1,out var upgrade), "공명 비용 누락");
                    if (GoldLeft < upgrade.RequiredGold) return false;
                    Check(a.TryProgressResonance(p,CanonicalResonanceTrack.MYTHIC), "공명 실패");
                    UpgradeGold += upgrade.RequiredGold;
                    return true;
                }
                if (!allowKidnap || !hasSpace) return false;
                Check(data.Summon.TryGetCost(a.GetKidnapCount(p),out int cost), "납치 비용 누락");
                if (GoldLeft < cost) return false;
                Check(a.TryProgressKidnap(p), "P" + p + " 납치 실패");
                return true;
            }

            public string Read()
            {
                int earned = a.GetInGameGoldEarnedForPlayerSlot(p), spent = a.GetInGameGoldSpentForPlayerSlot(p);
                Check(BattleWaveStateAuthority.DefaultInitialInGameGold + earned - spent == GoldLeft, "골드 장부 불일치");
                var grades = new int[5];
                foreach (int i in slots) if (Alien(i) > 0) grades[Grade(i)]++;
                var mythics = slots.Where(i => Grade(i) == 4).Select(Alien);
                return $"P{p} earned={earned} spent={spent} left={GoldLeft} kidnap={a.GetKidnapCount(p)} " +
                    $"merge={Merges} injector={Injectors} res={Resonance} first={firstMythic} " +
                    $"grades={string.Join("/",grades)} ids={string.Join(",",mythics)} out={Eliminated}";
            }
        }

        static IEnumerator Progress(BattleBalanceShowroom v, int port, string map, int level, bool budget, bool defer,
            int? investmentCap = null)
        {
            string mode = investmentCap.HasValue ? $"INVEST_R{investmentCap}" : budget ? "PROJECTED" : defer ? "LIVE_B" : "LIVE";
            var loaded = CanonicalBalanceLoader.Load(new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping());
            Check(loaded.IsValid, "밸런스 데이터 불일치");
            var rewards = KillRewards(loaded.Bundle);
            var setup = Prepare(v,port,map,level,BattleWaveStateAuthority.DefaultInitialInGameGold);
            while (setup.MoveNext()) yield return setup.Current;
            var a = v.Authority;
            var pilots = new[] {new Pilot(v,1,loaded.Bundle),new Pilot(v,2,loaded.Bundle)};
            int target = investmentCap ?? RouteCases.Single(c => c.Map == map).Resonance;
            if (investmentCap.HasValue)
            {
                var initial = v.ExportSnapshot();
                Check(initial.board.Length == 0 && initial.kills == 0 && initial.damage == 0
                    && initial.player1MythicResonance == 0 && initial.player2MythicResonance == 0
                    && a.GetKidnapCount(1) == 0 && a.GetKidnapCount(2) == 0, "투자 비교 초기화 오류");
            }
            void Log(int wave, string phase)
            {
                var line = $"{mode} {map} Lv{level} W{wave} {phase} sec={v.Elapsed:F1} kills={v.Metrics.Kills} " +
                    $"damage={v.Metrics.Damage:F1} cleared={a.HighestClearedWave} " +
                    pilots[0].Read() + " | " + pilots[1].Read();
                Results += line + "\n";
                Debug.Log("[Progress] " + line);
            }
            bool Act(int wave) => pilots[0].Act(wave,target,defer:defer) | pilots[1].Act(wave,target,defer:defer);

            int start = budget ? ShowroomWavePlan.LastWave : 1;
            for (int wave = 1; wave <= start; wave++)
            {
                int turns = 0;
                while (Act(wave))
                {
                    Check(++turns < 100, "성장 행동 반복 한도 초과");
                    yield return null;
                }
                if (wave == 1 || wave % 10 == 0) Log(wave,"ENTRY");
                if (wave == start) break;
                // Only the explicitly labelled projection skips combat. Never credit the final boss in advance.
                bool boss = loaded.Bundle.Waves.All.Single(w => w.Enabled && w.Wave == wave).IsBossWave;
                Check(a.TryAwardCooperativeKillGold(boss ? BattleMonsterLanePolicy.BOSS_SHARED :
                    BattleMonsterLanePolicy.EACH_FIELD, rewards[wave]), "가정 수입 반영 실패");
            }
            var before = v.ExportSnapshot();
            Check(before.mapId == map && before.board.Length > 0 && before.board.Where(b => !b.injector)
                .All(b => !b.manual && b.statsSource == ShowroomUnitTuning.Server && b.level == level), "초기 보드 오류");
            Check(v.ConfigureWaves(start,true), "웨이브 설정 실패");
            v.StartWaves();
            Check(v.CanonicalWavesStarted, "웨이브 시작 실패");
            var metrics = v.Metrics;
            float next = 0, lastProgress = 0, damage = 0;
            int lastWave = start;
            while (a.MatchState == MatchState.RUNNING)
            {
                Check(v.Metrics == metrics && v.Authority == a && Mathf.Approximately(Time.timeScale,1f)
                    && v.Elapsed < 5400f, "전투 조건 변경 또는 90분 초과");
                int wave = a.CurrentWave;
                if (wave > lastWave)
                {
                    lastWave = wave;
                    lastProgress = v.Elapsed;
                    if (wave % 10 == 0 || wave % 10 == 1) Log(wave, "ENTRY");
                    if (investmentCap.HasValue && wave == 60)
                    {
                        var snapshot = v.ExportSnapshot();
                        Check(snapshot.board.Where(b => !b.injector).All(b => !b.manual
                            && b.statsSource == ShowroomUnitTuning.Server && b.level == level), "W60 서버 수치 오류");
                        string line = $"{mode} {map} Lv{level} W60 BOARD " + InvestmentBoard(snapshot.board);
                        Results += line + "\n";
                        Debug.Log("[ProgressBoard] " + line);
                    }
                }
                if (metrics.Damage != damage)
                {
                    damage = metrics.Damage;
                    lastProgress = v.Elapsed;
                }
                if (!budget && wave >= 1 && a.HighestClearedWave < ShowroomWavePlan.LastWave && v.Elapsed >= next)
                {
                    if (Act(wave)) lastProgress = v.Elapsed;
                    next = v.Elapsed + .35f;
                }
                Check(v.Elapsed - lastProgress < 120f, "120초 동안 웨이브·피해·성장 변화 없음. 자동 행동만 중지합니다.");
                yield return null;
            }
            yield return null;
            var end = v.ExportSnapshot();
            Check(end.session == before.session && end.startingWave == start && end.wavePlanVersion == "SHORT_V1"
                && (a.MatchState == MatchState.CLEARED || a.MatchState == MatchState.FAILED), "전투 종료 정보 불일치");
            Log(lastWave, a.MatchState.ToString());
        }
    }
}
