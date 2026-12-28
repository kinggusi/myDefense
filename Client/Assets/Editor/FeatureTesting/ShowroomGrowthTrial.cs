using System;
using System.Collections;
using System.Linq;
using MyDefense.Battle;
using MyDefense.Battle.Runtime;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor
{
    // Explicit Play-only test. No production scene, matchmaking, progression or settlement.
    public static partial class ShowroomGrowthTrial
    {
        public readonly struct Case
        {
            public readonly string Map;
            public readonly int Level, Count, Resonance, Injectors;
            public Case(string map, int level, int count, int resonance, int injectors)
            {
                Map = map; Level = level; Count = count; Resonance = resonance; Injectors = injectors;
            }
            public override string ToString() => $"{Map} Lv{Level} perPlayer={Count} res={Resonance} berserk={Injectors}";
        }
        public const int Gold = 20000;
        const string Menu = "MyDefense/Balance Lab/성장 비교 (단축안 최종 보스)";
        static BattleBalanceShowroom owner;
        public static string Results { get; private set; }
        public static bool Running => owner != null;
        static BattleBalanceShowroom Current => UnityEngine.Object.FindFirstObjectByType<BattleBalanceShowroom>();

        const string Route = "MyDefense/Balance Lab/9행성 성장 구간 (단축안 최종 보스)";
        const string Boundary = "MyDefense/Balance Lab/신화 수 경계 (단축안 최종 보스)";
        [MenuItem(Route, true)]
        [MenuItem(Boundary, true)]
        [MenuItem(Menu, true)]
        static bool Available()
        {
            if (!Application.isPlaying || Running || !Mathf.Approximately(Time.timeScale, 1f)) return false;
            var v = Current;
            return v != null && v.gameObject.scene.path == BattleBalanceShowroom.ScenePath && v.Free && !v.TrialFetching;
        }

        [MenuItem(Route)]
        static void StartRoute() => Confirm(RouteCases);

        [MenuItem(Boundary)]
        static void StartBoundary() => Confirm(BoundaryCases);

        [MenuItem(Menu)]
        static void StartMenu() => Confirm(ComparisonCases);

        static void Confirm(Case[] cases)
        {
            if (!EditorUtility.DisplayDialog("성장 비교", $"현재 보드와 측정이 초기화됩니다. 로컬 개발 서버와 연결해 단축안 최종 보스 {cases.Length}회를 비교할까요? 결과는 Console에 기록됩니다.", "비교 시작", "취소")) return;
            Run(Current.Settings.serverPort, cases);
        }

        public static Case[] ComparisonCases => new[]
        {
            new Case("NEPTUNE", 1, 4, 0, 0),
            new Case("NEPTUNE", 10, 4, 0, 0),
            new Case("NEPTUNE", 10, 4, 3, 0),
            new Case("NEPTUNE", 10, 4, 3, 2),
            new Case("SUN", 50, 6, 5, 0),
            new Case("SUN", 50, 6, 5, 2)
        };

        public static Case[] BoundaryCases => new[]
        {
            new Case("NEPTUNE", 1, 2, 0, 0),
            new Case("NEPTUNE", 1, 3, 0, 0),
            new Case("SUN", 50, 4, 5, 0),
            new Case("SUN", 50, 5, 5, 0),
            new Case("SUN", 50, 4, 5, 1),
            new Case("SUN", 50, 4, 5, 2)
        };

        public static Case[] RouteCases => new[]
        {
            new Case("NEPTUNE", 1, 3, 0, 0),
            new Case("URANUS", 5, 4, 0, 0),
            new Case("SATURN", 10, 4, 1, 0),
            new Case("JUPITER", 15, 4, 2, 0),
            new Case("MARS", 20, 4, 3, 0),
            new Case("EARTH", 25, 5, 3, 0),
            new Case("VENUS", 35, 5, 4, 0),
            new Case("MERCURY", 40, 5, 5, 0),
            new Case("SUN", 50, 6, 5, 0)
        };

        public static void Run(int port, params Case[] cases)
        {
            if (!Available() || port < 1 || port > 65535 || cases == null || cases.Length == 0)
                throw new InvalidOperationException("실전형 쇼룸 자유 실험과 로컬 서버를 준비하세요.");
            owner = Current;
            owner.GrowthTrialActive = true;
            Results = "";
            owner.StartCoroutine(Guard(RunCases(owner, port, cases), owner.Settings.Copy()));
        }

        static IEnumerator Guard(IEnumerator trial, BattleBalanceShowroomSettings previousControls)
        {
            try
            {
                while (true)
                {
                    bool more;
                    try { more = trial.MoveNext(); }
                    catch (Exception e)
                    {
                        Results += "STOP: " + e.Message;
                        Debug.LogWarning("[Growth] " + e);
                        break;
                    }
                    if (!more) break;
                    yield return trial.Current;
                }
            }
            finally
            {
                if (owner) owner.FinishGrowthTrial(previousControls);
                owner = null;
            }
        }

        static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }

        // Use the same deterministic order on both boards. Fill the row closest to the shared
        // lane first, then expand outwards from its centre. Never enlarge a unit's range.
        static int[] Slots(BattleBalanceShowroom v, int player)
        {
            var path = PathManager.Instance.GetPath(LaneType.BossSharedLane);
            Vector3 start = path.First().position, end = path.Last().position;
            Vector3 axis = (end-start).normalized, mid = (start+end)*.5f;
            Vector3 Offset(int i) => v.Board.TileAt(player,i).position - mid;
            return Enumerable.Range(0,24)
                .OrderBy(i => Mathf.RoundToInt(Vector3.ProjectOnPlane(Offset(i),axis).magnitude * 100))
                .ThenBy(i => Mathf.RoundToInt(Mathf.Abs(Vector3.Dot(Offset(i),axis)) * 100))
                .ThenBy(i => i).ToArray();
        }
        static IEnumerator Prepare(BattleBalanceShowroom v, int port, string map, int level, int gold)
        {
            var settings = v.Settings;
            // Legacy menu comparisons always use one shared level and the full roster.
            settings.useGrowthProfiles = false;
            settings.realRules = false;
            settings.serverPort = port;
            settings.accountLevel = level;
            settings.mapId = map;
            settings.startingGold = gold;
            settings.dna = "NONE";
            Check(v.TryFetchTrialLevel(), "레벨 조회 불가: " + v.Status);
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (v.TrialFetching && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Check(v.TrialLevelReady && settings.accountLevel == level && settings.serverPort == port,
                "레벨 불일치: " + v.Status);
            var previous = v.Authority;
            var build = v.RebuildSession();
            deadline = Time.realtimeSinceStartupAsDouble + 25;
            while (!build.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Check(build.IsCompletedSuccessfully && v.Free && v.Authority != previous, "세션 재생성 실패: " + v.Status);
            yield return null;
            var a = v.Authority;
            Check(a.GetInGameGoldForPlayerSlot(1) == gold && a.GetInGameGoldForPlayerSlot(2) == gold, "초기 골드 불일치");
        }

        static IEnumerator RunCases(BattleBalanceShowroom v, int port, Case[] cases)
        {
            foreach (var test in cases)
            {
                Check(test.Count > 0 && test.Count < 24 && test.Resonance >= 0 && test.Resonance <= 5
                    && test.Injectors >= 0 && test.Injectors <= test.Count && test.Level >= 1 && test.Level <= 50
                    && PlanetContentCatalog.CanonicalMapIds.Contains(test.Map), "잘못된 비교 조건");
                var setup = Prepare(v, port, test.Map, test.Level, Gold);
                while (setup.MoveNext()) yield return setup.Current;
                var settings = v.Settings;
                var a = v.Authority;
                double deadline;
                for (int p=1; p<=2; p++)
                {
                    int[] slots = Slots(v,p);
                    settings.spawnPlayer = p;
                    for (int i=0; i<test.Count; i++)
                    {
                        settings.spawnId = 29 + i % 2;
                        settings.dna = "NONE";
                        v.Select(p,slots[i]);
                        Check(v.SpawnUnit(),v.Status);
                        if (i >= test.Injectors) continue;
                        settings.dna = "BERSERK";
                        v.Select(p,slots.Last());
                        Check(v.SpawnUnit(true) && a.TryTrialInjector(p,slots.Last(),slots[i]),"인젝터 적용 실패");
                        settings.dna = "NONE";
                    }
                    for (int i=0;i<test.Resonance;i++)
                        Check(a.TryTrialResonance(p, CanonicalResonanceTrack.MYTHIC),"공명 실패");
                    Debug.Log($"[Growth] P{p} slots={string.Join(",",slots.Take(test.Count))} gold={a.GetInGameGoldForPlayerSlot(p)}");
                }
                v.Board.RefreshBalanceShowroomStats();
                yield return null;
                var before = v.ExportSnapshot();
                Check(before.mapId == test.Map && before.board.Length == 2*test.Count &&
                    before.board.All(b => !b.manual && b.statsSource == ShowroomUnitTuning.Server && b.level == test.Level)
                    && before.board.Count(b => b.dna == "BERSERK") == 2*test.Injectors
                    && before.player1MythicResonance == test.Resonance && before.player2MythicResonance == test.Resonance,
                    "배치·성장 조건 불일치");
                Check(v.ConfigureWaves(80,true),"실험 시작 조건 불일치");
                v.StartWaves();
                var measurement = v.Metrics;
                Check(v.CanonicalWavesStarted && !a.TryTrialResonance(1,CanonicalResonanceTrack.MYTHIC),
                    "실험 시작 또는 진행 중 변경 차단 실패");
                deadline = Time.realtimeSinceStartupAsDouble + 75;
                while (a.MatchState == MatchState.RUNNING && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    Check(Mathf.Approximately(Time.timeScale, 1f), "실험 중 배속 변경");
                    yield return null;
                }
                Check(a.MatchState == MatchState.CLEARED || a.MatchState == MatchState.FAILED, "실험 중단 또는 시간 초과");
                yield return null;
                var r = v.ExportSnapshot();
                Check(r.startingWave == 80 && r.wavePlanVersion == "SHORT_V1" && r.session == before.session
                    && v.Metrics == measurement && r.board.Select(b => JsonUtility.ToJson(b))
                        .SequenceEqual(before.board.Select(b => JsonUtility.ToJson(b)))
                    && r.player1MythicResonance == test.Resonance && r.player2MythicResonance == test.Resonance,
                    "실험 도중 세션 변경");
                float combat = r.kills == 1 ? r.meanTtk : r.seconds;
                Check(combat > 0 && r.kills == (a.MatchState == MatchState.CLEARED ? 1 : 0), "보스 처치 기록 불일치");
                var message = $"{test} {a.MatchState} combat={combat:F2} total={r.seconds:F2} damage={r.damage:F1} " +
                    $"firing={r.units.Count(u => u.damage > 0)}/{r.units.Length} hitDps={r.damage/combat:F1}";
                Results += message + "\n";
                Debug.Log("[Growth] " + message);
            }
        }
    }
}
