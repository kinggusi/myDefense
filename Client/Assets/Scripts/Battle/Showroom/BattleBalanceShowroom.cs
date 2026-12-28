#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace MyDefense.Battle.Showroom
{
    /// <summary>Local-only harness around the real Battle authority, board, attack and wave components.</summary>
    // Align showroom pictures after BattleMonsterArtView (1500), before MonsterHealthView (1700).
    [DefaultExecutionOrder(1600)]
    public sealed partial class BattleBalanceShowroom : MonoBehaviour
    {
        public const string ScenePath = "Assets/Scenes/Tests/Battle/BattleBalanceShowroom.unity";
        public const string Limitations = "로컬 검증 (P2 수동 조작 없음) · 신화 후보는 공통, 변이는 개인 해금 기준 · 자유 실험만 시작 Gold 조절 · 네트워크/보상 검증 아님 · 측정 정지는 전투를 멈추지 않으며 TTK는 활성 측정 시간 기준 · 권장 1000×700 이상";
        [SerializeField] private GameObject _sessionTemplate;
        [SerializeField] private GameObject _monsterPrefab;
        [SerializeField] private GameObject _alienPrefab;
        [SerializeField] private Font _font;
        private NetworkRunner _runner;
        private GameObject _session;
        private BattleWaveStateAuthority _authority;
        private BattleWaveExecutor _executor;
        private FusionKidnapBoardView _board;
        private PlanetContentApplicator _planet;
        private BattleProjectileSpawner _projectiles;
        private BattleBalanceShowroomSettings _settings = new();
        private BattleBalanceShowroomSettings _appliedSettings;
        private CanonicalBalanceBundle _canonical;
        private readonly Dictionary<(int port, int level), BalanceLabPreview> _levelCatalogs = new();
        private readonly Dictionary<long, BalanceLabAlien> _localLevelOne = new();
        private BalanceLabPreview _sessionLevel;
        private readonly Dictionary<long, ShowroomUnitTuning> _tuning = new();
        private readonly Dictionary<MonsterStat, ulong> _observed = new();
        private readonly Dictionary<ulong, BattleUnitArtShot> _paintedShots = new();
        private readonly HashSet<NetworkObject> _freeTargets = new();
        private readonly HashSet<BattleMonsterNetworkState> _pendingArt = new();
        private readonly List<Renderer> _unitPictures = new(), _monsterPictures = new();
        private readonly List<(Renderer picture, Transform unit)> _boardPictures = new();
        private readonly List<UnityEngine.UI.Text> _hintLabels = new();
        private bool _refreshBadges;
        private readonly List<MonsterStat> _expiredObservers = new();
        private BattleMonsterArtCatalog _monsterArt;
        private BattleUnitArtCatalog _unitArt;
        private BattleBalanceShowroomMetrics _metrics;
        private ShowroomMetricsExport _baseline;
        private AlienRows _aliens;
        private MonsterRows _monsters;
        private long _generation;
        private ulong _nextTarget;
        private float _measureStart, _frozenElapsed, _bossDeadline;
        private bool _busy, _fetching, _measuring, _finished, _quitting;
        private string _status = "실제 Battle 맵을 준비합니다.";
        private string _warning;
        private int _selectedPlayer = 1, _selectedSlot = -1;
        private LineRenderer _rangeLine;
        private Material _rangeMaterial;
        private Coroutine _spawnRoutine;
        private UnityWebRequest _request;
        private int _nextObservedFrame;
        // Session-only development choices: never serialized into saved settings or board presets.
        private int _startingWave = 1, _startedWave;
        private bool _compactWaves;
        private string _startedWavePlan = "NONE";
        private string _wavePreviewMap;
        private int _wavePreviewNumber;
        private bool _wavePreviewCompact, _wavePreviewAvailable;
        private ShowroomWavePreview _originalWavePreview, _compactWavePreview;
        public bool Ready => !_busy && _authority != null && _authority.IsBalanceShowroomSession;
        public bool Free => Ready && !_appliedSettings.realRules;
        public bool CanonicalWavesStarted => Ready && _executor.BalanceShowroomWavesStarted;
        public BattleBalanceShowroomSettings Settings => _settings;
        public string Status => _status;
        public BattleWaveStateAuthority Authority => _authority;
        public FusionKidnapBoardView Board => _board;
        public BattleBalanceShowroomMetrics Metrics => _metrics;
        public int AliveCount => _observed.Keys.Count(IsAlive);
        private static bool IsAlive(MonsterStat stat) => stat != null && !stat.IsDead && stat.CurrentHp > 0;
        public float Elapsed => _measuring ? Mathf.Max(0, Time.time - _measureStart) : _frozenElapsed;
        public static long Key(int player, int slot) => ((long)player << 32) | (uint)(slot + 1);
        private bool CommandsAllowed => Ready && !_finished && _authority.MatchState == MatchState.RUNNING;
        private bool Editable => Free && CommandsAllowed;
        private bool CanConfigureWaves => Free && CommandsAllowed && !CanonicalWavesStarted;
        public bool SessionChangesPending => Ready && (_appliedSettings.realRules != _settings.realRules
            || _appliedSettings.mapId != _settings.mapId || _appliedSettings.EffectiveStartingGold != _settings.EffectiveStartingGold
            || _settings.useGrowthProfiles != _appliedSettings.useGrowthProfiles
            || (_settings.useGrowthProfiles ? GrowthChanged() :
                _appliedSettings.accountLevel != _settings.accountLevel || !ReferenceEquals(_sessionLevel, Catalog(_settings.accountLevel))));
        private string Folder => Path.Combine(Application.persistentDataPath, "BalanceShowroom");

        private async void Start()
        {
            try
            {
                var source = new StreamingAssetsCanonicalBalanceFileSource();
                var loaded = CanonicalBalanceLoader.Load(source, new ExistingMonsterPrefabRuntimeMapping());
                if (!loaded.IsValid) throw new InvalidOperationException(string.Join("\n", loaded.Errors));
                _canonical = loaded.Bundle;
                _profiles = UnitPresentationRegistry.Load();
                _unitArt = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                _monsterArt = Resources.Load<BattleMonsterArtCatalog>(BattleMonsterArtCatalog.ResourcePath);
                if (_monsterArt == null || !_monsterArt.Available)
                    Debug.LogWarning("몬스터 외형 카탈로그가 없어 기본 모델로 표시합니다.");
                if (!source.TryReadAllBytes("alien-spec.json", out byte[] aliens)
                    || !source.TryReadAllBytes("alien-level-stat.json", out byte[] levels)
                    || !source.TryReadAllBytes(CanonicalBalanceContract.MonsterFileName, out byte[] monsters))
                    throw new InvalidOperationException("Canonical 유닛/적 데이터가 없습니다.");
                _aliens = JsonUtility.FromJson<AlienRows>("{\"items\":" + Encoding.UTF8.GetString(aliens) + "}");
                // Only identity multipliers allow direct use of the canonical base stats.
                // Higher levels and the real-rules session always use AlienStatCalculator on the server.
                var levelRows = JsonUtility.FromJson<LevelRows>("{\"items\":" + Encoding.UTF8.GetString(levels) + "}").items;
                _growthMaxLevel = levelRows.Max(row => row.level);
                _growthMythicIds = _aliens.items.Where(row => row.grade == "MYTHIC").Select(row => row.alienId).OrderBy(id => id).ToArray();
                var first = levelRows.Single(row => row.level == 1);
                if (first.atkMultiplier != 1f || first.atkSpeedMultiplier != 1f || first.rangeMultiplier != 1f)
                    throw new InvalidOperationException("Lv.1 기본 배율을 확인하세요.");
                foreach (var row in _aliens.items)
                {
                    if (row.alienId < 1 || !ValidStats(row.baseAttack, row.attackSpeed, row.attackRange))
                        throw new InvalidOperationException("공식 유닛 기본 수치를 확인하세요.");
                    _localLevelOne.Add(row.alienId, new BalanceLabAlien { alienId = row.alienId, name = row.name, grade = row.grade,
                        level = 1, damage = row.baseAttack, attackRate = row.attackSpeed, range = row.attackRange });
                }
                _monsters = JsonUtility.FromJson<MonsterRows>(Encoding.UTF8.GetString(monsters));
                _settings.monsterId = _monsters.monsters[0].monsterId;
                await RebuildSession();
            }
            catch (Exception e) { _status = "준비 실패: " + e.Message; Debug.LogWarning(_status); }
        }

        public Task RebuildSession() => BuildSession(null);
        private async Task<bool> BuildSession(ShowroomBoardPreset preset)
        {
            if (_busy || _fetching || _quitting || _canonical == null || !InputsValid()) return false;
            var startSettings = (preset?.settings ?? _settings).Copy();
            startSettings.serverPort = _settings.serverPort; // A preset never chooses a network endpoint.
            if (!startSettings.Validate(out string error)) { _status = error; return false; }
            if (!TryGrowthCatalogs(startSettings, out var growth, out error)) { _status = error; return false; }
            var level = growth != null || preset != null && !preset.serverDefaults ? null : Catalog(startSettings.accountLevel);
            if (growth == null && (startSettings.realRules || preset?.serverDefaults == true) && level == null)
            { _status = "해당 레벨의 서버 실제 능력치를 먼저 조회해야 합니다."; return false; }
            CancelBoardPreset();
            _busy = true; _status = "새 로컬 전투 준비 중…";
            try
            {
                await StopSession();
                if (_quitting || !this) return false;
                ResetWaveConfiguration();
                _appliedSettings = startSettings; _tuning.Clear(); _generation = 0;
                _appliedSettings.startingGold = startSettings.EffectiveStartingGold;
                // A later lookup must not silently change existing or future units mid-experiment.
                _sessionLevel = level;
                _sessionGrowth = growth;
                if (_sessionLevel == null && growth == null) _appliedSettings.accountLevel = 1;
                _selectedSlot = -1; _nextTarget = 1000000000;
                string id = "BALANCE-SHOWROOM-" + (_appliedSettings.realRules ? "RULES-" : "FREE-") + Guid.NewGuid().ToString("N");
                var go = new GameObject("Balance Showroom Local Runner");
                _runner = go.AddComponent<NetworkRunner>(); _runner.ProvideInput = false;
                var args = new StartGameArgs { GameMode = GameMode.Single,
                    Address = NetAddress.LocalhostIPv4(0), PlayerCount = 1, SessionName = id,
                    SceneManager = go.AddComponent<NetworkSceneManagerDefault>(), ObjectProvider = go.AddComponent<BattleShowroomObjectProvider>() };
#if UNITY_EDITOR
                if (GrowthTrialActive && startSettings.useGrowthProfiles)
                {
                    // Only the isolated Single runner follows the editor experiment's gameplay clock.
                    var source = NetworkProjectConfig.Global;
                    args.Config = NetworkProjectConfig.Deserialize(NetworkProjectConfig.Serialize(source));
                    // Fusion excludes the registered prefab table from serialized settings.
                    args.Config.PrefabTable = source.PrefabTable;
                    args.Config.Simulation.SimulationUpdateTimeMode = SimulationConfig.SimulationTimeMode.DeltaTime;
                }
#endif
                var start = await _runner.StartGame(args);
                if (!start.Ok) throw new InvalidOperationException(start.ErrorMessage);
                if (_quitting || !this) return false;
                _session = Instantiate(_sessionTemplate); _session.name = "Balance Showroom Authority"; _session.SetActive(true);
                _authority = _session.GetComponent<BattleWaveStateAuthority>(); _executor = _session.GetComponent<BattleWaveExecutor>();
                _projectiles = _session.GetComponent<BattleProjectileSpawner>();
                var network = _session.GetComponent<NetworkObject>(); new NetworkObjectBaker().Bake(_session);
                network.NetworkTypeId = NetworkObjectTypeId.FromCustom(BattleShowroomCombat.SessionTypeId);
                _runner.Attach(network, _runner.LocalPlayer, allocate: true);
                if (!_session.GetComponent<BattleRunnerLifecycle>().PlayerRoster.TryAdd(_runner.LocalPlayer, "balance-lab-p1", out _))
                    throw new InvalidOperationException("로컬 참가자 설정 실패");
                if (!_executor.TryGetCanonicalSessionMetadata(out string version, out string hash, out string battleVersion, out string battleHash))
                    throw new InvalidOperationException("전투 데이터 확인 실패");
                if (!_authority.InitializeSession(new BattleSessionContext(id, version, hash, battleVersion, battleHash, 0, _appliedSettings.mapId),
                    new BattlePlayerIdentityMap("balance-lab-p1", "balance-lab-p2"))) throw new InvalidOperationException("세션 초기화 실패");
                if (!_authority.EnableShowroomMythicPool(_appliedSettings)) throw new InvalidOperationException("쇼룸 신화 후보 준비 실패");
                if (!_appliedSettings.realRules && !_authority.InitializeInGameGold(_appliedSettings.startingGold, _appliedSettings.startingGold))
                    throw new InvalidOperationException("실험 시작 Gold 설정 실패");
                // Subscribe before BoardView so per-instance overrides follow moves before snapshots refresh.
                _authority.BoardChanged += BoardChanged; _authority.BoardSwapped += BoardSwapped;
                _authority.KidnapApplied += UnitCreated;
                _board = _session.AddComponent<FusionKidnapBoardView>(); _board.BalanceShowroomStats = ResolveStats;
                _board.UnitViewChanged += RefreshViews;
                _board.ConfigureBalanceShowroomPrefab(_alienPrefab);
                _session.AddComponent<BattleFieldPerspective>();
                _planet = _session.AddComponent<PlanetContentApplicator>();
                if (!_executor.TryGetCanonicalPlanetBattles(out var planets) || !_planet.TryApply(_appliedSettings.mapId, planets, out error))
                    throw new InvalidOperationException(error ?? "행성 환경 확인 실패");
                // Development art picker is not part of this control surface. Existing registered Battle art remains intact.
                var artPicker = _session.GetComponent<BattleDevelopmentArtOverride>(); if (artPicker != null) artPicker.enabled = false;
                _projectiles.DevelopmentProjectileSpawned += Shot;
                BattleMonsterNetworkState.PresentationReady += MonsterReady;
                BattleMonsterNetworkState.PresentationRemoved += MonsterRemoved;
                BattleProjectileSpawner.PresentationPrimaryHit += Impact;
                _executor.OnMatchStateChanged += OnMatchStateChanged;
                _finished = false;
                if (preset != null)
                {
                    RestoreSlots(preset);
                    _settings = startSettings.Copy(); _inputs.Clear(); _inputErrors.Clear();
                }
                BeginMeasurement();
                _status = _appliedSettings.realRules
                    ? "준비 완료 · Gold로 유닛을 납치하고 실제 연속 Wave를 시작하세요."
                    : _sessionGrowth == null && _sessionLevel == null && _settings.accountLevel != 1
                    ? "요청 레벨 미조회 · 자유 실험은 로컬 공식 Lv.1로 시작합니다."
                    : "준비 완료 · 타일을 선택해 배치하고 내 보드에서 드래그로 이동·합성하세요.";
                _warning = _appliedSettings.realRules ? $"로컬 P1 · 신화는 전체 후보 풀 · 실전 시작 {_appliedSettings.startingGold:N0} G · 네트워크/보상 검증 제외 · TTK는 측정 시간 기준"
                    : "자유 실험 · 임시 수치/직접 소환 · 클리어 가능 조건의 증거가 아닙니다.";
                if (preset != null) _status = $"보드 {preset.slots.Length}칸 복원 완료 · 새 자유 실험";
                return true;
            }
            catch (Exception e) { _status = "세션 준비 실패: " + e.Message; Debug.LogWarning(_status); await StopSession(); return false; }
            finally { _busy = false; }
        }
#if UNITY_EDITOR
        internal sealed class UnitDraft
        {
            public long Id;
            public float Damage, Rate, Range;
            public BattleUnitSkillCast Basic, Active;
            public string RecipeKey;
            internal ShowroomSkillFx Fx;
            public string Label => $"초안 #{Id} · {Basic.Skill.SkillId} / {RecipeKey ?? Active?.Skill.SkillId ?? "없음"}";
        }

        private UnitDraft Draft => _authority != null ? _authority.CombatDraft : null;

        private ShowroomSkillFx _skillFx;
        public (int impacts, int arcs, int poisoned, int frozen, int lines) SkillFxCounts =>
            _skillFx == null ? default : (_skillFx.ImpactCount, _skillFx.ChainCount,
                _skillFx.PoisonCount, _skillFx.FrozenCount, _skillFx.ActiveLineCount);
        public bool SkillFxVisible
        {
            get => Draft?.Fx != null;
            set
            {
                if (Draft is not { } draft || draft.Active?.Recipe == null || value == SkillFxVisible) return;
                if (value && Free && !_finished)
                {
                    _skillFx ??= new ShowroomSkillFx(transform);
                    draft.Fx = _skillFx;
                }
                else
                {
                    draft.Fx = null;
                    _skillFx?.Clear();
                }
            }
        }

        private void RenderSkillFx()
        {
            if (Draft?.Fx is not { } fx) return;
            fx.BeginFrame();
            foreach (var stat in _observed.Keys)
            {
                if (!IsAlive(stat) || !stat.TryGetComponent<BattleMonsterNetworkState>(out var monster)
                    || monster.Object == null || !monster.Object.IsValid || monster.IsDead) continue;
                // The target owns one current DoT and slow, shared with DNA. Never
                // predict the remaining duration or restart it on a visual toggle.
                bool poison = monster.ShowroomPoisonActive;
                bool frozen = monster.CurrentMoveSpeedMultiplier < 1f;
                if (poison || frozen) fx.Status(monster.transform.position, poison, frozen);
            }
            fx.EndFrame();
        }

        public bool TryApplyUnitDraft(long id, float damage, float attackRate, float range,
            BattleUnitSkillCast basic, BattleUnitSkillCast active, out string error, ShowroomSkillRecipe recipe = null)
        {
            error = "자유 실험에서 새 세션을 준비한 뒤 유닛과 적을 배치하기 전에 적용하세요.";
            if (!Editable || !_authority.IsBalanceShowroomFreeSession || !BoardActionAllowed || GrowthTrialActive
                || SessionChangesPending || CanonicalWavesStarted || Draft != null || _generation != 0
                || _observed.Count != 0 || _freeTargets.Count != 0 || !InputsValid()) return false;
            for (int player = 1; player <= 2; ++player)
                for (int slot = 0; slot < 24; ++slot)
                    if (_authority.IsBoardOccupied(player, slot)) return false;

            var controls = _settings.Copy();
            controls.spawnId = id;
            controls.damage = damage; controls.attackRate = attackRate; controls.range = range;
            if (!controls.Validate(out error)) return false;
            // Resolve again from this session, not an EditorWindow's possibly stale catalog.
            BattleUnitSkillCast Resolve(BattleUnitSkillCast requested, int slot)
            {
                if (requested == null) return null;
                foreach (long species in _localLevelOne.Keys)
                    if (_executor.TryGetCanonicalUnitSkill(species, slot, out var cast)
                        && cast.Skill.SkillId == requested.Skill.SkillId) return cast;
                return null;
            }
            var draft = new UnitDraft { Id = id, Damage = damage, Rate = attackRate, Range = range,
                Basic = Resolve(basic, 0), Active = Resolve(active, 1) };
            if (!_localLevelOne.ContainsKey(id) || draft.Basic == null || (active != null && draft.Active == null))
            {
                error = "공식 ID와 현재 세션의 기본·특수 스킬 연결을 확인하세요.";
                return false;
            }
            if (recipe != null)
            {
                if (active != null) { error = "기존 특수기와 직접 제작 중 하나를 선택하세요."; return false; }
                if (!recipe.Validate(out error)) return false;
                draft.Active = BattleUnitSkillCast.CreateShowroomSpecial(draft.Basic.Projectile, recipe);
                draft.RecipeKey = "제작-" + Hash128.Compute(JsonUtility.ToJson(draft.Active.Recipe)).ToString().Substring(0, 8);
            }
            _authority.CombatDraft = draft;
            long previousId = _settings.spawnId;
            _settings.spawnId = id;
            ForgetInput("id");
            if (!SpawnUnit())
            {
                _authority.CombatDraft = null;
                _settings.spawnId = previousId;
                error = _status;
                return false;
            }
            if (recipe != null) SkillFxVisible = true;
            ResetMeasurement();
            _status = draft.Label + " · 같은 ID에 적용 중 · 새 세션 준비로 해제";
            return true;
        }

        public bool GrowthTrialActive { get; set; }
        public bool TrialFetching => _fetching;
        public bool TrialLevelReady => !_fetching && HasLevel(_settings.accountLevel);
        public bool TryFetchTrialLevel()
        {
            if (!Free || _fetching) return false;
            _inputs.Clear();
            _inputErrors.Clear();
            FetchLevel();
            return _fetching;
        }
        public void FinishGrowthTrial(BattleBalanceShowroomSettings previousControls)
        {
            _settings = previousControls;
            _inputs.Clear();
            _inputErrors.Clear();
            GrowthTrialActive = false;
            _status = "성장 비교 종료 · Console [Growth] 확인 · 입력값 복원됨 (새 세션부터 적용)";
        }
#else
        private const bool GrowthTrialActive = false;
#endif
        public void FetchLevel()
        {
            if (_fetching || _busy || !InputsValid()) return;
            if (!_settings.Validate(out string reason)) { _status = reason; return; }
            StartCoroutine(FetchLevelRoutine(_settings.accountLevel, _settings.serverPort));
        }
        private IEnumerator FetchLevelRoutine(int level, int port)
        {
            _fetching = true;
            _levelCatalogs.Remove((port, level)); // A failed refresh cannot reuse stale data.
            using (var request = UnityWebRequest.Get($"http://127.0.0.1:{port}/api/dev/balance-lab/aliens?level={level}"))
            {
                _request = request; request.timeout = 8; yield return request.SendWebRequest(); _request = null;
                if (request.result != UnityWebRequest.Result.Success) _status = "수치 조회 실패. local/dev 서버가 필요합니다: " + request.error;
                else
                {
                    try
                    {
                        var preview = JsonUtility.FromJson<BalanceLabPreview>(request.downloadHandler.text);
                        if (preview == null || preview.contentHash != _canonical.Manifest.ContentHash || preview.balanceVersion != _canonical.Manifest.BalanceVersion
                            || preview.aliens == null || !HasExactAlienIds(preview.aliens.Where(a => a != null).Select(a => a.alienId), _aliens.items.Select(a => a.alienId))
                            || preview.aliens.Any(a => a == null || a.level != level
                                || !_localLevelOne.TryGetValue(a.alienId, out var spec) || spec.grade != a.grade
                                || !ValidStats(a.damage, a.attackRate, a.range)))
                            throw new InvalidOperationException("실제 레벨 수치/Balance 버전이 일치하지 않습니다.");
                        _levelCatalogs[(port, level)] = preview; _status = $"포트 {port} · Lv.{level} 실제 수치 {preview.aliens.Length}종 조회 완료.";
                    }
                    catch (Exception e) { _status = e.Message; }
                }
            }
            _fetching = false;
        }
        private BalanceLabPreview Catalog(int level) =>
            _levelCatalogs.TryGetValue((_settings.serverPort, level), out var preview)
            && preview.contentHash == _canonical.Manifest.ContentHash && preview.balanceVersion == _canonical.Manifest.BalanceVersion ? preview : null;
        private bool HasLevel(int level) => Catalog(level) != null;
        private static bool ValidStats(float damage, float rate, float range) => BalanceLabSettings.Bound(damage, .001f, 1000000)
            && BalanceLabSettings.Bound(rate, .01f, 50) && BalanceLabSettings.Bound(range, .1f, 100);
        public static bool HasExactAlienIds(IEnumerable<long> received, IEnumerable<long> expected)
        {
            if (received == null || expected == null) return false;
            long[] ids = received.ToArray(); var canonical = new HashSet<long>(expected);
            return ids.Length == canonical.Count && ids.Distinct().Count() == ids.Length && canonical.SetEquals(ids);
        }
        private FusionKidnapBoardView.BattleAlienAttackSnapshotJson ResolveStats(int player, int slot, long alien)
        {
            if (!_localLevelOne.ContainsKey(alien) || _authority == null || _authority.GetBoardAlienId(player, slot) != alien) return null;
            var tune = GetTuning(player, slot, alien);
            if (_appliedSettings.realRules && tune.statsSource != ShowroomUnitTuning.Server) return null;
            return new FusionKidnapBoardView.BattleAlienAttackSnapshotJson { alienId = alien, level = tune.level, damage = tune.damage, attackRate = tune.rate, range = tune.range };
        }
        private string UnitLabel(int player, ShowroomUnitTuning tune)
        {
            var label = $"P{player} #{tune.generation} {NameFor(tune.alienId)}";
#if UNITY_EDITOR
            if (Draft is { } draft && draft.Id == tune.alienId) label += $" [{draft.Label}]";
#endif
            return label;
        }
        private void Retire(long key)
        {
            if (_tuning.Remove(key, out var old)) _metrics?.Retire(old.generation, Elapsed);
        }
        private ShowroomUnitTuning GetTuning(int player, int slot, long alien)
        {
            long key = Key(player, slot);
            if (!_tuning.TryGetValue(key, out var tune) || tune.alienId != alien)
            {
                Retire(key);
                tune = new ShowroomUnitTuning { alienId = alien, generation = ++_generation };
                var catalog = _sessionGrowth?.For(player, alien) ?? _sessionLevel;
                if (catalog != null) tune.Apply(catalog.aliens.First(a => a.alienId == alien), ShowroomUnitTuning.Server);
                else tune.Apply(_localLevelOne[alien], ShowroomUnitTuning.Local);
#if UNITY_EDITOR
                if (Draft is { } draft && draft.Id == alien)
                    tune.Override(draft.Damage, draft.Rate, draft.Range);
#endif
                _tuning[key] = tune;
                if (!_busy && !_finished && !_authority.IsBoardSlotLockedForMythicChoice(player, slot))
                    _metrics?.Deploy(player, tune, UnitLabel(player, tune), Elapsed);
            }
            return tune;
        }
        private void UnitCreated(int player, int slot, long alien)
        {
            Retire(Key(player, slot));
            if (!_localLevelOne.ContainsKey(alien)) return;
            GetTuning(player, slot, alien);
            if (_selectedPlayer == player && _selectedSlot == slot) Select(player, slot);
        }
        private void BoardChanged(int player, int from, int to, bool merged, long alien, byte grade)
        {
            long source = Key(player, from), target = Key(player, to);
            if (merged)
            {
                Retire(source);
                // Opening the Mythic chooser leaves an attack-suppressed material on the target.
                // Keep its identity for inspection but stop both clocks until the result exists.
                if (alien > 0) UnitCreated(player, to, alien);
                else if (_tuning.TryGetValue(target, out var held)) _metrics?.Retire(held.generation, Elapsed);
            }
            else { if (_tuning.TryGetValue(source, out var tune)) _tuning[target] = tune; else _tuning.Remove(target); _tuning.Remove(source); }
            if (_selectedPlayer == player && (_selectedSlot == from || _selectedSlot == to)) Select(player, to);
        }
        private void BoardSwapped(int player, int from, int to)
        {
            long a = Key(player, from), b = Key(player, to); _tuning.TryGetValue(a, out var first); _tuning.TryGetValue(b, out var second);
            _tuning.Remove(a); _tuning.Remove(b); if (first != null) _tuning[b] = first; if (second != null) _tuning[a] = second;
            if (_selectedPlayer == player) { if (_selectedSlot == from) _selectedSlot = to; else if (_selectedSlot == to) _selectedSlot = from; }
        }
        public bool SpawnUnit(bool injector = false)
        {
            if (!Free || !CommandsAllowed || !InputsValid()) return false;
            int player = _settings.spawnPlayer;
            int slot = _selectedPlayer == player && _selectedSlot >= 0 && !_authority.IsBoardOccupied(player, _selectedSlot) ? _selectedSlot
                : Enumerable.Range(0, 24).Where(i => !_authority.IsBoardOccupied(player, i)).DefaultIfEmpty(-1).First();
            if (slot < 0) { _status = "보드가 가득 찼습니다 (24/24)."; return false; }
            if (!_authority.TryBalanceShowroomSpawn(player, slot, _settings.spawnId, _settings.dna, injector)) { _status = "소환 거부: ID/DNA/보드 상태를 확인하세요."; return false; }
            Select(player, slot); _status = $"P{player} {slot + 1}번 칸에 1개 배치"; return true;
        }
        public void Select(int player, int slot)
        {
            if (player < 1 || player > 2 || slot < 0 || slot > 23) return;
            _selectedPlayer = player; _selectedSlot = slot;
            long alien = Ready ? _authority.GetBoardAlienId(player, slot) : 0;
            if (alien <= 0) return;
            var value = ResolveStats(player, slot, alien); if (value == null) return;
            _settings.damage = value.damage; _settings.attackRate = value.attackRate; _settings.range = value.range;
            foreach (string key in new[] { "damage", "rate", "range" }) ForgetInput(key);
        }
        public void ApplySelected(bool actual)
        {
            if (!InputsValid()) return;
            if (!Editable || _selectedSlot < 0 || !_settings.Validate(out string reason)) { _status = "자유 실험에서 유닛을 선택하고 수치를 확인하세요."; return; }
            long alien = _authority.GetBoardAlienId(_selectedPlayer, _selectedSlot);
            if (alien <= 0 || _authority.IsMythicChoiceActive(_selectedPlayer)) { _status = "합성 대기 중이 아닌 유닛을 선택하세요."; return; }
            var actualStats = actual ? Catalog(_settings.accountLevel)?.aliens.FirstOrDefault(a => a.alienId == alien) : null;
            if (actual && _sessionGrowth != null && _authority.IsBoardMutationSealed(_selectedPlayer, _selectedSlot))
            { _status = "미해금 신화는 Lv.1입니다. 성장 조건에서 해금하세요."; return; }
            if (actual && actualStats == null)
            { _status = "이 유닛/레벨의 실제 수치를 먼저 조회하세요. 임시 수치로 대체하지 않습니다."; return; }
            for (int slot = 0; slot < 24; slot++)
            {
                if (slot != _selectedSlot && !_settings.sameSpecies) continue;
                if (_authority.GetBoardAlienId(_selectedPlayer, slot) != alien) continue;
                var tune = GetTuning(_selectedPlayer, slot, alien);
                if (actual) tune.Apply(actualStats, ShowroomUnitTuning.Server);
                else tune.Override(_settings.damage, _settings.attackRate, _settings.range);
            }
            Select(_selectedPlayer, _selectedSlot);
            _board.RefreshBalanceShowroomStats(); ResetMeasurement(); _status = actual ? "실제 레벨 수치 적용 / 측정 새 구간" : "임시 수치 적용 / 측정 새 구간";
        }
        public void ApplyDna()
        {
            if (Editable && _selectedSlot >= 0 && _authority.TryBalanceShowroomDna(_selectedPlayer, _selectedSlot, _settings.dna))
            { _board.RefreshBalanceShowroomStats(); ResetMeasurement(); _status = "실험 DNA 즉시 적용. 실제 인젝터 동작은 드래그로 별도 확인하세요."; }
        }
        public bool RemoveSelected()
        {
            if (!Editable || _selectedSlot < 0 || !_authority.IsBoardOccupied(_selectedPlayer, _selectedSlot))
            { _status = "자유 실험에서 제거할 유닛이나 인젝터를 선택하세요."; return false; }
            if (!_authority.TryBalanceShowroomRemove(_selectedPlayer, _selectedSlot))
            { _status = "제거할 수 없습니다. 신화 후보 선택을 먼저 완료하세요."; return false; }
            Retire(Key(_selectedPlayer, _selectedSlot));
            _selectedSlot = -1; _status = "선택한 칸을 비웠습니다. 이전 기여도는 유지됩니다.";
            return true;
        }
        public void ClearBoard()
        {
            if (!Editable) return;
            // A pending choice locks that player's board. Check both before deleting either.
            if (_authority.IsMythicChoiceActive(1) || _authority.IsMythicChoiceActive(2))
            { _status = "신화 후보 선택을 먼저 완료하세요. 보드와 측정을 유지합니다."; return; }
            for (int p = 1; p <= 2; p++) for (int s = 0; s < 24; s++)
            {
                if (!_authority.IsBoardOccupied(p, s)) continue;
                if (!_authority.TryBalanceShowroomRemove(p, s))
                { _status = $"P{p} {s + 1}번 칸 제거 거부 · 측정 유지"; return; }
                Retire(Key(p, s));
            }
            _selectedSlot = -1; ResetMeasurement(); _status = "보드를 비웠습니다.";
        }
        private void ResetWaveConfiguration()
        {
            _startingWave = 1; _compactWaves = false;
            _startedWave = 0; _startedWavePlan = "NONE";
            _wavePreviewMap = null; _wavePreviewNumber = 0; _wavePreviewAvailable = false;
            ForgetInput("startingWave");
        }
        public bool ConfigureWaves(int firstWave, bool compact)
        {
            if (!CanConfigureWaves || firstWave < 1 || firstWave > 80) return false;
            if (_startingWave != firstWave) ForgetInput("startingWave");
            _startingWave = firstWave; _compactWaves = compact;
            RefreshWavePreview();
            return true;
        }
        private void RefreshWavePreview()
        {
            string mapId = _appliedSettings?.mapId;
            if (_wavePreviewMap == mapId && _wavePreviewNumber == _startingWave && _wavePreviewCompact == _compactWaves) return;
            _wavePreviewMap = mapId; _wavePreviewNumber = _startingWave; _wavePreviewCompact = _compactWaves;
            _wavePreviewAvailable = _canonical != null && !string.IsNullOrEmpty(mapId)
                && ShowroomWavePlan.TryPreview(_canonical, mapId, _startingWave, false, out _originalWavePreview)
                && ShowroomWavePlan.TryPreview(_canonical, mapId, _startingWave, true, out _compactWavePreview);
        }
        public void StartWaves()
        {
            if (!CommandsAllowed || CanonicalWavesStarted || !InputsValid()) return;
            int firstWave = Free ? _startingWave : 1;
            bool compact = Free && _compactWaves;
            if (Free) ClearEnemies();
            ResetMeasurement();
            if (!_executor.StartBalanceShowroomWaves(firstWave, compact)) { _status = "연속 Wave를 시작하지 못했습니다. 새 세션으로 다시 준비하세요."; return; }
            _startedWave = firstWave; _startedWavePlan = compact ? "SHORT_V1" : "CANONICAL";
            _status = Free ? $"{(compact ? "단축안" : "원본")} Wave {firstWave}부터 실행 · 선택 고정 · 재시작은 새 세션"
                : $"실제 연속 Wave 실행 중. 실전 시작 Gold {_appliedSettings.startingGold:N0} G.";
        }
        public void SpawnEnemies()
        {
            if (!Free || CanonicalWavesStarted || !CommandsAllowed || !InputsValid()) return;
            if (!_settings.Validate(out string error)) { _status = error; return; }
            if (_spawnRoutine != null) StopCoroutine(_spawnRoutine);
            _spawnRoutine = StartCoroutine(SpawnEnemiesRoutine(_settings.Copy()));
        }
        private IEnumerator SpawnEnemiesRoutine(BattleBalanceShowroomSettings settings)
        {
            var row = _monsters.monsters.FirstOrDefault(m => m.monsterId == settings.monsterId);
            if (row == null) { _status = "적 ID를 확인하세요."; yield break; }
            bool boss = BattleBalanceShowroomSettings.IsBossType(row.monsterType);
            if (boss) _bossDeadline = Time.time + settings.bossSeconds;
            for (int i = 0; i < settings.monsterCount && Free && CommandsAllowed; i++)
            {
                LaneType lane = boss ? LaneType.BossSharedLane : settings.spawnPlayer == 1 ? LaneType.Player1Lane : LaneType.Player2Lane;
                var path = PathManager.Instance?.GetPath(lane);
                if (path == null || path.Count < 2) { _status = "실제 이동 경로가 없습니다."; yield break; }
                Vector3 position = path[0].position;
                if (settings.stationary && _selectedSlot >= 0) position = _board.TileAt(_selectedPlayer, _selectedSlot).position + new Vector3(0, .4f, 1.6f);
                var obj = _runner.Spawn(_monsterPrefab, position, Quaternion.identity); if (obj == null) yield break;
                ulong id = ++_nextTarget;
                var identity = new BattleMonsterRuntimeIdentity(_executor.RuntimeSession, id, row.monsterId,
                    boss ? BattleMonsterLanePolicy.BOSS_SHARED : BattleMonsterLanePolicy.EACH_FIELD,
                    boss ? null : settings.spawnPlayer == 1 ? "balance-lab-p1" : "balance-lab-p2", 1, id, boss);
                obj.GetComponent<BattleMonsterRuntimeContext>().Initialize(identity); obj.GetComponent<BattleMonsterNetworkState>().InitializeRuntimeIdentity(identity);
                var movement = obj.GetComponent<BattleMonsterMovement>(); movement.Lane = lane; movement.Speed = settings.stationary ? 0 : settings.monsterSpeed;
                if (settings.stationary) { movement.enabled = false; obj.transform.position = position; }
                var stat = obj.GetComponent<MonsterStat>(); stat.InitializeHp(settings.monsterHp); stat.InitializeBattleContext(lane, false);
                _freeTargets.Add(obj);
                if (settings.spawnInterval > 0) yield return new WaitForSeconds(settings.spawnInterval); else yield return null;
            }
            _spawnRoutine = null;
        }
        public void ClearEnemies()
        {
            if (!Editable || CanonicalWavesStarted) return;
#if UNITY_EDITOR
            _skillFx?.Clear();
#endif
            if (_spawnRoutine != null) StopCoroutine(_spawnRoutine); _spawnRoutine = null;
            // Despawn can synchronously invoke PresentationRemoved.
            foreach (var obj in _freeTargets.ToArray()) if (obj != null && obj.IsValid)
            {
                MonsterRemoved(obj.GetComponent<BattleMonsterNetworkState>());
                _runner.Despawn(obj);
            }
            _freeTargets.Clear(); _bossDeadline = 0; ResetMeasurement(); _status = "적만 제거했습니다. 처치/보상으로 집계하지 않습니다.";
        }
        public void ResetMeasurement()
        {
            if (CommandsAllowed) BeginMeasurement();
        }
        private void BeginMeasurement()
        {
            if (_executor?.RuntimeSession == null) return;
            _metrics = new BattleBalanceShowroomMetrics(_executor.RuntimeSession.BattleSessionId, _metrics); _measureStart = Time.time; _frozenElapsed = 0; _measuring = true;
            foreach (var pair in _observed) if (IsAlive(pair.Key)) _metrics.RegisterTarget(pair.Value, 0);
            foreach (var pair in _tuning)
            {
                int player = (int)(pair.Key >> 32), slot = (int)((uint)pair.Key - 1);
                if (!_authority.IsBoardSlotLockedForMythicChoice(player, slot))
                    _metrics.Deploy(player, pair.Value, UnitLabel(player, pair.Value), 0);
            }
        }
        public void ToggleMeasurement()
        {
            if (!CommandsAllowed) return;
            if (_measuring) _frozenElapsed = Elapsed;
            else _measureStart = Time.time - _frozenElapsed;
            _measuring = !_measuring;
        }
        private void OnMatchStateChanged(MatchState state)
        {
            if (_finished || (state != MatchState.CLEARED && state != MatchState.FAILED)) return;
            _frozenElapsed = Elapsed;
            _measuring = false;
            foreach (var tune in _tuning.Values) _metrics?.Retire(tune.generation, _frozenElapsed);
            _finished = true;
#if UNITY_EDITOR
            SkillFxVisible = false;
#endif
            _status = state == MatchState.CLEARED ? "클리어 · 측정 종료" : "실패 · 측정 종료";
        }
        private bool IsCurrentMonster(BattleMonsterNetworkState state) =>
            state != null && state.Object != null && state.Object.IsValid && state.Runner == _runner &&
            state.IsInitialized && state.BattleSessionId.ToString() == _executor?.RuntimeSession?.BattleSessionId;
        private void MonsterReady(BattleMonsterNetworkState state)
        {
            if (_finished || !IsCurrentMonster(state)) return;
            var stat = state.GetComponent<MonsterStat>();
            if (stat == null || !_observed.TryAdd(stat, state.RuntimeMonsterId)) return;
            stat.DevelopmentDamageApplied += Damage;
            _metrics?.RegisterTarget(state.RuntimeMonsterId, Elapsed);
            _pendingArt.Add(state);
        }
        private void MonsterRemoved(BattleMonsterNetworkState state)
        {
            if (state == null) return;
            var stat = state.GetComponent<MonsterStat>();
            if (stat == null || !_observed.Remove(stat)) return;
            stat.DevelopmentDamageApplied -= Damage;
            _pendingArt.Remove(state);
            _freeTargets.Remove(state.GetComponent<NetworkObject>());
        }
        private void LateUpdate()
        {
            // Identity is published before the Wave executor sets scale and HP.
            foreach (var state in _pendingArt)
            {
                if (!IsCurrentMonster(state) || _monsterArt == null || !_monsterArt.Available) continue;
                var view = state.GetComponent<BattleMonsterArtView>() ?? state.gameObject.AddComponent<BattleMonsterArtView>();
                view.enabled = true;
                float scale = BattleMonsterNetworkState.ResolvePresentationScale(state.PresentationScale);
                if (!view.Configure(_monsterArt, state.MonsterId.ToString(), scale, state, _planet?.ActiveMapId,
                        state.IsBoss ? _executor.BossWarningRatio(state.SpawnWave) : 0f))
                    Debug.LogWarning("등록된 몬스터 외형이 없습니다: " + state.MonsterId);
                else _monsterPictures.Add(view.BodyRenderer);
            }
            _pendingArt.Clear();
            if (!Ready) return;
            if (_refreshBadges) RefreshGradeBadges();
            Camera camera = Camera.main;
            if (camera == null) return;
            FaceCamera(_unitPictures, camera.transform.rotation, true);
            // Preserve the flat comparison view only when explicitly previewing a
            // chosen model. In auto mode use the same size and relief as Battle.
            for (int i = _boardPictures.Count - 1; i >= 0; --i)
            {
                var (picture, unit) = _boardPictures[i];
                if (picture == null || unit == null) { _boardPictures.RemoveAt(i); continue; }
                if (_settings.previewVisual < 0 || !picture.enabled) continue;
                Vector3 center = picture.transform.position;
                center.z = unit.position.z; // Foot is near the front edge of the tile.
                AlignPicture(picture, camera.transform.rotation, center, true);
            }
            FaceCamera(_monsterPictures, camera.transform.rotation, false);
#if UNITY_EDITOR
            RenderSkillFx();
#endif
        }
        // Battle poses are authored for a tilted camera; this lab uses a 90-degree overhead view.
        // Only modify the transient artwork, never the tile, collider, logical root or shared mesh.
        private static void FaceCamera(List<Renderer> pictures, Quaternion rotation, bool fitTile)
        {
            for (int i = pictures.Count - 1; i >= 0; --i)
            {
                Renderer picture = pictures[i];
                if (picture == null) { pictures.RemoveAt(i); continue; }
                if (picture.enabled) AlignPicture(picture, rotation, picture.transform.position, fitTile);
            }
        }

        private static void AlignPicture(Renderer picture, Quaternion rotation, Vector3 anchor, bool fitTile)
        {
            Transform body = picture.transform;
            body.rotation = rotation;
            if (fitTile)
            {
                Vector3 size = picture.localBounds.size;
                float span = Mathf.Max(size.x, size.y);
                if (span > 1.02f) body.localScale *= 1.02f / span;
            }
            body.position += anchor - picture.bounds.center;
        }

        private void RefreshViews(GameObject unit) => _nextObservedFrame = 0;
        private void RefreshGradeBadges()
        {
            _refreshBadges = false;
            if (_board.Interaction == null) return;
            // The overlay's 24x16 grade badge covers most of a showroom tile. The original
            // world marker remains on unpainted units. DNA, merge hints and rings stay visible.
            _board.Interaction.GetComponentsInChildren(true, _hintLabels);
            foreach (var label in _hintLabels)
            {
                if (label.name != "Grade" || label.transform.parent.name != "Grade badge"
                    || !label.transform.parent.TryGetComponent<BattleHudGraphic>(out var frame)) continue;
                label.enabled = frame.enabled = label.text == "DNA";
            }
            _hintLabels.Clear();
        }
        private void CacheUnitPictures(Transform unit, bool boardArt = false)
        {
            // Reconfiguration can leave the previous stage alive until the frame ends.
            for (int i = unit.childCount - 1; i >= 0; --i)
            {
                Transform stage = unit.GetChild(i);
                if (stage.name != "Battle unit artwork") continue;
                for (int j = 0; j < stage.childCount; ++j)
                {
                    if (!stage.GetChild(j).TryGetComponent<MeshRenderer>(out var picture)) continue;
                    if (!boardArt) _unitPictures.Add(picture);
                    // Drones and dolls have their own registered offset and flight path.
                    else if (picture.name == "Unit") _boardPictures.Add((picture, unit));
                }
                break;
            }
        }
        private void Damage(AppliedDamageObservation hit) { if (_measuring) _metrics?.Record(hit, Elapsed); }
        private void Shot(BattleProjectileNetworkState projectile)
        {
            if (_finished || projectile == null || projectile.BattleSessionId.ToString() != _executor?.RuntimeSession?.BattleSessionId) return;
            int player = (int)(projectile.AttackerServerId >> 32), slot = (int)((uint)projectile.AttackerServerId - 1);
            long alien = _authority.GetBoardAlienId(player, slot);
            if (!_localLevelOne.ContainsKey(alien)) return;
            var tune = GetTuning(player, slot, alien);
            _metrics?.RegisterShot(projectile.RuntimeProjectileId, tune.generation, UnitLabel(player, tune), _measuring);
            var unit = _board.UnitAt(player, slot); var art = unit == null ? null : EnsureArtwork(unit.gameObject);
            if (art == null || !art.enabled) return;
            if (art.IsRoster)
            {
                // Animate the species' own body and keep the original projectile.
                art.PlayRosterAttack(projectile);
                return;
            }
            var shot = art.CaptureShot(projectile); _paintedShots[projectile.RuntimeProjectileId] = shot;
            (projectile.GetComponent<BattlePaintedProjectileView>() ?? projectile.gameObject.AddComponent<BattlePaintedProjectileView>()).Configure(projectile, art, shot);
        }
        private void Impact(BattleProjectileSpawner sender, ulong projectile, long attacker, Vector3 position)
        {
            if (sender != _projectiles || !_paintedShots.TryGetValue(projectile, out var shot)) return;
            _paintedShots.Remove(projectile); BattleArtImpact.Play(shot.Effects, shot.Visual >= BattleUnitVisual.Puppeteer1 ? 2 : 4, position + Vector3.up * .1f, .72f, .30f);
        }
        private string NameFor(long id) => _aliens?.items?.FirstOrDefault(a => a.alienId == id)?.name ?? ("ID " + id);
        private void Update()
        {
            UpdateViewport();
            if (!Ready) return;
            OnMatchStateChanged(_authority.MatchState);
            if (Time.frameCount >= _nextObservedFrame)
            {
                _nextObservedFrame = Time.frameCount + 10;
                _refreshBadges = true;
                // Destroyed local fade-outs may bypass Fusion's despawn callback.
                foreach (var stat in _observed.Keys) if (stat == null) _expiredObservers.Add(stat);
                foreach (var stat in _expiredObservers) _observed.Remove(stat);
                _expiredObservers.Clear();
                _freeTargets.RemoveWhere(obj => obj == null || !obj.IsValid);
                foreach (var unit in _board.VisibleUnits) if (unit != null)
                {
                    var drag = unit.GetComponent<FusionKidnapUnitDrag>();
                    if (drag != null) drag.enabled = CommandsAllowed && !GrowthTrialActive;
                    // Prefer registered profiles, then the explicit preview or the species' own Battle art.
                    var art = EnsureArtwork(unit);
                    var grade = unit.transform.Find("GradeLabel");
                    if (grade != null) grade.gameObject.SetActive(art == null || !art.IsArtworkActive);
                }
            }
            if (!GrowthTrialActive && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Camera.main != null
                && Camera.main.pixelRect.Contains(Mouse.current.position.ReadValue()))
            {
                Vector2 pos = Mouse.current.position.ReadValue();
                var picked = _board.Interaction?.Pick(pos);
                if (picked != null) Select(picked.PlayerSlot, picked.SlotIndex);
                else if (Physics.Raycast(Camera.main.ScreenPointToRay(pos), out var hit, 500))
                    for (int p = 1; p <= 2; p++) for (int s = 0; s < 24; s++)
                        if (_board.TileAt(p, s) == hit.transform) Select(p, s);
            }
            DrawRange();
        }
        private UnitPresentationRegistry _profiles;
        private BattleUnitArtView EnsureArtwork(GameObject unit)
        {
            var data = unit.GetComponent<UnitData>(); if (data == null || data.specId <= 0) return null;
            bool registered = _profiles.TryGet(data.specId, data.grade, out var profile);
            var art = unit.GetComponent<BattleUnitArtView>();
            if (registered)
            {
                if (art == null) art = unit.AddComponent<BattleUnitArtView>();
                if ((!art.IsArtworkActive || art.Profile != profile || art.BoundSpecId != data.specId) && art.Configure(profile, false))
                    CacheUnitPictures(unit.transform);
                return art;
            }
            var visual = (BattleUnitVisual)_settings.previewVisual;
            bool roster = _settings.previewVisual < 0 && BattleRosterArt.UsesRoster(data.specId);
            if (_unitArt == null || (!roster && _settings.previewVisual < 0
                && !BattleUnitArtCatalog.TryGetCanonicalVisual(data.specId, out visual)))
            {
                if (art != null) art.ReleaseArtwork();
                return null;
            }
            if (art == null) art = unit.AddComponent<BattleUnitArtView>();
            if (art.IsArtworkActive && art.Profile == null && art.BoundSpecId == data.specId
                && art.IsRoster == roster && (roster || art.Visual == visual)) return art;
            bool configured = roster ? art.ConfigureRoster(_unitArt, data.specId) : art.Configure(_unitArt, visual, false);
            if (!configured)
            {
                art.ReleaseArtwork();
                return null;
            }
            CacheUnitPictures(unit.transform, art.UsesBoardSheet);
            return art;
        }
        private async Task StopSession()
        {
#if UNITY_EDITOR
            if (Draft != null) Draft.Fx = null;
            _skillFx?.Dispose();
            _skillFx = null;
#endif
            if (_executor != null) _executor.OnMatchStateChanged -= OnMatchStateChanged;
            if (_spawnRoutine != null) StopCoroutine(_spawnRoutine); _spawnRoutine = null;
            if (_projectiles != null) _projectiles.DevelopmentProjectileSpawned -= Shot;
            BattleProjectileSpawner.PresentationPrimaryHit -= Impact;
            BattleMonsterNetworkState.PresentationReady -= MonsterReady;
            BattleMonsterNetworkState.PresentationRemoved -= MonsterRemoved;
            _pendingArt.Clear();
            _unitPictures.Clear(); _boardPictures.Clear(); _monsterPictures.Clear(); _hintLabels.Clear();
            foreach (var item in _observed) if (item.Key != null) item.Key.DevelopmentDamageApplied -= Damage;
            _observed.Clear(); _freeTargets.Clear(); _paintedShots.Clear(); _bossDeadline = 0;
            if (_authority != null) { _authority.BoardChanged -= BoardChanged; _authority.BoardSwapped -= BoardSwapped; _authority.KidnapApplied -= UnitCreated; }
            if (_board != null)
            {
                _board.UnitViewChanged -= RefreshViews;
                // Units live under the tiles, not the session. Only remove this board's views.
                foreach (var unit in _board.VisibleUnits) if (unit != null) Destroy(unit);
                _board.enabled = false;
            }
            var runner = _runner; var session = _session;
            _runner = null; _session = null; _board = null; _authority = null; _executor = null; _projectiles = null;
            if (session != null) session.SetActive(false);
            if (runner != null && !runner.IsShutdown) await runner.Shutdown(true);
            if (session != null) Destroy(session); if (runner != null) Destroy(runner.gameObject);
            await Task.Yield();
        }
        private async void OnDestroy()
        {
            _quitting = true; _request?.Abort();
            ReleaseTransient(_rangeLine == null ? null : _rangeLine.gameObject); ReleaseTransient(_rangeMaterial);
            ReleaseTransient(_buttonTexture); ReleaseTransient(_activeTexture); ReleaseTransient(_inputTexture);
            await StopSession();
        }
        private static void ReleaseTransient(UnityEngine.Object value)
        { if (value == null) return; if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        public ShowroomMetricsExport ExportSnapshot() => new() { mode = _appliedSettings?.realRules == true ? "LOCAL_REAL_RULES" : "FREE_EXPERIMENT",
#if UNITY_EDITOR
            limitations = Draft == null ? Limitations : $"{Draft.Label} · 배치 기본값 {Draft.Damage}/{Draft.Rate}/{Draft.Range} · {Limitations}",
            customSkill = Draft?.Active?.Recipe?.Copy(),
#else
            limitations = Limitations,
#endif
            session = _metrics?.Session, mapId = _appliedSettings?.mapId, balanceVersion = _canonical?.Manifest.BalanceVersion,
            contentHash = _canonical?.Manifest.ContentHash, settingsJson = JsonUtility.ToJson(_appliedSettings),
            seconds = Elapsed, damage = _metrics?.Damage ?? 0, dotDamage = _metrics?.DotDamage ?? 0, overkill = _metrics?.Overkill ?? 0, kills = _metrics?.Kills ?? 0,
            meanTtk = _metrics?.Kills > 0 ? _metrics.TtkSum / _metrics.Kills : -1, wave = _authority != null ? _authority.CurrentWave : 0,
            startingWave = _startedWave, wavePlanVersion = _startedWavePlan,
            alive = AliveCount, spentGold = _authority != null ? _authority.GetInGameGoldSpentForPlayerSlot(1) : 0,
            units = _metrics?.Rows.OrderByDescending(r => r.damage).Select(r => r.Snapshot(Elapsed, _metrics.Damage)).ToArray() ?? Array.Empty<ShowroomDamageRow>(),
            currentControlsJson = JsonUtility.ToJson(_settings), board = CaptureBoard(), enemies = CaptureEnemies(),
            player1Gold = Ready ? _authority.GetInGameGoldForPlayerSlot(1) : 0,
            player2Gold = Ready ? _authority.GetInGameGoldForPlayerSlot(2) : 0,
            player1NormalResonance = Ready ? _authority.GetResonanceLevel(1, CanonicalResonanceTrack.NORMAL) : 0,
            player1MythicResonance = Ready ? _authority.GetResonanceLevel(1, CanonicalResonanceTrack.MYTHIC) : 0,
            player2NormalResonance = Ready ? _authority.GetResonanceLevel(2, CanonicalResonanceTrack.NORMAL) : 0,
            player2MythicResonance = Ready ? _authority.GetResonanceLevel(2, CanonicalResonanceTrack.MYTHIC) : 0 };
        private ShowroomBoardExport[] CaptureBoard()
        {
            var rows = new List<ShowroomBoardExport>(); if (!Ready) return rows.ToArray();
            for (int p = 1; p <= 2; p++) for (int s = 0; s < 24; s++)
            {
                if (!_authority.IsBoardOccupied(p, s)) continue;
                long id = _authority.GetBoardAlienId(p, s); bool injector = _authority.IsBoardInjector(p, s);
                var stats = injector ? null : ResolveStats(p, s, id); var tune = injector ? null : GetTuning(p, s, id);
                rows.Add(new ShowroomBoardExport { player = p, slot = s, alienId = id, injector = injector,
                    grade = _authority.GetBoardGrade(p, s), dna = _authority.GetBoardMutationType(p, s), mutationState = _authority.GetBoardMutationState(p, s),
                    generation = tune?.generation ?? 0, level = tune?.level ?? 0, manual = tune?.manual ?? false, statsSource = tune?.statsSource,
                    baseDamage = stats?.damage ?? 0, baseAttackRate = stats?.attackRate ?? 0, baseRange = stats?.range ?? 0 });
            }
            return rows.ToArray();
        }
        private ShowroomEnemyExport[] CaptureEnemies()
        {
            return _observed.Where(p => IsAlive(p.Key)).Select(p => new ShowroomEnemyExport {
                runtimeId = p.Value, monsterId = p.Key.GetComponent<BattleMonsterNetworkState>()?.MonsterId.ToString(),
                currentHp = p.Key.CurrentHp, x = p.Key.transform.position.x, y = p.Key.transform.position.y, z = p.Key.transform.position.z }).ToArray();
        }
        private string BoardFolder => Path.Combine(Folder, "Boards");
        private string[] _boardFiles = Array.Empty<string>();
        private int _boardIndex;
        private ShowroomBoardPreset _preparedBoard;
        private string _preparedFile;
        private bool BoardActionAllowed => Ready && !_fetching && !_authority.IsMythicChoiceActive(1)
            && !_authority.IsMythicChoiceActive(2);

        private static string LevelDigest(BalanceLabPreview level) =>
            level == null ? "" : Hash128.Compute(JsonUtility.ToJson(level)).ToString();

        private void ValidateBoard(ShowroomBoardPreset preset)
        {
            var settings = preset.settings;
            if (preset.contentHash != _canonical.Manifest.ContentHash || preset.balanceVersion != _canonical.Manifest.BalanceVersion
                || settings.realRules || !settings.Validate(out _) || !_localLevelOne.ContainsKey(settings.spawnId)
                || !_monsters.monsters.Any(m => m.monsterId == settings.monsterId))
                throw new InvalidOperationException("시작 설정 또는 밸런스 버전이 다릅니다.");
            if (!TryGrowthCatalogs(settings, out var growth, out string growthError))
                throw new InvalidOperationException(growthError);
            if (growth != null)
            {
                if (preset.serverDefaults || preset.serverDigest != growth.Digest())
                    throw new InvalidOperationException("보드와 같은 P1·P2 성장 수치를 먼저 조회하세요.");
            }
            else if (preset.serverDefaults)
            {
                var catalog = Catalog(settings.accountLevel);
                if (catalog == null || LevelDigest(catalog) != preset.serverDigest)
                    throw new InvalidOperationException($"시작 Lv.{settings.accountLevel} 서버 수치를 다시 확인하세요.");
            }
            else if (settings.accountLevel != 1 || !string.IsNullOrEmpty(preset.serverDigest))
                throw new InvalidOperationException("로컬 시작 수치는 공식 Lv.1만 허용됩니다.");

            var occupied = new HashSet<long>();
            foreach (var row in preset.slots)
            {
                if (row == null || row.player < 1 || row.player > 2 || row.slot < 0 || row.slot >= 24
                    || !occupied.Add(Key(row.player, row.slot)) || Array.IndexOf(BattleBalanceShowroomSettings.Dnas, row.dna) < 0)
                    throw new InvalidOperationException("보드 위치가 중복되거나 슬롯·DNA가 잘못되었습니다.");
                bool dna = row.dna != "NONE";
                if (dna && (!_executor.TryGetCanonicalMutationSpec(row.dna, out var spec) || !spec.Enabled || (row.injector && !spec.InjectorEnabled)))
                    throw new InvalidOperationException("사용할 수 없는 DNA입니다.");
                if (row.injector)
                {
                    if (!dna || row.dna == "BLANK" || row.mutationState != 1 || row.alienId != 0 || row.grade != byte.MaxValue
                        || row.manual || row.level != 0 || !string.IsNullOrEmpty(row.statsSource) || row.generation != 0
                        || row.baseDamage != 0 || row.baseAttackRate != 0 || row.baseRange != 0)
                        throw new InvalidOperationException("인젝터 정보가 잘못되었습니다.");
                    continue;
                }
                bool locked = growth != null && row.grade == 4 && !settings.Growth(row.player).Owns(row.alienId);
                if (!_localLevelOne.TryGetValue(row.alienId, out var local) || row.mutationState != (locked ? 4 : dna ? 3 : 0)
                    || locked && row.level != 1
                    || row.grade < 0 || row.grade > 4 || GradeFilters[row.grade + 1] != local.grade
                    || row.level < 1 || row.level > 1000 || !ValidStats(row.baseDamage, row.baseAttackRate, row.baseRange)
                    || row.manual != (row.statsSource == ShowroomUnitTuning.Manual))
                    throw new InvalidOperationException("유닛 ID·등급·능력치가 잘못되었습니다.");
                if (row.manual) continue;
                var source = growth?.For(row.player, row.alienId);
                if (source == null || source.aliens.First(a => a.alienId == row.alienId).level != row.level) source = Catalog(row.level);
                var expected = row.statsSource == ShowroomUnitTuning.Local ? local :
                    row.statsSource == ShowroomUnitTuning.Server ? source?.aliens.FirstOrDefault(a => a.alienId == row.alienId) : null;
                if (expected == null || expected.level != row.level || expected.damage != row.baseDamage
                    || expected.attackRate != row.baseAttackRate || expected.range != row.baseRange)
                    throw new InvalidOperationException($"ID {row.alienId} Lv.{row.level} 수치 불일치 · 해당 레벨을 다시 조회하세요.");
            }
        }

        public string SaveBoardPreset()
        {
#if UNITY_EDITOR
            if (Draft != null) { _status = "스킬 초안은 보드 저장에서 제외됩니다. 측정 결과를 내보내세요."; return null; }
#endif
            if (!BoardActionAllowed || !Free) return null;
            try
            {
                var preset = new ShowroomBoardPreset { settings = _appliedSettings.Copy(), slots = CaptureBoard(),
                    balanceVersion = _canonical.Manifest.BalanceVersion, contentHash = _canonical.Manifest.ContentHash,
                    serverDefaults = _sessionLevel != null, serverDigest = _sessionGrowth?.Digest() ?? LevelDigest(_sessionLevel) };
                foreach (var row in preset.slots) if (string.IsNullOrEmpty(row.dna)) row.dna = "NONE";
                ValidateBoard(preset);
                string name = "board-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                    + "-" + Guid.NewGuid().ToString("N") + ".json";
                Directory.CreateDirectory(BoardFolder);
                using (var file = new FileStream(Path.Combine(BoardFolder, name), FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(file, new UTF8Encoding(false))) writer.Write(preset.Encode());
                CancelBoardPreset();
                _boardFiles = new[] { name }; _boardIndex = 0;
                _status = $"현재 보드 {preset.slots.Length}칸을 새 파일에 저장했습니다.";
                return name;
            }
            catch (Exception e) { _status = "보드 저장 실패: " + e.Message; return null; }
        }
        private ShowroomBoardPreset ReadBoard(string name)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"\Aboard-[0-9]{8}-[0-9]{6}-[a-f0-9]{32}\.json\z"))
                throw new FormatException("보드 파일명을 확인하세요.");
            using var file = File.OpenRead(Path.Combine(BoardFolder, name));
            if (file.Length < 2 || file.Length > 131072) throw new FormatException("보드 파일 크기를 확인하세요.");
            using var reader = new StreamReader(file);
            var preset = ShowroomBoardPreset.Decode(reader.ReadToEnd());
            ValidateBoard(preset);
            return preset;
        }
        public void CancelBoardPreset() { _preparedBoard = null; _preparedFile = null; }
        public bool PrepareBoardPreset(string fileName)
        {
            CancelBoardPreset();
            if (!BoardActionAllowed) return false;
            try
            {
                _preparedBoard = ReadBoard(fileName); _preparedFile = fileName;
                _status = "보드 확인 완료 · 복원 확정 전에는 현재 실험이 유지됩니다.";
                return true;
            }
            catch (Exception e) { _status = "복원 불가: " + e.Message; return false; }
        }
        public Task<bool> RestoreBoardPreset()
        {
            if (_preparedBoard == null || !BoardActionAllowed) return Task.FromResult(false);
            try
            {
                var preset = ReadBoard(_preparedFile);
                if (preset.checksum != _preparedBoard.checksum) throw new InvalidOperationException("선택한 파일이 변경되었습니다.");
                return BuildSession(preset);
            }
            catch (Exception e) { CancelBoardPreset(); _status = "복원 불가: " + e.Message; return Task.FromResult(false); }
        }
        private void RestoreSlots(ShowroomBoardPreset preset)
        {
            foreach (var row in preset.slots)
            {
                if (!_authority.TryBalanceShowroomSpawn(row.player, row.slot, row.alienId, row.dna, row.injector))
                    throw new InvalidOperationException($"P{row.player} {row.slot + 1}번 복원 실패");
                if (row.injector) continue;
                var tune = GetTuning(row.player, row.slot, row.alienId);
                tune.statsSource = row.statsSource; tune.level = row.level; tune.manual = row.manual;
                tune.damage = row.baseDamage; tune.rate = row.baseAttackRate; tune.range = row.baseRange;
            }
            _board.RefreshBalanceShowroomStats();
        }

        public void SaveSettings()
        {
            if (!InputsValid()) return;
            if (!_settings.Validate(out string error)) { _status = error; return; }
            try
            {
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, "settings.json");
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, JsonUtility.ToJson(_settings, true));
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                _status = "실험 설정 저장 (운영 데이터 변경 없음)";
            }
            catch (Exception e) { _status = "설정 저장 실패: " + e.Message; }
        }
        public void LoadSettings()
        {
            try
            {
                var value = JsonUtility.FromJson<BattleBalanceShowroomSettings>(File.ReadAllText(Path.Combine(Folder, "settings.json")));
                if (value == null || !value.Validate(out _) || _aliens?.items == null || !_aliens.items.Any(a => a.alienId == value.spawnId)
                    || _monsters?.monsters == null || !_monsters.monsters.Any(m => m.monsterId == value.monsterId))
                    throw new InvalidOperationException("실험 설정 또는 유닛·몬스터 ID가 유효하지 않습니다.");
                _settings = value; _inputs.Clear(); _inputErrors.Clear();
                _status = "컨트롤 설정 불러오기 완료. 보드 배치는 복원하지 않으며 새 세션 준비로 적용합니다.";
            }
            catch (Exception e) { _status = "설정 불러오기 실패: " + e.Message; }
        }
        public void Export()
        {
            if (!InputsValid()) return;
            if (!Ready) { _status = "세션 준비 완료 후 저장하세요."; return; }
            try
            {
                var snapshot = ExportSnapshot();
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, "result-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(path + ".json", JsonUtility.ToJson(snapshot, true));
                File.WriteAllText(path + ".csv", BattleBalanceShowroomMetrics.Csv(snapshot), new UTF8Encoding(true));
                _status = "JSON/CSV 저장: " + path;
            }
            catch (Exception e) { _status = "결과 저장 실패: " + e.Message; }
        }
#if UNITY_EDITOR
        public void ConfigureForEditor(GameObject template, GameObject monster, GameObject alien, Font font) { _sessionTemplate = template; _monsterPrefab = monster; _alienPrefab = alien; _font = font; }
#endif
        [Serializable] private sealed class AlienRows { public AlienRow[] items; }
        [Serializable] private sealed class AlienRow { public long alienId; public string name, grade; public float baseAttack, attackSpeed, attackRange; }
        [Serializable] private sealed class LevelRows { public LevelRow[] items; }
        [Serializable] private sealed class LevelRow { public int level; public float atkMultiplier, atkSpeedMultiplier, rangeMultiplier; }
        [Serializable] private sealed class MonsterRows { public MonsterRow[] monsters; }
        [Serializable] private sealed class MonsterRow { public string monsterId, monsterType; }
    }
}
#endif
