using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Battle art only. A slot here never changes the owned, unlocked or summonable pools.</summary>
    public static class BattleRosterArt
    {
        public const int Count = 44;
        // Visual slots only. Keep these independent of the random merge, unlock and skill tables.
        // Lower grades share motifs by column, not an evolution target.
        private static readonly string[] Families =
            { "버블리", "트윈블레이드", "섀도우", "볼타", "봄비", "프로스", "윈디" };
        private static readonly string[] Mythics =
        {
            "디아드", "메카론", "퍼펫티어 · 군단", "퍼펫티어 · 귀환",
            "네리온", "루나", "베노크", "브레인코어", "타이탄골렘", "마그몬", "오키드", "아스트로노바",
            "피닉스", "솔라", "사이오닉", "캐논"
        };
        // Long edge of the painted silhouette as a percentage of a tile (catalogue 07).
        private static readonly byte[] Sizes =
        {
            92,98,97,94,91,96,85,          // Legendary
            82,88,87,85,82,87,76,          // Unique
            74,79,78,76,73,78,69,          // Epic
            66,71,70,68,66,70,62,          // Normal
            108,112,114,114,105,109,108,106,116,111,107,112,118,109,106,112
        };

        // Contact patches keep their catalogue size. Only the Mythic body grows above the socket.
        internal static float FootprintRatio(long id) => id is >= 1 and <= Count ? Sizes[id - 1] * .01f : 1f;
        internal static float TileRatio(long id) => FootprintRatio(id) * (id is >= 29 and <= Count ? 1.05f : 1f);

        // Linear light on crests and armour. Keep the eyes and dark outlines legible at 32 px.
        internal static Vector4 RankLight(long id) => id switch
        {
            >= 29 and <= Count => new(1f, .34f, .69f, 1f),
            >= 1 and <= 7 => new(.27f, 1f, .61f, .76f),
            >= 8 and <= 14 => new(1f, .69f, .22f, .50f),
            >= 15 and <= 21 => new(.68f, .51f, 1f, .28f),
            _ => Vector4.zero
        };

        private static readonly string[] Sheets = { "Legend", "Unique", "Epic", "Normal", "Mythic" };
        private static readonly string[] Suffixes = { "", "Side", "Rear" };
        private static readonly BattleUnitPoseArt[] Bodies = new BattleUnitPoseArt[Count];
        private static readonly BattleUnitPoseArt[] Featured = new BattleUnitPoseArt[4];
        private static readonly BattleUnitPoseArt[] Ready = new BattleUnitPoseArt[3];
        // Authored at 2172 x 724. Register the bottom of each silhouette against
        // the same 6% gutter as the attack sheets. The cannon extends into cell 2.
        private static readonly RectInt[] ReadyFrames =
        {
            new(42, 40, 640, 640), new(707, 16, 700, 700), new(1418, 6, 724, 712)
        };
        private static Texture2D _portraits;

        public static string Label(long id) => id switch
        {
            >= 1 and <= 28 => Families[(id - 1) % 7],
            >= 29 and <= Count => Mythics[id - 29],
            _ => null
        };
        public static bool UsesRoster(long id) => id is >= 1 and <= 28 or >= 33 and <= Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            System.Array.Clear(Bodies, 0, Bodies.Length);
            System.Array.Clear(Featured, 0, Featured.Length);
            System.Array.Clear(Ready, 0, Ready.Length);
            _portraits = null;
        }

        // Front guard only. Keep the portrait, inspection and strike paths independent.
        internal static BattleUnitPoseArt ReadyPose(long id)
        {
            int index = id switch { 1 => 0, 2 => 1, 30 => 2, _ => -1 };
            if (index < 0) return null;
            if (Ready[index]?.Pose(BattleArtPose.Idle)?.Available == true) return Ready[index];
            var texture = Resources.Load<Texture2D>("Battle/Roster/Ready");
            if (texture == null || texture.width < 3 || Mathf.Abs(texture.width - 3 * texture.height) > 4)
            {
                Debug.LogWarning("Missing or invalid Battle atlas Battle/Roster/Ready");
                return null;
            }
            RectInt src = ReadyFrames[index];
            float sx = texture.width / 2172f, sy = texture.height / 724f;
            var rect = new RectInt(Mathf.RoundToInt(src.x * sx), Mathf.RoundToInt(src.y * sy),
                Mathf.RoundToInt(src.width * sx), Mathf.RoundToInt(src.height * sy));
            var anchor = new Vector3(.5f, 0f, index == 2 ? 750f * sy : rect.height);
            var idle = BattleDirectionArt.Roster(new[] { texture, texture, texture },
                new[] { rect, rect, rect }, new[] { anchor, anchor, anchor });
            var shape = index switch
            {
                0 => BattleReliefShape.Narrow, 1 => BattleReliefShape.Pilot, _ => BattleReliefShape.Armour
            };
            return Ready[index] = BattleUnitPoseArt.Roster(idle, null, shape);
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

        private static BattleUnitPoseArt LoadBody(long id, string sheet, int cell)
        {
            var idle = LoadDirections(sheet, cell);
            if (idle == null) return null;
            // Last two cells on the large strike sheet are Phoenix and Cannon.
            var strike = id switch
            {
                >= 1 and <= 7 or >= 22 and <= 28 => LoadDirections(sheet + "Strike", cell),
                41 => LoadDirections("LegendStrike", 7),
                44 => LoadDirections("LegendStrike", 8),
                _ => null
            };
            var shape = id switch
            {
                37 or 38 => BattleReliefShape.Armour,
                34 or 36 or 42 or 44 => BattleReliefShape.Console,
                39 or 40 or 41 => BattleReliefShape.Wings,
                <= 28 when cell is 0 or 3 or 5 => BattleReliefShape.Narrow,
                <= 28 when cell == 6 => BattleReliefShape.Wings,
                _ => BattleReliefShape.Pilot
            };
            return BattleUnitPoseArt.Roster(idle, strike, shape);
        }

        private static BattleDirectionArt LoadDirections(string sheet, int cell)
        {
            var textures = new Texture2D[3];
            var frames = new RectInt[3];
            var anchors = new Vector3[3];
            int columns = sheet == "Mythic" ? 4 : 3;
            for (int i = 0; i < textures.Length; i++)
            {
                string path = "Battle/Roster/" + sheet + Suffixes[i];
                var texture = Resources.Load<Texture2D>(path);
                if (texture == null || texture.width * 3 != texture.height * columns || texture.height < 3)
                {
                    Debug.LogWarning("Missing or invalid Battle atlas " + path);
                    return null;
                }
                textures[i] = texture;
                frames[i] = Cell(cell, columns, texture.width, 3);
                anchors[i] = new Vector3(.5f, 0f, frames[i].height);
            }
            return BattleDirectionArt.Roster(textures, frames, anchors);
        }

        // The sheets are packed with transparent gutters and registered feet inside every cell.
        // Directions share the same top-left ordering, even when downsampled on mobile.
        private static RectInt Cell(int index, int columns, int edge, int rows)
        {
            int Pixel(int value) => Mathf.RoundToInt(value * (float)edge / columns);
            int col = index % columns, row = rows - 1 - index / columns;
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
                    frames[i] = Cell(row * 4 + column, 4, textures[i].width, 4);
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
            if (_portraits == null || _portraits.width != _portraits.height)
            {
                Debug.LogWarning("Missing or invalid Battle/Roster/AugmentPortraits");
                return null;
            }
            int index = (int)id - 29;
            float size = _portraits.width / 4f;
            return Sprite.Create(_portraits, new Rect(index % 4 * size, (3 - index / 4) * size, size, size),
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
