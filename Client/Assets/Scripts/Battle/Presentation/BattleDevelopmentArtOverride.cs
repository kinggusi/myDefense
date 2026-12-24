using System;
using System.Collections.Generic;
using MyDefense.Battle.Combat;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>
    /// Presents authoritative species and projectiles. Local preview overrides are development-only.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class BattleDevelopmentArtOverride : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public enum Selection { Off, Mixed, Diad, Mecharon, Puppeteer1, Puppeteer2 }
        private Selection _selection;
        private bool _expanded;
        private Vector2 _panelScroll;
        public Selection CurrentSelection => _selection;
#endif
        private readonly Dictionary<UnitData, BattleUnitArtView> _views = new();
        private readonly Dictionary<ulong, ShotArt> _shots = new();
        private readonly List<BattleProjectileNetworkState> _pendingProjectiles = new();
        private readonly List<UnitData> _staleUnits=new();
        private readonly List<ulong> _expiredShots=new();
        private FusionKidnapBoardView _board;
        private BattleUnitArtCatalog _catalog;
        private bool _darkBold = true;
        private float _nextRefresh;
        private Camera _camera;
        private Vector3 _previousCameraPosition;
        private Quaternion _previousCameraRotation;
        private float _previousCameraSize;
        private bool _cameraFramed;
        private BattleFieldPerspective _fieldPerspective;
        private string _error;
        public int ObservedShots { get; private set; }
        public int ObservedImpacts { get; private set; }
        public int ImpactOnlyCount { get; private set; }
        public int SkippedUnstampedImpacts { get; private set; }

        private void OnEnable()
        {
            _catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            _board=GetComponent<FusionKidnapBoardView>();
            if(_board!=null){_board.UnitViewChanged-=UnitChanged;_board.UnitViewChanged+=UnitChanged;}
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_board != null && _selection != Selection.Off) _board.OnDevelopmentArtworkChanged(true);
#endif
            BattleProjectileNetworkState.PresentationSpawned += ObserveSpawn;
            BattleProjectileSpawner.PresentationPrimaryArtHit += ObserveHit;
            BattleProjectileSpawner.PresentationSessionReset += ResetForSession;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (string argument in Environment.GetCommandLineArgs())
            {
                if (!argument.StartsWith("-battleArt=", StringComparison.OrdinalIgnoreCase)) continue;
                string value = argument.Substring("-battleArt=".Length);
                if (TryParseSelection(value, out Selection selection)) SetSelection(selection);
                else _error = "Unknown -battleArt value: " + value;
            }
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static bool TryParseSelection(string value, out Selection selection)
        {
            if (Enum.TryParse(value, true, out selection) && Enum.IsDefined(typeof(Selection), selection)) return true;
            selection = Selection.Off; return false;
        }

        public static BattleUnitVisual VisualFor(Selection selection, long alienSpecId)
        {
            // A development alias, not a canonical character assignment. The
            // replicated species identity survives move/swap and late joins.
            if (selection == Selection.Mixed) return (BattleUnitVisual)((Math.Max(1L, alienSpecId) - 1L) % 4L);
            return selection == Selection.Mecharon ? BattleUnitVisual.Mecharon
                : selection == Selection.Puppeteer1 ? BattleUnitVisual.Puppeteer1
                : selection == Selection.Puppeteer2 ? BattleUnitVisual.Puppeteer2 : BattleUnitVisual.Diad;
        }

        public void SetSelection(Selection selection)
        {
            if (!Enum.IsDefined(typeof(Selection), selection)) return;
            if (_selection != Selection.Off) ReleaseViews();
            _selection = selection; _error = null; _nextRefresh = 0f;
            if (_board != null) _board.OnDevelopmentArtworkChanged(selection != Selection.Off);
            if (selection == Selection.Off) RestoreCamera();
            Debug.Log("[BattleArt] Development local visual override=" + selection
                + "; canonical IDs/statistics/commands are unchanged.");
        }
#endif

        private bool TryGetVisual(long species, out BattleUnitVisual visual)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_selection != Selection.Off)
            {
                visual = VisualFor(_selection, species);
                return true;
            }
