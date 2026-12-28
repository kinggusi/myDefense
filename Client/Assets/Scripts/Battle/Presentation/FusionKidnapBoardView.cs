using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;
using Unity.Profiling;

namespace MyDefense.Battle.Presentation
{
    /// <summary>
    /// Presents the authoritative Kidnap board using the shared unit prefab.
    /// Optional local artwork never changes the unit identity or attack snapshot.
    /// </summary>
    public sealed class FusionKidnapBoardView : MonoBehaviour
    {
        public static FusionKidnapBoardView Active { get; private set; }

        private BattleWaveStateAuthority _authority;
        private Transform _player1Grid;
        private Transform _player2Grid;
        private GameObject _unitPrefab;
        private bool _unitPrefabResolved;
        private readonly Dictionary<int, Dictionary<long, BattleAlienAttackSnapshotJson>> _attackCatalogs = new();
        private sealed class EntryRequest
        {
            public BattleSessionContext Session;
            public string PlayerId;
            public float RetryAt = float.PositiveInfinity;
            public int Retries;

            public void ScheduleRetry(long status)
            {
                float delay = EntryRetryDelay(status, Retries);
                if (delay <= 0f) return;
                Retries++;
                RetryAt = Time.unscaledTime + delay;
            }
        }
        private readonly Dictionary<int, EntryRequest> _entryRequests = new();
        private int _selectedLocalMythicSlot = -1;
        private bool _soloPlayerOneMode;
        private BattleWaveExecutor _dailyWaveExecutor;
        private UnitPresentationRegistry _artRegistry;
        private readonly Dictionary<ulong, (BattleUnitArtShot shot, long attacker, float started)> _artShots = new();
        private readonly List<ulong> _expiredArtShots = new();
        private float _nextArtCleanup;
        private BattleDevelopmentArtOverride _artOverride;
        private readonly Dictionary<long,GameObject> _unitViews=new();
        private readonly List<GameObject> _visibleUnits=new();
        private readonly List<long> _staleViewKeys=new();
        private readonly Transform[,] _tileViews=new Transform[2,24];
        private readonly bool[] _mirroredTiles=new bool[2];
        public IReadOnlyList<GameObject> VisibleUnits=>_visibleUnits;
        public BattleWaveStateAuthority Authority=>_authority;
        public event Action<GameObject> UnitViewChanged;
        internal event Action<int,int> MythicRevealed;
        public BattleBoardInteractionPresentation Interaction {get;private set;}
        private static readonly ProfilerMarker ReconcileMarker=new("Battle.Board.Reconcile");

        public int SelectedLocalMythicSlot => _selectedLocalMythicSlot;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Only the isolated Fusion Single balance showroom may replace account lookups.
        public Func<int, int, long, BattleAlienAttackSnapshotJson> BalanceShowroomStats;
        private bool UsesBalanceShowroomStats => _authority != null && _authority.IsBalanceShowroomSession;
        public void RefreshBalanceShowroomStats()
        {
            if (!UsesBalanceShowroomStats) return;
            ApplyCatalogToExistingUnits(1); ApplyCatalogToExistingUnits(2);
        }
        public void ConfigureBalanceShowroomPrefab(GameObject prefab)
        {
            if (!UsesBalanceShowroomStats || prefab == null || prefab.GetComponent<UnitAttack>() == null) return;
            _unitPrefab = prefab; _unitPrefabResolved = true;
        }
#endif

        public void SetSoloPlayerOneMode(bool enabled)
        {
            _soloPlayerOneMode = enabled;
            _player2Grid ??= GameObject.Find("EnemyGridParent")?.transform;
            if (_player2Grid != null)
                _player2Grid.gameObject.SetActive(!enabled);
        }

        private void OnEnable()
        {
            Active = this;
            _authority = GetComponent<BattleWaveStateAuthority>();
            if (_authority == null) return;
            _player1Grid = GameObject.Find("GridManager")?.transform;
            _player2Grid = GameObject.Find("EnemyGridParent")?.transform;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _unitPrefab = UsesBalanceShowroomStats ? null : ResolveUnitPrefab();
#else
            _unitPrefab = ResolveUnitPrefab();
#endif
            _unitPrefabResolved = true;
            Interaction=GetComponent<BattleBoardInteractionPresentation>();
            if(Interaction==null)Interaction=gameObject.AddComponent<BattleBoardInteractionPresentation>();
            Interaction.Initialize(this,_authority);
            BattleUnitArtCatalog artCatalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            if (artCatalog != null)
            {
                var surface = GetComponent<BattleBoardSurfaceView>() ?? gameObject.AddComponent<BattleBoardSurfaceView>();
                surface.Configure(_player1Grid, _player2Grid, artCatalog);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!UsesBalanceShowroomStats)
#endif
                ConnectRegisteredArtwork();
            _artOverride = GetComponent<BattleDevelopmentArtOverride>() ?? gameObject.AddComponent<BattleDevelopmentArtOverride>();
            _authority.KidnapApplied += ApplyKidnap;
            _authority.InjectorApplied += ApplyInjector;
            _authority.MutationApplied += ApplyMutation;
            _authority.BoardChanged += ApplyBoardChange;
            _authority.BoardSwapped += ApplyBoardSwap;
            _authority.ResonanceUpgraded += ApplyResonanceUpgrade;
            BindDailyWaveEvents();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _entryRequests.Clear();
            _attackCatalogs.Clear();
            DisconnectRegisteredArtwork();
            if (Active == this)
                Active = null;
            if (_authority != null)
            {
                _authority.KidnapApplied -= ApplyKidnap;
                _authority.InjectorApplied -= ApplyInjector;
                _authority.MutationApplied -= ApplyMutation;
                _authority.BoardChanged -= ApplyBoardChange;
                _authority.BoardSwapped -= ApplyBoardSwap;
                _authority.ResonanceUpgraded -= ApplyResonanceUpgrade;
            }
            UnbindDailyWaveEvents();
            if(Interaction!=null)Interaction.CancelAll();
            _unitViews.Clear();_visibleUnits.Clear();
            Array.Clear(_tileViews,0,_tileViews.Length);
        }

