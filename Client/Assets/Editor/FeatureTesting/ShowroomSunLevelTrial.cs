using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Showroom;
using MyDefense.Shared.Contracts;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor
{
    public static partial class ShowroomGrowthTrial
    {
        const string FixedMenu = "MyDefense/Balance Lab/태양 고정 보드 (Lv.30·35·40·50)";

        const string MixedMenu = "MyDefense/Balance Lab/9행성 혼합 보드 (W10·80)";

        // Keep the earlier Mythic-only RouteCases and its live progression caps unchanged.
        public static (string Map, int Level, int Resonance)[] MixedRouteCases => new[]
        {
            ("NEPTUNE", 1, 0), ("URANUS", 5, 0), ("SATURN", 10, 1),
            ("JUPITER", 15, 2), ("MARS", 20, 3), ("EARTH", 25, 3),
            ("VENUS", 30, 4), ("MERCURY", 35, 5), ("SUN", 40, 5)
        };

        [MenuItem(MixedMenu, true)]
        [MenuItem(FixedMenu, true)]
        static bool CanCompareLevels() => Available();

        [MenuItem(FixedMenu)]
        static void ConfirmLevels()
        {
            if (EditorUtility.DisplayDialog("태양 · 고정 보드 16전",
                "임시 보드와 측정을 초기화합니다. 10·60·70·80 보스마다 같은 보드로 레벨만 바꿉니다. 1배속, 중단은 Play 종료, 결과는 Console [SunLevels].",
                "비교 시작", "취소")) RunSunLevels(Current.Settings.serverPort);
        }

        [MenuItem(MixedMenu)]
        static void ConfirmMixedRoute()
        {
            if (EditorUtility.DisplayDialog("9행성 · 혼합 보드 18전",
                "임시 보드와 측정을 초기화합니다. 행성별 후보 레벨로 첫 보스(공명 0)와 최종 보스만 비교합니다. 연속 플레이가 아닙니다. 중단은 Play 종료, 결과는 Console [PlanetRoute].",
                "비교 시작", "취소")) RunMixedRoute(Current.Settings.serverPort);
        }

        public static void RunSunLevels(int port) => StartFixedTrials(port, false);
        public static void RunMixedRoute(int port) => StartFixedTrials(port, true);

        static void StartFixedTrials(int port, bool mixed)
        {
            Check(Available() && port > 0 && port <= 65535, "자유 실험과 로컬 서버를 확인하세요.");
            owner = Current;
            owner.GrowthTrialActive = true;
            Results = "";
            owner.StartCoroutine(Guard(CompareLevels(owner, port, mixed), owner.Settings.Copy()));
        }

        // One rotation per wave so no level always goes first.
        public static int[] FixedSunLevels(int wave) => wave switch
        {
            10 => new[] { 30, 35, 40, 50 },
            60 => new[] { 35, 40, 50, 30 },
            70 => new[] { 40, 50, 30, 35 },
            80 => new[] { 50, 30, 35, 40 },
            _ => throw new System.ArgumentOutOfRangeException(nameof(wave))
        };

        // LIVE_B Dec 20: W10 from Lv30, W60/70/80 from Lv40. Zero is an empty tile.
        public static ShowroomBoardExport[] FixedSunBoard(int wave)
        {
            var rows = new List<ShowroomBoardExport>();
            void Place(int player, params int[] ids)
            {
                Check(ids.Length == 24, "슬롯 수 불일치");
                for (int i = 0; i < ids.Length; i++)
                {
                    if (ids[i] == 0) continue;
                    string dna = "";
                    if (player == 2 && i == (wave == 10 ? 7 : 15)) dna = "GIANT";
                    if (player == 2 && wave != 10 && i == 12) dna = "SWIFT";
                    rows.Add(new ShowroomBoardExport { player = player, slot = i, alienId = ids[i], dna = dna });
                }
            }
            switch (wave)
            {
                case 10:
                    Place(1, 11, 14, 8, 12, 9, 19, 28, 18, 24, 16, 25, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
                    Place(2, 28, 14, 13, 25, 26, 24, 15, 7, 20, 21, 17, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
                    break;
                case 60:
                    Place(1, 5, 7, 36, 3, 29, 33, 20, 8, 37, 11, 17, 22, 0, 0, 19, 0, 0, 0, 0, 0, 0, 0, 0, 0);
                    Place(2, 27, 10, 18, 23, 25, 0, 16, 7, 2, 14, 12, 17, 6, 42, 5, 29, 11, 0, 9, 1, 0, 0, 0, 0);
                    break;
                case 70:
                    Place(1, 5, 7, 36, 3, 29, 33, 4, 8, 37, 11, 17, 21, 20, 26, 16, 15, 12, 22, 25, 28, 27, 0, 0, 0);
                    Place(2, 18, 10, 23, 22, 20, 24, 15, 19, 2, 0, 12, 17, 6, 42, 7, 29, 32, 8, 29, 1, 0, 0, 0, 0);
                    break;
                case 80:
                    Place(1, 5, 40, 36, 3, 29, 33, 4, 8, 37, 13, 18, 11, 20, 21, 14, 9, 12, 28, 24, 25, 26, 19, 23, 22);
                    Place(2, 24, 18, 23, 25, 0, 0, 15, 16, 41, 28, 12, 0, 6, 42, 29, 29, 32, 4, 29, 1, 5, 0, 0, 0);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(wave));
            }
            return rows.ToArray();
        }

        static void VerifyFixedBoard(ShowroomMetricsExport snapshot, ShowroomBoardExport[] expected,
            string map, int level, int resonance)
        {
            Check(snapshot.mapId == map && snapshot.player1NormalResonance == 0
                && snapshot.player2NormalResonance == 0 && snapshot.player1MythicResonance == resonance
                && snapshot.player2MythicResonance == resonance, $"{map} 행성 또는 공명 불일치");
            Check(snapshot.board.Length == expected.Length && snapshot.board.Zip(expected, (b, e) =>
                b.player == e.player && b.slot == e.slot && b.alienId == e.alienId && !b.injector
                && b.dna == e.dna && !b.manual && b.statsSource == ShowroomUnitTuning.Server
                && b.level == level).All(same => same), "고정 보드·DNA·서버 수치 확인 실패");
        }

        static IEnumerable<(string map, int wave, int level, int resonance)> FixedTrials(bool mixed)
        {
            if (mixed)
            {
                foreach (var row in MixedRouteCases)
                {
                    yield return (row.Map, 10, row.Level, 0);
                    yield return (row.Map, 80, row.Level, row.Resonance);
                }
                yield break;
            }
            foreach (int wave in new[] { 10, 60, 70, 80 })
                foreach (int level in FixedSunLevels(wave))
                    yield return ("SUN", wave, level, wave == 10 ? 0 : 5);
        }

        static IEnumerator CompareLevels(BattleBalanceShowroom v, int port, bool mixed)
        {
            var loaded = CanonicalBalanceLoader.Load(new StreamingAssetsCanonicalBalanceFileSource(),
                new ExistingMonsterPrefabRuntimeMapping());
            Check(loaded.IsValid, "밸런스 로드 실패");
            foreach (var (map, wave, level, resonance) in FixedTrials(mixed))
            {
                Check(ShowroomWavePlan.TryPreview(loaded.Bundle, map, wave, true, out var boss)
                    && boss.Count == 1 && boss.BossSeconds > 0 && boss.TeamHp > 0, "보스 조건 누락");
                var expected = FixedSunBoard(wave);
                var setup = Prepare(v, port, map, level, Gold);
                while (setup.MoveNext()) yield return setup.Current;
                var a = v.Authority;
                foreach (var b in expected)
                    Check(a.TryBalanceShowroomSpawn(b.player, b.slot, b.alienId, b.dna), "고정 배치 실패");
                for (int p = 1; p <= 2; p++)
                    for (int i = 0; i < resonance; i++)
                        Check(a.TryTrialResonance(p, CanonicalResonanceTrack.MYTHIC), "고정 공명 적용 실패");
                v.Board.RefreshBalanceShowroomStats();
                yield return null;
                var before = v.ExportSnapshot();
                VerifyFixedBoard(before, expected, map, level, resonance);
                Check(v.ConfigureWaves(wave, true), "단축안 설정 실패");
                v.StartWaves();
                Check(v.CanonicalWavesStarted, "보스 시작 실패");
                var metrics = v.Metrics;
                double deadline = Time.realtimeSinceStartupAsDouble + 75;
                while (a.MatchState == MatchState.RUNNING && a.HighestClearedWave < wave)
                {
                    Check(Time.realtimeSinceStartupAsDouble < deadline && Mathf.Approximately(Time.timeScale, 1f),
                        "보스 시간 또는 배속 오류");
                    yield return null;
                }
                var end = v.ExportSnapshot();
                bool win = a.HighestClearedWave == wave;
                VerifyFixedBoard(end, expected, map, level, resonance);
                Check(end.session == before.session && end.wave == wave && end.startingWave == wave
                    && end.wavePlanVersion == "SHORT_V1" && metrics == v.Metrics
                    && (win ? end.kills == 1 && end.meanTtk > 0 : a.MatchState == MatchState.FAILED && end.kills == 0)
                    && end.board.Select(b => JsonUtility.ToJson(b)).SequenceEqual(before.board.Select(b => JsonUtility.ToJson(b))),
                    "보스 결과 또는 보드 변경 오류");
                string line = System.FormattableString.Invariant($"W{wave} Lv{level} {(win ? "PASS" : "FAIL")} sec={(win ? end.meanTtk : end.seconds):F2} damage={end.damage:F1} hp={boss.TeamHp:F1} units={expected.Length} res={resonance}");
                if (mixed) line = map + " " + line;
                Results += line + "\n";
                Debug.Log((mixed ? "[PlanetRoute] " : "[SunLevels] ") + line);
            }
            var reset = v.RebuildSession();
            while (!reset.IsCompleted) yield return null;
            Check(reset.IsCompletedSuccessfully && v.Free && !v.CanonicalWavesStarted, "실험 후 초기화 실패");
        }
    }
}
