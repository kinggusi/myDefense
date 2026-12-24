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
            "네리온", "볼타", "베노크", "브레인코어", "타이탄골렘", "봄비", "프로스", "아스트로노바"
        };
        private static readonly string[] Sheets = { "Legend", "Unique", "Epic", "Normal", "Mythic" };
        private static readonly string[] Suffixes = { "", "Side", "Rear" };
        private static readonly BattleUnitPoseArt[] Bodies = new BattleUnitPoseArt[Count];
        private static readonly BattleUnitPoseArt[,] MutatedBodies = new BattleUnitPoseArt[3, 4];
        private static readonly BattleUnitPoseArt[] Featured = new BattleUnitPoseArt[4];
        private static Texture2D _portraits;

        public static string Label(long id) => id is >= 1 and <= Count ? Labels[id - 1] : null;
        public static bool UsesRoster(long id) => id is >= 1 and <= 28 or >= 33 and <= Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            System.Array.Clear(Bodies, 0, Bodies.Length);
            System.Array.Clear(MutatedBodies, 0, MutatedBodies.Length);
            System.Array.Clear(Featured, 0, Featured.Length);
            _portraits = null;
        }

        public static bool TryGet(long id, out BattleUnitPoseArt body)
        {
            body = null;
            if (!UsesRoster(id)) return false;
            var cached = Bodies[id - 1];
            if (cached?.Pose(BattleArtPose.Idle)?.Available == true)
            {
                body = cached;
                return true;
            }

            int sheet = id >= 33 ? 4 : (int)(id - 1) / 7;
            int cell = id >= 33 ? (int)id - 33 : ((int)id - 1) % 7;
            body = LoadBody(id, Sheets[sheet], cell);
            Bodies[id - 1] = body;
            return body != null;
        }

        // Mutation artwork never adds a summonable species.
        internal static BattleUnitPoseArt Mutation(long id, string type)
        {
            int species = id switch { 24 => 0, 4 => 1, 2 => 2, _ => -1 };
            int variant = type switch { "GIANT" => 0, "TOXIC" => 1, "FROZEN" => 2, "OBESE" => 3, _ => -1 };
            if (species < 0 || variant < 0 || (species == 2 && variant != 3)) return null;
            ref var entry = ref MutatedBodies[species, variant];
            if (entry?.Pose(BattleArtPose.Idle)?.Available != true)
                entry = variant switch
                {
                    3 => LoadBody(id, "Plump", species * 3),
                    2 => LoadBody(id, "Frost", species * 3),
                    _ => LoadBody(id, id == 24 ? "Normal" : "Legend", 7 + variant)
                };
            return entry;
        }

        private static BattleUnitPoseArt LoadBody(long id, string sheet, int cell)
        {
            var idle = LoadDirections(id, sheet, cell, false);
            if (idle == null) return null;
            var strike = id is >= 1 and <= 7 or >= 22 and <= 28
                ? LoadDirections(id, sheet, cell, true) : null;
            var shape = id switch
            {
                3 or 7 or 12 or 37 => BattleReliefShape.Armour,
                4 or 16 or 18 => BattleReliefShape.Console,
                6 or 11 or 13 or 28 or 40 => BattleReliefShape.Wings,
                17 or 22 or 23 or 24 or 39 => BattleReliefShape.Narrow,
                _ => BattleReliefShape.Pilot
            };
            return BattleUnitPoseArt.Roster(idle, strike, shape);
        }

        private static BattleDirectionArt LoadDirections(long id, string sheet, int cell, bool attack)
        {
            var textures = new Texture2D[3];
            var frames = new RectInt[3];
            var anchors = new Vector3[3];
            bool packed = sheet is "Frost" or "Plump";
            string prefix = "Battle/Roster/" + sheet + (attack ? "Strike" : "");
            for (int i = 0; i < textures.Length; i++)
            {
                string path = packed ? prefix : prefix + Suffixes[i];
                var texture = packed && i > 0 ? textures[0] : Resources.Load<Texture2D>(path);
                if (texture == null || texture.width != texture.height || texture.width < 3)
                {
                    Debug.LogWarning("Missing or invalid Battle atlas " + path);
                    return null;
                }
                textures[i] = texture;
                int index = packed ? cell + i : cell;
                frames[i] = Cell(index, 3, texture.width);
                anchors[i] = new Vector3(.5f, 0f, frames[i].height);
            }
            return BattleDirectionArt.Roster(textures, frames, anchors);
        }

        // Plan B is packed with transparent gutters and registered feet inside every cell.
        // Directions share the same top-left ordering, even when downsampled on mobile.
        private static RectInt Cell(int index, int columns, int edge)
        {
            int Pixel(int value) => Mathf.RoundToInt(value * (float)edge / columns);
            int col = index % columns, row = columns - 1 - index / columns;
            return new RectInt(Pixel(col), Pixel(row), Pixel(col + 1) - Pixel(col), Pixel(row + 1) - Pixel(row));
        }

        // The puppet variants share a controller, but the fourth column is an independent
        // doll so that idle, projectile and return art follow the live doll count.
        internal static BattleUnitPoseArt FeaturedUnit(BattleUnitVisual visual) =>
            FeaturedPart(visual switch
            {
                BattleUnitVisual.Diad => 0, BattleUnitVisual.Mecharon => 1,
                BattleUnitVisual.Puppeteer1 or BattleUnitVisual.Puppeteer2 => 2, _ => -1
            });

        internal static BattleUnitPoseArt FeaturedDoll => FeaturedPart(3);

        private static BattleUnitPoseArt FeaturedPart(int column)
        {
            if (column < 0) return null;
            if (Featured[column]?.Available(false) == true) return Featured[column];
            var textures = new Texture2D[3];
            for (int i = 0; i < textures.Length; i++)
            {
                string path = "Battle/Roster/Special" + Suffixes[i];
                textures[i] = Resources.Load<Texture2D>(path);
                if (textures[i] == null || textures[i].width != textures[i].height || textures[i].width < 4)
                {
                    Debug.LogWarning("Missing or invalid Battle atlas " + path);
                    return null;
                }
            }
            var poses = new BattleDirectionArt[4];
            for (int row = 0; row < poses.Length; row++)
            {
                var frames = new RectInt[3];
                var anchors = new Vector3[3];
                for (int i = 0; i < textures.Length; i++)
                {
                    frames[i] = Cell(row * 4 + column, 4, textures[i].width);
                    anchors[i] = new Vector3(.5f, 0f, frames[i].height);
                }
                poses[row] = BattleDirectionArt.Roster(textures, frames, anchors);
            }
            var shape = column switch
            {
                0 => BattleReliefShape.Twins,
                1 => BattleReliefShape.Armour,
                3 => BattleReliefShape.Doll,
                _ => BattleReliefShape.Pilot
            };
            return Featured[column] = BattleUnitPoseArt.FourPoses(poses, shape);
        }

        // The card includes the full puppet formation, unlike the independently animated board.
        // The caller owns the sprite only. Never load the turnarounds to draw a selection card.
        public static Sprite CreateAugmentPortrait(long id)
        {
            if (id is < 29 or > Count) return null;
            if (_portraits == null) _portraits = Resources.Load<Texture2D>("Battle/Roster/AugmentPortraits");
            if (_portraits == null || _portraits.width * 3 != _portraits.height * 4)
            {
                Debug.LogWarning("Missing or invalid Battle/Roster/AugmentPortraits");
                return null;
            }
            int index = (int)id - 29;
            float size = _portraits.width / 4f;
            return Sprite.Create(_portraits, new Rect(index % 4 * size, (2 - index / 4) * size, size, size),
                new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
        }

        public static Sprite CreatePreview(long id, BattleArtFacing facing = BattleArtFacing.Front)
        {
            if (!TryGet(id, out var body) && BattleUnitArtCatalog.TryGetCanonicalVisual(id, out var visual))
                body = FeaturedUnit(visual);
            return body?.Pose(BattleArtPose.Idle)?.Create(facing, 1.5f, false);
        }
    }
}