        private void Update()
        {
            if (_authority == null || !_authority.Object || !_authority.Object.IsValid)
                return;
            using var profiling=ReconcileMarker.Auto();
            _staleViewKeys.Clear();
            foreach(var pair in _unitViews)if(pair.Value==null)_staleViewKeys.Add(pair.Key);
            foreach(long key in _staleViewKeys)_unitViews.Remove(key);
            _visibleUnits.RemoveAll(unit=>unit==null);
            if (_artRegistry != null) RefreshArtworkState();

            BindDailyWaveEvents();

            EnsureAttackCatalog(1, _authority.Player1UserId.ToString());
            if (!_soloPlayerOneMode)
                EnsureAttackCatalog(2, _authority.Player2UserId.ToString());

            // Reconcile from the replicated occupancy snapshot so late joins,
            // scene reloads, and reconnects do not depend on past RPC events.
            for (int slotIndex = 0; slotIndex < 24; slotIndex++)
            {
                ReconcileSlot(1, slotIndex);
                if (!_soloPlayerOneMode)
                    ReconcileSlot(2, slotIndex);
            }
        }

        private void ConnectRegisteredArtwork()
        {
            var registry = UnitPresentationRegistry.Load();
            foreach (var profile in registry.Profiles)
            {
                if (!profile.useInBattle) continue;
                _artRegistry = registry;
                UnitViewChanged += BindRegisteredArtwork;
                BattleProjectileNetworkState.PresentationSpawned += OnArtworkLaunch;
                BattleProjectileSpawner.PresentationPrimaryHit += OnArtworkHit;
                BattleProjectileSpawner.PresentationSessionReset += OnArtworkReset;
                break;
            }
        }

        private void DisconnectRegisteredArtwork()
        {
            if (_artRegistry == null) return;
            UnitViewChanged -= BindRegisteredArtwork;
            BattleProjectileNetworkState.PresentationSpawned -= OnArtworkLaunch;
            BattleProjectileSpawner.PresentationPrimaryHit -= OnArtworkHit;
            BattleProjectileSpawner.PresentationSessionReset -= OnArtworkReset;
            foreach (var unit in _visibleUnits) UnitPresentationRegistry.ReleaseBattle(unit);
            _artShots.Clear();
            _artRegistry = null;
        }

        private bool DevelopmentOverrideActive
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return _artOverride != null && _artOverride.isActiveAndEnabled
                    && _artOverride.CurrentSelection != BattleDevelopmentArtOverride.Selection.Off;
#else
                return false;
#endif
            }
        }

        private void BindRegisteredArtwork(GameObject unit)
        {
            if (!DevelopmentOverrideActive) _artRegistry.BindBattle(unit);
        }

        internal bool HasRegisteredShot(ulong projectileId) => _artShots.ContainsKey(projectileId);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Change ownership synchronously: a shot or merge can arrive before the next Update.
        internal void OnDevelopmentArtworkChanged(bool active)
        {
            if (_artRegistry == null) return;
            _artShots.Clear();
            foreach (var unit in _visibleUnits)
                if (active) UnitPresentationRegistry.ReleaseBattle(unit);
                else _artRegistry.BindBattle(unit);
        }
