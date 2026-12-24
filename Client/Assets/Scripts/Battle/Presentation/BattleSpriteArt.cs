using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    // Presentation identities are deliberately independent of canonical Alien IDs.
    public enum BattleUnitVisual { Diad, Mecharon, Puppeteer1, Puppeteer2 }
    public enum BattleArtFacing { Front, Side, Rear }
    public enum BattleArtPose { Idle, Windup, Attack, Recover }
    internal enum BattleReliefShape { Default, Pilot, Narrow, Wings, Armour, Console, Twins, Doll }

    [Serializable]
    public sealed class BattleDirectionArt
    {
        [SerializeField] private Texture2D _original;
        [SerializeField] private Texture2D _darkBold;
        [SerializeField] private RectInt[] _frames;
        [SerializeField] private float[] _feet;
        // Registered poses use one atlas. A roster turnaround has a separate sheet per view.
        [NonSerialized] private Texture2D[] _directions;
        // Pivot (xy) and units of source height (z) align the hand-painted contact points.
        [NonSerialized] private Vector3[] _registration;
        public bool Available => _original != null && _frames?.Length == 3 &&
            (_directions == null || _directions.Length == 3 && _directions[1] != null && _directions[2] != null);
        internal static BattleDirectionArt Roster(Texture2D[] textures, RectInt[] frames, Vector3[] registration) =>
            new BattleDirectionArt { _original = textures[0], _directions = textures, _frames = frames, _registration = registration };
        private BattleDirectionArt() { }
        public bool HasDarkBold => Available && _darkBold != null
            && _darkBold.width == _original.width && _darkBold.height == _original.height;
        public bool HasValidBounds
        {
            get
            {
                if (!Available) return false;
                for (int i = 0; i < _frames.Length; i++)
                    if (!BattleEffectArt.ValidFrame(OriginalAt(i), _frames[i])) return false;
                return true;
            }
        }
        private Texture2D OriginalAt(int index) => _directions == null ? _original : _directions[index];

        public Sprite Create(BattleArtFacing facing, float height, bool darkBold)
        {
            int index = (int)facing;
            if (!Available || (uint)index >= 3u || darkBold && !HasDarkBold || height <= 0f) return null;
            RectInt r = _frames[index];
            var texture = darkBold ? _darkBold : OriginalAt(index);
            if (!BattleEffectArt.ValidFrame(texture, r)) return null;
            float foot = _feet != null && _feet.Length == 3 ? _feet[index] : 0.5f;
            var anchor = _registration != null ? _registration[index] : new Vector3(foot, 0f, r.height);
            return Sprite.Create(texture,
                new Rect(r.x, r.y, r.width, r.height), new Vector2(anchor.x, anchor.y), anchor.z / height,
                0, SpriteMeshType.FullRect);
        }

#if UNITY_EDITOR
        public BattleDirectionArt(Texture2D original, Texture2D darkBold, RectInt[] frames, float[] feet)
        { _original = original; _darkBold = darkBold; _frames = frames; _feet = feet; }
#endif
    }

    [Serializable]
    public sealed class BattleUnitPoseArt
    {
        [SerializeField] private BattleDirectionArt[] _poses;
        private BattleUnitPoseArt() { }
        internal BattleReliefShape Shape { get; private set; }
        internal static BattleUnitPoseArt Roster(BattleDirectionArt idle, BattleDirectionArt attack, BattleReliefShape shape) =>
            new BattleUnitPoseArt { _poses = new[] { idle, null, attack }, Shape = shape };
        internal static BattleUnitPoseArt FourPoses(BattleDirectionArt[] poses, BattleReliefShape shape) =>
            new BattleUnitPoseArt { _poses = poses, Shape = shape };
        public BattleDirectionArt Pose(BattleArtPose pose)
            => _poses != null && (int)pose < _poses.Length ? _poses[(int)pose] : null;
        public bool Available(bool darkBold)
        {
            if (_poses == null || _poses.Length != 4) return false;
            foreach (BattleDirectionArt pose in _poses)
                if (pose == null || !pose.Available || darkBold && !pose.HasDarkBold) return false;
            return true;
        }
        public bool HasValidBounds
        {
            get { if (_poses == null || _poses.Length != 4) return false; foreach (var pose in _poses) if (pose?.HasValidBounds != true) return false; return true; }
        }
#if UNITY_EDITOR
        public BattleUnitPoseArt(BattleDirectionArt[] poses) => _poses = poses;
#endif
    }

    [Serializable]
    public sealed class BattleEffectArt
    {
        [SerializeField] private Texture2D _texture;
        [SerializeField] private RectInt[] _frames;
        public bool Available => _texture != null && _frames != null && _frames.Length == 6;
        public bool HasValidBounds => Available && ValidFrames(_texture, _frames);
        internal static bool ValidFrames(Texture2D texture, RectInt[] frames)
        {
            if (texture == null || frames == null) return false;
            foreach (var r in frames) if (!ValidFrame(texture, r)) return false;
            return true;
        }
        internal static bool ValidFrame(Texture2D texture, RectInt r)
            => texture != null && r.width > 0 && r.height > 0 && r.x >= 0 && r.y >= 0 &&
                (long)r.x + r.width <= texture.width && (long)r.y + r.height <= texture.height;
        public Sprite Create(int index)
        {
            if (!Available || index < 0 || index >= 6) return null;
            RectInt r = _frames[index];
            if (r.width <= 0 || r.height <= 0) return null;
            return Sprite.Create(_texture, new Rect(r.x, r.y, r.width, r.height), Vector2.one * .5f,
                Mathf.Max(r.width, r.height), 0, SpriteMeshType.FullRect);
        }
#if UNITY_EDITOR
        public BattleEffectArt(Texture2D texture, RectInt[] frames) { _texture = texture; _frames = frames; }
#endif
    }

    public static class BattleSpriteGeometry
    {
        // Directional sprites already contain the overhead perspective. Keep their painted plane
        // facing the gameplay camera as the HUD, spectator or development view changes projection.
        public static Quaternion ViewRotation
        {
            get
            {
                Camera camera = Camera.main;
                return camera != null ? camera.transform.rotation * Quaternion.Euler(-25f, 0f, 0f) : Quaternion.Euler(25f, 0f, 0f);
            }
        }
        public static Mesh CreateRelief(Sprite pose) => CreateRelief(pose, BattleReliefShape.Default, BattleArtFacing.Front);

        // Smooth lobes in cell coordinates. Head, hull and tools each turn the light
        // independently. Only built on first use of a cached pose, never per frame.
        private static float Depth(BattleReliefShape shape, BattleArtFacing facing, float u, float v)
        {
            if (shape == BattleReliefShape.Default)
                return .13f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI);

            float Dome(float x, float y, float rx, float ry)
            {
                float dx = (u - x) / rx, dy = (v - y) / ry;
                float t = Mathf.Max(0f, 1f - dx * dx - dy * dy);
                return t * t;
            }

            bool side = facing == BattleArtFacing.Side;
            float face = side ? .60f : .50f;
            float hull = .061f * Dome(.5f, .46f, .50f, .52f);
            float Pair(float offset, float y, float width, float height) =>
                Dome(.5f - offset, y, width, height) + Dome(.5f + offset, y, width, height);
            return hull + (shape switch
            {
                BattleReliefShape.Twins when !side => .106f * Pair(.182f, .607f, .221f, .268f)
                    + .042f * Dome(.5f, .275f, .26f, .214f),
                BattleReliefShape.Armour => .097f * Dome(face, .711f, .26f, .224f)
                    + .103f * Pair(.273f, .397f, .214f, .252f) + .045f * Dome(.5f, .38f, .2f, .24f),
                BattleReliefShape.Console => .087f * Dome(face, .65f, .297f, .246f)
                    + .109f * Dome(.5f, .359f, .466f, .216f),
                BattleReliefShape.Wings => .104f * Dome(face, .541f, .245f, .314f)
                    + .056f * Pair(.309f, .53f, .208f, .325f),
                BattleReliefShape.Doll => .121f * Dome(face, .62f, .33f, .34f),
                _ => .102f * Dome(face, .615f, shape == BattleReliefShape.Narrow ? .26f : .343f, .284f)
                    + .056f * Dome(.50f, .286f, .273f, .224f)
            });
        }

        internal static Mesh CreateRelief(Sprite pose, BattleReliefShape shape, BattleArtFacing facing)
        {
            int segments = shape == BattleReliefShape.Default ? 12 : 20;
            int stride = segments + 1;
            var vertices = new Vector3[stride * stride];
            var uv = new Vector2[vertices.Length];
            var poseUv = new Vector2[vertices.Length];
            var indices = new int[segments * segments * 6];
            float height = pose.rect.height / pose.pixelsPerUnit;
            for (int row = 0; row <= segments; row++)
            for (int col = 0; col <= segments; col++)
            {
                float u = (float)col / segments, v = (float)row / segments;
                int i = row * stride + col;
                poseUv[i] = new Vector2(u, v);
                vertices[i] = new Vector3((u * pose.rect.width - pose.pivot.x) / pose.pixelsPerUnit,
                    (v * pose.rect.height - pose.pivot.y) / pose.pixelsPerUnit,
                    -height * Depth(shape, facing, u, v));
                uv[i] = new Vector2((pose.rect.x + u * pose.rect.width) / pose.texture.width,
                    (pose.rect.y + v * pose.rect.height) / pose.texture.height);
            }
            int o = 0;
            for (int row = 0; row < segments; row++)
            for (int col = 0; col < segments; col++)
            {
                int l = row * stride + col, h = l + stride;
                indices[o++] = l; indices[o++] = h; indices[o++] = l + 1;
                indices[o++] = l + 1; indices[o++] = h; indices[o++] = h + 1;
            }
            var mesh = new Mesh { name = "Battle Artwork Relief" };
            mesh.vertices = vertices; mesh.uv = uv; mesh.uv2 = poseUv; mesh.triangles = indices;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        public static void Release(UnityEngine.Object owned)
        {
            if (owned == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(owned);
            else UnityEngine.Object.DestroyImmediate(owned);
        }
    }

    /// <summary>Reference-counted pose geometry shared by matching units. Original textures are never owned here.</summary>
    public static class BattleUnitPoseCache
    {
        private sealed class Entry {public Sprite Sprite;public Mesh Mesh;public int References;}
        private static readonly Dictionary<(BattleUnitPoseArt art,BattleArtPose pose,BattleArtFacing facing,float height,bool dark,bool register),Entry> Entries=new();
        private static readonly Dictionary<Sprite,(BattleUnitPoseArt art,BattleArtPose pose,BattleArtFacing facing,float height,bool dark,bool register)> Keys=new();
        public static int PoseCount=>Entries.Count;
        public static int CreatedCount {get;private set;}
        public static Sprite Acquire(BattleUnitPoseArt art,BattleArtPose pose,BattleArtFacing facing,float height,bool dark,bool register,out Mesh mesh)
        {
            var key=(art,pose,facing,height,dark,register);
            if(!Entries.TryGetValue(key,out Entry entry))
            {
                Sprite sprite=art.Pose(pose)?.Create(facing,height,dark);if(sprite==null){mesh=null;return null;}
                mesh=BattleSpriteGeometry.CreateRelief(sprite, art.Shape, facing);
                if(register)
                {
                    Sprite idle=art.Pose(BattleArtPose.Idle).Create(facing,height,dark);
                    float factor=(idle.rect.width/idle.pixelsPerUnit)/(sprite.rect.width/sprite.pixelsPerUnit);
                    Vector3[] vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i].x*=factor;
                    mesh.vertices=vertices;mesh.RecalculateBounds();BattleSpriteGeometry.Release(idle);
                }
                entry=new Entry{Sprite=sprite,Mesh=mesh};Entries.Add(key,entry);Keys.Add(sprite,key);CreatedCount++;
            }
            entry.References++;mesh=entry.Mesh;return entry.Sprite;
        }
        public static void Retain(Sprite sprite){if(sprite!=null&&Keys.TryGetValue(sprite,out var key))Entries[key].References++;}
        public static void Release(Sprite sprite)
        {
            if(sprite==null||!Keys.TryGetValue(sprite,out var key))return;
            Entry entry=Entries[key];if(--entry.References>0)return;
            Keys.Remove(sprite);Entries.Remove(key);BattleSpriteGeometry.Release(entry.Mesh);BattleSpriteGeometry.Release(entry.Sprite);
        }
    }
}
