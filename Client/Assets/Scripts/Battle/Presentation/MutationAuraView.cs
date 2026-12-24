using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyDefense.Battle.Presentation
{
    /// <summary>One camera-facing orbit at the painted foot. Only active DNA owns a visible pass.</summary>
    public sealed class MutationAuraView : MonoBehaviour
    {
        private const string ShaderPath = "Battle/Presentation/Mutation/DnaOrbit";
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private readonly Transform[] _groups = new Transform[Profiles.Length];
        private Transform _auraRoot;
        private BattleUnitArtView _art;
        private Material _ink;
        private Mesh _plane;
        private float _elapsed, _rate;

        public string ActiveMutationType { get; private set; } = "NONE";

        public void Apply(string mutationType)
        {
            var profile = Resolve(mutationType);
            bool active = profile.Type != null;
            ActiveMutationType = profile.Type ?? "NONE";
            if (_art == null) TryGetComponent(out _art);
            if (_art != null) _art.ApplyMutationAppearance(ActiveMutationType);
            if (!active)
            {
                if (_auraRoot != null) _auraRoot.gameObject.SetActive(false);
                return;
            }

            if (_auraRoot == null && !CreateOrbit()) return;
            _elapsed = 0f;
            _rate = profile.Rate;
            _ink.SetColor("_Tint", profile.Color);
            _ink.SetFloat("_Facets", profile.Facets);
            _ink.SetVector("_Size", new Vector4(profile.Width, profile.Height, 0f, 0f));
            _ink.SetFloat(Phase, 0f);
            for (int i = 0; i < Profiles.Length; i++)
                _groups[i].gameObject.SetActive(Profiles[i].Type == profile.Type);
            _auraRoot.gameObject.SetActive(isActiveAndEnabled);
            Anchor();
        }

        private void OnEnable()
        {
            if (_auraRoot != null && ActiveMutationType != "NONE") _auraRoot.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (_auraRoot != null) _auraRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_auraRoot == null || !_auraRoot.gameObject.activeSelf) return;
            _elapsed += Time.deltaTime;
            _ink.SetFloat(Phase, _elapsed * _rate);
            Anchor();
        }

        private void Anchor()
        {
            // A restored slot can receive DNA before its body is bound. Both grids and
            // the showroom use the body's ground socket, independent of the tile's Y scale.
            if (_art == null) TryGetComponent(out _art);
            _auraRoot.position = _art != null && _art.IsArtworkActive
                ? _art.Foot : transform.position - Vector3.up * .735f;
        }

        private bool CreateOrbit()
        {
            Shader shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogWarning("Missing Battle DNA orbit shader at " + ShaderPath, this);
                return false;
            }

            _ink = new Material(shader);
            _plane = new Mesh
            {
                name = "DNA orbit plane",
                vertices = new[] { new Vector3(-.5f,0,0), new Vector3(.5f,0,0), new Vector3(-.5f,1,0), new Vector3(.5f,1,0) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0,2,1, 2,3,1 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 4f)
            };
            _auraRoot = new GameObject("MutationAura").transform;
            _auraRoot.SetParent(transform, false);
            for (int i = 0; i < Profiles.Length; i++)
            {
                var profile = Profiles[i];
                var group = new GameObject("Profile_" + profile.Type);
                group.SetActive(false);
                group.transform.SetParent(_auraRoot, false);
                _groups[i] = group.transform;
                var orbit = new GameObject("Orbit", typeof(MeshFilter), typeof(MeshRenderer));
                orbit.transform.SetParent(group.transform, false);
                orbit.transform.localScale = new Vector3(profile.Width, profile.Height, 1f);
                orbit.GetComponent<MeshFilter>().sharedMesh = _plane;
                var renderer = orbit.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _ink;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return true;
        }

        private void OnDestroy()
        {
            if (_auraRoot != null) BattleSpriteGeometry.Release(_auraRoot.gameObject);
            BattleSpriteGeometry.Release(_plane);
            BattleSpriteGeometry.Release(_ink);
        }

        public static string ResolveMarker(string mutationType) => Resolve(mutationType).Marker ?? string.Empty;
        public static Color ResolveColor(string mutationType) => Resolve(mutationType).Color;

        private static Profile Resolve(string type)
        {
            if (string.IsNullOrWhiteSpace(type)) return default;
            type = type.Trim();
            foreach (var profile in Profiles)
                if (string.Equals(profile.Type, type, StringComparison.OrdinalIgnoreCase)) return profile;
            return default;
        }

        private readonly struct Profile
        {
            public readonly string Type, Marker;
            public readonly Color Color;
            public readonly float Width, Height, Rate, Facets;
            public Profile(string type, string marker, Color color, float width, float height, float rate, float facets)
            {
                Type = type; Marker = marker; Color = color;
                Width = width; Height = height; Rate = rate; Facets = facets;
            }
        }

        private static readonly Profile[] Profiles =
        {
            new("GIANT",   "GIA", new Color(1f, .35f, .15f), 1.16f, .74f, .88f, 3),
            new("BERSERK", "BER", new Color(.75f, .05f, .05f), 1.10f, .91f, 1.70f, 5),
            new("SWIFT",   "SWI", new Color(.1f, .85f, 1f), 1.09f, .83f, 2.05f, 2),
            new("TOXIC",   "TOX", new Color(.25f, 1f, .2f), 1.12f, .79f, 1.15f, 4),
            new("GREEDY",  "GRE", new Color(1f, .8f, .05f), 1.08f, .82f, 1.30f, 6),
            new("OBESE",   "OBE", new Color(.8f, .25f, .95f), 1.16f, .69f, -.78f, 2),
            new("FROZEN",  "FRO", new Color(.35f, .6f, 1f), 1.10f, .87f, .72f, 6),
            new("BLANK",   "BLK", new Color(.55f, .55f, .55f), 1.02f, .63f, 0f, 1)
        };
    }
}
