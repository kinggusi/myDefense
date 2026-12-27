using MyDefense.Battle.Combat;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Follows an existing network projectile; no collisions or damage.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class BattlePaintedProjectileView : MonoBehaviour
    {
        private BattleProjectileNetworkState _state;
        private BattleUnitArtView _source;
        private BattleUnitArtShot _shot;
        private BattleUnitVisual _kind;
        private ulong _projectileId;
        private SpriteRenderer _paint;
        private SpriteRenderer[] _burst;
        private BattleRosterProjectileStyle _style;
        private SpriteRenderer _wake;
        private Sprite _wakeSprite;
        private Sprite _sprite;
        private Vector3 _launchOffset;
        private Vector3 _lastHeading;
        private float _initialDistance;
        private Renderer[] _legacy;
        private bool[] _legacyEnabled;
        private bool _released;
        private bool _initialized;

        public void Configure(BattleProjectileNetworkState state, BattleUnitArtView source)
            => Configure(state, source, source.CaptureShot(state));

        public void Configure(BattleProjectileNetworkState state, BattleUnitArtView source, BattleUnitArtShot shot)
        {
            PrepareArtwork(source, shot, state.RuntimeProjectileId);
            _state = state;
        }

        private void PrepareArtwork(BattleUnitArtView source, BattleUnitArtShot shot, ulong projectileId)
        {
            ReleaseArtwork();
            _released = false;
            _initialized = false;
            _source = source; _shot = shot; _kind = shot.Visual; _projectileId = projectileId;
            _style = source != null && source.IsRoster && shot.Profile == null
                ? BattleRosterProjectileStyle.For(shot.AlienSpecId, shot.IsSpecial) : default;
            _legacy = GetComponentsInChildren<Renderer>(true);
            _legacyEnabled = new bool[_legacy.Length];
            for (int i = 0; i < _legacy.Length; i++)
                _legacyEnabled[i] = _legacy[i].enabled;
            _paint = new GameObject("Painted network projectile").AddComponent<SpriteRenderer>();
            _paint.enabled = false; _paint.sortingOrder = 5;
        }

        private void LateUpdate()
        {
            if (_state == null || _paint == null || _state.Object == null || !_state.Object.IsValid) return;
            if (!_state.TryGetLocalPresentationPosition(out Vector3 current)) return;
            Vector3 target = _state.ResolvePresentationTarget(out Transform lockedTarget);
            DrawArtwork(current,target,lockedTarget);
        }

        private void DrawArtwork(Vector3 current,Vector3 target,Transform lockedTarget)
        {
            Vector3 visualTarget=BattleMonsterArtView.ResolveHitPoint(lockedTarget,target);
            if (!_initialized)
            {
                if (!InitializeArtwork(visualTarget)) return;
                // Keep the time base in simulation space, including late first observations.
                _initialDistance = Mathf.Max(.001f, Vector3.Distance(_shot.SimulationOrigin, target));
            }
            float remaining = Mathf.Clamp01(Vector3.Distance(current, target) / _initialDistance);
            float progress = 1f - remaining;
            // Only the sprite trajectory is adjusted. Simulation origin, locked
            // target, travel time, collisions and accepted hit remain untouched.
            Vector3 position = current + _launchOffset * remaining+(visualTarget-target)*progress;
            if (_style.Active)
            {
                DrawRoster(position, visualTarget, progress);
                return;
            }
            if (_kind >= BattleUnitVisual.Puppeteer1)
            {
                float height = _kind == BattleUnitVisual.Puppeteer2 ? (_shot.IsSpecial ? 1.35f : .38f) : .16f;
                position += Vector3.up * (Mathf.Sin(progress * Mathf.PI) * height);
            }
            else if (_kind == BattleUnitVisual.Mecharon && _shot.IsSpecial)
            {
                float arc = Mathf.Sin(progress * Mathf.PI);
                position += arc * (Vector3.up * .55f + Vector3.right * ((_shot.Pattern % 3) - 1) * .38f);
            }
            Vector3 heading = ResolveHeading(visualTarget - position);
            Camera camera = Camera.main;
            Quaternion rotation = camera != null ? camera.transform.rotation : Quaternion.Euler(60f, 0f, 0f);
            float size = _kind == BattleUnitVisual.Mecharon ? .52f
                : _kind == BattleUnitVisual.Diad && _shot.IsSpecial ? 1.25f : .74f;
            if (_kind >= BattleUnitVisual.Puppeteer1)
            {
                rotation = BattleSpriteGeometry.ViewRotation;
                _paint.transform.localScale = new Vector3(heading.x < 0f ? -1f : 1f, 1f, 1f);
            }
            else
            {
                float angle = camera != null ? Mathf.Atan2(Vector3.Dot(heading, camera.transform.up),
                    Vector3.Dot(heading, camera.transform.right)) * Mathf.Rad2Deg : 0f;
                rotation = Quaternion.AngleAxis(angle, rotation * Vector3.forward) * rotation;
                _paint.transform.localScale = Vector3.one * size;
            }
            _paint.transform.SetPositionAndRotation(position, rotation);
            if (_burst != null)
            {
                for (int i = 0; i < _burst.Length; i++)
                {
                    float delay = .12f * (i + 1);
                    _burst[i].enabled = progress > delay;
                    _burst[i].transform.position = position - heading.normalized * (delay * _initialDistance);
                }
            }
            if (_shot.Matches(_source)) _source.UpdateFlight(_projectileId, position);
        }

        private Vector3 ResolveHeading(Vector3 delta)
        {
            // A zero-length final frame must not snap the blade or puppet back to the right.
            if (delta.sqrMagnitude > .0001f) _lastHeading = delta;
            return _lastHeading;
        }

        private void DrawRoster(Vector3 position, Vector3 target, float progress)
        {
            Camera camera = Camera.main;
            Quaternion view = camera != null ? camera.transform.rotation : Quaternion.Euler(60f, 0f, 0f);
            Vector3 delta = ResolveHeading(target - position);
            float angle = Mathf.Atan2(Vector3.Dot(delta, view * Vector3.up),
                Vector3.Dot(delta, view * Vector3.right)) * Mathf.Rad2Deg;
            Quaternion aim = view * Quaternion.Euler(0, 0, angle);
            _style.Sample(progress, out float bend, out float spin, out float width);
            // The painted silhouette can bow slightly between the two sockets. Its wake
            // stays aligned with the flight even when the core is spinning.
            position += aim * Vector3.up * bend;
            _paint.transform.SetPositionAndRotation(position, aim * Quaternion.Euler(0, 0, spin));
            _paint.transform.localScale = Vector3.one * width;
            if (_wake == null) return;
            float stretch = Mathf.SmoothStep(0f, 1f, progress * 4f)
                * Mathf.SmoothStep(0f, 1f, (1f - progress) * 6f);
            Vector3 trail = _style.WakeShape(progress);
            _wake.transform.SetPositionAndRotation(position - aim * Vector3.right * (width * .46f * stretch * trail.x),
                aim * Quaternion.Euler(0f, 0f, trail.z));
            _wake.transform.localScale = new Vector3(.85f * stretch * trail.x, .56f * trail.y, 1f);
        }

        private bool InitializeArtwork(Vector3 target)
        {
            // A move, merge or deletion cannot change this projectile's launch
            // metadata. Source is optional and only supplies matching animation.
            _shot.Observe(_source, target);
            _sprite = _style.Active ? _style.CreateSprite(_shot.Catalog, false) : _shot.CreateProjectileSprite();
            if (_sprite == null) return false;
            Vector3 emission = _style.Active
                ? _shot.LaunchFoot + BattleSpriteGeometry.ViewRotation * Vector3.up * (.56f * Mathf.Min(1.05f, BattleRosterArt.TileRatio(_shot.AlienSpecId)))
                : _shot.ResolveEmissionPoint(target);
            if (_style.Active) emission = Vector3.MoveTowards(emission, target,
                Mathf.Min(.18f, Vector3.Distance(emission, target) * .45f));
            _lastHeading = target - emission;
            _launchOffset = emission - _shot.SimulationOrigin;
            _paint.sprite = _sprite; _paint.enabled = true; _initialized = true;
            if (_style.Active)
            {
                RosterShotInk.Bind(_paint);
                _paint.color = _style.Tint;
                _wakeSprite = _style.CreateSprite(_shot.Catalog, true);
                if (_wakeSprite != null)
                {
                    _wake = new GameObject("Painted wake").AddComponent<SpriteRenderer>();
                    _wake.transform.SetParent(_paint.transform, false);
                    _wake.sprite = _wakeSprite;
                    _wake.sharedMaterial = _paint.sharedMaterial;
                    _wake.sortingOrder = _paint.sortingOrder - 1;
                    _wake.color = _style.Tint * new Color(1, 1, 1, .64f);
                }
            }
            else if (_kind == BattleUnitVisual.Mecharon && !_shot.IsSpecial)
            {
                _burst = new SpriteRenderer[2];
                for (int i = 0; i < _burst.Length; i++)
                {
                    var shell = new GameObject("Barrage shell").AddComponent<SpriteRenderer>();
                    shell.transform.SetParent(_paint.transform, false);
                    shell.sprite = _sprite;
                    shell.transform.localScale = Vector3.one * (.87f - i * .09f);
                    shell.sortingOrder = _paint.sortingOrder;
                    shell.enabled = false;
                    _burst[i] = shell;
                }
            }
            for (int i = 0; i < _legacy.Length; i++) if (_legacy[i] != null) _legacy[i].enabled = false;
            if (_style.Active) _style.Flash(_shot.Catalog, false, emission, target - emission);
            else BattleArtImpact.Play(_shot.Effects, _kind == BattleUnitVisual.Mecharon ? 0
                : _kind == BattleUnitVisual.Diad ? 0 : 3, emission, .42f, .14f,
                _kind == BattleUnitVisual.Mecharon ? target - emission : Vector3.zero);
            return true;
        }

        public void ReleaseArtwork()
        {
            if (_released) return;
            _released = true;
            _shot.EndFlight(_source);
            if (_legacy != null)
                for (int i = 0; i < _legacy.Length; i++)
                    if (_legacy[i] != null) _legacy[i].enabled = _legacyEnabled[i];
            BattleSpriteGeometry.Release(_paint != null ? _paint.gameObject : null);
            if (_style.Active)
            {
                RosterShotInk.Release(_sprite);
                RosterShotInk.Release(_wakeSprite);
            }
            else BattleSpriteGeometry.Release(_sprite);
            _wake = null; _wakeSprite = null; _style = default;
            _paint = null; _sprite = null; _legacy = null; _burst = null;
        }
        private void OnDestroy() => ReleaseArtwork();
        private void OnDisable() => ReleaseArtwork();
    }

    /// <summary>Short-lived, owned artwork emitted only from a real presentation event.</summary>
    public sealed class BattleArtImpact : MonoBehaviour
    {
        internal enum Motion { Pulse, Cleave, Shock, Collapse, Airburst }
        private Motion _motion;
        private Quaternion _contactRotation;
        private Sprite _sprite;
        private SpriteRenderer _renderer;
        private float _started;
        private float _life;
        private float _size;
        private Color _tint;
        private bool _roster;

        public static void Play(BattleEffectArt atlas, int index, Vector3 position, float size, float life, Vector3 direction = default)
            => PlayTinted(atlas, index, position, size, life, direction, Color.white, false);

        internal static void PlayTinted(BattleEffectArt atlas, int index, Vector3 position, float size,
            float life, Vector3 direction, Color tint, bool roster = true, Motion motion = Motion.Pulse)
        {
            Sprite sprite = roster ? RosterShotInk.Acquire(atlas, index) : atlas?.Create(index);
            if (sprite == null) return;
            var root = new GameObject("Accepted Battle artwork");
            var impact = root.AddComponent<BattleArtImpact>();
            impact._sprite = sprite; impact._started = Time.time; impact._life = Mathf.Max(.01f, life); impact._size = size;
            impact._renderer = root.AddComponent<SpriteRenderer>();
            impact._renderer.sprite = sprite; impact._renderer.sortingOrder = 6;
            impact._roster = roster;
            if (roster) RosterShotInk.Bind(impact._renderer);
            impact._renderer.color = impact._tint = tint;
            Camera camera = Camera.main;
            Quaternion rotation = camera != null ? camera.transform.rotation : Quaternion.Euler(60f, 0f, 0f);
            if (camera != null && direction.sqrMagnitude > .0001f)
                rotation = Quaternion.AngleAxis(Mathf.Atan2(Vector3.Dot(direction, camera.transform.up),
                    Vector3.Dot(direction, camera.transform.right)) * Mathf.Rad2Deg, camera.transform.forward) * rotation;
            root.transform.SetPositionAndRotation(position, rotation);
            impact._motion = motion;
            impact._contactRotation = rotation;
            impact.Pose(0f);
        }

        private void Update()
        {
            float phase = (Time.time - _started) / _life;
            if (phase >= 1f) { Destroy(gameObject); return; }
            Pose(phase);
        }

        // One visual per contact. Neither the hit count nor the damage radius follows this animation.
        private void Pose(float phase)
        {
            float t = Mathf.Sqrt(Mathf.Clamp01(phase));
            float radius = Mathf.Lerp(.70f, 1.15f, t);
            float x = radius, y = radius, twist = 0f;
            switch (_motion)
            {
                case Motion.Cleave:
                    x = .82f + .52f*t; y = .44f + .59f*t; twist = -32f + 72f*t;
                    break;
                case Motion.Shock:
                    x = .53f + .89f*t; y = .53f + .49f*t;
                    break;
                case Motion.Collapse:
                    x = y = 1.13f - .68f*phase; twist = 80f*phase;
                    break;
                case Motion.Airburst:
                    x = .52f + .78f*t; y = .94f + .26f*t; twist = -38f*phase;
                    break;
            }
            if (_motion != Motion.Pulse)
                transform.rotation = _contactRotation * Quaternion.Euler(0, 0, twist);
            transform.localScale = new Vector3(x, y, 1f) * _size;
            _renderer.color = new Color(_tint.r, _tint.g, _tint.b, _tint.a * (1f - phase));
        }
        public void ReleaseArtwork()
        {
            if (_roster) RosterShotInk.Release(_sprite);
            else BattleSpriteGeometry.Release(_sprite);
            _sprite = null;
        }
        private void OnDestroy() => ReleaseArtwork();
    }
}
