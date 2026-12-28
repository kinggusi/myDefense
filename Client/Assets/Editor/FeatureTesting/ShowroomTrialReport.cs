using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyDefense.Battle.Showroom;
using UnityEngine;

namespace MyDefenseGame.Editor
{
    // Keep only comparable, finished W1 runs. Never serialize the session, account response or UI controls.
    [Serializable]
    public sealed class ShowroomTrialReport
    {
        public const int MinRuns = 10;
        public string schema = "growth-1", id, map, version, hash, battleHash, plan;
        public string[] ownership;
        public int[] levels;
        public bool variedDraws;
        public ShowroomBatchOptions options;
        public List<Round> rounds = new();

        [Serializable]
        public sealed class Round
        {
            public string replayStamp;
            public bool clear, replayable;
            public int wave, kills;
            public float seconds, damage;
            public int[] mythics, spent, earned, kidnaps, merges, injectors, mutations, upgradeGold;
            public int[] freeRerolls;
            public Unit[] units;
        }

        [Serializable]
        public sealed class Unit
        {
            public int player;
            public long alien;
            public float damage, active;
            public float Dps => active > 0 ? damage / active : 0;
        }

        public static ShowroomTrialReport Begin(BattleBalanceShowroomSettings settings, ShowroomBatchOptions options)
        {
            if (!settings.useGrowthProfiles) throw new InvalidOperationException("성장 조건을 먼저 설정하세요.");
            var players = new[] { settings.Growth(1), settings.Growth(2) };
            return new ShowroomTrialReport {
                id = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0,8),
                map = settings.mapId,
                variedDraws = options.runs > 1,
                options = options.Copy(),
                levels = players.Select(p => p.IsAccount ? 0 : p.level).ToArray(),
                ownership = players.Select(p => p.IsAccount ? "account:" + p.accountDigest :
                    string.Join("/",p.unlockedMythicIds.Distinct().OrderBy(id => id))).ToArray()
            };
        }

        static Unit[] Combine(IEnumerable<Unit> units) => units.GroupBy(u => (u.player,u.alien))
            .Select(g => new Unit { player = g.Key.player, alien = g.Key.alien, damage = g.Sum(u => u.damage), active = g.Sum(u => u.active) })
            .OrderByDescending(u => u.damage).ThenBy(u => u.player).ThenBy(u => u.alien).ToArray();

        public Unit[] Roster() => Combine(rounds.SelectMany(r => r.units));
        public float Rate => rounds.Count == 0 ? 0 : (float)rounds.Count(r => r.clear) / rounds.Count;
        public double Average(Func<Round,int[]> stat,int player) => rounds.Count == 0 ? 0 : rounds.Average(r => stat(r)[player]);
        public float Damage => rounds.Sum(r => r.damage);

        bool Comparable(ShowroomTrialReport other) =>
            other.variedDraws == variedDraws && other.hash == hash && other.battleHash == battleHash && other.version == version && other.map == map
            && other.plan == plan && other.ownership.SequenceEqual(ownership) && other.options.speed == options.speed
            && other.options.autoMutate == options.autoMutate && other.options.autoInject == options.autoInject
            && other.options.autoFreeReroll == options.autoFreeReroll
            && other.options.preserveEarlyDamage == options.preserveEarlyDamage
            && other.options.compact == options.compact;

        public IEnumerable<IGrouping<int,Round>> Upgrades(IEnumerable<ShowroomTrialReport> history) =>
            history.Where(h => Comparable(h) && h.levels.SequenceEqual(levels))
                .SelectMany(h => h.rounds.Select(r => (cap:h.options.resonance, r)))
                .GroupBy(x => x.cap, x => x.r).OrderBy(g => g.Key);

        // Compare the exact balance, route, unlocks and strategy. No inference for different
        // account levels, async multiplayer or untested levels. Repeated starts at
        // index zero cannot establish coverage; then weight completed rounds by games.
        public int SuggestedLevel(IEnumerable<ShowroomTrialReport> history, int targetPercent)
        {
            if (!variedDraws || levels[0] <= 0 || levels[0] != levels[1] || string.IsNullOrEmpty(hash)) return 0;
            return history.Where(h => Comparable(h) && h.levels[0] > 0 && h.levels[0] == h.levels[1]
                && h.options.resonance == options.resonance)
                .GroupBy(h => h.levels[0]).OrderBy(g => g.Key)
                .Where(g => g.Any(h => h.rounds.Count >= MinRuns) &&
                    g.Sum(h => h.rounds.Count(r => r.clear)) * 100L >= targetPercent * (long)g.Sum(h => h.rounds.Count))
                .Select(g => g.Key).FirstOrDefault();
        }

        public void Append(ShowroomBatchResult result)
        {
            var s = result.snapshot;
            if (s == null || s.startingWave != 1 || s.mapId != map || string.IsNullOrEmpty(s.contentHash)
                || s.seconds <= 0 || result.reachedWave < 1 || result.reachedWave > ShowroomWavePlan.LastWave
                || (result.cleared && result.reachedWave != ShowroomWavePlan.LastWave)
                || (rounds.Count > 0 && (result.battleHash != battleHash || s.contentHash != hash || s.balanceVersion != version || s.wavePlanVersion != plan)))
                throw new InvalidOperationException("다른 조건의 전투 또는 재현 결과는 합산하지 않습니다.");
            hash = s.contentHash; battleHash = result.battleHash; version = s.balanceVersion; plan = s.wavePlanVersion;
            var round = new Round {
                clear = result.cleared, wave = result.reachedWave, kills = s.kills, seconds = s.seconds, damage = s.damage,
                mythics = result.mythics, earned = result.earned, spent = result.spent, upgradeGold = result.upgradeGold,
                kidnaps = result.kidnaps, merges = result.merges, injectors = result.injectors, mutations = result.mutations,
                freeRerolls = result.freeRerolls,
                replayable = !result.cleared && result.replay != null,
                units = Combine(s.units.Select(u => new Unit { player=u.player, alien=u.alienId, damage=u.damage, active=u.activeSeconds }))
            };
            if (!Valid(round)) throw new InvalidDataException("불완전한 전투 장부입니다.");
            rounds.Add(round);
        }

