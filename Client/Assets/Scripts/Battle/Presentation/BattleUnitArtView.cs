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
        // The atlas has a 6% transparent gutter above and below each registered silhouette.
        private const float CellHeight = 1.10f / .88f;
        private BattleUnitPoseArt _roster;
        private string _activeMutation;
        private long BoardArtId => IsRoster ? BoundSpecId : 29 + (long)_kind;
        private float BoardHeight => CellHeight * BattleRosterArt.TileRatio(BoardArtId);

        // BattleUnitRelief already limits GIANT and OBESE locally. Never shrink the whole unit again.
        private BattleRosterMotion _rosterMotion;
        public bool IsRoster => _roster != null;
        internal bool UsesBoardSheet => IsRoster || _featuredBody != null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private Quaternion? _inspectionRotation;
#endif
        private bool _darkBold;
        private Transform _stage;
        private Material _material;
        private MeshRenderer _legacy;
        private bool _legacyEnabled;
        private readonly Dictionary<(BattleUnitPoseArt, BattleArtPose, BattleArtFacing), Sprite> _sprites = new();
        private readonly Dictionary<Sprite, Mesh> _meshes = new();
        private ArtNode _body;
        private BattleUnitPoseArt _featuredBody, _featuredDoll, _readyBody;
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
        private BattleArtFacing _watchFacing;
        private bool _watchMirror;
        private float _watchUntil = -1f;
        private float _watchBearing, _guardLean;
        private int _shotPattern;
        internal bool TightFormation { get; set; }
        private float _placedAt = float.NegativeInfinity;
        private bool _mergeLanding;

        internal void SettleOnTile(bool merged)
        {
            _placedAt = Time.unscaledTime;
            _mergeLanding = merged;
        }

        private float LandingLift()
        {
            float t = (Time.unscaledTime - _placedAt) / (_mergeLanding ? .22f : .15f);
            if (t < 0f || t >= 1f) return 0f;
            return (_mergeLanding ? .067f : .038f) * (1f - t) * Mathf.Cos(t * Mathf.PI * 1.45f);
        }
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
        private float BodyHeight => UsesBoardSheet ? BoardHeight : _profile != null ? _profile.worldHeight :
            _kind == BattleUnitVisual.Mecharon ? 1.24f : 1.32f;
        public Vector3 Foot
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (_inspectionRotation.HasValue)
                    return transform.position - _inspectionRotation.Value * Vector3.up * (BodyHeight * .5f);
