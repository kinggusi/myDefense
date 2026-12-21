using System.Collections.Generic;
using MyDefense.Battle.Combat;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Passive artwork only. It never reads or changes combat statistics.</summary>
    public sealed class BattleUnitArtView : MonoBehaviour
    {
        private BattleUnitArtCatalog _catalog;
        private BattleUnitVisual _kind;
        private UnitPresentationProfile _profile;
        private BattleUnitPoseArt _front;
        public bool IsFrontOnly => _front != null;
        private bool _darkBold;
        private Transform _stage;
        private Material _material;
        private MeshRenderer _legacy;
        private bool _legacyEnabled;
        private readonly Dictionary<(BattleUnitPoseArt, BattleArtPose, BattleArtFacing), Sprite> _sprites = new();
        private readonly Dictionary<Sprite, Mesh> _meshes = new();
        private ArtNode _body;
        private readonly ArtNode[] _dolls = new ArtNode[3];
        private readonly LineRenderer[,] _strings = new LineRenderer[3, 3];
        private Material _stringMaterial;
        private readonly Vector3[] _curve = new Vector3[20];
        private readonly SpriteRenderer[] _ribbonPulses = new SpriteRenderer[3];
        private readonly SpriteRenderer[] _ribbonEnds = new SpriteRenderer[3];
        private SpriteRenderer _handGlow;
        private Sprite _handMagic;
        private readonly Dictionary<ulong, (Vector3 position, int doll)> _flights = new();
        private float _shotTime = -100f;
        private float _returnStarted = float.NegativeInfinity;
        private Vector3 _returnFrom;
        private Vector3 _aim;
        private BattleArtFacing _facing;
        private bool _mirror;
        private int _shotPattern;
        private bool _strongShot;
        private float _idlePhase;
        private bool _released;
        private Texture2D _shadowTexture;
        private Sprite _shadowSprite;
        private SpriteRenderer _shadow;
        private float _previewDim=1;
        private Transform _tileParent;
        private Mesh _tileMesh;
        public bool TryGetBodyBounds(out Bounds bounds){if(_body==null||!IsArtworkActive){bounds=default;return false;}bounds=_body.Bounds;return true;}
        public GameObject CreateRenderGhost()
        {
            if(_stage==null)return null;
            GameObject ghost=Instantiate(_stage.gameObject);ghost.name="Unit render-only drag preview";
            ghost.transform.SetPositionAndRotation(_stage.position,_stage.rotation);ghost.transform.localScale=_stage.lossyScale;
            ghost.AddComponent<BattleRenderGhostLease>().Initialize(_sprites.Values,_stage);
            return ghost;
        }
        public void SetPreviewDim(float value){_previewDim=Mathf.Clamp01(value);}
        public BattleUnitVisual Visual => _kind;
        public BattleUnitArtCatalog Catalog => _catalog;
        public UnitPresentationProfile Profile => _profile;
        public bool DarkBold => _darkBold;
        public long BoundSpecId { get; private set; }
        public bool IsArtworkActive => !_released && _stage != null;
        public int ObservedShotOrdinal { get; private set; }
        public uint ShotGeneration { get; private set; }
        public Vector3 Foot
        {
            get
            {
                Vector3 foot = transform.position + (_profile != null ? _profile.footOffset : -Vector3.up * .735f);
                Transform parent = transform.parent;
                if (_tileParent != parent)
                {
                    _tileParent = parent;
                    _tileMesh = parent != null && parent.name.StartsWith("Tile_", System.StringComparison.Ordinal)
                        && parent.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                }
                // Spawned units and moved units both stand on the painted tile surface.
                if (parent != null && _tileMesh != null)
                {
                    foot.y = parent.TransformPoint(Vector3.up * _tileMesh.bounds.max.y).y + .010f
                        + (_profile != null ? _profile.footOffset.y + .735f : 0f);
                    // The front sheets include a transparent margin below the feet.
                    // Keep the contact shadow with the body, inside the painted tile.
                    if (_front != null) foot.z -= .16f;
                }
                return foot;
            }
        }
        private static Quaternion ArtRotation => BattleSpriteGeometry.ViewRotation;

        public bool Configure(BattleUnitArtCatalog catalog, BattleUnitVisual kind, bool darkBold)
            => ConfigureInternal(catalog, kind, darkBold, null);

        public bool Configure(UnitPresentationProfile profile, bool darkBold)
            => profile != null && profile.IsValid(darkBold, out _)
                && ConfigureInternal(profile.fallbackCatalog, profile.animationArchetype, darkBold, profile);

        public bool ConfigureFront(BattleUnitArtCatalog catalog, long species)
        {
            if (!BattleRosterArt.TryFront(species, out var front) || catalog == null || catalog.ReliefShader == null)
                return false;
            if (!ConfigureInternal(catalog, default, false, null, front)) return false;
            BoundSpecId = species;
            return true;
        }

        public void PlayFrontAttack(BattleProjectileNetworkState projectile)
        {
            if (IsFrontOnly)
                AnimateShot(projectile.RuntimeProjectileId, projectile.ResolvePresentationTargetPosition(),
                    false, 0, projectile.IsUnitSpecial);
        }

        private bool ConfigureInternal(BattleUnitArtCatalog catalog, BattleUnitVisual kind, bool darkBold,
            UnitPresentationProfile profile, BattleUnitPoseArt front = null)
        {
            if (catalog == null || (front == null && profile == null && !catalog.Available(kind, darkBold))) return false;
            ReleaseArtwork();
            _released = false;
            _catalog = catalog; _kind = kind; _darkBold = darkBold;
            _profile = profile;
            _front = front;
            long instanceKey = GetComponent<UnitData>()?.serverId ?? GetInstanceID();
            _idlePhase = (instanceKey % 97) * 2.39996f;
            BoundSpecId = GetComponent<UnitData>()?.specId ?? 0L;
            _stage = new GameObject("Battle unit artwork").transform;
            _stage.SetParent(transform, false);
            _material = new Material(catalog.ReliefShader);
            _body = new ArtNode(_stage, "Unit", _material);
            _legacy = GetComponent<MeshRenderer>();
            if (_legacy != null) { _legacyEnabled = _legacy.enabled; _legacy.enabled = false; }
            CreateShadow();
            if (kind >= BattleUnitVisual.Puppeteer1)
            {
                _stringMaterial = new Material(Shader.Find("Sprites/Default"));
                _handMagic = (_profile != null ? _profile.Effects : catalog.Effects(kind)).Create(3);
                _handGlow = CreateGlyph("Controller hand glow");
                for (int i = 0; i < (_kind == BattleUnitVisual.Puppeteer1 ? 3 : 1); i++)
                {
                    _dolls[i] = new ArtNode(_stage, "Doll " + i, _material);
                    _ribbonPulses[i] = CreateGlyph("Control ribbon pulse " + i);
                    _ribbonEnds[i] = CreateGlyph("Doll control contact " + i);
                    for (int layer = 0; layer < 3; layer++)
                    {
                        var line = new GameObject("Control ribbon " + i + " " + layer).AddComponent<LineRenderer>();
                        line.transform.SetParent(_stage, false);
                        line.sharedMaterial = _stringMaterial; line.positionCount = _curve.Length;
                        line.useWorldSpace = true; line.numCapVertices = 3; line.numCornerVertices = 2;
                        line.sortingOrder = layer + 1;
                        line.enabled = false;
                        _strings[i, layer] = line;
                    }
                }
            }
            LateUpdate();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void SetShowroomFacing(float degrees)
        {
            float angle = Mathf.Abs(degrees);
            _facing = angle < 45f ? BattleArtFacing.Front : angle < 135f ? BattleArtFacing.Side : BattleArtFacing.Rear;
            _mirror = _facing == BattleArtFacing.Side && degrees < 0;
        }
#endif

        internal void AnimateShot(ulong projectileId, Vector3 target, bool showDollFlight, int pattern, bool special)
        {
            _shotTime = Time.time; _aim = target;
            _shotPattern = pattern;
            _strongShot = special;
            Vector3 delta = target - Foot;
            _facing = Mathf.Abs(delta.x) > Mathf.Abs(delta.z) * .65f ? BattleArtFacing.Side
                : delta.z > 0f ? BattleArtFacing.Rear : BattleArtFacing.Front;
            _mirror = _facing == BattleArtFacing.Side && delta.x < 0f;
            if (showDollFlight && _kind >= BattleUnitVisual.Puppeteer1)
                _flights[projectileId] = (EmissionPoint, _kind == BattleUnitVisual.Puppeteer1 ? pattern % 3 : 0);
        }

        public BattleUnitArtShot CaptureShot(BattleProjectileNetworkState state)
            => CaptureShot(state.RuntimeProjectileId, state.IsUnitSpecial,
                state.AttackerAlienSpecId > 0 ? (int)state.UnitShotPattern : -1);

        public BattleUnitArtShot CaptureShot(ulong projectileId, bool isSpecial = false, int pattern = -1)
            => new(_catalog, _kind, _darkBold, BoundSpecId, Foot, transform.position + Vector3.up,
                ++ObservedShotOrdinal, ShotGeneration, _profile, isSpecial, projectileId, pattern);

        public void ResetShotHistory()
        {
            // IDs restart at 1 in a new Runner session. Invalidate old optional
            // source references as well, so late cleanup cannot end a new flight.
            ShotGeneration++;
            _flights.Clear();
            ObservedShotOrdinal = 0; _shotTime = -100f;
            _facing = BattleArtFacing.Front; _mirror = false;
            _returnStarted = float.NegativeInfinity;
        }

        public void EndFlight(ulong projectileId) => _flights.Remove(projectileId);
        public void ReturnDollFrom(Vector3 impact)
        {
            if (_kind != BattleUnitVisual.Puppeteer2) return;
            _returnFrom = impact;
            _returnStarted = Time.time;
        }
        public void UpdateFlight(ulong projectileId, Vector3 point)
        {
            if (_flights.TryGetValue(projectileId, out var flight)) _flights[projectileId] = (point, flight.doll);
        }

        public Vector3 EmissionPoint
        {
            get
            {
                if (_profile != null) return _profile.Muzzle(Foot, _aim);
                Vector3 local = _kind == BattleUnitVisual.Mecharon
                    ? new Vector3(_facing == BattleArtFacing.Side ? .30f : .23f, .55f, -.065f)
                    : _kind == BattleUnitVisual.Diad ? new Vector3(.05f, .54f, -.065f)
                    : new Vector3(.23f, .56f, -.045f);
                if (_facing == BattleArtFacing.Rear) local.z = .065f;
                if (_mirror) local.x = -local.x;
                return Foot + ArtRotation * (local * 1.46f);
            }
        }

        public static Vector3 ResolveEmissionPoint(BattleUnitVisual visual, Vector3 foot, Vector3 target)
        {
            Vector3 delta = target - foot;
            bool side = Mathf.Abs(delta.x) > Mathf.Abs(delta.z) * .65f;
            bool rear = !side && delta.z > 0f;
            Vector3 local = visual == BattleUnitVisual.Mecharon ? new Vector3(side ? .30f : .23f, .55f, -.065f)
                : visual == BattleUnitVisual.Diad ? new Vector3(.05f, .54f, -.065f) : new Vector3(.23f, .56f, -.045f);
            if (rear) local.z = .065f;
            if (side && delta.x < 0f) local.x = -local.x;
            return foot + ArtRotation * (local * 1.46f);
        }

        internal static Vector3 DollRestOffset(BattleUnitVisual kind, int index)
            => new Vector3((index - (kind == BattleUnitVisual.Puppeteer1 ? 1 : 0)) * .36f, .055f, -.31f);

        private void LateUpdate()
        {
            if (_stage == null || _catalog == null) return;
            _stage.SetPositionAndRotation(Foot, Quaternion.identity);
            Vector3 s = transform.lossyScale;
            _stage.localScale = new Vector3(Inverse(s.x), Inverse(s.y), Inverse(s.z));
            float age = Time.time - _shotTime;
            float windup = _profile != null ? _profile.windupSeconds : .045f;
            float attackEnd = windup + (_profile != null ? _profile.attackSeconds : .095f);
            float recoverEnd = attackEnd + (_profile != null ? _profile.recoverSeconds : .18f);
            BattleArtPose pose = age < windup ? BattleArtPose.Windup : age < attackEnd ? BattleArtPose.Attack
                : age < recoverEnd ? BattleArtPose.Recover : BattleArtPose.Idle;
            BattleArtPose previous = pose == BattleArtPose.Idle ? BattleArtPose.Recover : (BattleArtPose)((int)pose - 1);
            float sinceChange = age - (pose == BattleArtPose.Idle ? recoverEnd : pose == BattleArtPose.Recover ? attackEnd :
                pose == BattleArtPose.Attack ? windup : 0f);
            float blend = 1f - Mathf.SmoothStep(0f, 1f, sinceChange / .045f);
            float wind = age < windup ? Mathf.SmoothStep(0f, 1f, age / windup)
                : 1f - Mathf.SmoothStep(0f, 1f, (age - windup) / .052f);
            float release = age < windup ? 0 : Mathf.SmoothStep(0f, 1f, (age - windup) / .052f)
                * (1f - Mathf.SmoothStep(0f, 1f, (age - windup - .052f) / Mathf.Max(.01f, recoverEnd - windup - .052f)));
            float breath = Mathf.Sin(Time.time * 2.7f + _idlePhase);
            if (_front != null)
            {
                // Keep a single illustration grounded and fire the normal projectile. No synthetic rear view.
                const float height = 1.075f;
                float kick = wind * .026f - release * .045f;
                Show(_body, _front, BattleArtPose.Idle, BattleArtFacing.Front, Foot, height,
                    _facing == BattleArtFacing.Side && !_mirror,
                    motion: new Vector4(kick, .008f * breath - .035f * wind + .025f * release, 0f, 0f));
                ShowShadow();
                return;
            }
            Vector4 motion;
            float reach = _strongShot ? 1.35f : 1f;
            switch (_kind)
            {
                case BattleUnitVisual.Diad:
                    float swing = ((_shotPattern & 1) == 0 ? 1f : -1f) * reach;
                    motion = new Vector4((release * .082f - wind * .034f) * swing, .016f * breath,
                        swing * (release * .10f - wind * .048f), 0f);
                    break;
                case BattleUnitVisual.Mecharon:
                    motion = new Vector4((wind * .016f - release * .080f) * reach, -release * .072f,
                        release * .032f, 0f);
                    break;
                case BattleUnitVisual.Puppeteer1:
                    float hand = ((_shotPattern & 1) == 0 ? 1f : -1f);
                    motion = new Vector4(hand * (release * .040f - wind * .018f), .009f * breath + wind * .022f,
                        hand * (release * .095f - wind * .060f), 0f);
                    break;
                default: // The returning doll pulls the controller into a single longer cast.
                    motion = new Vector4(reach * (release * .064f - wind * .028f), .009f * breath + wind * .032f,
                        release * .074f - wind * .056f, 0f);
                    break;
            }
            // A pristine idle or a freshly reset session has no recovery image to blend from.
            if (age > recoverEnd + .045f || age < 0f) blend = 0f;
            Show(_body, _profile != null ? _profile.Body : _catalog.Unit(_kind), pose, _facing, Foot,
                _profile != null ? _profile.worldHeight : (_kind == BattleUnitVisual.Mecharon ? 1.24f : 1.32f), _mirror,
                previous, blend, motion);
            if (_handGlow != null) _handGlow.enabled = false;
            for (int i = 0; i < _dolls.Length; i++)
            {
                if (_dolls[i] == null) continue;
                bool flying = false;
                Vector3 flyingPoint = _aim;
                foreach (var flight in _flights)
                    if (flight.Value.doll == i)
                    { flying = true; flyingPoint = flight.Value.position; }
                Vector3 at = Foot + DollRestOffset(_kind, i);
                float returnPhase = (Time.time - _returnStarted) / .36f;
                bool returning = !flying && _kind == BattleUnitVisual.Puppeteer2 && returnPhase >= 0f && returnPhase < 1f;
                if (returning)
                {
                    float t = Mathf.SmoothStep(0f, 1f, returnPhase);
                    at = Vector3.Lerp(_returnFrom, at, t) + Vector3.up * (.4f * Mathf.Sin(t * Mathf.PI));
                }
                if (flying) _dolls[i].Hide();
                else Show(_dolls[i], _catalog.Doll, returning ? BattleArtPose.Recover : BattleArtPose.Idle,
                    _facing, at, .455f, _mirror);
                float tether = flying ? 1f : returning ? 1f - Mathf.SmoothStep(0f, 1f, returnPhase) : 0f;
                for (int layer = 0; layer < 3; layer++) _strings[i, layer].enabled = tether > .01f;
                _ribbonPulses[i].enabled = _ribbonEnds[i].enabled = tether > .01f;
                if (tether > .01f)
                    DrawRibbon(i, EmissionPoint, flying ? flyingPoint + ArtRotation * Vector3.up * .16f :
                        at + ArtRotation * Vector3.up * .23f, tether);
            }
            ShowShadow();
        }

        private void ShowShadow()
        {
            if (_shadow != null)
            {
                _shadow.color=new Color(1,1,1,_previewDim);
                _shadow.transform.SetPositionAndRotation(Foot + Vector3.up * .003f, Quaternion.Euler(90f, 0f, 0f));
                _shadow.transform.localScale = _kind == BattleUnitVisual.Mecharon ? new Vector3(1.06f, .72f, 1f)
                    : new Vector3(.88f, .59f, 1f);
            }
        }

        private Sprite PoseSprite(BattleUnitPoseArt art, BattleArtPose pose, BattleArtFacing facing, float height)
        {
            var key = (art, pose, facing);
            if (!_sprites.TryGetValue(key, out Sprite sprite))
            {
                bool register=art==_catalog.Unit(_kind)&&_kind==BattleUnitVisual.Mecharon&&(pose==BattleArtPose.Windup||pose==BattleArtPose.Recover);
                sprite=BattleUnitPoseCache.Acquire(art,pose,facing,height,_darkBold,register,out Mesh mesh);
                if (sprite == null) return null;
                _sprites.Add(key, sprite);
                _meshes.Add(sprite, mesh);
            }
            return sprite;
        }

        private void Show(ArtNode node, BattleUnitPoseArt art, BattleArtPose pose,
            BattleArtFacing facing, Vector3 position, float height, bool mirror, BattleArtPose previous = BattleArtPose.Idle,
            float blend = 0f, Vector4 motion = default)
        {
            Sprite sprite = PoseSprite(art, pose, facing, height);
            if (sprite == null) { node.Hide(); return; }
            Sprite old = blend > 0f ? PoseSprite(art, previous, facing, height) : null;
            node.Show(_meshes[sprite], sprite.texture, position, ArtRotation, mirror, _previewDim, motion, old,
                old != null ? _meshes[old] : null, blend);
        }

        private void DrawRibbon(int index, Vector3 start, Vector3 end, float weight)
        {
            Vector3 cross = Vector3.Cross(Vector3.up, end - start).normalized;
            float slack = Mathf.Lerp(.12f, .035f, Mathf.Clamp01((end-start).magnitude / 2f));
            for (int i = 0; i < _curve.Length; i++)
            {
                float t = (float)i / (_curve.Length - 1);
                float belly = Mathf.Sin(t * Mathf.PI);
                _curve[i] = Vector3.Lerp(start, end, t) + belly * (cross * (.055f * Mathf.Sin(t * 5f - Time.time * 9f)) - Vector3.up * slack);
            }
            Camera camera = Camera.main;
            float pixel = camera != null && camera.orthographic
                ? 2f * camera.orthographicSize / Mathf.Max(1, camera.pixelHeight) : .01f;
            for (int layer = 0; layer < 3; layer++)
            {
                LineRenderer line = _strings[index, layer];
                line.SetPositions(_curve);
                line.startWidth = pixel * (layer == 0 ? 3.1f : layer == 1 ? 1.8f : 1.0f);
                line.endWidth = line.startWidth * .72f;
                Color color = layer == 0 ? new Color(.61f, .16f, 1f, .34f)
                    : layer == 1 ? new Color(.055f, .018f, .10f, .96f) : new Color(.94f, .74f, 1f, .88f);
                color.a *= weight * _previewDim;
                line.startColor = line.endColor = color;
            }
            float flow = Mathf.Repeat(Time.time * .60f + index * .173f, 1f) * (_curve.Length - 1);
            int segment = Mathf.Min(_curve.Length - 2, Mathf.FloorToInt(flow));
            Vector3 spark = Vector3.Lerp(_curve[segment], _curve[segment + 1], flow - segment);
            Quaternion rotation = camera != null ? camera.transform.rotation : Quaternion.Euler(60f, 0f, 0f);
            DrawGlyph(_ribbonPulses[index], spark, pixel * 4f, .75f * weight * _previewDim, rotation);
            DrawGlyph(_ribbonEnds[index], end, pixel * 5f, .66f * weight * _previewDim, rotation);
            _handGlow.enabled = true;
            DrawGlyph(_handGlow, start, pixel * 6f, .76f * weight * _previewDim, rotation);
        }

        private SpriteRenderer CreateGlyph(string name)
        {
            var glyph = new GameObject(name).AddComponent<SpriteRenderer>();
            glyph.transform.SetParent(_stage, false); glyph.sprite = _handMagic; glyph.sortingOrder = 4; glyph.enabled=false;
            return glyph;
        }

        private static void DrawGlyph(SpriteRenderer glyph, Vector3 position, float size, float alpha, Quaternion rotation)
        {
            if (glyph == null) return;
            glyph.transform.SetPositionAndRotation(position, rotation);
            glyph.transform.localScale = Vector3.one * size;
            glyph.color = new Color(1f, 1f, 1f, alpha);
        }

        private void CreateShadow()
        {
            _shadowTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var pixels = new Color32[1024];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                pixels[y * 32 + x] = new Color32(5, 12, 22, (byte)((1f - Mathf.SmoothStep(0f, 1f, radius)) * 173f));
            }
            _shadowTexture.SetPixels32(pixels); _shadowTexture.Apply();
            _shadowSprite = Sprite.Create(_shadowTexture, new Rect(0, 0, 32, 32), Vector2.one * .5f, 32f);
            _shadow = new GameObject("Contact shadow").AddComponent<SpriteRenderer>();
            _shadow.transform.SetParent(_stage, false); _shadow.sprite = _shadowSprite;
        }

        public void ReleaseArtwork()
        {
            if (_released) return;
            _released = true;
            if (_legacy != null) _legacy.enabled = _legacyEnabled;
            foreach (Sprite sprite in _sprites.Values) BattleUnitPoseCache.Release(sprite);
            _meshes.Clear(); _sprites.Clear(); ResetShotHistory();
            BattleSpriteGeometry.Release(_stage != null ? _stage.gameObject : null);
            BattleSpriteGeometry.Release(_material); BattleSpriteGeometry.Release(_stringMaterial);
            BattleSpriteGeometry.Release(_shadowSprite); BattleSpriteGeometry.Release(_shadowTexture);
            BattleSpriteGeometry.Release(_handMagic); _handMagic = null; _handGlow = null;
            _stage = null; _legacy = null; _front = null;
            for (int i = 0; i < 3; i++) { _dolls[i] = null; _ribbonPulses[i] = null; _ribbonEnds[i] = null; }
        }
        private void OnDestroy() => ReleaseArtwork();
        private static float Inverse(float value) => Mathf.Abs(value) > .0001f ? 1f / value : 1f;

        private sealed class ArtNode
        {
            private readonly MeshFilter _filter;
            private readonly MeshRenderer _renderer;
            private readonly MaterialPropertyBlock _properties = new();
            public Bounds Bounds=>_renderer.bounds;
            public ArtNode(Transform parent, string name, Material material)
            {
                var root = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                root.transform.SetParent(parent, false);
                _filter = root.GetComponent<MeshFilter>(); _renderer = root.GetComponent<MeshRenderer>();
                _renderer.sharedMaterial = material;
            }
            public void Hide() => _renderer.enabled = false;
            public void Show(Mesh mesh, Texture texture, Vector3 position, Quaternion rotation, bool mirror, float dim,
                Vector4 motion, Sprite old, Mesh oldMesh, float blend)
            {
                _filter.sharedMesh = mesh;
                _properties.SetTexture("_MainTex", texture);
                _properties.SetFloat("_PresentationDim",dim);
                _properties.SetVector("_PoseMotion", motion);
                _properties.SetFloat("_PreviousWeight", old != null ? blend : 0f);
                if (old != null)
                {
                    Texture2D from = old.texture;
                    Rect rect = old.rect;
                    _properties.SetTexture("_PreviousTex", from);
                    _properties.SetVector("_PreviousRect", new Vector4(rect.x / from.width, rect.y / from.height, rect.width / from.width, rect.height / from.height));
                    Bounds current = mesh.bounds, prior = oldMesh.bounds;
                    float ratio = prior.size.x / current.size.x;
                    _properties.SetVector("_PreviousGeometry", new Vector4(ratio - 1f, prior.min.x - current.min.x * ratio, 0f, 0f));
                }
                _renderer.SetPropertyBlock(_properties);
                _renderer.transform.SetPositionAndRotation(position, rotation);
                _renderer.transform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
                _renderer.enabled = true;
            }
        }
    }
}
