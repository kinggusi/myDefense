using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyDefense.Battle.Presentation
{
    /// <summary>One world-space floor mesh for both boards. The GPU animates the light between board changes.</summary>
    internal sealed class BattleGradeFootlights : IDisposable
    {
        private const int Capacity = 2 * 24;
        private static readonly Vector3 Lift = new(0f, .005f, .061f);
        private static readonly Vector2[] Corners =
        {
            new(-.52f, -.29f), new(.52f, -.29f), new(.52f, .30f), new(-.52f, .30f)
        };
        // Linear emission values. The matching HUD palette is in display space.
        private static readonly Color[] Emission =
        {
            new(.85f, .93f, 1f), new(.54f, .048f, 1f), new(1f, .49f, .008f),
            new(.012f, 1f, .24f), new(1f, .023f, .175f)
        };

        private readonly MeshRenderer _renderer;
        private readonly Material _material;
        private readonly Mesh _mesh;
        private readonly Vector3[] _vertices = new Vector3[Capacity * 4];
        private readonly Vector2[] _offsets = new Vector2[Capacity * 4];
        private readonly Vector2[] _grades = new Vector2[Capacity * 4];
        private readonly Color[] _colors = new Color[Capacity * 4];
        private readonly int[] _indices = new int[Capacity * 6];
        private readonly Vector3[] _centers = new Vector3[Capacity];
        private Matrix4x4 _toLocal;
        private int _count, _uploaded;
        private bool _moved, _dirty;

        public static BattleGradeFootlights Create(Transform parent)
        {
            const string path = "Battle/Presentation/GradeFootlight";
            var shader = Resources.Load<Shader>(path);
            if (shader != null && shader.isSupported) return new BattleGradeFootlights(parent, shader);
            Debug.LogWarning("Battle footlight shader unavailable. Using HUD grade lights. " + path, parent);
            return null;
        }

        private BattleGradeFootlights(Transform parent, Shader shader)
        {
            _mesh = new Mesh { name = "Board grade lights" };
            _mesh.MarkDynamic();
            _material = new Material(shader);
            var go = new GameObject("Grade footlights", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, true);
            go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.GetComponent<MeshRenderer>();
            _renderer.enabled = false;
            _renderer.sharedMaterial = _material;
            _renderer.sortingOrder = 1;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            for (int i = 0; i < Capacity; ++i)
            {
                int index = i * 6, vertex = i * 4;
                _indices[index] = _indices[index + 3] = vertex;
                _indices[index + 1] = _indices[index + 5] = vertex + 2;
                _indices[index + 2] = vertex + 1;
                _indices[index + 4] = vertex + 3;
                Array.Copy(Corners, 0, _offsets, vertex, 4);
            }
        }

        public void Begin()
        {
            _count = 0;
            var matrix = _renderer.transform.worldToLocalMatrix;
            _moved = _toLocal != matrix;
            _toLocal = matrix;
        }

        public void Add(Vector3 foot, Vector3 previewOffset, byte grade)
        {
            if (grade >= Emission.Length || _count >= Capacity) return;
            int index = _count++, vertex = index * 4;
            Vector3 origin = foot + Lift;
            Vector3 center = origin + previewOffset;
            // Dragging moves the light without changing the spark phase at every pixel.
            Vector2 parameters = new(grade, origin.x * 13.7f + origin.z * 7.8f);
            if (!_moved && index < _uploaded && _centers[index] == center && _grades[vertex] == parameters)
                return;

            _centers[index] = center;
            for (int j = 0; j < 4; ++j)
            {
                var p = Corners[j];
                _vertices[vertex + j] = _toLocal.MultiplyPoint3x4(center + new Vector3(p.x, 0, p.y));
                _grades[vertex + j] = parameters;
                _colors[vertex + j] = Emission[grade];
            }
            _dirty = true;
        }

        public void End()
        {
            if (_count == 0) { Hide(); return; }
            if (_dirty || _count != _uploaded)
            {
                if (_count < _uploaded) _mesh.Clear();
                int size = _count * 4;
                _mesh.SetVertices(_vertices, 0, size);
                _mesh.SetUVs(1, _grades, 0, size);
                _mesh.SetColors(_colors, 0, size);
                if (_count != _uploaded)
                {
                    _mesh.SetUVs(0, _offsets, 0, size);
                    _mesh.SetIndices(_indices, 0, _count * 6, MeshTopology.Triangles, 0);
                }
                _uploaded = _count;
                _dirty = false;
            }
            if (!_renderer.enabled) _renderer.enabled = true;
        }

        public void Hide()
        {
            _toLocal = default;
            if (_renderer != null && _renderer.enabled) _renderer.enabled = false;
        }

        public void Dispose()
        {
            Hide();
            if (_renderer != null) BattleSpriteGeometry.Release(_renderer.gameObject);
            BattleSpriteGeometry.Release(_material);
            BattleSpriteGeometry.Release(_mesh);
        }
    }
}
