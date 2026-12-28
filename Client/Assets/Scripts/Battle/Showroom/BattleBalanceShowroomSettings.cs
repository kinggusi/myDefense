#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using UnityEngine;

namespace MyDefense.Battle.Showroom
{
    [Serializable]
    public sealed class ShowroomGrowthProfile
    {
        public int level = 1;
        public long[] unlockedMythicIds = Array.Empty<long>();
        // No account identifier, token or raw attack catalog belongs in settings or replay files.
        public string accountDigest = "";
        public bool IsAccount => !string.IsNullOrEmpty(accountDigest);
        public bool Owns(long id) => unlockedMythicIds != null && Array.IndexOf(unlockedMythicIds, id) >= 0;
        public void SetPreset(int newLevel, long[] mythicIds, int count)
        {
            level = newLevel;
            unlockedMythicIds = mythicIds.OrderBy(id => id).Take(count).ToArray();
            accountDigest = "";
        }
        public void SetOwned(long id, bool value)
        {
            if (IsAccount || value == Owns(id)) return;
            unlockedMythicIds = value ? unlockedMythicIds.Append(id).OrderBy(i => i).ToArray()
                : unlockedMythicIds.Where(i => i != id).ToArray();
        }
        public bool Valid(int maxLevel, long[] mythics) =>
            level >= 1 && level <= maxLevel && unlockedMythicIds != null
            && unlockedMythicIds.Length <= mythics.Length && unlockedMythicIds.All(id => Array.IndexOf(mythics, id) >= 0)
            && unlockedMythicIds.Distinct().Count() == unlockedMythicIds.Length
            && (!IsAccount || (level == 1 && accountDigest.Length == 32 && accountDigest.All(Uri.IsHexDigit)));
    }

    [Serializable]
    public sealed class BattleBalanceShowroomSettings
    {
        public bool realRules;
        public string mapId = "NEPTUNE";
        // Free experiment input. The rules-mode default belongs to the Battle authority.
        public int startingGold = 300;
        public int EffectiveStartingGold => realRules ? BattleWaveStateAuthority.DefaultInitialInGameGold : startingGold;
        public int accountLevel = 1;
        public int serverPort = 8080;
        public long spawnId = 29;
        public int spawnPlayer = 1;
        public string dna = "NONE";
        public float damage = 20, attackRate = 1, range = 4;
        public string monsterId = "";
        public float monsterHp = 1000, monsterSpeed = 1, spawnInterval = .5f, bossSeconds = 120;
        public int monsterCount = 10;
        public bool stationary;
        public bool showRange = true;
        public bool sameSpecies;
        public int previewVisual = -1;
        public bool useGrowthProfiles;
        [SerializeField] private ShowroomGrowthProfile player1 = new(), player2 = new();
        public ShowroomGrowthProfile Growth(int player) => player switch
        {
            1 => player1 ??= new ShowroomGrowthProfile(),
            2 => player2 ??= new ShowroomGrowthProfile(),
            _ => throw new ArgumentOutOfRangeException(nameof(player))
        };
        public static bool IsBossType(string type) =>
            string.Equals(type, "WAVE_BOSS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, "BOSS", StringComparison.OrdinalIgnoreCase);
        public bool Validate(out string error)
        {
            error = null;
            if (Array.IndexOf(Maps, mapId) < 0) error = "등록된 행성을 선택하세요.";
            else if (EffectiveStartingGold < 0 || EffectiveStartingGold > 1000000 || accountLevel < 1 || accountLevel > 1000
                || serverPort < 1 || serverPort > 65535 || spawnPlayer < 1 || spawnPlayer > 2 || spawnId < 1) error = "입력 범위를 확인하세요.";
            else if (!BalanceLabSettings.Bound(damage, .001f, 1000000) || !BalanceLabSettings.Bound(attackRate, .01f, 50)
                || !BalanceLabSettings.Bound(range, .1f, 100)) error = "공격력 .001~100만 / 초당공격 .01~50 / 사거리 .1~100";
            else if (!BalanceLabSettings.Bound(monsterHp, 1, 10000000) || !BalanceLabSettings.Bound(monsterSpeed, 0, 30)
                || !BalanceLabSettings.Bound(spawnInterval, 0, 30) || !BalanceLabSettings.Bound(bossSeconds, 1, 3600)
                || monsterCount < 1 || monsterCount > 100) error = "적 수치 범위를 확인하세요.";
            else if (Array.IndexOf(Dnas, dna) < 0 || previewVisual < -1 || previewVisual > 3) error = "DNA/미리보기 외형을 확인하세요.";
            else if (useGrowthProfiles && (player1?.unlockedMythicIds == null || player2?.unlockedMythicIds == null))
                error = "P1·P2 성장 설정을 확인하세요.";
            return error == null;
        }
        public BattleBalanceShowroomSettings Copy() => JsonUtility.FromJson<BattleBalanceShowroomSettings>(JsonUtility.ToJson(this));
        public static readonly string[] Maps = { "NEPTUNE", "URANUS", "SATURN", "JUPITER", "MARS", "EARTH", "VENUS", "MERCURY", "SUN" };
        public static readonly string[] MapNames = { "해왕성", "천왕성", "토성", "목성", "화성", "지구", "금성", "수성", "태양" };
        public static readonly string[] Dnas = { "NONE", "GIANT", "BERSERK", "SWIFT", "TOXIC", "GREEDY", "OBESE", "FROZEN", "BLANK" };
        public static readonly string[] DnaNames = { "없음", "광역", "보스", "신속", "독성", "약탈", "도박", "빙결", "꽝" };
    }