#endif
        private void RefreshArtworkState()
        {
            if (_artShots.Count == 0 || Time.unscaledTime < _nextArtCleanup) return;
            _nextArtCleanup = Time.unscaledTime + 1f;
            _expiredArtShots.Clear();
            foreach (var pair in _artShots)
                if (Time.unscaledTime - pair.Value.started > 12f) _expiredArtShots.Add(pair.Key);
            foreach (ulong id in _expiredArtShots) _artShots.Remove(id);
        }

        private void OnArtworkLaunch(BattleProjectileNetworkState projectile)
        {
            if (DevelopmentOverrideActive || projectile == null || _authority == null
                || projectile.Runner != _authority.Runner || projectile.gameObject.scene != gameObject.scene
                || !TryGetUnitTransform(projectile.AttackerServerId, out var unit)
                || !unit.TryGetComponent<BattleUnitArtView>(out var art)
                || !art.IsArtworkActive || art.Profile == null || !art.Profile.useInBattle) return;
            // Snapshot at launch. Never re-resolve a potentially reused slot at impact.
            var shot = art.CaptureShot(projectile);
            if (!shot.Matches(art)) return;
            var painted = projectile.GetComponent<BattlePaintedProjectileView>()
                ?? projectile.gameObject.AddComponent<BattlePaintedProjectileView>();
            painted.Configure(projectile, art, shot);
            _artShots[projectile.RuntimeProjectileId] = (shot, projectile.AttackerServerId, Time.unscaledTime);
        }

        private void OnArtworkHit(BattleProjectileSpawner sender, ulong id, long attacker, Vector3 position)
        {
            if (DevelopmentOverrideActive || sender == null || _authority == null || sender.Runner != _authority.Runner
                || sender.gameObject.scene != gameObject.scene
                || !_artShots.TryGetValue(id, out var stamp) || stamp.attacker != attacker) return;
            _artShots.Remove(id);
            BattleArtImpact.Play(stamp.shot.Effects, stamp.shot.Visual >= BattleUnitVisual.Puppeteer1 ? 2 : 4,
                position + Vector3.up * .1f, .72f, .30f);
        }

        private void OnArtworkReset(BattleProjectileSpawner sender)
        {
            if (sender == null || sender.gameObject.scene != gameObject.scene || _authority == null
                || sender.Runner != _authority.Runner) return;
            _artShots.Clear();
            foreach (var unit in _visibleUnits)
                if (unit != null && unit.TryGetComponent<BattleUnitArtView>(out var art) && art.Profile != null)
                    art.ResetShotHistory();
        }

        private void ReconcileSlot(int playerSlot, int slotIndex)
        {
            Transform grid = playerSlot == 1 ? _player1Grid : _player2Grid;
            Transform tile = ResolveTile(grid, slotIndex);
            if (tile == null) return;
            Transform unit = UnitAt(playerSlot,slotIndex);
            bool occupied = _authority.IsBoardOccupied(playerSlot, slotIndex);
            if (occupied && unit != null &&
                _authority.IsBoardInjector(playerSlot, slotIndex) != (unit.GetComponent<BattleInjectorCartridgeView>() != null))
            {
                // A consumed slot can be filled again between two received snapshots.
                Object.Destroy(unit.gameObject);
                return;
            }
            // During a drag the source object is temporarily reparented to the
            // grid, so its source tile is intentionally empty. Do not create a
            // second visual while the pointer is holding the original unit.
            if (occupied && unit == null)
                if (_authority.IsBoardInjector(playerSlot, slotIndex))
                    ApplyInjector(playerSlot, slotIndex, _authority.GetBoardMutationType(playerSlot, slotIndex));
                else
                    ApplyKidnap(playerSlot, slotIndex, _authority.GetBoardAlienId(playerSlot, slotIndex), _authority.GetBoardGrade(playerSlot, slotIndex));
            else if (!occupied && unit != null)
                Object.Destroy(unit.gameObject);
            else if (occupied && unit != null && !_authority.IsBoardInjector(playerSlot, slotIndex))
                SyncUnitRuntimeState(unit.gameObject, playerSlot, slotIndex, _authority.GetBoardAlienId(playerSlot, slotIndex));
        }

        public Transform UnitAt(int playerSlot,int slotIndex)
        {
            if((playerSlot!=1&&playerSlot!=2)||!IsValidBoardSlot(slotIndex))return null;
            long key=((long)playerSlot<<32)|(uint)(slotIndex+1);
            if(_unitViews.TryGetValue(key,out GameObject cached)&&cached!=null)return cached.transform;
            Transform tile=ResolveTile(GetGrid(playerSlot),slotIndex);
            Transform found=tile==null?null:tile.Find("FusionKidnapUnit");
            if(found!=null)RegisterUnit(found.gameObject,playerSlot,slotIndex);
            return found;
        }

        private void RegisterUnit(GameObject unit,int playerSlot,int slotIndex)
        {
            long key=((long)playerSlot<<32)|(uint)(slotIndex+1),oldKey=0;
            if(_unitViews.TryGetValue(key,out GameObject existing)&&existing==unit)return;
            foreach(var pair in _unitViews)if(pair.Value==unit){oldKey=pair.Key;break;}
            if(oldKey!=0)_unitViews.Remove(oldKey);
            _unitViews[key]=unit;if(!_visibleUnits.Contains(unit))_visibleUnits.Add(unit);
            UnitViewChanged?.Invoke(unit);
        }

        private void ApplyKidnap(int playerSlot, int slotIndex, long alienId)
        {
            ApplyKidnap(playerSlot, slotIndex, alienId, _authority != null ? _authority.GetBoardGrade(playerSlot, slotIndex) : (byte)0);
        }

        private void ApplyKidnap(int playerSlot, int slotIndex, long alienId, byte grade)
        {
            if (slotIndex < 0 || slotIndex >= 24) return;
            Transform grid = playerSlot == 1 ? _player1Grid : _player2Grid;
            if (grid == null) return;
            int row = slotIndex / 6;
            int column = slotIndex % 6;
            // GridManager authors rows from the bottom (z=0). Present the
            // logical sequence from the top row on screen. A remote field is
            // rotated 180 degrees by BattleFieldPerspective, so its authored
            // row order is already visually inverted.
            bool isMirroredField = Mathf.Abs(Mathf.DeltaAngle(grid.localEulerAngles.y, 180f)) < 45f;
            int authoredColumn = isMirroredField ? 5 - column : column;
            int authoredRow = 3 - row;
            Transform tile = ResolveTile(grid, slotIndex);
            if (tile == null || tile.Find("FusionKidnapUnit") != null) return;

            GameObject unit = CreateUnitVisual(playerSlot, slotIndex, alienId, grade);
            unit.name = "FusionKidnapUnit";
            unit.transform.SetParent(tile, false);
            // Grid tiles are authored with a flattened Y scale (0.1). Compensate
            // the child transform so the temporary visual is not embedded in
            // the floor and keeps a round world-space shape.
            Vector3 tileScale = tile.lossyScale;
            unit.transform.localPosition = new Vector3(
                0f,
                SafeDivide(0.8f, tileScale.y),
                0f);
            unit.transform.localScale = new Vector3(
                SafeDivide(0.55f, tileScale.x),
                SafeDivide(0.55f, tileScale.y),
                SafeDivide(0.55f, tileScale.z));
            ApplyPlayerTint(unit.GetComponent<Renderer>(), playerSlot);
            ConfigureUnitData(unit, playerSlot, slotIndex, alienId, grade);
            if (unit.TryGetComponent(out UnitAttack attack)) attack.BindBoardAuthority(_authority);
            ApplyAttackSnapshot(unit, playerSlot, alienId);
            ApplyGradeVisual(unit.transform, grade, alienId);
            ApplyInitialActiveMutationVisual(unit);
            FusionKidnapUnitDrag drag = unit.AddComponent<FusionKidnapUnitDrag>();
            drag.Initialize(this, _authority, playerSlot, slotIndex);
            RegisterUnit(unit,playerSlot,slotIndex);
            Debug.Log($"[FusionKidnapBoardView] slot={playerSlot} alienId={alienId} grid={grid.name} tile={tile.name} row={row} column={column} mirrored={isMirroredField} index={slotIndex}.");
        }

        private void ApplyInjector(int playerSlot, int slotIndex, string mutationType)
        {
            Transform tile = ResolveTile(GetGrid(playerSlot), slotIndex);
            if (tile == null || tile.Find("FusionKidnapUnit") != null) return;
            var unit = new GameObject("FusionKidnapUnit", typeof(BoxCollider), typeof(UnitData));
            ApplyUnitTransform(unit.transform, tile);
            unit.GetComponent<BoxCollider>().size = new Vector3(1.5f, 1.4f, 1.5f);
            ConfigureUnitData(unit, playerSlot, slotIndex, 0, byte.MaxValue);
            unit.AddComponent<BattleInjectorCartridgeView>().Bind(mutationType);
            unit.AddComponent<FusionKidnapUnitDrag>().Initialize(this, _authority, playerSlot, slotIndex);
            RegisterUnit(unit, playerSlot, slotIndex);
        }

        private void ApplyMutation(int playerSlot, int sourceSlotIndex, int targetSlotIndex, string mutationType)
        {
            Transform grid = playerSlot == 1 ? _player1Grid : _player2Grid;
            Transform source = ResolveTile(grid, sourceSlotIndex);
            Transform cartridge = source != null ? source.Find("FusionKidnapUnit") : null;
            if (cartridge != null && cartridge.GetComponent<BattleInjectorCartridgeView>() != null)
            {
                Interaction?.Acknowledge(cartridge.gameObject, playerSlot, sourceSlotIndex, targetSlotIndex);
                Object.Destroy(cartridge.gameObject);
            }
            Transform target = ResolveTile(grid, targetSlotIndex);
            if (target == null) return;
            Transform targetUnit = target.Find("FusionKidnapUnit");
            if (targetUnit != null)
                SyncUnitRuntimeState(targetUnit.gameObject, playerSlot, targetSlotIndex, _authority.GetBoardAlienId(playerSlot, targetSlotIndex));
            // Presentation of the approved RPC only. Snapshot reconciliation never replays consumption.
            BattleDnaTransfer.Play(transform, source, target, targetUnit, mutationType);
        }

        private static void ApplyMutationVisual(GameObject unit, string mutationType)
        {
            if (unit == null) return;
            string normalized = string.IsNullOrWhiteSpace(mutationType)
                ? "NONE"
                : mutationType.Trim().ToUpperInvariant();
            string marker = MutationAuraView.ResolveMarker(normalized);
            bool active = !string.IsNullOrEmpty(marker);
            TextMesh label = FindUnitLabel(unit.transform, "MutationLabel");
            if (active)
            {
                label ??= CreateUnitLabel(
                    unit.transform,
                    "MutationLabel",
                    new Vector3(0f, 0f, -0.86f),
                    36,
                    0.14f);
                label.text = "M:" + marker;
                label.gameObject.SetActive(true);
                BattleHudPresentation.SuppressWorldMarker(label.GetComponent<Renderer>());
            }
            else if (label != null)
            {
                label.text = string.Empty;
                label.gameObject.SetActive(false);
            }

            MutationAuraView aura = unit.GetComponent<MutationAuraView>();
            if (active)
            {
                aura ??= unit.AddComponent<MutationAuraView>();
                aura.Apply(normalized);
            }
            else if (aura != null)
            {
                aura.Apply(null);
            }
        }

        public bool TryGetUnitTransform(long serverId, out Transform unit)
        {
            unit = null;
            if (!TryDecodeUnitServerId(serverId, out int playerSlot, out int slotIndex))
                return false;

            unit=UnitAt(playerSlot,slotIndex);
            return unit != null;
        }

        public static bool TryDecodeUnitServerId(long serverId, out int playerSlot, out int slotIndex)
        {
            playerSlot = (int)(serverId >> 32);
            slotIndex = (int)((uint)serverId - 1);
            return (playerSlot == 1 || playerSlot == 2) && slotIndex >= 0 && slotIndex < 24;
        }

        private static bool ApplyInitialActiveMutationVisual(GameObject unit)
        {
            UnitData data = unit == null ? null : unit.GetComponent<UnitData>();
            if (data == null)
                return false;
            if (string.IsNullOrWhiteSpace(data.activeMutationType))
            {
                ApplyMutationVisual(unit, null);
                return false;
            }
            ApplyMutationVisual(unit, data.activeMutationType);
            return true;
        }

        public Transform GetGrid(int playerSlot) => playerSlot == 1 ? _player1Grid : _player2Grid;

        public int EnsureSelectedLocalMythicSlot(int playerSlot)
        {
            if (IsSelectableMythic(playerSlot, _selectedLocalMythicSlot))
                return _selectedLocalMythicSlot;
            return SelectNextLocalMythicSlot(playerSlot, 1);
        }

        public int SelectNextLocalMythicSlot(int playerSlot, int direction)
        {
            if (_authority == null || (playerSlot != 1 && playerSlot != 2))
                return _selectedLocalMythicSlot = -1;
            int step = direction < 0 ? -1 : 1;
            int start = IsValidBoardSlot(_selectedLocalMythicSlot)
                ? _selectedLocalMythicSlot
                : (step > 0 ? -1 : 24);
            for (int offset = 1; offset <= 24; offset++)
            {
                int candidate = (start + step * offset) % 24;
                if (candidate < 0) candidate += 24;
                if (IsSelectableMythic(playerSlot, candidate))
                    return _selectedLocalMythicSlot = candidate;
            }
            return _selectedLocalMythicSlot = -1;
        }

        private bool IsSelectableMythic(int playerSlot, int slotIndex)
            => IsValidBoardSlot(slotIndex)
                && _authority.IsBoardOccupied(playerSlot, slotIndex)
                && !_authority.IsBoardInjector(playerSlot, slotIndex)
                && _authority.GetBoardGrade(playerSlot, slotIndex) == 4;

        private static bool IsValidBoardSlot(int slotIndex) => slotIndex >= 0 && slotIndex < 24;

        private GameObject ResolveUnitPrefab()
        {
            if (_unitPrefabResolved)
                return _unitPrefab;

            GameManager manager = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            _unitPrefab = manager == null ? null : manager.unitPrefab;
            _unitPrefabResolved = true;
            if (_unitPrefab == null)
                Debug.LogWarning("[FusionKidnapBoardView] GameManager.unitPrefab is not available; battle units will be visual-only.");
            return _unitPrefab;
        }

        private GameObject CreateUnitVisual(int playerSlot, int slotIndex, long alienId, byte grade)
        {
            GameObject prefab = ResolveUnitPrefab();
            if (prefab != null)
            {
                GameObject unit = Object.Instantiate(prefab);
                AlienMergeHintView legacyMergeHint = unit.GetComponent<AlienMergeHintView>();
                if (legacyMergeHint != null)
                    legacyMergeHint.enabled = false;
                return unit;
            }

            // Keep the old primitive fallback for development scenes that do not
            // contain GameManager, but make the limitation explicit in the log.
            return GameObject.CreatePrimitive(PrimitiveType.Sphere);
        }

        private void ConfigureUnitData(GameObject unit, int playerSlot, int slotIndex, long alienId, byte grade)
        {
            UnitData data = unit == null ? null : unit.GetComponent<UnitData>();
            if (data == null)
                return;

            // The board slot is the runtime identity for this temporary Fusion
            // presentation. It must be unique across both player fields so the
            // damage audit can distinguish two copies of the same Alien species.
            data.serverId = ((long)playerSlot << 32) | (uint)(slotIndex + 1);
            data.specId = alienId;
            data.grade = GradeName(grade);
            data.unitName = "Alien-" + alienId;
            ApplyMutationState(data, playerSlot, slotIndex);
        }

        private void SyncUnitRuntimeState(GameObject unit, int playerSlot, int slotIndex, long alienId)
        {
            UnitData data = unit == null ? null : unit.GetComponent<UnitData>();
            if (data == null)
                return;
            string previousActiveMutation = data.activeMutationType;
            bool snapshotChanged = ApplyAuthoritativeUnitState(
                data,
                playerSlot,
                slotIndex,
                alienId,
                _authority.GetBoardGrade(playerSlot, slotIndex),
                _authority.GetBoardMutationState(playerSlot, slotIndex),
                _authority.GetBoardMutationType(playerSlot, slotIndex));
            bool activeMutationChanged = !string.Equals(
                previousActiveMutation,
                data.activeMutationType,
                StringComparison.Ordinal);
            if (activeMutationChanged)
                ApplyMutationVisual(unit, data.activeMutationType);
            bool authorityChanged = unit.TryGetComponent(out UnitAttack attack) && attack.BindBoardAuthority(_authority);
            if (snapshotChanged || authorityChanged)
            {
                ApplyAttackSnapshot(unit, playerSlot, alienId);
                UnitViewChanged?.Invoke(unit);
            }
            else if (attack != null && attack.enabled && _authority.IsAuthoritative &&
                !_authority.IsBoardSlotLockedForMythicChoice(playerSlot, slotIndex) &&
                !_authority.TryGetBoardDisplayStats(playerSlot, slotIndex, alienId, out _))
            {
                // A slot can be refilled with the very same species and DNA between
                // frames, or an Injector can replace DNA with the same type.
                ApplyAttackSnapshot(unit, playerSlot, alienId);
            }
        }

        private static bool ApplyAuthoritativeUnitState(
            UnitData data,
            int playerSlot,
            int slotIndex,
            long alienId,
            byte grade,
            byte mutationState,
            string mutationType)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            long serverId = ((long)playerSlot << 32) | (uint)(slotIndex + 1);
            string gradeName = GradeName(grade);
            string previousActiveMutation = data.activeMutationType;
            bool metadataChanged = data.serverId != serverId
                || data.specId != alienId
                || !string.Equals(data.grade, gradeName, StringComparison.Ordinal);

            if (metadataChanged)
            {
                data.serverId = serverId;
                data.specId = alienId;
                data.grade = gradeName;
                data.unitName = "Alien-" + alienId;
            }

            ApplyMutationState(data, mutationState, mutationType);
            return metadataChanged
                || !string.Equals(previousActiveMutation, data.activeMutationType, StringComparison.Ordinal);
        }

        private void ApplyMutationState(UnitData data, int playerSlot, int slotIndex)
        {
            if (data == null || _authority == null)
                return;
            ApplyMutationState(
                data,
                _authority.GetBoardMutationState(playerSlot, slotIndex),
                _authority.GetBoardMutationType(playerSlot, slotIndex));
        }

        public static void ApplyMutationState(UnitData data, byte state, string mutationType)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            data.pendingMutationType = BattleReconnectSnapshotBuilder.ResolvePendingMutationType(state, mutationType);
            data.activeMutationType = state == 3 ? mutationType : null;
        }

        private static string GradeName(byte grade)
        {
            return grade switch
            {
                1 => "EPIC",
                2 => "UNIQUE",
                3 => "LEGEND",
                4 => "MYTHIC",
                _ => "NORMAL"
            };
        }

        public static string GradeNameForPresentation(byte grade)=>GradeName(grade);
        public void SelectMythicIfApplicable(int player,int slot){if(IsSelectableMythic(player,slot))_selectedLocalMythicSlot=slot;}

        private const float MinimumDropProgress = 0.70f;

        public bool TryFindNearestSlot(int playerSlot, Vector3 worldPosition, int sourceSlotIndex, out int slotIndex)
        {
            slotIndex = -1;
            if (playerSlot is not (1 or 2)) return false;
            Transform grid = GetGrid(playerSlot);
            Transform source = ResolveTile(grid, sourceSlotIndex);
            if (source == null) return false;

            // The source wins ties. Pick one destination before testing progress so a
            // short diagonal drag cannot fall through to a different neighbour.
            Vector2 start = Ground(source.position);
            Vector2 release = Ground(worldPosition);
            float bestSquared = (release - start).sqrMagnitude;
            int nearest = sourceSlotIndex;
            Vector2 target = start;
            for (int i = 0; i < 24; i++)
            {
                if (i == sourceSlotIndex) continue;
                Transform tile = ResolveTile(grid, i);
                if (tile == null) continue;
                Vector2 center = Ground(tile.position);
                float squared = (release - center).sqrMagnitude;
                if (squared < bestSquared)
                {
                    nearest = i;
                    bestSquared = squared;
                    target = center;
                }
            }

            if (nearest == sourceSlotIndex) return false;
            Vector2 path = target - start;
            // Only movement towards the target counts. Allow for camera ray rounding at 70%.
            float progress = Vector2.Dot(release - start, path) / path.sqrMagnitude;
            if (progress < MinimumDropProgress - 0.00001f) return false;

            // Beyond the outer rim the closest tile would otherwise accept drops at any distance.
            int columnNeighbour = nearest % 6 == 5 ? nearest - 1 : nearest + 1;
            int rowNeighbour = nearest / 6 == 3 ? nearest - 6 : nearest + 6;
            if (!WithinHalfPitch(columnNeighbour) || !WithinHalfPitch(rowNeighbour)) return false;

            slotIndex = nearest;
            return true;

            static Vector2 Ground(Vector3 p) => new(p.x, p.z);

            bool WithinHalfPitch(int neighbour)
            {
                Transform other = ResolveTile(grid, neighbour);
                if (other == null) return false;
                Vector2 step = Ground(other.position) - target;
                return Mathf.Abs(Vector2.Dot(release - target, step)) <= 0.5f * step.sqrMagnitude;
            }
        }

        public void SnapUnitToSlot(GameObject unit, int playerSlot, int slotIndex)
        {
            if (unit == null) return;
            Transform tile = ResolveTile(GetGrid(playerSlot), slotIndex);
            if (tile == null) return;
            ApplyUnitTransform(unit.transform, tile);
        }

        private void ApplyBoardChange(int playerSlot, int fromSlotIndex, int toSlotIndex, bool merged, long resultAlienId, byte resultGrade)
        {
            Transform grid = playerSlot == 1 ? _player1Grid : _player2Grid;
            if (grid == null) return;
            Transform sourceTile = ResolveTile(grid, fromSlotIndex);
            Transform targetTile = ResolveTile(grid, toSlotIndex);
            if (sourceTile == null || targetTile == null) return;
            Transform sourceUnit = UnitAt(playerSlot,fromSlotIndex);

            if (merged)
            {
                if (fromSlotIndex != toSlotIndex && sourceUnit != null)
                    Object.Destroy(sourceUnit.gameObject);
                Transform targetUnit = targetTile.Find("FusionKidnapUnit");
                if (targetUnit != null && resultAlienId > 0)
                {
                    // The target visual is reused for the merge result. Keep
                    // its runtime UnitData in sync with the authoritative
                    // result so grade/spec-based UI and subsequent merges do
                    // not continue to treat an Epic result as the old Normal.
                    ConfigureUnitData(targetUnit.gameObject, playerSlot, toSlotIndex, resultAlienId, resultGrade);
                    ApplyAttackSnapshot(targetUnit.gameObject, playerSlot, resultAlienId);
                    ApplyGradeVisual(targetUnit, resultGrade, resultAlienId);
                    ApplyInitialActiveMutationVisual(targetUnit.gameObject);
                    UnitViewChanged?.Invoke(targetUnit.gameObject);
                    if (targetUnit.TryGetComponent<BattleUnitArtView>(out var resultArt))
                        resultArt.SettleOnTile(true);
                    if (fromSlotIndex == toSlotIndex && resultGrade == 4)
                        MythicRevealed?.Invoke(playerSlot, toSlotIndex);
                }
                Debug.Log($"[FusionKidnapBoardView] merge slot={playerSlot} source={fromSlotIndex} target={toSlotIndex} resultAlienId={resultAlienId} resultGrade={resultGrade}.");
                Interaction?.Acknowledge(sourceUnit==null?null:sourceUnit.gameObject,playerSlot,fromSlotIndex,toSlotIndex);
                return;
            }

            if (sourceUnit == null) return;

            if (targetTile.Find("FusionKidnapUnit") != null) return;
            ApplyUnitTransform(sourceUnit, targetTile);
            FusionKidnapUnitDrag drag = sourceUnit.GetComponent<FusionKidnapUnitDrag>();
            if (drag != null)
                drag.UpdateSlotIndex(toSlotIndex);
            SyncUnitRuntimeState(
                sourceUnit.gameObject,
                playerSlot,
                toSlotIndex,
                _authority.GetBoardAlienId(playerSlot, toSlotIndex));
            RegisterUnit(sourceUnit.gameObject,playerSlot,toSlotIndex);
            if (sourceUnit.TryGetComponent<BattleUnitArtView>(out var moved)) moved.SettleOnTile(false);
            Interaction?.Acknowledge(sourceUnit.gameObject,playerSlot,fromSlotIndex,toSlotIndex);
            Debug.Log($"[FusionKidnapBoardView] move slot={playerSlot} source={fromSlotIndex} target={toSlotIndex}.");
        }

        private void ApplyBoardSwap(int playerSlot, int sourceSlotIndex, int targetSlotIndex)
        {
            Transform grid = playerSlot == 1 ? _player1Grid : _player2Grid;
            Transform sourceTile = ResolveTile(grid, sourceSlotIndex);
            Transform targetTile = ResolveTile(grid, targetSlotIndex);
            if (sourceTile == null || targetTile == null) return;
            Transform sourceUnit = sourceTile.Find("FusionKidnapUnit");
            Transform targetUnit = targetTile.Find("FusionKidnapUnit");
            if (sourceUnit == null || targetUnit == null) return;

            ApplyUnitTransform(sourceUnit, targetTile);
            ApplyUnitTransform(targetUnit, sourceTile);
            FusionKidnapUnitDrag sourceDrag = sourceUnit.GetComponent<FusionKidnapUnitDrag>();
            FusionKidnapUnitDrag targetDrag = targetUnit.GetComponent<FusionKidnapUnitDrag>();
            if (sourceDrag != null) sourceDrag.UpdateSlotIndex(targetSlotIndex);
            if (targetDrag != null) targetDrag.UpdateSlotIndex(sourceSlotIndex);
            SyncUnitRuntimeState(
                sourceUnit.gameObject,
                playerSlot,
                targetSlotIndex,
                _authority.GetBoardAlienId(playerSlot, targetSlotIndex));
            RegisterUnit(sourceUnit.gameObject,playerSlot,targetSlotIndex);
            RegisterUnit(targetUnit.gameObject,playerSlot,sourceSlotIndex);
            if (sourceUnit.TryGetComponent<BattleUnitArtView>(out var first)) first.SettleOnTile(false);
            if (targetUnit.TryGetComponent<BattleUnitArtView>(out var second)) second.SettleOnTile(false);
            Interaction?.Acknowledge(sourceUnit.gameObject,playerSlot,sourceSlotIndex,targetSlotIndex);
            SyncUnitRuntimeState(
                targetUnit.gameObject,
                playerSlot,
                sourceSlotIndex,
                _authority.GetBoardAlienId(playerSlot, sourceSlotIndex));
            Debug.Log($"[FusionKidnapBoardView] swap slot={playerSlot} source={sourceSlotIndex} target={targetSlotIndex}.");
        }

        private static void ApplyUnitTransform(Transform unit, Transform tile)
        {
            unit.SetParent(tile, false);
            Vector3 tileScale = tile.lossyScale;
            unit.localPosition = new Vector3(0f, SafeDivide(0.8f, tileScale.y), 0f);
            unit.localScale = new Vector3(
                SafeDivide(0.55f, tileScale.x),
                SafeDivide(0.55f, tileScale.y),
                SafeDivide(0.55f, tileScale.z));
        }

        private static void ApplyPlayerTint(Renderer renderer, int playerSlot)
        {
            new BattleRendererTint(renderer).Apply(playerSlot == 1 ? Color.cyan : Color.magenta);
        }

        private static void ApplyGradeVisual(Transform unit, byte grade, long alienId)
        {
            if (unit == null) return;
            Renderer renderer = unit.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                Color color = ColorForAlien(alienId);
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_Color", color);
                properties.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(properties);
            }
            TextMesh label = FindUnitLabel(unit, "GradeLabel")
                ?? CreateUnitLabel(unit, "GradeLabel", new Vector3(0f, 0f, -0.58f), 48, 0.18f);
            label.gameObject.SetActive(true);
            label.text = grade switch { 1 => "E", 2 => "U", 3 => "L", 4 => "M", _ => "N" };
            BattleHudPresentation.SuppressWorldMarker(label.GetComponent<Renderer>());
        }

        private static TextMesh FindUnitLabel(Transform unit, string labelName)
        {
            Transform labelTransform = unit == null ? null : unit.Find(labelName);
            return labelTransform == null ? null : labelTransform.GetComponent<TextMesh>();
        }

        private static TextMesh CreateUnitLabel(
            Transform unit,
            string labelName,
            Vector3 localPosition,
            int fontSize,
            float localScale)
        {
            GameObject labelObject = new GameObject(labelName);
            labelObject.transform.SetParent(unit, false);
            labelObject.transform.localPosition = localPosition;
            labelObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            labelObject.transform.localScale = Vector3.one * localScale;
            TextMesh label = labelObject.AddComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.characterSize = 1f;
            label.fontSize = fontSize;
            label.color = Color.white;
            return label;
        }

        private static Color ColorForAlien(long alienId)
        {
            long normalizedAlienId = alienId > 0L ? alienId : 1L;
            int speciesIndex = (int)((normalizedAlienId - 1L) % 7L);
            return speciesIndex switch
            {
                0 => new Color(0.90f, 0.15f, 0.15f), // red
                1 => new Color(1.00f, 0.45f, 0.05f), // orange
                2 => new Color(0.95f, 0.82f, 0.08f), // yellow
                3 => new Color(0.15f, 0.75f, 0.25f), // green
                4 => new Color(0.12f, 0.45f, 0.95f), // blue
                5 => new Color(0.25f, 0.18f, 0.65f), // indigo
                _ => new Color(0.62f, 0.20f, 0.82f)  // purple
            };
        }

        private Transform ResolveTile(Transform grid, int slotIndex)
        {
            if (grid == null || slotIndex < 0 || slotIndex >= 24) return null;
            int row = slotIndex / 6;
            int column = slotIndex % 6;
            bool isMirroredField = Mathf.Abs(Mathf.DeltaAngle(grid.localEulerAngles.y, 180f)) < 45f;
            int cache=grid==_player1Grid?0:grid==_player2Grid?1:-1;
            if(cache>=0)
            {
                if(_mirroredTiles[cache]!=isMirroredField){for(int i=0;i<24;i++)_tileViews[cache,i]=null;_mirroredTiles[cache]=isMirroredField;}
                if(_tileViews[cache,slotIndex]!=null)return _tileViews[cache,slotIndex];
            }
            int authoredColumn = isMirroredField ? 5 - column : column;
            int authoredRow = 3 - row;
            Transform tile=grid.Find($"Tile_{authoredColumn}_{authoredRow}");
            if(cache>=0)_tileViews[cache,slotIndex]=tile;
            return tile;
        }

        public Transform TileAt(int playerSlot,int slotIndex)=>ResolveTile(GetGrid(playerSlot),slotIndex);

        private static float SafeDivide(float value, float divisor)
        {
            return Mathf.Abs(divisor) > 0.0001f ? value / divisor : value;
        }

        private static float EntryRetryDelay(long status, int retries)
        {
            if (retries >= 2 || !(status == 0 || status == 408 || status == 429 || status >= 500)) return 0f;
            return retries == 0 ? 5f : 10f;
        }

        private void EnsureAttackCatalog(int playerSlot, string playerId)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (UsesBalanceShowroomStats) return;