        bool Valid(Round r) => r != null && r.units != null && r.units.All(u => u != null)
            && new[] { r.mythics, r.earned, r.spent, r.upgradeGold, r.kidnaps, r.merges, r.injectors, r.mutations, r.freeRerolls }
                .All(a => a != null && a.Length == 2 && a.All(n => n >= 0))
            && (options.autoFreeReroll || r.freeRerolls.All(n => n == 0));

        public string Csv()
        {
            var csv = new StringBuilder("planet,run,clear,wave,seconds,kills,damage,player,mythics,earned,spent,upgradeGold,kidnaps,merges,injectors,mutations,autoFreeReroll,freeRerolls,preserveEarlyDamage\n");
            for (var i = 0; i < rounds.Count; i++)
            {
                var r = rounds[i];
                for (var p = 0; p < 2; p++)
                    csv.AppendLine(FormattableString.Invariant($"{map},{i+1},{(r.clear ? 1 : 0)},{r.wave},{r.seconds:R},{r.kills},{r.damage:R},{p+1},{r.mythics[p]},{r.earned[p]},{r.spent[p]},{r.upgradeGold[p]},{r.kidnaps[p]},{r.merges[p]},{r.injectors[p]},{r.mutations[p]},{(options.autoFreeReroll ? 1 : 0)},{r.freeRerolls[p]},{(options.preserveEarlyDamage ? 1 : 0)}"));
            }
            return csv.ToString();
        }

        public static string Root => Path.Combine(Application.persistentDataPath,"BalanceShowroom","Growth");
        public string Folder => Path.Combine(Root,id);
        string ReplayPath(int i) => Path.Combine(Folder,$"wave-{i+1:D3}.json");
        public ShowroomBatchReplay LoadReplay(int i)
        {
            if (!rounds[i].replayable) throw new InvalidOperationException("재현할 수 없는 전투입니다.");
            var replay = JsonUtility.FromJson<ShowroomBatchReplay>(File.ReadAllText(ReplayPath(i)));
            if (replay == null || replay.wave != rounds[i].wave || replay.settings?.mapId != map
                || replay.options == null || replay.options.autoFreeReroll != options.autoFreeReroll
                || replay.options.preserveEarlyDamage != options.preserveEarlyDamage
                || replay.contentHash != hash || replay.battleHash != battleHash || replay.balanceVersion != version
                || string.IsNullOrEmpty(rounds[i].replayStamp) || replay.stamp != rounds[i].replayStamp)
                throw new InvalidDataException("기록과 일치하지 않는 보드입니다.");
            return replay;
        }

        static void Save(string path, string data)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp,data);
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }

        // Persist each finished match so stopping a 100-game run can't lose the earlier ones.
        public void Record(ShowroomBatchResult result)
        {
            Append(result);
            Directory.CreateDirectory(Folder);
            if (rounds.Last().replayable)
            {
                rounds.Last().replayStamp = result.replay.stamp = id + ":" + rounds.Count;
                Save(ReplayPath(rounds.Count-1),JsonUtility.ToJson(result.replay));
            }
            Save(Path.Combine(Folder,"players.csv"),Csv());
            Save(Path.Combine(Folder,"report.json"),JsonUtility.ToJson(this));
        }

        public static IEnumerable<ShowroomTrialReport> History()
        {
            if (!Directory.Exists(Root)) yield break;
            foreach (var dir in Directory.GetDirectories(Root).OrderByDescending(x => x))
            {
                ShowroomTrialReport h;
                try
                {
                    h = JsonUtility.FromJson<ShowroomTrialReport>(File.ReadAllText(Path.Combine(dir,"report.json")));
                    // Older growth-1 reports never rerolled and had no counter field.
                    if (h?.options?.autoFreeReroll == false && h.rounds != null)
                        foreach (var r in h.rounds)
                            if (r != null && (r.freeRerolls == null || r.freeRerolls.Length == 0)) r.freeRerolls = new int[2];
                    if (h?.schema != "growth-1" || h.id != Path.GetFileName(dir) || h.options?.Valid != true
                        || string.IsNullOrEmpty(h.hash) || string.IsNullOrEmpty(h.battleHash) || h.ownership?.Any(o=>o == null) == true
                        || h.rounds?.Any(r=> r == null || r.wave < 1 || r.wave > ShowroomWavePlan.LastWave || !(r.seconds > 0)) == true
                        || !BattleBalanceShowroomSettings.Maps.Contains(h.map) || h.levels?.Length != 2
                        || h.ownership?.Length != 2 || h.rounds == null || h.rounds.Count == 0 || !h.rounds.All(h.Valid))
                        throw new InvalidDataException("손상된 기록");
                }
                catch (Exception ex) { Debug.LogWarning($"성장 기록을 건너뜁니다: {Path.GetFileName(dir)} · {ex.Message}"); continue; }
                yield return h;
            }
        }
    }
}