    // A separate, versioned file. Ordinary settings.json never contains a board.
    [Serializable] public sealed class ShowroomBoardPreset
    {
        public int schema = 1;
        public string contentHash, balanceVersion, serverDigest, checksum;
        public bool serverDefaults;
        public BattleBalanceShowroomSettings settings;
        public ShowroomBoardExport[] slots;

        public string Encode()
        {
            checksum = "";
            checksum = Hash128.Compute(JsonUtility.ToJson(this)).ToString();
            return JsonUtility.ToJson(this);
        }
        public static ShowroomBoardPreset Decode(string json)
        {
            var preset = JsonUtility.FromJson<ShowroomBoardPreset>(json);
            if (preset == null || preset.schema != 1 || preset.settings == null || preset.slots == null
                || preset.slots.Length > 48 || string.IsNullOrEmpty(preset.checksum) || preset.checksum.Length != 32)
                throw new FormatException("손상되었거나 지원하지 않는 보드 파일입니다.");
            // Schema 1 boards written before growth profiles must be checked against their
            // original bytes, not against a current reserialization with new default fields.
            string marker = "\"checksum\":\"" + preset.checksum + "\"";
            if (json.IndexOf(marker, StringComparison.Ordinal) < 0 ||
                Hash128.Compute(json.Replace(marker, "\"checksum\":\"\"")).ToString() != preset.checksum)
                throw new FormatException("보드 파일 체크섬이 일치하지 않습니다.");
            return preset;
        }
    }

    [Serializable] public sealed class ShowroomUnitTuning
    {
        public const string Local = "LOCAL_LV1", Server = "SERVER", Manual = "MANUAL";
        public long alienId;
        public int level = 1;
        public bool manual;
        public string statsSource;
        public float damage, rate, range;
        public long generation;
        public void Apply(BalanceLabAlien stats, string source)
        {
            if (stats == null || stats.alienId != alienId || stats.level < 1
                || (source != Server && (source != Local || stats.level != 1)))
                throw new ArgumentException("유닛과 능력치 출처가 일치하지 않습니다.");
            manual = false; statsSource = source; level = stats.level;
            damage = stats.damage; rate = stats.attackRate; range = stats.range;
        }
        public void Override(float attack, float speed, float distance)
        {
            manual = true; statsSource = Manual;
            damage = attack; rate = speed; range = distance;
        }
    }
}
#endif