#endif
            if (!_authority.IsAuthoritative) return;
            BattleSessionContext session = _authority.Executor?.RuntimeSession;
            bool matches = _authority.MatchesEntryPlayer(session, playerSlot, playerId);
            if (matches && _entryRequests.TryGetValue(playerSlot, out var current)
                && current.Session == session && current.PlayerId == playerId)
            {
                if (Time.unscaledTime < current.RetryAt) return;
                current.RetryAt = float.PositiveInfinity;
                StartCoroutine(LoadAttackCatalog(playerSlot, current));
                return;
            }
            _entryRequests.Remove(playerSlot);
            if (_attackCatalogs.Remove(playerSlot))
                ApplyCatalogToExistingUnits(playerSlot);
            if (!matches) return;
            var entry = new EntryRequest { Session = session, PlayerId = playerId };
            _entryRequests[playerSlot] = entry;
            StartCoroutine(LoadAttackCatalog(playerSlot, entry));
        }

        private IEnumerator LoadAttackCatalog(int playerSlot, EntryRequest pending)
        {
            string playerId = pending.PlayerId;
            string query = "?playerId=" + UnityWebRequest.EscapeURL(playerId);
            string body = null;
            long status = 0;
            var alpha = _authority.Alpha;
            if (alpha != null)
            {
                // Host's own authenticated match ticket, never the remote player's token.
                yield return alpha.Ticket.Send("/snapshots" + query, null, result =>
                {
                    status = result.Status;
                    if (result.Success) body = result.Body;
                });
            }
            else
            {
                string url = RuntimeEnvironmentConfig.ApiBaseUrl + "/battle/entry/attack-snapshots" + query;
                using UnityWebRequest request = UnityWebRequest.Get(url);
                request.timeout = 10;
                yield return request.SendWebRequest();
                status = request.result == UnityWebRequest.Result.ConnectionError
                    || request.result == UnityWebRequest.Result.DataProcessingError ? 0 : request.responseCode;
                if (request.result == UnityWebRequest.Result.Success) body = request.downloadHandler.text;
            }

            if (!_entryRequests.TryGetValue(playerSlot, out var current) || current != pending) yield break;
            if (_authority == null || !_authority.MatchesEntryPlayer(pending.Session, playerSlot, playerId))
            {
                _entryRequests.Remove(playerSlot);
                yield break;
            }
            if (body == null)
            {
                pending.ScheduleRetry(status);
                Debug.LogWarning($"[FusionKidnapBoardView] Attack snapshot load failed for player {playerSlot}: {status}");
                yield break;
            }

            BattleAttackSnapshotCatalogJson response;
            try
            {
                response = JsonUtility.FromJson<BattleAttackSnapshotCatalogJson>(body);
            }
            catch (Exception exception)
            {
                pending.ScheduleRetry(0);
                Debug.LogError($"[FusionKidnapBoardView] Attack snapshot JSON is invalid: {exception.Message}");
                yield break;
            }

            BattleWaveExecutor executor = _authority.Executor;
            if (response == null)
            {
                pending.ScheduleRetry(0);
                yield break;
            }
            if (!IsCompatibleCatalog(response, executor)
                || !string.Equals(response.playerId, playerId, StringComparison.Ordinal))
            {
                Debug.LogError($"[FusionKidnapBoardView] Attack snapshot balance mismatch for player {playerSlot}.");
                yield break;
            }

            var catalog = new Dictionary<long, BattleAlienAttackSnapshotJson>();
            foreach (BattleAlienAttackSnapshotJson entry in response.aliens ?? Array.Empty<BattleAlienAttackSnapshotJson>())
            {
                if (entry != null && entry.alienId > 0
                    && IsFinitePositive(entry.damage)
                    && IsFinitePositive(entry.attackRate)
                    && IsFinitePositive(entry.range))
                    catalog[entry.alienId] = entry;
            }
            if (catalog.Count == 0)
            {
                pending.ScheduleRetry(0);
                Debug.LogError($"[FusionKidnapBoardView] Attack snapshot catalog is empty for player {playerSlot}.");
                yield break;
            }

            if (response.unlockedMythicIds == null || !Array.TrueForAll(response.unlockedMythicIds, catalog.ContainsKey)
                || !_authority.BindMythicUnlocks(pending.Session, playerSlot, playerId, response.unlockedMythicIds, catalog.Keys))
            {
                pending.ScheduleRetry(0);
                Debug.LogWarning($"[FusionKidnapBoardView] Missing Mythic ownership or attack snapshots for player {playerSlot}.");
                yield break;
            }
            _attackCatalogs[playerSlot] = catalog;
            ApplyCatalogToExistingUnits(playerSlot);
            Debug.Log($"[FusionKidnapBoardView] Applied {catalog.Count} server-calculated attack snapshots for player {playerSlot}.");
        }

        internal static bool IsCompatibleCatalog(BattleAttackSnapshotCatalogJson response, BattleWaveExecutor executor)
        {
            return executor != null && IsCompatibleCatalog(
                response,
                executor.CanonicalBalanceVersion,
                executor.CanonicalContentHash);
        }

        public static bool IsCompatibleCatalog(
            BattleAttackSnapshotCatalogJson response,
            string canonicalBalanceVersion,
            string canonicalContentHash)
        {
            return response != null
                && string.Equals(response.balanceVersion, canonicalBalanceVersion, StringComparison.Ordinal)
                && string.Equals(response.contentHash, canonicalContentHash, StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyCatalogToExistingUnits(int playerSlot)
        {
            Transform grid = GetGrid(playerSlot);
            if (grid == null)
                return;
            for (int slot = 0; slot < 24; slot++)
            {
                // The unit can be temporarily parented to the grid during a drag.
                Transform unit = UnitAt(playerSlot, slot);
                UnitData data = unit == null ? null : unit.GetComponent<UnitData>();
                if (data != null && data.specId > 0)
                    ApplyAttackSnapshot(unit.gameObject, playerSlot, data.specId);
            }
        }

        private void ApplyResonanceUpgrade(int playerSlot, CanonicalResonanceTrack track, int level, int remainingGold)
        {
            ApplyCatalogToExistingUnits(playerSlot);
        }

        private void BindDailyWaveEvents()
        {
            BattleWaveExecutor executor = _authority == null ? null : _authority.Executor;
            if (ReferenceEquals(_dailyWaveExecutor, executor))
                return;
            UnbindDailyWaveEvents();
            _dailyWaveExecutor = executor;
            if (_dailyWaveExecutor == null)
                return;
            _dailyWaveExecutor.OnRoundChanged += RefreshDailyWaveAttackSnapshots;
            _dailyWaveExecutor.OnRegularWaveCompleted += RefreshDailyWaveAttackSnapshots;
            _dailyWaveExecutor.OnMatchStateChanged += RefreshDailyTerminalAttackSnapshots;
        }

        private void UnbindDailyWaveEvents()
        {
            if (_dailyWaveExecutor == null)
                return;
            _dailyWaveExecutor.OnRoundChanged -= RefreshDailyWaveAttackSnapshots;
            _dailyWaveExecutor.OnRegularWaveCompleted -= RefreshDailyWaveAttackSnapshots;
            _dailyWaveExecutor.OnMatchStateChanged -= RefreshDailyTerminalAttackSnapshots;
            _dailyWaveExecutor = null;
        }

        private void RefreshDailyWaveAttackSnapshots(int _)
        {
            if (_dailyWaveExecutor != null)
                ApplyCatalogToExistingUnits(1);
        }

        private void RefreshDailyTerminalAttackSnapshots(MatchState _)
        {
            if (_dailyWaveExecutor != null)
                ApplyCatalogToExistingUnits(1);
        }

        private bool ApplyAttackSnapshot(GameObject unit, int playerSlot, long alienId)
        {
            if (unit == null) return false;
            UnitData data = unit.GetComponent<UnitData>();
            UnitAttack attack = unit.GetComponent<UnitAttack>();
            if (data == null || attack == null || !TryDecodeUnitServerId(data.serverId, out int owner, out int slot)
                || owner != playerSlot || data.specId != alienId)
                return false;
            BattleAlienAttackSnapshotJson entry = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (UsesBalanceShowroomStats)
                entry = BalanceShowroomStats?.Invoke(playerSlot, slot, alienId);
            else
#endif
            if (_attackCatalogs.TryGetValue(playerSlot, out Dictionary<long, BattleAlienAttackSnapshotJson> catalog))
                catalog.TryGetValue(alienId, out entry);
            if (entry == null)
            {
                if (_authority != null && _authority.IsSpawnedForAccess && _authority.IsAuthoritative)
                {
                    attack.enabled = false;
                    _authority.SetBoardDisplayStats(playerSlot, slot, alienId, default);
                }
                return false;
            }
            attack.enabled = true;

            AlienAttackSnapshot snapshot = AlienAttackSnapshot.FromCalculatedStats(
                data.serverId,
                entry.damage,
                entry.attackRate,
                entry.range,
                data.activeMutationType);
            byte grade = _authority.GetBoardGrade(playerSlot, slot);
            if (_authority?.Executor != null)
                _authority.Executor.TryApplyCanonicalResonance(
                    grade,
                    _authority.GetResonanceLevel(playerSlot, CanonicalResonanceTrack.NORMAL),
                    _authority.GetResonanceLevel(playerSlot, CanonicalResonanceTrack.MYTHIC),
                    snapshot,
                    out snapshot);
            if (!string.IsNullOrWhiteSpace(data.activeMutationType)
                && _authority?.Executor != null
                && _authority.Executor.TryGetCanonicalMutationSpec(data.activeMutationType, out var mutationSpec))
                snapshot = MutationAttackSnapshotCalculator.Apply(snapshot, mutationSpec);
            BattleWaveExecutor executor = _authority?.Executor;
            if (executor != null
                && executor.TryApplyActiveDailyBattleStatus(snapshot, out AlienAttackSnapshot dailySnapshot))
                snapshot = dailySnapshot;
            attack.ApplyAttackSnapshot(snapshot);
            if (_authority.IsAuthoritative)
            {
                // Publish the final battle values, never a locally reconstructed estimate.
                var stats = IsFinitePositive(snapshot.Damage) && IsFinitePositive(snapshot.AttackRate)
                    && IsFinitePositive(snapshot.Range)
                    ? new Vector3(snapshot.Damage, snapshot.AttackRate, snapshot.Range) : default;
                _authority.SetBoardDisplayStats(playerSlot, slot, alienId, stats);
            }
            return true;
        }

        private static bool IsFinitePositive(float value)
            => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        [Serializable]
        public sealed class BattleAttackSnapshotCatalogJson
        {
            public string playerId;
            public string balanceVersion;
            public string contentHash;
            public BattleAlienAttackSnapshotJson[] aliens;
            public long[] unlockedMythicIds;
        }

        [Serializable]
        public sealed class BattleAlienAttackSnapshotJson
        {
            public long alienId;
            public int level;
            public float damage;
            public float attackRate;
            public float range;
        }
    }
}
