using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Battle art only. A slot here never changes the owned, unlocked or summonable pools.</summary>
    public static class BattleRosterArt
    {
        public const int Count = 40;
        // These labels describe the draft artwork. The authoritative balance names remain independent.
        private static readonly string[] Labels =
        {
            "플레임", "트윈블레이드", "골렘", "캐논", "사이오닉", "크레센트", "가디언",
            "알케미", "크리스탈", "섀도우", "피닉스", "트리톤", "오키드", "솔라",
            "마그몬", "에코", "크로니", "유포", "루나", "젤리", "허니",
            "버블리", "스파키", "리프리", "락키", "플레리", "실리", "윈디",
            "디아드", "메카론", "퍼펫티어 · 군단", "퍼펫티어 · 귀환",
            "네리온", "볼타", "베노크", "브레인코어", "타이탄골렘", "봄리", "프로스", "아스트로노바"
        };
        private static readonly string[] Sheets = { "Legend", "Unique", "Epic", "Normal", "Mythic" };
        private static readonly BattleUnitPoseArt[] Fronts = new BattleUnitPoseArt[Count];

        public static string Label(long id) => id is >= 1 and <= Count ? Labels[id - 1] : null;
        public static bool UsesFront(long id) => id is >= 1 and <= 28 or >= 33 and <= Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => System.Array.Clear(Fronts, 0, Fronts.Length);

        public static bool TryFront(long id, out BattleUnitPoseArt body)
        {
            body = null;
            if (!UsesFront(id)) return false;
            body = Fronts[id - 1];
            if (body?.Pose(BattleArtPose.Idle)?.HasFront == true) return true;

            int sheet = (int)(id - 1) / 7;
            if (id >= 33) sheet = 4;
            int cell = id >= 33 ? (int)id - 33 : ((int)id - 1) % 7;
            var texture = Resources.Load<Texture2D>("Battle/Roster/" + Sheets[sheet]);
            if (texture == null || texture.width != texture.height || texture.width % 3 != 0) return false;
            int size = texture.width / 3;
            var area = new RectInt(cell % 3 * size, (2 - cell / 3) * size, size, size);
            // Astronova's halo extends two source pixels above the nominal gutter.
            if (id == 40) area.yMax += Mathf.CeilToInt(size * 2f / 418f);
            body = BattleUnitPoseArt.FrontOnly(texture, area);
            Fronts[id - 1] = body;
            return true;
        }

        // Caller owns the preview sprite, never the shared texture.
        public static Sprite CreatePreview(long id)
        {
            if (TryFront(id, out var body))
                return body.Pose(BattleArtPose.Idle).Create(BattleArtFacing.Front, 1.5f, false);
            if (!BattleUnitArtCatalog.TryGetCanonicalVisual(id, out var visual)) return null;
            var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            return catalog != null ? catalog.Unit(visual)?.Pose(BattleArtPose.Idle)?.Create(BattleArtFacing.Front, 1.5f, true) : null;
        }
    }
}
