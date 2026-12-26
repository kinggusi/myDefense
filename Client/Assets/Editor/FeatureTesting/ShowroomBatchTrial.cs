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
    [Serializable]
    public sealed class ShowroomBatchOptions
    {
        public int runs = 10, speed = 1, resonance = 5;
        public bool compact = true, autoMutate = true, autoInject = true;
        public bool autoFreeReroll;
        public bool preserveEarlyDamage;

        public bool DeferEarlyMerge(int wave, int grade, bool hasSpace) =>
            preserveEarlyDamage && hasSpace && wave >= 1 && wave <= 10 && (grade == 0 || grade == 1);

        public bool Valid => (runs == 1 || runs == 10 || runs == 50 || runs == 100)
            && (speed == 1 || speed == 2 || speed == 4) && resonance >= 0 && resonance <= 5;
        public ShowroomBatchOptions Copy() => (ShowroomBatchOptions)MemberwiseClone();
    }

    [Serializable]
    public sealed class ShowroomBatchResult
    {
        public ShowroomMetricsExport snapshot;
        public string battleHash;
        public bool cleared;
        public int reachedWave;
        public int[] mythics, spent, earned, kidnaps, merges, injectors, mutations, upgradeGold;
        public int[] freeRerolls = new int[2];
        public ShowroomBatchReplay replay;
    }

    // A board checkpoint, not a save state. The enemies, cooldowns and random stream restart.
    [Serializable]
    public sealed class ShowroomBatchReplay
    {
        public int schema = 1, wave;
        public string stamp;
        public string balanceVersion, contentHash, battleVersion, battleHash;
        public ShowroomBatchOptions options;
        public BattleBalanceShowroomSettings settings;
        public ShowroomBoardExport[] board;
        public int[] resonance, gold, kidnaps;

        public bool Matches(string version, string hash, string battle, string battleDigest)
        {
            if (schema != 1 || wave < 1 || wave > ShowroomWavePlan.LastWave || options == null || !options.Valid
                || string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(battleDigest)
                || balanceVersion != version || contentHash != hash || battleVersion != battle || battleHash != battleDigest
                || settings == null || !settings.useGrowthProfiles || settings.realRules || !settings.Validate(out _)
                || board == null || board.Length > 48 || resonance?.Length != 2 || gold?.Length != 2 || kidnaps?.Length != 2
                || resonance.Any(v => v < 0 || v > options.resonance) || gold.Any(v => v < 0)
                || kidnaps.Any(v => v < 0 || v > 1000000)) return false;
            var taken = new bool[48];
            foreach (var item in board)
            {
                if (item == null || item.player < 1 || item.player > 2 || item.slot < 0 || item.slot >= 24
                    || item.manual || (item.injector ? item.alienId != 0 || string.IsNullOrEmpty(item.dna) : item.alienId <= 0))
                    return false;
                int index = (item.player - 1) * 24 + item.slot;
                if (taken[index]) return false;
                taken[index] = true;
            }
            return true;
        }
    }

    public static partial class ShowroomGrowthTrial
    {
        public static string BatchStatus { get; private set; } = "";
        public static bool BatchRunning { get; private set; }
        static bool stopRequested;
        static BattleBalanceShowroomSettings priorControls;
        static float priorSpeed;

        public static void StartBatch(ShowroomBatchOptions options, Action<ShowroomBatchResult> completed,
            ShowroomBatchReplay replay = null)
        {
            Check(Available() && !BatchRunning, "실전형 쇼룸 자유 실험에서 1배속으로 시작하세요.");
            Check(options?.Valid == true && completed != null, "회차, 배속, 공명, 결과 처리를 확인하세요.");
            var v = Current;
            var a = v.Authority;
            if (replay != null)
            {
                replay = JsonUtility.FromJson<ShowroomBatchReplay>(JsonUtility.ToJson(replay));
                Check(replay.Matches(a.Executor.CanonicalBalanceVersion, a.Executor.CanonicalContentHash,
                    a.Executor.BattleContentVersion, a.Executor.BattleContentHash), "재현 데이터 손상 또는 밸런스 버전 불일치");
            }
            var plan = (replay?.options ?? options).Copy();
            plan.speed = options.speed;
            if (replay != null) plan.runs = 1;
            var controls = (replay?.settings ?? v.Settings).Copy();
            controls.serverPort = v.Settings.serverPort; // Never trust a stored network endpoint.
            controls.realRules = false;
            controls.startingGold = BattleWaveStateAuthority.DefaultInitialInGameGold;
            controls.dna = "NONE";
            Check(controls.useGrowthProfiles, "P1·P2 성장 조건을 먼저 켜세요.");
            Check(controls.Validate(out string error), error);
            priorControls = v.Settings.Copy();
            priorSpeed = Time.timeScale;
            owner = v;
            BatchRunning = v.GrowthTrialActive = true;
            stopRequested = false;
            BatchStatus = "성장 조건 준비 중";
            AssemblyReloadEvents.beforeAssemblyReload += AbortBatch;
            EditorApplication.playModeStateChanged += BatchPlayMode;
            EditorApplication.update += CheckBatchOwner;
            v.StartCoroutine(BatchGuard(BatchSessions(v, controls, plan, completed, replay)));
        }

        public static void StopBatch()
        {
            if (!BatchRunning) return;
            stopRequested = true;
            Time.timeScale = priorSpeed;
            BatchStatus = "중단 요청 · 진행 중인 회차는 집계하지 않습니다";
        }

        static void CheckBatchOwner()
        {
            if (!owner || !owner.isActiveAndEnabled) AbortBatch();
        }
        static void BatchPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) AbortBatch();
        }
        static void AbortBatch()
        {
            if (!BatchRunning) return;
            BatchStatus = "중단됨";
            FinishBatch();
        }
        static void FinishBatch()
        {
            if (!BatchRunning) return;
            Time.timeScale = priorSpeed;
            AssemblyReloadEvents.beforeAssemblyReload -= AbortBatch;
            EditorApplication.playModeStateChanged -= BatchPlayMode;
            EditorApplication.update -= CheckBatchOwner;
            BatchRunning = false;
            if (owner) owner.FinishGrowthTrial(priorControls);
            priorControls = null;
            owner = null;
        }

        // Drive nested iterators explicitly so failures reach this one cleanup boundary.
        static IEnumerator BatchGuard(IEnumerator batch)
        {
            try
            {
                while (BatchRunning && !stopRequested)
                {
                    bool more;
                    try { more = batch.MoveNext(); }
                    catch (Exception ex)
                    {
                        BatchStatus = "측정 중단: " + ex.Message;
                        Debug.LogWarning("[ShowroomBatch] " + ex);
                        break;
                    }
                    if (!more) break;
                    yield return batch.Current;
                }
                if (stopRequested) BatchStatus = "중단됨 · 완료한 회차만 저장";
            }
            finally { FinishBatch(); }
        }

        static IEnumerator BatchSessions(BattleBalanceShowroom v, BattleBalanceShowroomSettings settings,
            ShowroomBatchOptions plan, Action<ShowroomBatchResult> completed, ShowroomBatchReplay replay)
        {
            var loaded = CanonicalBalanceLoader.Load(new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping());
            Check(loaded.IsValid, "전투 밸런스 데이터 오류");
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(settings), v.Settings);
            if (!v.GrowthReady(out _))
            {
                Check(v.FetchGrowthLevels(), "성장 정보 조회 실패: " + v.Status);
                while (v.TrialFetching) yield return null;
            }
            Check(v.GrowthReady(out var reason), reason);
            for (int run = 1; run <= plan.runs; run++)
            {
                string caption = $"{settings.mapId} · {run}/{plan.runs} · {plan.speed}배속";
                BatchStatus = caption + " · 세션 준비";
                var old = v.Authority;
                var build = v.RebuildSession();
                double deadline = Time.realtimeSinceStartupAsDouble + 45;
                while (!build.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Check(build.IsCompletedSuccessfully && v.Free && v.Authority != old, "새 세션을 만들 수 없습니다: " + v.Status);
                yield return null;
                if (replay == null && plan.runs > 1)
                    Check(v.Authority.Executor.TrySetTrialDrawIndex(run - 1), "회차별 납치 순서 설정 실패");
                var trial = BatchFight(v, loaded.Bundle, settings, plan, caption, completed, replay);
                while (trial.MoveNext()) yield return trial.Current;
                Time.timeScale = priorSpeed;
                if (stopRequested) yield break;
            }
            BatchStatus = replay != null ? "실패 웨이브 재전투 종료" : $"{settings.mapId} · {plan.runs}회 완료";
        }

        static int[] Pair(Func<int,int> read) => new[] {read(1),read(2)};

        static ShowroomBatchReplay Checkpoint(BattleBalanceShowroom v, BattleBalanceShowroomSettings settings,
            ShowroomBatchOptions plan, int wave)
        {
            var a = v.Authority;
            return new ShowroomBatchReplay
            {
                wave = wave, settings = settings.Copy(), options = plan.Copy(), board = v.ExportSnapshot().board,
                balanceVersion = a.Executor.CanonicalBalanceVersion, contentHash = a.Executor.CanonicalContentHash,
                battleVersion = a.Executor.BattleContentVersion, battleHash = a.Executor.BattleContentHash,
                gold = Pair(a.GetInGameGoldForPlayerSlot), kidnaps = Pair(a.GetKidnapCount),
                resonance = Pair(p => a.GetResonanceLevel(p,CanonicalResonanceTrack.MYTHIC))
            };
        }

        // Allow frame/tick quantization, but never silently record a run on two different clocks.
        internal static bool TrialClockMatches(double elapsed, int ticks, float secondsPerTick) =>
            elapsed >= 0 && ticks >= 0 && secondsPerTick > 0 && Math.Abs(elapsed - ticks * (double)secondsPerTick) <= 1;

        static IEnumerator BatchFight(BattleBalanceShowroom v, CanonicalBalanceBundle bundle,
            BattleBalanceShowroomSettings settings, ShowroomBatchOptions plan, string caption,
            Action<ShowroomBatchResult> completed, ShowroomBatchReplay replay)
        {
            var a = v.Authority;
            int first = replay?.wave ?? 1;
            var pilots = new[] {new Pilot(v,1,bundle,plan), new Pilot(v,2,bundle,plan)};
            bool Act(int w) => pilots[0].Act(w,plan.resonance,defer:true) | pilots[1].Act(w,plan.resonance,defer:true);
            if (replay != null)
            {
                Check(replay.Matches(a.Executor.CanonicalBalanceVersion,a.Executor.CanonicalContentHash,
                    a.Executor.BattleContentVersion,a.Executor.BattleContentHash), "새 세션의 밸런스 버전 불일치");
                for (int i = 0; i < 2; i++)
                    Check(a.TryRestoreTrialEconomy(i+1,replay.gold[i],replay.kidnaps[i],replay.resonance[i]), "재현 골드·공명 복원 실패");
                foreach (var row in replay.board)
                    Check(a.TryBalanceShowroomSpawn(row.player,row.slot,row.alienId,row.dna,row.injector)
                        && a.GetBoardGrade(row.player,row.slot) == row.grade
                        && a.GetBoardMutationState(row.player,row.slot) == row.mutationState, "재현 보드 복원 실패");
                yield return null;
            }
            else
            {
                Check(Pair(a.GetInitialInGameGoldForPlayerSlot).All(x => x == BattleWaveStateAuthority.DefaultInitialInGameGold),
                    "초기 골드 불일치");
                int turns = 0;
                while (Act(first))
                {
                    Check(++turns < 100, "초기 자동 배치 제한 초과");
                    yield return null;
                }
            }
            var before = v.ExportSnapshot();
            Check(before.mapId == settings.mapId && before.board.All(row => !row.manual), "초기 보드 오류");
            Check(v.ConfigureWaves(first,plan.compact), "웨이브 설정 실패");
            var checkpoint = Checkpoint(v,settings,plan,first);
            v.StartWaves();
            Check(v.CanonicalWavesStarted, "웨이브 시작 실패");
            var metrics = v.Metrics;
            int wave = first, tick = a.Runner.Tick.Raw;
            double start = Time.timeAsDouble;
            float next = 0, lastProgress = 0, damage = 0;
            Time.timeScale = plan.speed;
            while (a.MatchState == MatchState.RUNNING)
            {
                Check(v.Metrics == metrics && v.Authority == a && Mathf.Approximately(Time.timeScale,plan.speed)
                    && v.Elapsed < 5400f, "전투 조건 변경 또는 90분 초과");
                Check(TrialClockMatches(Time.timeAsDouble-start,unchecked(a.Runner.Tick.Raw-tick),a.Runner.DeltaTime),
                    "Fusion 틱과 전투 시간 불일치: 배속을 낮춰 주세요.");
                if (a.CurrentWave > wave)
                {
                    wave = a.CurrentWave;
                    lastProgress = v.Elapsed;
                }
                if (checkpoint.wave < wave && !a.IsMythicChoiceActive(1) && !a.IsMythicChoiceActive(2))
                    checkpoint = Checkpoint(v,settings,plan,wave);
                if (metrics.Damage != damage)
                {
                    damage = metrics.Damage;
                    lastProgress = v.Elapsed;
                }
                if (a.CurrentWave >= 1 && a.HighestClearedWave < ShowroomWavePlan.LastWave && v.Elapsed >= next)
                {
                    if (Act(wave)) lastProgress = v.Elapsed;
                    next = v.Elapsed + .35f;
                    BatchStatus = $"{caption} · W{wave} · {v.Elapsed:0}초";
                }
                Check(v.Elapsed-lastProgress < 120f, "120초 동안 웨이브·피해·성장 변화 없음");
                yield return null;
            }
            Time.timeScale = priorSpeed;
            yield return null;
            var end = v.ExportSnapshot();
            Check(end.session == before.session && end.startingWave == first
                && end.wavePlanVersion == (plan.compact ? "SHORT_V1" : "CANONICAL")
                && (a.MatchState == MatchState.CLEARED || a.MatchState == MatchState.FAILED), "전투 종료 정보 불일치");
            for (int p = 1; p <= 2; p++)
                Check(a.GetInitialInGameGoldForPlayerSlot(p) + a.GetInGameGoldEarnedForPlayerSlot(p)
                    - a.GetInGameGoldSpentForPlayerSlot(p) == a.GetInGameGoldForPlayerSlot(p), "골드 장부 불일치");
            bool cleared = a.MatchState == MatchState.CLEARED;
            completed(new ShowroomBatchResult
            {
                snapshot = end, battleHash = a.Executor.BattleContentHash, cleared = cleared, reachedWave = wave,
                mythics = Pair(p => pilots[p-1].Mythics), spent = Pair(a.GetInGameGoldSpentForPlayerSlot),
                earned = Pair(a.GetInGameGoldEarnedForPlayerSlot), kidnaps = Pair(a.GetKidnapCount),
                merges = Pair(p => pilots[p-1].Merges), injectors = Pair(p => pilots[p-1].Injectors),
                mutations = Pair(p => pilots[p-1].Mutations), upgradeGold = Pair(p => pilots[p-1].UpgradeGold),
                freeRerolls = Pair(p => pilots[p-1].FreeRerolls),
                replay = cleared || checkpoint.wave != wave ? null : checkpoint
            });
        }
    }
}