#endif
            return BattleUnitArtCatalog.TryGetCanonicalVisual(species, out visual);
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + .15f;
            if (_catalog == null) _error = "Battle art catalog missing. Run Generate Battle Presentation Assets.";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_selection != Selection.Off && !_cameraFramed) FrameBattleCamera();
#endif
            _staleUnits.Clear();_expiredShots.Clear();
            foreach (var pair in _views) if (pair.Key == null || pair.Value == null) _staleUnits.Add(pair.Key);
            foreach (UnitData unit in _staleUnits) _views.Remove(unit);
            foreach (var shot in _shots) if (shot.Value.artwork.HasExpired(Time.unscaledTime)) _expiredShots.Add(shot.Key);
            foreach (ulong id in _expiredShots) _shots.Remove(id);
            if(_board!=null)foreach(GameObject unit in _board.VisibleUnits)UnitChanged(unit);
        }
        private void UnitChanged(GameObject unit)
        {
            if (unit == null) return;
            EnsureView(unit.GetComponent<UnitData>());
        }

        private void LateUpdate()
        {
            for (int i = _pendingProjectiles.Count - 1; i >= 0; i--)
            {
                BattleProjectileNetworkState pending = _pendingProjectiles[i];
                if (pending == null || pending.Object == null || !pending.Object.IsValid || TryObserveSpawn(pending))
                    _pendingProjectiles.RemoveAt(i);
            }
        }

        private BattleUnitArtView EnsureView(UnitData unit)
        {
            if (unit == null || unit.gameObject.scene != gameObject.scene
                || unit.name != "FusionKidnapUnit" || unit.specId <= 0) return null;
            var shell = unit.GetComponent<BattleMutationShellView>();
            if (unit.TryGetComponent<BattleUnitArtView>(out var bound) && bound.enabled && bound.IsArtworkActive
                && bound.Profile != null && bound.BoundSpecId == unit.specId)
            {
                _views.Remove(unit);
                if (shell != null) shell.Hide();
                return bound;
            }
            bool animated = TryGetVisual(unit.specId, out BattleUnitVisual kind);
            if (!animated && !BattleRosterArt.UsesRoster(unit.specId))
            {
                if (_views.Remove(unit, out BattleUnitArtView old) && old != null)
                {
                    old.ReleaseArtwork();
                    old.enabled = false;
                    BattleSpriteGeometry.Release(old);
                }
                var registered = unit.GetComponent<BattleUnitArtView>();
                if (registered != null && registered.enabled && registered.IsArtworkActive && registered.BoundSpecId == unit.specId)
                {
                    // A registered profile can provide its own body without using a built-in species alias.
                    if (shell != null) shell.Hide();
                    return registered;
                }
                if (string.IsNullOrEmpty(MutationAuraView.ResolveMarker(unit.activeMutationType)))
                {
                    if (shell != null) shell.Hide();
                }
                else
                {
                    if (shell == null) shell = unit.gameObject.AddComponent<BattleMutationShellView>();
                    shell.Show(unit.activeMutationType);
                }
                return null;
            }
            if (shell != null) shell.Hide();
            if (_catalog == null) return null;
            if (!animated)
            {
                if (!_views.TryGetValue(unit, out var roster) || roster == null || !roster.enabled)
                {
                    // Reuse the view released by a previous profile or development override.
                    roster = bound != null ? bound : unit.gameObject.AddComponent<BattleUnitArtView>();
                    roster.enabled = true;
                    _views[unit] = roster;
                }
                if (roster.IsRoster && roster.BoundSpecId == unit.specId) return roster;
                if (roster.ConfigureRoster(_catalog, unit.specId)) return roster;
                roster.ReleaseArtwork();
                _error = "Missing front, side or rear art for Alien " + unit.specId;
                return null;
            }
            if (_views.TryGetValue(unit, out BattleUnitArtView current) && current != null && current.enabled)
            {
                if ((current.IsRoster || current.Visual != kind || current.BoundSpecId != unit.specId || current.DarkBold != _darkBold)
                    && !current.Configure(_catalog, kind, _darkBold))
                { _error = "Artwork unavailable for merged unit: " + kind; return null; }
                return current;
            }
            // Retain one component for the lifetime of the board unit. Destroy is deferred in
            // Play Mode and can otherwise remove a view already rebound by a same-frame toggle.
            var art = unit.GetComponent<BattleUnitArtView>() ?? unit.gameObject.AddComponent<BattleUnitArtView>();
            art.enabled = true;
            if (!art.Configure(_catalog, kind, _darkBold))
            {
                _error = "Artwork unavailable for " + kind + (_darkBold ? " / Dark + Bold" : " / Original");
                art.ReleaseArtwork(); art.enabled = false; return null;
            }
            _views[unit] = art;
            return art;
        }

        private void ObserveSpawn(BattleProjectileNetworkState projectile)
        {
            if (projectile == null || FusionKidnapBoardView.Active == null) return;
            if (projectile.AttackerAlienSpecId > 0 && !TryGetVisual(projectile.AttackerAlienSpecId, out _)
                && !BattleRosterArt.UsesRoster(projectile.AttackerAlienSpecId)) return;
            if (projectile.gameObject.scene != gameObject.scene) return;
            if (!TryObserveSpawn(projectile) && !_pendingProjectiles.Contains(projectile))
                _pendingProjectiles.Add(projectile);
        }

        private bool TryObserveSpawn(BattleProjectileNetworkState projectile)
        {
            if (FusionKidnapBoardView.Active == null) return false;
            if (_board != null)
            {
                if (_board.Authority == null || !_board.Authority.IsSpawnedForAccess) return false;
                if (projectile.Runner != _board.Authority.Runner) return true;
            }
            if (_shots.ContainsKey(projectile.RuntimeProjectileId)) return true;
            if (!projectile.HasStateAuthority)
            {
                _fieldPerspective ??= FindFirstObjectByType<BattleFieldPerspective>();
                if (_fieldPerspective != null && !_fieldPerspective.IsApplied) return false;
                if (!projectile.TryGetLocalPresentationPosition(out _)) return false;
            }
            if (!FusionKidnapBoardView.Active.TryGetUnitTransform(projectile.AttackerServerId, out Transform unit)) return false;
            // The first real shot can precede the periodic board scan.
            var data = unit.GetComponent<UnitData>();
            if (data == null || (projectile.AttackerAlienSpecId > 0 && projectile.AttackerAlienSpecId != data.specId)
                || (!TryGetVisual(data.specId, out _) && !BattleRosterArt.UsesRoster(data.specId))) return true;
            BattleUnitArtView art = EnsureView(data);
            if (art == null || !art.enabled) return false;
            if (art.Profile != null) return true; // Registered projectile presentation belongs to the board.
            if (art.IsRoster && !BattleRosterProjectileStyle.For(projectile.AttackerAlienSpecId, projectile.IsUnitSpecial).Active)
            {
                art.PlayRosterAttack(projectile);
                return true;
            }
            BattleUnitArtShot shot = art.CaptureShot(projectile);
            var painted = projectile.GetComponent<BattlePaintedProjectileView>()
                ?? projectile.gameObject.AddComponent<BattlePaintedProjectileView>();
            painted.Configure(projectile, art, shot);
            _shots[projectile.RuntimeProjectileId] = new ShotArt
                { artwork = shot, source = art, attackerId = projectile.AttackerServerId, roster = art.IsRoster };
            ObservedShots++;
            return true;
        }

        private void ObserveHit(BattleProjectileSpawner sender, ulong projectileId, long attackerId,
            long species, bool special, Vector3 position, bool removed)
        {
            if (sender == null || sender.gameObject.scene != gameObject.scene || projectileId == 0) return;
            if (_board != null && (_board.Authority == null || !_board.Authority.IsSpawnedForAccess
                || sender.Runner == null || !sender.Runner.IsRunning || sender.Runner != _board.Authority.Runner)) return;
            if (!_shots.TryGetValue(projectileId, out ShotArt shot))
            {
                if (_board != null && _board.HasRegisteredShot(projectileId)) return;
                bool dedicated = TryGetVisual(species, out BattleUnitVisual kind);
                bool roster = !dedicated && BattleRosterArt.UsesRoster(species);
                if (roster && !BattleRosterProjectileStyle.For(species, special).Active) return;
                // A short-lived shot may never spawn on this peer. Its authority stamp can identify
                // the impact without binding to a slot that has since been emptied or swapped.
                if (!FusionKidnapBoardView.TryDecodeUnitServerId(attackerId, out _, out _)
                    || species <= 0 || (!roster && (!dedicated || _catalog?.Effects(kind)?.HasValidBounds != true)))
                {
                    SkippedUnstampedImpacts++;
                    return;
                }
                shot = new ShotArt
                {
                    artwork = new BattleUnitArtShot(_catalog, kind, _darkBold, species, default, default,
                        0, 0, isSpecial: special, projectileId: projectileId),
                    attackerId = attackerId,
                    roster = roster,
                    impactOnly = true
                };
                // Keep this entry for the same lifetime as a captured shot. A late projection of
                // this projectile must not start a flight after its authoritative hit was shown.
                _shots.Add(projectileId, shot);
            }
            if (shot.attackerId != attackerId || (species > 0 &&
                (shot.artwork.AlienSpecId != species || shot.artwork.IsSpecial != special)))
            {
                SkippedUnstampedImpacts++;
                return;
            }
            if (shot.roster)
            {
                // A replicated hit may outlive its source unit or arrive before the flight.
                // Always use the launch identity and the spawner's projected contact point.
                if (shot.presented) return;
                shot.presented = true;
                var style = BattleRosterProjectileStyle.For(shot.artwork.AlienSpecId, shot.artwork.IsSpecial);
                style.Flash(shot.artwork.Catalog, true, position, position - shot.artwork.LaunchFoot);
                if (!removed) shot.artwork.Observe(shot.source, position);
                shot.artwork.EndFlight(shot.source);
                // Keep the launch stamp until expiry so late deliveries cannot paint the same hit twice.
                shot.source = null;
            }
            else shot.artwork.PlayImpact(position, shot.source, removed);
            if (shot.impactOnly) ImpactOnlyCount++;
            else if (!shot.roster) _shots.Remove(projectileId);
            ObservedImpacts++;
        }

        private void ResetForSession(BattleProjectileSpawner sender)
        {
            if (sender == null || sender.gameObject.scene != gameObject.scene) return;
            if (_board != null && _board.Authority != null && _board.Authority.IsSpawnedForAccess
                && sender.Runner != _board.Authority.Runner) return;
            _shots.Clear(); _pendingProjectiles.Clear();
            foreach (BattleUnitArtView view in _views.Values)
                if (view != null) view.ResetShotHistory();
            ObservedShots = 0; ObservedImpacts = 0; ImpactOnlyCount = 0; SkippedUnstampedImpacts = 0;
            _nextRefresh = 0f; _fieldPerspective = null;
        }

        private void FrameBattleCamera()
        {
            Transform p1 = GameObject.Find("GridManager")?.transform;
            Transform p2 = GameObject.Find("EnemyGridParent")?.transform;
            _camera = Camera.main;
            if (p1 == null || p2 == null || _camera == null || !_camera.orthographic) return;
            _previousCameraPosition = _camera.transform.position; _previousCameraRotation = _camera.transform.rotation;
            _previousCameraSize = _camera.orthographicSize;
            Quaternion rotation = Quaternion.Euler(60f, 0f, 0f);
            Quaternion inverse = Quaternion.Inverse(rotation);
            Bounds projected = new(); bool any = false;
            foreach (Transform grid in new[] { p1, p2 })
            {
                if (!grid.gameObject.activeInHierarchy) continue;
                for (int row = 0; row < 4; row++)
                for (int col = 0; col < 6; col++)
                {
                    Transform tile = grid.Find($"Tile_{col}_{row}");
                    if (tile == null) continue;
                    foreach (Vector3 corner in new[] { new Vector3(-.60f, .05f, -.60f),
                        new Vector3(.60f, .05f, .60f), new Vector3(-.60f, 1.65f, -.60f), new Vector3(.60f, 1.65f, .60f) })
                    {
                        Vector3 point = inverse * (tile.position + corner);
                        if (!any) { projected = new Bounds(point, Vector3.zero); any = true; } else projected.Encapsulate(point);
                    }
                }
            }
            if (!any) return;
            _camera.transform.SetPositionAndRotation(rotation * projected.center - rotation * Vector3.forward * 30f, rotation);
            _camera.orthographicSize = Mathf.Max(projected.extents.y, projected.extents.x / Mathf.Max(.1f, _camera.aspect)) * 1.12f;
            _cameraFramed = true;
        }

        private void RestoreCamera()
        {
            if (_cameraFramed && _camera != null)
            { _camera.transform.SetPositionAndRotation(_previousCameraPosition, _previousCameraRotation); _camera.orthographicSize = _previousCameraSize; }
            _cameraFramed = false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnGUI()
        {
            if(BattleHudPresentation.HasActiveModal)return;
            float width = 246f;
            bool hud = BattleHudPresentation.HasActiveHud;
            if (hud)
            {
                _expanded = BattleHudPresentation.IsDevelopmentDrawerOpen(1);
                if(GUI.Button(BattleHudPresentation.DevelopmentToggleRect(1),"Dev Art: "+_selection)) _expanded=BattleHudPresentation.ToggleDevelopmentDrawer(1);
                if(!_expanded)return;
            }
            Rect panel = hud ? BattleHudPresentation.DevelopmentDrawerRect(width+20,335) : new Rect(Screen.width-width-8,8,width,_expanded?335:32);
            if(hud) BattleHudPresentation.RegisterDevelopmentInput(panel);
            GUILayout.BeginArea(panel, GUI.skin.box);
            if (!hud && GUILayout.Button("Dev Battle Art: " + _selection + (_expanded ? " [-]" : " [+]"))) _expanded = !_expanded;
            if (_expanded)
            {
                _panelScroll=GUILayout.BeginScrollView(_panelScroll);
                GUILayout.Label("Off shows each species' battle art. Other options preview local artwork.");
                Selection[] options = { Selection.Off, Selection.Mixed, Selection.Diad, Selection.Mecharon, Selection.Puppeteer1, Selection.Puppeteer2 };
                int selected = GUILayout.SelectionGrid((int)_selection,
                    new[] { "Off", "Mixed dev aliases", "Diad", "Mecharon", "Puppet 1", "Puppet 2" }, 2);
                if (selected != (int)_selection) SetSelection(options[selected]);
                bool look = GUILayout.Toggle(_darkBold, "Dark + Bold (clean edge candidate)");
                if (look != _darkBold) { _darkBold = look; SetSelection(_selection); }
                GUILayout.Label("Preview overrides affect visuals on this device.");
                GUILayout.Label("Shots " + ObservedShots + " / accepted impacts " + ObservedImpacts);
                GUILayout.Label("Impact only: " + ImpactOnlyCount + "  Unidentified: " + SkippedUnstampedImpacts);
                if (!string.IsNullOrEmpty(_error)) GUILayout.Label(_error);
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }
#endif

        private void ReleaseViews()
        {
            foreach (var pair in _views)
                if (pair.Value != null && pair.Value.Profile == null)
                {
                    pair.Value.ReleaseArtwork();
                    pair.Value.enabled = false;
                }
            _views.Clear();
            _shots.Clear();
            _pendingProjectiles.Clear();
            foreach (BattlePaintedProjectileView projectile in FindObjectsByType<BattlePaintedProjectileView>(FindObjectsSortMode.None))
                if (projectile.gameObject.scene == gameObject.scene) projectile.ReleaseArtwork();
        }
        private sealed class ShotArt
        {
            public BattleUnitArtShot artwork;
            public BattleUnitArtView source;
            public long attackerId;
            public bool impactOnly;
            public bool roster;
            public bool presented;
        }
        private void OnDisable()
        {
            if(_board!=null)_board.UnitViewChanged-=UnitChanged;
            BattleProjectileNetworkState.PresentationSpawned -= ObserveSpawn;
            BattleProjectileSpawner.PresentationPrimaryArtHit -= ObserveHit;
            BattleProjectileSpawner.PresentationSessionReset -= ResetForSession;
            ReleaseViews();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_board != null && _selection != Selection.Off) _board.OnDevelopmentArtworkChanged(false);
#endif
            RestoreCamera();
        }
    }
}