#endif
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
                    // The transparent gutter ends just above this socket. Leave the lower
                    // third of the pad clear, with a little extra room for the resting dolls.
                    if (UsesBoardSheet)
                        foot.z -= _featuredDoll != null ? .185f : .24f;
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

        public bool ConfigureRoster(BattleUnitArtCatalog catalog, long species)
        {
            if (catalog == null || catalog.ReliefShader == null || !BattleRosterArt.TryGet(species, out var roster))
                return false;
            _rosterMotion = BattleRosterMotion.For(species);
            return ConfigureInternal(catalog, default, false, null, roster, species);
        }

        internal void ApplyMutationAppearance(string type)
        {
            _activeMutation = type;
        }

        public void PlayRosterAttack(BattleProjectileNetworkState projectile)
        {
            if (IsRoster)
                AnimateShot(projectile.RuntimeProjectileId, projectile.ResolvePresentationTargetPosition(),
                    false, 0, projectile.IsUnitSpecial);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Character inspection reuses the board's pose renderer. It has no Runner or attack commands.
        internal void SetInspectionRotation(Quaternion rotation) => _inspectionRotation = rotation;

        internal void InspectDirection(BattleArtFacing facing, bool mirror, bool fire)
        {
            if (!_inspectionRotation.HasValue || !IsArtworkActive) return;
            if (!fire)
            {
                _shotTime = -100f;
                _facing = facing;
                _mirror = facing == BattleArtFacing.Side && mirror;
                return;
            }
            Vector3 direction = facing == BattleArtFacing.Side ? (mirror ? Vector3.left : Vector3.right)
                : facing == BattleArtFacing.Rear ? Vector3.forward : Vector3.back;
            AnimateShot(0, Foot + direction, false, ObservedShotOrdinal++, false);
        }
#endif

        private bool ConfigureInternal(BattleUnitArtCatalog catalog, BattleUnitVisual kind, bool darkBold,
            UnitPresentationProfile profile, BattleUnitPoseArt roster = null, long rosterId = 0)
        {
            if (catalog == null || (roster == null && profile == null && !catalog.Available(kind, darkBold))) return false;
            ReleaseArtwork();
            _released = false;
            _catalog = catalog; _kind = kind; _darkBold = darkBold;
            _profile = profile;
            _roster = roster;
            TightFormation = false;
            _placedAt = float.NegativeInfinity;
            _featuredBody = roster == null && profile == null ? BattleRosterArt.FeaturedUnit(kind) : null;
            _featuredDoll = _featuredBody != null && kind >= BattleUnitVisual.Puppeteer1
                ? BattleRosterArt.FeaturedDoll : null;
            var unit = GetComponent<UnitData>();
            long instanceKey = unit?.serverId ?? GetInstanceID();
            if (instanceKey == 0) instanceKey = GetInstanceID();
            _idlePhase = (instanceKey % 97) * 2.39996f;
            BoundSpecId = roster != null ? rosterId : unit?.specId ?? 0L;
            _readyBody = UsesBoardSheet ? BattleRosterArt.ReadyPose(BoardArtId) : null;
            ApplyMutationAppearance(GetComponent<MutationAuraView>()?.ActiveMutationType ?? unit?.activeMutationType);
            _stage = new GameObject("Battle unit artwork").transform;
            _stage.SetParent(transform, false);
            _material = new Material(catalog.ReliefShader);
            if (UsesBoardSheet)
            {
                _material.SetFloat("_BoardRelief", 1f);
                // The same illumination follows the body, its dolls and its render-only drag ghost.
                _material.SetVector("_RankLight", BattleRosterArt.RankLight(BoardArtId));
                _material.SetFloat("_BreathOffset", _idlePhase);
            }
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
                ++ObservedShotOrdinal, ShotGeneration, _profile, isSpecial, projectileId, pattern, TightFormation);

        public void ResetShotHistory()
        {
            // IDs restart at 1 in a new Runner session. Invalidate old optional
            // source references as well, so late cleanup cannot end a new flight.
            ShotGeneration++;
            _flights.Clear();
            ObservedShotOrdinal = 0; _shotTime = -100f;
            _facing = BattleArtFacing.Front; _mirror = false;
            _watchUntil = -1f;
            _watchFacing = BattleArtFacing.Front;
            _watchMirror = false;
            _watchBearing = _guardLean = 0f;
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

        internal const float BoardDollHeight = .383f;
        internal static Vector3 DollRestOffset(BattleUnitVisual kind, int index, bool boardArt, bool tight = false)
        {
            int lane = index - (kind == BattleUnitVisual.Puppeteer1 ? 1 : 0);
            if (boardArt && tight && kind == BattleUnitVisual.Puppeteer1)
                return new Vector3(lane * .287f, lane == 0 ? .094f : .182f, -.14f);
            return boardArt ? new Vector3(lane * .344f, .135f, -.148f) : new Vector3(lane * .36f, .055f, -.31f);
        }

        // Visual interest only. Do not steer the socket or advance the shot sequence.
        internal void Watch(Vector3 target)
        {
            Vector3 d = target - transform.position;
            float x = Mathf.Abs(d.x), z = Mathf.Abs(d.z);
            if (x + z < .05f) return;
            bool hasQuarter = _readyBody != null && d.z < 0f;
            // A small dead band keeps a moving target on a corner from flipping the sprite each sample.
            float threshold = (hasQuarter ? 1.38f : .72f) + (_watchFacing == BattleArtFacing.Side ? -.12f : .12f);
            bool side = x > z * threshold;
            _watchFacing = side ? BattleArtFacing.Side : d.z > 0f ? BattleArtFacing.Rear : BattleArtFacing.Front;
            if (x > .12f || _watchUntil < Time.unscaledTime)
                _watchMirror = side ? d.x < 0f : hasQuarter && d.x > 0f;
            if (!side && !hasQuarter) _watchMirror = false;
            _watchBearing = d.x / (x + z);
            _watchUntil = Time.unscaledTime + .34f;
        }

        private bool Guard(float age, out BattleArtFacing facing, out bool mirror)
        {
            facing = _facing;
            mirror = _mirror;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_inspectionRotation.HasValue) return false;
#endif
            bool watching = _watchUntil >= Time.unscaledTime;
            if (!UsesBoardSheet || _tileMesh == null && !watching || age < .48f || _flights.Count != 0)
            {
                _guardLean = 0f;
                return false;
            }
            facing = watching ? _watchFacing : BattleArtFacing.Front;
            bool quarter = _readyBody != null && facing == BattleArtFacing.Front;
            mirror = watching ? _watchMirror : quarter && transform.position.x < 0f;
            float target = watching ? _watchBearing * (mirror ? -1f : 1f) : 0f;
            _guardLean = Mathf.MoveTowards(_guardLean, target, Time.unscaledDeltaTime * 6f);
            return quarter;
        }

        private void LateUpdate()
        {
            if (_stage == null || _catalog == null) return;
            _stage.SetPositionAndRotation(Foot, Quaternion.identity);
            Vector3 s = transform.lossyScale;
            _stage.localScale = new Vector3(Inverse(s.x), Inverse(s.y), Inverse(s.z));
            float age = Time.time - _shotTime;
            // Local idle animation also runs during pre-wave waits. The tile, shadow and shot sockets stay fixed.
            float phase = Time.unscaledTime * (2.5f + .17f * (BoundSpecId % 5)) + _idlePhase;
            float breath = Mathf.Sin(phase);
            bool quarter = Guard(age, out var facing, out bool mirror);
            if (IsRoster)
            {
                float lag = Mathf.Sin(phase - 1.08f);
                _rosterMotion.Sample(age, breath, lag, facing, _strongShot, out var body, out var parts, out float strike);
                body.x += .028f * _guardLean;
                body.y += LandingLift();
                body.z -= .024f * _guardLean;
                var art = quarter ? _readyBody : _roster;
                Show(_body, art, BattleArtPose.Idle, facing, Foot, BodyHeight, mirror,
                    BattleArtPose.Attack, art.Pose(BattleArtPose.Attack) != null ? strike : 0f, body, parts);
                ShowShadow(body.y);
                return;
            }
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
            Vector4 motion;
            float reach = _strongShot ? 1.35f : 1f;
            switch (_kind)
            {
                case BattleUnitVisual.Diad:
                    float swing = ((_shotPattern & 1) == 0 ? 1f : -1f) * reach;
                    motion = new Vector4((release * .082f - wind * .034f) * swing, .033f * breath,
                        swing * (release * .10f - wind * .048f), 0f);
                    break;
                case BattleUnitVisual.Mecharon:
                    motion = new Vector4((wind * .016f - release * .080f) * reach, .018f * breath - release * .072f,
                        release * .032f, 0f);
                    break;
                case BattleUnitVisual.Puppeteer1:
                    float hand = ((_shotPattern & 1) == 0 ? 1f : -1f);
                    motion = new Vector4(hand * (release * .040f - wind * .018f), .029f * breath + wind * .022f,
                        hand * (release * .095f - wind * .060f), 0f);
                    break;
                default: // The returning doll pulls the controller into a single longer cast.
                    motion = new Vector4(reach * (release * .064f - wind * .028f), .029f * breath + wind * .032f,
                        release * .074f - wind * .056f, 0f);
                    break;
            }
            // A pristine idle or a freshly reset session has no recovery image to blend from.
            if (age > recoverEnd + .045f || age < 0f) blend = 0f;
            motion.x += .023f * _guardLean;
            motion.z -= .018f * _guardLean;
            var featuredParts = FeaturedMotion(phase, wind, release);
            if (_featuredBody != null)
            {
                motion.y += LandingLift();
                if (_featuredDoll != null && TightFormation)
                    featuredParts.x -= .063f;
                if (_strongShot) motion.w += release * .24f;
            }
            if (_featuredBody != null && age > attackEnd && age < recoverEnd)
            {
                float settle = Mathf.Sin(Mathf.PI * (age - attackEnd) / (recoverEnd - attackEnd));
                featuredParts.y -= .03f * settle;
                featuredParts.z += .019f * settle;
                if (_kind == BattleUnitVisual.Mecharon) motion.y += .032f * settle;
            }
            var featured = quarter ? _readyBody : _profile != null ? _profile.Body : _featuredBody ?? _catalog.Unit(_kind);
            Show(_body, featured, pose, facing, Foot, BodyHeight, mirror, previous, blend, motion, featuredParts);
            if (_handGlow != null) _handGlow.enabled = false;
            for (int i = 0; i < _dolls.Length; i++)
            {
                if (_dolls[i] == null) continue;
                bool flying = false;
                Vector3 flyingPoint = _aim;
                foreach (var flight in _flights)
                    if (flight.Value.doll == i)
                    { flying = true; flyingPoint = flight.Value.position; }
                Vector3 at = Foot + DollRestOffset(_kind, i, _featuredDoll != null, TightFormation);
                float returnPhase = (Time.time - _returnStarted) / .36f;
                bool returning = !flying && _kind == BattleUnitVisual.Puppeteer2 && returnPhase >= 0f && returnPhase < 1f;
                if (returning)
                {
                    float t = Mathf.SmoothStep(0f, 1f, returnPhase);
                    at = Vector3.Lerp(_returnFrom, at, t) + Vector3.up * (.4f * Mathf.Sin(t * Mathf.PI));
                }
                if (flying) _dolls[i].Hide();
                else Show(_dolls[i], _featuredDoll ?? _catalog.Doll, returning ? BattleArtPose.Recover : BattleArtPose.Idle,
                    facing, at, _featuredDoll != null ? BoardDollHeight : .455f, mirror,
                    motion: new Vector4(0f, returning ? 0f : .035f * Mathf.Sin(phase + 2.1f * i + 1f), 0f, 0f));
                float tether = flying ? 1f : returning ? 1f - Mathf.SmoothStep(0f, 1f, returnPhase) : 0f;
                for (int layer = 0; layer < 3; layer++) _strings[i, layer].enabled = tether > .01f;
                _ribbonPulses[i].enabled = _ribbonEnds[i].enabled = tether > .01f;
                if (tether > .01f)
                    DrawRibbon(i, EmissionPoint, flying ? flyingPoint + ArtRotation * Vector3.up * .16f :
                        at + ArtRotation * Vector3.up * .23f, tether);
            }
            ShowShadow(motion.y);
        }

        private Vector4 FeaturedMotion(float phase, float wind, float release)
        {
            if (_featuredBody == null) return default;
            float lag = Mathf.Sin(phase - .91f);
            return _kind switch
            {
                BattleUnitVisual.Diad => new(.016f * lag + .041f * release, -.021f * lag,
                    .013f * lag, -.04f * release),
                BattleUnitVisual.Mecharon => new(.008f * lag - .042f * release, -.025f * release,
                    .009f * lag + .023f * wind, .053f * release),
                BattleUnitVisual.Puppeteer1 => new(.014f * lag + .029f * wind, .026f * lag + .046f * release,
                    -.014f * lag, -.019f * release),
                _ => new(.012f * lag - .038f * release, .020f * lag - .056f * release,
                    .022f * wind, .045f * release)
            };
        }

        private bool Grounded => UsesBoardSheet && BoardArtId is 30 or 37 or 38 or 44;

        private void ShowShadow(float lift)
        {
            if (_shadow != null)
            {
                bool grounded = Grounded;
                float hover = UsesBoardSheet && !grounded ? Mathf.Clamp01(.46f + 6f * lift) : 0f;
                float landing = UsesBoardSheet ? Mathf.Max(0f, LandingLift()) : 0f;
                _shadow.color = new Color(1, 1, 1, _previewDim * (1f - hover * .38f) * (1f - landing * 3f));
                float inset = UsesBoardSheet ? .068f + hover * .04f : 0f;
                _shadow.transform.SetPositionAndRotation(Foot + new Vector3(.026f, .003f, inset), Quaternion.Euler(90f, 0f, 0f));
                _shadow.transform.localScale = grounded || _kind == BattleUnitVisual.Mecharon ? new Vector3(1.14f, .61f, 1f)
                    : new Vector3(.985f - .14f * hover, .53f - .07f * hover, 1f);
                if (UsesBoardSheet) _shadow.transform.localScale *= Mathf.Clamp(BattleRosterArt.FootprintRatio(BoardArtId), .65f, 1.12f) * (1f - landing * 1.9f);
            }
        }

        private Sprite PoseSprite(BattleUnitPoseArt art, BattleArtPose pose, BattleArtFacing facing, float height)
        {
            var key = (art, pose, facing);
            if (!_sprites.TryGetValue(key, out Sprite sprite))
            {
                bool register=art==_catalog.Unit(_kind)&&_kind==BattleUnitVisual.Mecharon&&(pose==BattleArtPose.Windup||pose==BattleArtPose.Recover);
                bool useVariant = _darkBold && art != _featuredBody && art != _featuredDoll && art != _readyBody;
                sprite = BattleUnitPoseCache.Acquire(art, pose, facing, height, useVariant, register, out Mesh mesh);
                if (sprite == null) return null;
                _sprites.Add(key, sprite);
                _meshes.Add(sprite, mesh);
            }
            return sprite;
        }

        private void Show(ArtNode node, BattleUnitPoseArt art, BattleArtPose pose,
            BattleArtFacing facing, Vector3 position, float height, bool mirror, BattleArtPose previous = BattleArtPose.Idle,
            float blend = 0f, Vector4 motion = default, Vector4 parts = default)
        {
            Sprite sprite = PoseSprite(art, pose, facing, height);
            if (sprite == null) { node.Hide(); return; }
            Sprite old = blend > 0f ? PoseSprite(art, previous, facing, height) : null;
            Quaternion rotation = ArtRotation;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_inspectionRotation.HasValue) rotation = _inspectionRotation.Value;
#endif
            var dna = node == _body ? BattleMutationAppearance.Resolve(_activeMutation,
                facing == BattleArtFacing.Side) : default;
            node.Show(_meshes[sprite], sprite.texture, position, rotation, mirror, _previewDim, motion, parts, old,
                old != null ? _meshes[old] : null, blend, dna);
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
            bool grounded = Grounded;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                // The short dark footprint and the longer shadow away from the key
                // light share a single soft sprite, so moving a unit needs no extra draw.
                float u = (x - 15.5f) / 15.5f, v = (y - 15.5f) / 15.5f;
                float contact = grounded ? new Vector2((Mathf.Abs(u) - .4f) * 2.35f, v * 2.65f).magnitude
                    : new Vector2((u + .06f) * 1.29f, v * 2.45f).magnitude;
                float cast = new Vector2(u - .14f, v + .16f * u).magnitude;
                float alpha = .6f * (1f - Mathf.SmoothStep(0, 1, contact))
                    + .61f * (1f - Mathf.SmoothStep(0, 1, cast));
                pixels[y * 32 + x] = new Color32(2, 6, 19, (byte)(Mathf.Min(.95f, alpha) * 255f));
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
            _stage = null; _legacy = null; _roster = null;
            _featuredBody = _featuredDoll = _readyBody = null;
            _activeMutation = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _inspectionRotation = null;
#endif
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
                Vector4 motion, Vector4 parts, Sprite old, Mesh oldMesh, float blend, BattleMutationAppearance dna)
            {
                _filter.sharedMesh = mesh;
                _properties.SetTexture("_MainTex", texture);
                _properties.SetFloat("_PresentationDim",dim);
                _properties.SetVector("_PoseMotion", motion);
                _properties.SetVector("_PartMotion", parts);
                dna.Bind(_properties);
                _properties.SetFloat("_PreviousWeight", old != null ? blend : 0f);
                if (old != null)
                {
                    Texture2D from = old.texture;
                    Rect rect = old.rect;
                    _properties.SetTexture("_PreviousTex", from);
                    _properties.SetVector("_PreviousRect", new Vector4(rect.x / from.width, rect.y / from.height, rect.width / from.width, rect.height / from.height));
                    Bounds current = mesh.bounds, prior = oldMesh.bounds;
                    float rx = prior.size.x / current.size.x, ry = prior.size.y / current.size.y;
                    _properties.SetVector("_PreviousGeometry", new Vector4(rx - 1f, prior.min.x - current.min.x * rx,
                        ry - 1f, prior.min.y - current.min.y * ry));
                }
                _renderer.SetPropertyBlock(_properties);
                _renderer.transform.SetPositionAndRotation(position, rotation);
                _renderer.transform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
                _renderer.enabled = true;
            }
        }
    }
}
