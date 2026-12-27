using System.Collections.Generic;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    // Per-species geometry shared across a wave. Coordinates are artist-trimmed LTRB,
    // from the upper left of each 1536 x 1024 plate. No sprite slicing on the CPU.
    internal sealed class BattlePlanetFauna
    {
        private static readonly Vector4[] Cuts =
        {
            new(128,40,436,315), new(492,34,926,304), new(938,14,1510,339),
            new(135,350,420,634), new(469,350,840,647), new(864,345,1528,646),
            new(112,697,364,960), new(406,672,802,997), new(847,649,1497,1005),
            new(113,90,410,334), new(462,43,883,330), new(889,36,1530,334),
            new(90,441,371,636), new(459,358,868,645), new(895,337,1512,648),
            new(103,687,374,985), new(431,666,827,989), new(859,654,1525,1005),
            new(146,123,411,335), new(453,57,841,338), new(906,28,1521,345),
            new(92,428,400,622), new(439,354,820,630), new(868,346,1516,646),
            new(103,702,418,970), new(490,650,817,977), new(843,648,1509,1008)
        };

        private static readonly Dictionary<int,BattlePlanetFauna> Active = new();
        internal readonly Texture2D Texture;
        internal readonly Vector4 Cell;
        internal readonly Mesh Surface;
        internal readonly float Top;
        private readonly int _key;
        private int _users;

        public static BattlePlanetFauna Acquire(int world, int rank)
        {
            if (world < 1 || world > 9 || rank < 0 || rank > 2) return null;
            int key = (world - 1) * 3 + rank;
            if (!Active.TryGetValue(key, out var item) || !item.Surface || !item.Texture)
            {
                var texture = Resources.Load<Texture2D>("Battle/Roster/Fauna" + (key / 9 + 1));
                if (!texture) return null;
                Active[key] = item = new BattlePlanetFauna(key, texture);
            }
            item._users++;
            return item;
        }

        public void Release()
        {
            if (--_users != 0) return;
            if (Active.TryGetValue(_key, out var item) && item == this) Active.Remove(_key);
            BattleSpriteGeometry.Release(Surface);
        }

        private BattlePlanetFauna(int key, Texture2D texture)
        {
            Texture = texture;
            _key = key;
            var cut = Cuts[key];
            float width = cut.z - cut.x, height = cut.w - cut.y;
            var uv = new Rect(cut.x / 1536f, 1 - cut.w / 1024f, width / 1536f, height / 1024f);
            Cell = new Vector4(uv.x * texture.width, uv.y * texture.height, uv.width * texture.width, uv.height * texture.height);
            // Keep the lane and the hit socket readable even for long tails and spread wings.
            float aspect = width / height;
            float fit = Mathf.Min(1f, (key % 3 == 2 ? 1.14f : 1.25f) / aspect);
            // Compress around the same point used by the live and despawned projectile sockets.
            float bottom = (1f - fit) * BattleMonsterArtView.ContactFraction;
            Top = bottom + fit;
            const int columns = 16, rows = 12, stride = columns + 1;
            var points = new Vector3[stride * (rows + 1)];
            var coords = new Vector2[points.Length];
            var triangles = new int[columns * rows * 6];
            int t = 0;
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= columns; i++)
            {
                int n = j * stride + i;
                float x = (float)i / columns, y = (float)j / rows;
                points[n] = new Vector3((x - .5f) * aspect * fit, bottom + y * fit, 0f);
                coords[n] = uv.position + Vector2.Scale(new Vector2(x,y), uv.size);
                if (i == columns || j == rows) continue;
                triangles[t++] = n; triangles[t++] = n + stride; triangles[t++] = n + 1;
                triangles[t++] = n + 1; triangles[t++] = n + stride; triangles[t++] = n + stride + 1;
            }
            Surface = new Mesh { name = "Battle fauna " + key, vertices = points, uv = coords, triangles = triangles };
            Surface.bounds = new Bounds(Vector3.up * .5f, new Vector3(2,1.4f,.1f));
            Surface.UploadMeshData(true);
        }
    }
}
