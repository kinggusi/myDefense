#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;

namespace MyDefense.Battle.Showroom
{
    [Serializable]
    public sealed class BalanceLabSettings
    {
        public long alienId = 29;
        public int level = 1;
        public int unitCount = 1;
        public int firstSlot = 12;
        public string mutation = "NONE";
        public int resonance;
        public bool manualStats;
        public float damage = 10f;
        public float attackRate = 1f;
        public float range = 4f;
        public string monsterId;
        public float monsterHp = 1000f;
        public float monsterSpeed;
        public int monsterCount = 1;
        public float spawnInterval;
        public float seconds = 30f;
        public int repeats = 1;
        public int seed = 1;
        public int previewVisual = -1;
        public bool darkBold;
        public int serverPort = 8080;
        public bool Validate(out string error)
        {
            error = null;
            if (alienId <= 0 || level < 1 || level > 1000) error = "유닛 ID/레벨을 확인하세요.";
            else if (unitCount < 1 || unitCount > 24 || firstSlot < 0 || firstSlot > 23 || firstSlot + unitCount > 24) error = "유닛 배치는 24칸 범위여야 합니다.";
            else if (resonance < 0 || resonance > 5) error = "공명은 0~5단계입니다.";
            else if (string.IsNullOrWhiteSpace(monsterId)) error = "몬스터를 선택하세요.";
            else if (!Bound(monsterHp, 1f, 1000000f) || !Bound(monsterSpeed, 0f, 30f)
                || monsterCount < 1 || monsterCount > 100 || !Bound(spawnInterval, 0f, 30f)) error = "몬스터 HP 1~100만, 속도 0~30, 개체수 1~100, 간격 0~30초를 사용하세요.";
            else if (seconds != 10f && seconds != 30f && seconds != 60f) error = "측정 시간은 10/30/60초입니다.";
            else if (repeats < 1 || repeats > 10) error = "반복은 1~10회입니다.";
            else if (seed < 0 || seed > 999999) error = "실험 시드는 0~999999입니다.";
            else if (serverPort < 1 || serverPort > 65535) error = "서버 포트를 확인하세요.";
            else if (previewVisual < -1 || previewVisual > 3) error = "미리보기 외형을 확인하세요.";
            else if (manualStats && (!Bound(damage, .001f, 100000f) || !Bound(attackRate, .01f, 20f) || !Bound(range, .1f, 100f)))
                error = "임시 능력치 범위: 피해 .001~10만, 초당공격 .01~20, 사거리 .1~100.";
            return error == null;
        }
        public static bool Bound(float value, float min, float max) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= min && value <= max;
    }
    [Serializable] public sealed class BalanceLabAlien { public long alienId; public string name; public string grade; public int level; public float damage; public float attackRate; public float range; }
    [Serializable] public sealed class BalanceLabPreview { public string balanceVersion; public string contentHash; public int maxLevel; public BalanceLabAlien[] aliens; }
}
#endif
