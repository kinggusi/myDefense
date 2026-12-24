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
using MyDefense.Battle.Balance;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using UnityEngine;
using UnityEngine.Networking;

namespace MyDefense.Battle.Showroom
{
    /// <summary>Isolated, local-only combat fixture. Does not register rosters or submit rewards.</summary>
    public sealed class DevelopmentBalanceLab : BattleShowroomWindow
    {
        public const string ScenePath = "Assets/Scenes/Tests/Battle/DevelopmentBalanceLab.unity";
        [SerializeField] private GameObject _sessionTemplate;
        [SerializeField] private GameObject _alienPrefab;
        [SerializeField] private GameObject _monsterPrefab;
        [SerializeField] private Vector3[] _slots;
        private BalanceLabSettings _settings;
        private BalanceLabSettings _runningSettings;
        private BalanceLabPreview _preview;
        private CanonicalBalanceBundle _canonical;
        private AlienDocument _aliens;
        private MonsterDocument _monsters;
        private UnitPresentationRegistry _profiles;
        private NetworkRunner _runner;
        private GameObject _session;
        private BattleWaveExecutor _executor;
        private BattleWaveStateAuthority _authority;
        private BattleProjectileSpawner _spawner;
        private readonly List<GameObject> _units = new();
        private readonly List<MonsterStat> _observed = new();
        private readonly Dictionary<long, BattleUnitArtView> _art = new();
        private readonly List<BalanceLabResult> _results = new();
        private readonly Dictionary<ulong, BattleUnitArtShot> _shots = new();
        private readonly List<ulong> _expiredShots = new();
        private float _nextShotCleanup;
        private BalanceLabResult[] _baseline;
        private BalanceLabMeasurement _measurement;
        private readonly Dictionary<string, string> _textInputs = new();
        private bool _busy, _cancel, _fetching, _destroying;
        private string _status = "실제 레벨 능력치를 조회하거나 임시 능력치 모드를 선택하세요.";
        private double _startTime;
        private bool _clockStarted;
        private int _spawned;
        private int _currentRun;
        private string _batchId;
        private AlienAttackSnapshot _applied;
        private UnityWebRequest _request;
        private Task _shutdown;
        private Vector2 _uiScroll;
        private GUIStyle _labelStyle, _boxStyle, _buttonStyle, _toggleStyle, _inputStyle;
        private GUISkin _styleSkin;
        private float _contentWidth;
        public bool IsRunning => _busy;
        public IReadOnlyList<BalanceLabResult> Results => _results;
        public BalanceLabSettings Settings => _settings;
        public string Status => _status;
        public bool IsFetching => _fetching;
        public bool HasActualStats => _settings != null && PreviewEntry() != null;
        public void FetchActualStats() { if (!_busy && !_fetching && _canonical != null) StartCoroutine(FetchStats()); }
        public void CancelExperiment() => _cancel = true;
        protected override string Title => "밸런스 실험실";
        protected override string SessionDescription => "Fusion Single · 테스트 전용 · 계정/운영 데이터 변경 없음";
        private float Elapsed => _clockStarted ? (float)(Time.timeAsDouble - _startTime) : 0f;

        private void Start()
        {
            _settings = BattleShowroomPreferences.Load<BalanceLabSettings>("BalanceLab");
            try
            {
                var source = new StreamingAssetsCanonicalBalanceFileSource();
                var loaded = CanonicalBalanceLoader.Load(source, new ExistingMonsterPrefabRuntimeMapping());
                if (!loaded.IsValid) throw new InvalidOperationException(string.Join("\n", loaded.Errors));
                _canonical = loaded.Bundle;
                if (!source.TryReadAllBytes("alien-spec.json", out byte[] aliens) || !source.TryReadAllBytes(CanonicalBalanceContract.MonsterFileName, out byte[] monsters))
                    throw new InvalidOperationException("Canonical 유닛/몬스터 데이터가 없습니다.");
                _aliens = JsonUtility.FromJson<AlienDocument>("{\"items\":" + Encoding.UTF8.GetString(aliens) + "}");
                _monsters = JsonUtility.FromJson<MonsterDocument>(Encoding.UTF8.GetString(monsters));
                if (_monsters?.monsters == null || _monsters.monsters.Length == 0) throw new InvalidOperationException("몬스터 목록이 비어 있습니다.");
                if (string.IsNullOrWhiteSpace(_settings.monsterId)) _settings.monsterId = _monsters.monsters[0].monsterId;
                _profiles = UnitPresentationRegistry.Load();
                UpdatePreviewRect();
            }
            catch (Exception e) { _status = e.Message; _canonical = null; }
        }

        // Lab-only layout. The other showroom windows retain their existing layout and skin.
        public static Rect ControlsRectFor(float width, float height)
        {
            float margin = Mathf.Min(12f, Mathf.Max(0f, width) * .05f);
            float available = Mathf.Max(1f, width - margin * 2f);
            float panel = Mathf.Min(available, Mathf.Max(240f, Mathf.Min(360f, width * .49f - 24f)));
            return new Rect(margin, margin, panel, Mathf.Max(1f, height - margin * 2f));
        }
        public static Rect PreviewRectFor(float width, float height)
        {
            Rect controls = ControlsRectFor(width, height);
            float start = Mathf.Clamp((controls.xMax + controls.x) / Mathf.Max(1f, width), 0f, .99f);
            return new Rect(start, 0f, 1f - start, 1f);
        }
        public static float ContentWidthFor(float panelWidth, float scrollbarWidth)
            => Mathf.Max(1f, panelWidth - Mathf.Max(16f, scrollbarWidth) - 8f);
        public static float InputWidthFor(float contentWidth) => Mathf.Min(contentWidth * .42f, 110f);
        public static float ArrowWidthFor(float contentWidth) => Mathf.Min(30f, contentWidth * .2f);

        private void Update()
        {
            UpdatePreviewRect();
            float now = Time.unscaledTime;
            if (_shots.Count == 0 || now < _nextShotCleanup) return;
            _nextShotCleanup = now + .15f;
            foreach (var shot in _shots)
                if (shot.Value.HasExpired(now)) _expiredShots.Add(shot.Key);
            foreach (ulong id in _expiredShots) _shots.Remove(id);
            _expiredShots.Clear();
        }
        private void UpdatePreviewRect()
        {
            Camera camera = Camera.main;
            Rect expected = PreviewRectFor(Screen.width, Screen.height);
            if (camera != null && camera.rect != expected) camera.rect = expected;
        }
        private void EnsureUiStyles()
        {
            if (_styleSkin == GUI.skin && _labelStyle != null) return;
            _styleSkin = GUI.skin;
            _labelStyle = WrappedStyle(GUI.skin.label);
            _boxStyle = WrappedStyle(GUI.skin.box);
            _buttonStyle = WrappedStyle(GUI.skin.button);
            _toggleStyle = WrappedStyle(GUI.skin.toggle);
            _inputStyle = new GUIStyle(GUI.skin.textField) { margin = new RectOffset(0, 0, 2, 2) };
        }
        private static GUIStyle WrappedStyle(GUIStyle source) => new(source)
        {
            wordWrap = true, fixedWidth = 0f, fixedHeight = 0f, stretchWidth = false,
            margin = new RectOffset(0, 0, 2, 2)
        };
        protected override void OnGUI()
        {
            EnsureUiStyles();
            Rect panel = ControlsRectFor(Screen.width, Screen.height);
            Color oldColor = GUI.color;
            bool oldEnabled = GUI.enabled;
            GUI.color = new Color(.06f, .09f, .14f);
            GUI.DrawTexture(new Rect(0f, 0f, panel.xMax + panel.x, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUILayout.BeginArea(panel);
            try
            {
                UiLabel(Title, true, panel.width);
                UiLabel(SessionDescription, false, panel.width);
                GUILayout.BeginHorizontal(GUIStyle.none, GUILayout.Width(panel.width));
                float half = (panel.width - 6f) * .5f;
                if (GUILayout.Button("Feature Test Hub", _buttonStyle, GUILayout.Width(half), GUILayout.Height(30f))) ReturnToHub();
                GUILayout.Space(6f);
                if (GUILayout.Button("Reset", _buttonStyle, GUILayout.Width(half), GUILayout.Height(30f))) ResetControls();
                GUILayout.EndHorizontal();
                _contentWidth = ContentWidthFor(panel.width, GUI.skin.verticalScrollbar.fixedWidth);
                _uiScroll.x = 0f;
                _uiScroll = GUILayout.BeginScrollView(_uiScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar,
                    GUIStyle.none, GUILayout.Width(panel.width), GUILayout.ExpandHeight(true));
                GUILayout.BeginVertical(GUIStyle.none, GUILayout.Width(_contentWidth));
                DrawControls();
                GUILayout.EndVertical();
                GUILayout.EndScrollView();
            }
            finally { GUILayout.EndArea(); GUI.enabled = oldEnabled; GUI.color = oldColor; }
        }

        // GUI wordWrap alone cannot reliably split very long paths/hashes. Break only over-wide tokens for display.
        public static string WrapLongTokens(string text, float width, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            var result = new StringBuilder(text.Length);
            var token = new StringBuilder();
            void Flush()
            {
                var line = new StringBuilder();
                foreach (char c in token.ToString())
                {
                    string candidate = line.ToString() + c;
                    if (line.Length > 0 && style.CalcSize(new GUIContent(candidate)).x > Mathf.Max(1f, width - 4f))
                    { result.Append(line).Append('\n'); line.Clear(); }
                    line.Append(c);
                }
                result.Append(line); token.Clear();
            }
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) { Flush(); result.Append(c); }
                else token.Append(c);
            }
            Flush(); return result.ToString();
        }
        private void UiLabel(string text, bool box = false, float width = -1f)
        {
            width = width > 0f ? width : _contentWidth;
            GUIStyle style = box ? _boxStyle : _labelStyle;
            string wrapped = WrapLongTokens(text, width, style);
            GUILayout.Label(wrapped, style, GUILayout.Width(width), GUILayout.Height(Mathf.Max(22f, style.CalcHeight(new GUIContent(wrapped), width))));
        }
        private bool UiButton(string text)
        {
            string wrapped = WrapLongTokens(text, _contentWidth, _buttonStyle);
            return GUILayout.Button(wrapped, _buttonStyle, GUILayout.Width(_contentWidth),
                GUILayout.Height(Mathf.Max(30f, _buttonStyle.CalcHeight(new GUIContent(wrapped), _contentWidth))));
        }
        private bool UiToggle(bool value, string text)
        {
            string wrapped = WrapLongTokens(text, _contentWidth, _toggleStyle);
            return GUILayout.Toggle(value, wrapped, _toggleStyle, GUILayout.Width(_contentWidth),
                GUILayout.Height(Mathf.Max(28f, _toggleStyle.CalcHeight(new GUIContent(wrapped), _contentWidth))));
        }

        protected override void DrawControls()
        {
            if (_settings == null) return;
            UiLabel(_status, true);
            bool previous = GUI.enabled;
            GUI.enabled = !_busy && !_fetching && _canonical != null;
            UiLabel("1 · 유닛 / 실제 능력치", true);
            if (_aliens?.items != null)
            {
                int index = Array.FindIndex(_aliens.items, a => a.alienId == _settings.alienId);
                index = Selector(index, _aliens.items.Select(a => a.name + " [" + a.alienId + "]").ToArray());
                if (index >= 0) _settings.alienId = _aliens.items[index].alienId;
            }
            _settings.level = IntInput("레벨", _settings.level);
            _settings.serverPort = IntInput("로컬 서버 포트", _settings.serverPort);
            if (UiButton("서버 실제 능력치 조회")) StartCoroutine(FetchStats());
            _settings.manualStats = UiToggle(_settings.manualStats, "테스트용 임시 수치 사용 (운영 데이터 저장 안 함)");
            BalanceLabAlien entry = PreviewEntry();
            if (entry != null) UiLabel($"실제 Lv.{entry.level}: 피해 {entry.damage:0.###} / 초당 {entry.attackRate:0.###} / 사거리 {entry.range:0.###}");
            if (_settings.manualStats)
            {
                if (entry != null && UiButton("실제 값으로 복원"))
                { _settings.damage = entry.damage; _settings.attackRate = entry.attackRate; _settings.range = entry.range; _textInputs.Clear(); }
                _settings.damage = FloatInput("공격 피해", _settings.damage);
                _settings.attackRate = FloatInput("초당 공격", _settings.attackRate);
                _settings.range = FloatInput("사거리", _settings.range);
            }
            _settings.unitCount = IntInput("배치 수", _settings.unitCount);
            _settings.firstSlot = IntInput("시작 칸 (1~24)", _settings.firstSlot + 1) - 1;
            _settings.resonance = IntInput("공명 (0~5)", _settings.resonance);
            string[] mutations = new[] { "NONE" }.Concat(_canonical?.MutationSpecs.Select(m => m.MutationType) ?? Array.Empty<string>()).ToArray();
            int mutationIndex = Selector(Array.IndexOf(mutations, _settings.mutation), mutations);
            if (mutationIndex >= 0) _settings.mutation = mutations[mutationIndex];
            UiLabel("변이 Snapshot 직접 측정입니다. 인젝터/합성 정책 검증을 대신하지 않습니다.");
            string[] looks = { "등록 외형 / 기본 전투 외형", "개발 예시: Diad", "개발 예시: Mecharon", "개발 예시: Puppeteer 1", "개발 예시: Puppeteer 2" };
            _settings.previewVisual = Selector(_settings.previewVisual + 1, looks) - 1;
            _settings.darkBold = UiToggle(_settings.darkBold, "DarkBold 외형");
            UiLabel("2 · 몬스터", true);
            if (_monsters?.monsters != null)
            {
                int index = Selector(Array.FindIndex(_monsters.monsters, m => m.monsterId == _settings.monsterId), _monsters.monsters.Select(m => m.monsterId + " / " + m.monsterType).ToArray());
                if (index >= 0) _settings.monsterId = _monsters.monsters[index].monsterId;
            }
            if (UiButton("몬스터 기본 HP·속도 불러오기") && _canonical.MonsterDefinitions.TryGet(_settings.monsterId, out var definition))
            { _settings.monsterHp = definition.BaseMaxHp; _settings.monsterSpeed = definition.MoveSpeed; _textInputs.Clear(); }
            _settings.monsterHp = FloatInput("HP", _settings.monsterHp);
            _settings.monsterSpeed = FloatInput("이동속도 (0=정지)", _settings.monsterSpeed);
            _settings.monsterCount = IntInput("총 생성 수", _settings.monsterCount);
            _settings.spawnInterval = FloatInput("생성 간격(초)", _settings.spawnInterval);
            UiLabel("3 · 실행", true);
            float[] durations = { 10f, 30f, 60f };
            int duration = GUILayout.SelectionGrid(Mathf.Max(0, Array.IndexOf(durations, _settings.seconds)), new[] { "10초", "30초", "60초" }, 3,
                _buttonStyle, GUILayout.Width(_contentWidth), GUILayout.Height(30f));
            _settings.seconds = durations[duration];
            _settings.repeats = IntInput("반복 (1~10)", _settings.repeats);
            _settings.seed = IntInput("실험 시드", _settings.seed);
            if (UiButton("실험 시작")) BeginExperiment();
            if (UiButton("설정 저장")) SaveSettings();
            if (UiButton("저장된 설정 불러오기")) LoadSettings();
            GUI.enabled = _busy;
            if (UiButton("중단 (부분 결과 보존)")) _cancel = true;
            GUI.enabled = previous;
            UiLabel("DPS = 실제 HP 감소 / 전체 측정 시간. 전멸 뒤 대기 시간 포함. TTK = 개별 생성→처치. 같은 시드라도 프레임에 따라 결과가 달라질 수 있습니다.");
            if (_measurement != null)
            {
                UiLabel($"적용 피해 {_applied.Damage:0.###} / 초당 {_applied.AttackRate:0.###} / 사거리 {_applied.Range:0.###}\n스냅샷 참고 DPS {_applied.Damage * _applied.AttackRate * (_runningSettings?.unitCount ?? 1):0.###} (스킬 계수·표적 수·광역·지속·보스 보정 제외)");
                DrawResult(_measurement.Result, "현재 " + _currentRun);
            }
            UiLabel("결과 · 반복별 비교", true);
            foreach (BalanceLabResult result in _results) DrawResult(result, "실험 " + result.run);
            var complete = _results.Where(r => r.completed).ToArray();
            if (complete.Length > 0) UiLabel($"완료 {complete.Length}회 평균 DPS {complete.Average(r => r.actualDps):0.###} / 최소 {complete.Min(r => r.actualDps):0.###} / 최대 {complete.Max(r => r.actualDps):0.###}");
            GUI.enabled = !_busy && _results.Count > 0;
            if (UiButton("현재 완료 결과를 비교 기준으로 고정"))
                _baseline = _results.Where(r => r.completed).Select(r => JsonUtility.FromJson<BalanceLabResult>(JsonUtility.ToJson(r))).ToArray();
            if (UiButton("결과 JSON + CSV 저장")) ExportResults();
            GUI.enabled = previous;
            if (_baseline?.Length > 0)
            {
                float baseline = _baseline.Average(r => r.actualDps);
                UiLabel($"고정 기준 {_baseline.Length}회 평균 DPS {baseline:0.###}");
                if (complete.Length > 0) UiLabel($"현재 − 기준: {complete.Average(r => r.actualDps) - baseline:+0.###;-0.###;0} DPS (서로 다른 설정 비교)");
            }
        }

        private BalanceLabAlien PreviewEntry() => _preview?.aliens?.FirstOrDefault(a => a.alienId == _settings.alienId && a.level == _settings.level);
        private IEnumerator FetchStats()
        {
            if (_fetching || _busy || _settings.serverPort < 1 || _settings.serverPort > 65535 || _settings.level < 1) yield break;
            _fetching = true;
            int level = _settings.level;
            using (var request = UnityWebRequest.Get($"http://127.0.0.1:{_settings.serverPort}/api/dev/balance-lab/aliens?level={level}"))
            {
                _request = request; request.timeout = 10; request.redirectLimit = 0;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) { _preview = null; _status = "조회 실패: " + request.error + ". local/dev 서버를 확인하세요."; }
                else
                {
                    try
                    {
                        var response = JsonUtility.FromJson<BalanceLabPreview>(request.downloadHandler.text);
                        if (response == null || response.aliens == null || response.balanceVersion != _canonical.Manifest.BalanceVersion || response.contentHash != _canonical.Manifest.ContentHash)
                            throw new InvalidOperationException("서버/Unity Balance 버전 또는 해시가 다릅니다. 실제 수치 모드를 차단합니다.");
                        if (response.aliens.Any(a => a == null || a.level != level || !BalanceLabSettings.Bound(a.damage, .001f, 100000f)
                            || !BalanceLabSettings.Bound(a.attackRate, .01f, 20f) || !BalanceLabSettings.Bound(a.range, .1f, 100f)))
                            throw new InvalidOperationException("서버 Snapshot의 레벨/능력치가 유효하지 않습니다.");
                        _preview = response; _status = "실제 능력치 조회 완료. " + response.balanceVersion;
                    }
                    catch (Exception e) { _preview = null; _status = e.Message; }
                }
                _request = null;
            }
            _fetching = false;
        }

        public async void BeginExperiment()
        {
            if (_busy || _fetching || _canonical == null) return;
            if (!_settings.Validate(out string error)) { _status = error; return; }
            AlienRow alien = _aliens.items.FirstOrDefault(a => a.alienId == _settings.alienId);
            if (alien == null || !_canonical.MonsterDefinitions.TryGet(_settings.monsterId, out _)) { _status = "Canonical ID가 아닙니다."; return; }
            BalanceLabAlien entry = PreviewEntry();
            if (!_settings.manualStats && (entry == null || _preview.contentHash != _canonical.Manifest.ContentHash)) { _status = "현재 유닛·레벨의 실제 능력치를 먼저 조회하세요."; return; }
            _runningSettings = JsonUtility.FromJson<BalanceLabSettings>(JsonUtility.ToJson(_settings));
            float damage = _runningSettings.manualStats ? _runningSettings.damage : entry.damage;
            float rate = _runningSettings.manualStats ? _runningSettings.attackRate : entry.attackRate;
            float range = _runningSettings.manualStats ? _runningSettings.range : entry.range;
            _busy = true; _cancel = false; _batchId = Guid.NewGuid().ToString("N"); _results.Clear();
            try
            {
                for (_currentRun = 1; _currentRun <= _runningSettings.repeats && !_cancel && !_destroying; _currentRun++)
                {
                    await StartRun(alien, damage, rate, range);
                    if (_cancel || _destroying) break;
                    _status = $"측정 {_currentRun}/{_runningSettings.repeats} · {_runningSettings.seconds:0}초 · 실제 HP 감소 집계";
                    while (!_cancel && !_destroying && Elapsed < _runningSettings.seconds)
                    {
                        SpawnDueTargets();
                        _measurement.Advance(Elapsed);
                        await Task.Yield();
                    }
                    _measurement.Finish(Elapsed, !_cancel && !_destroying, _cancel ? "사용자 중단" : "고정 측정 시간 종료");
                    _results.Add(_measurement.Result);
                    _measurement = null;
                    await StopRun();
                }
                _status = _cancel ? "중단됨. 부분 결과는 완료 평균에서 제외합니다." : "측정 완료. 결과를 저장하거나 설정을 바꿔 비교하세요.";
            }
            catch (Exception e)
            {
                if (_measurement != null) { _measurement.Finish(Elapsed, false, "실험 오류"); _results.Add(_measurement.Result); _measurement = null; }
                _status = "실험 실패: " + e.Message; Debug.LogWarning("[BalanceLab] " + e.Message);
            }
            finally { await StopRun(); _busy = false; }
        }

        private async Task StartRun(AlienRow alien, float damage, float rate, float range)
        {
            await StopRun();
            if (_destroying || _cancel) return;
            if (_sessionTemplate == null || _alienPrefab == null || _monsterPrefab == null || _slots == null || _slots.Length != 24)
                throw new InvalidOperationException("실험실 Prefab/24칸 설정이 누락되었습니다. 생성 메뉴를 다시 실행하세요.");
            var go = new GameObject("Balance Lab Offline Runner");
            _runner = go.AddComponent<NetworkRunner>();
            var runner = _runner;
            runner.ProvideInput = false;
            string sessionId = "LAB-" + _batchId.Substring(0, 12) + "-" + _runningSettings.seed;
            var start = await runner.StartGame(new StartGameArgs { GameMode = GameMode.Single, Address = NetAddress.LocalhostIPv4(0),
                PlayerCount = 1, SessionName = sessionId, SceneManager = go.AddComponent<NetworkSceneManagerDefault>(), ObjectProvider = go.AddComponent<BattleShowroomObjectProvider>() });
            if (_destroying || _cancel) return;
            if (!start.Ok || runner.GameMode != GameMode.Single || !runner.LocalPlayer.IsRealPlayer) throw new InvalidOperationException("Fusion Single 시작 실패: " + start.ErrorMessage);
            _session = Instantiate(_sessionTemplate); _session.name = "Balance Lab Session"; _session.SetActive(true);
            _executor = _session.GetComponent<BattleWaveExecutor>(); _authority = _session.GetComponent<BattleWaveStateAuthority>();
            _spawner = _session.GetComponent<BattleProjectileSpawner>();
            var network = _session.GetComponent<NetworkObject>();
            new NetworkObjectBaker().Bake(_session); network.NetworkTypeId = NetworkObjectTypeId.FromCustom(BattleShowroomCombat.SessionTypeId);
            runner.Attach(network, runner.LocalPlayer, allocate: true);
            if (!_authority.HasStateAuthority || !_session.GetComponent<BattleRunnerLifecycle>().PlayerRoster.TryAdd(runner.LocalPlayer, "lab-player", out _))
                throw new InvalidOperationException("실험 권위 설정 실패");
            if (!_spawner.SetDevelopmentSequenceSeed(_runningSettings.seed)) throw new InvalidOperationException("실험 시드 초기화 실패");
            if (!_executor.TryGetCanonicalSessionMetadata(out string version, out string hash, out string battleVersion, out string battleHash))
                throw new InvalidOperationException("Canonical 전투 데이터가 없습니다.");
            if (hash != _canonical.Manifest.ContentHash || version != _canonical.Manifest.BalanceVersion) throw new InvalidOperationException("실험 시작 도중 Balance가 변경되었습니다.");
            var context = new BattleSessionContext(sessionId, version, hash, battleVersion, battleHash, 0, "NEPTUNE");
            if (!_authority.InitializeSession(context, new BattlePlayerIdentityMap("lab-player", "lab-opposite"))) throw new InvalidOperationException("실험 Session 초기화 실패");
            var attackers = Enumerable.Range(0, _runningSettings.unitCount).Select(i => (1L << 32) | (uint)(_runningSettings.firstSlot + i + 1)).ToArray();
            _measurement = new BalanceLabMeasurement(sessionId, _runningSettings.seconds, attackers);
            _measurement.Result.run = _currentRun; _measurement.Result.balanceVersion = version; _measurement.Result.contentHash = hash;
            _measurement.Result.settingsJson = JsonUtility.ToJson(_runningSettings); _measurement.Result.statsSource = _runningSettings.manualStats ? "MANUAL_OVERRIDE" : "SERVER_STAT_CALCULATOR";
            _measurement.Result.experimentId = _batchId; _measurement.Result.battleVersion = battleVersion; _measurement.Result.battleContentHash = battleHash;
            _measurement.Result.alienId = alien.alienId; _measurement.Result.level = _runningSettings.level; _measurement.Result.grade = alien.grade;
            _measurement.Result.baseDamage = damage; _measurement.Result.baseAttackRate = rate; _measurement.Result.baseRange = range;
            _spawner.DevelopmentProjectileSpawned += ObserveShot;
            BattleProjectileSpawner.PresentationPrimaryHit += ObservePrimaryImpact;
            for (int i = 0; i < _runningSettings.unitCount; i++)
            {
                var unit = Instantiate(_alienPrefab, _slots[_runningSettings.firstSlot + i] + Vector3.up * .4f, Quaternion.identity);
                _units.Add(unit);
                var data = unit.GetComponent<UnitData>(); var attack = unit.GetComponent<UnitAttack>();
                if (data == null || attack == null) throw new InvalidOperationException("실제 유닛 Prefab에 공격 컴포넌트가 없습니다.");
                data.serverId = attackers[i]; data.specId = alien.alienId; data.grade = alien.grade;
                data.activeMutationType = _runningSettings.mutation == "NONE" ? null : _runningSettings.mutation;
                var snapshot = AlienAttackSnapshot.FromCalculatedStats(data.serverId, damage, rate, range, data.activeMutationType);
                byte grade = GradeCode(alien.grade);
                if (!_executor.TryApplyCanonicalResonance(grade, _runningSettings.resonance, _runningSettings.resonance, snapshot, out snapshot)) throw new InvalidOperationException("공명 계산 실패");
                if (!string.IsNullOrEmpty(data.activeMutationType))
                {
                    if (!_executor.TryGetCanonicalMutationSpec(data.activeMutationType, out CanonicalMutationSpec mutation)) throw new InvalidOperationException("Canonical 변이가 없습니다.");
                    snapshot = MutationAttackSnapshotCalculator.Apply(snapshot, mutation);
                }
                attack.ApplyAttackSnapshot(snapshot); _applied = snapshot;
                _measurement.Result.appliedSnapshot = snapshot;
                ConfigureArt(unit, data.serverId);
            }
            _startTime = Time.timeAsDouble; _clockStarted = true; _spawned = 0;
            SpawnDueTargets();
        }

        private void SpawnDueTargets()
        {
            while (_spawned < _runningSettings.monsterCount && Elapsed >= _spawned * _runningSettings.spawnInterval)
            {
                ulong id = (ulong)++_spawned;
                if (!_canonical.Monsters.TryGet(_runningSettings.monsterId, out var definition) || !definition.Enabled)
                    throw new InvalidOperationException("활성 몬스터 정의를 찾을 수 없습니다: " + _runningSettings.monsterId);
                bool boss = !definition.CountsTowardLaneLimit;
                LaneType lane = boss ? LaneType.BossSharedLane : LaneType.Player1Lane;
                var path = PathManager.Instance?.GetPath(lane);
                if (path == null || path.Count < 2) throw new InvalidOperationException("몬스터 이동 경로가 없습니다.");
                // Stationary dummies are deliberately near the selected board slots, not at a distant lane entry.
                Vector3 position = _runningSettings.monsterSpeed == 0f
                    ? _slots[_runningSettings.firstSlot] + new Vector3(((int)id - 1) % 5 * .45f, .2f, 1.5f + ((int)id - 1) / 5 * .45f)
                    : path[0].position;
                var spawned = _runner.Spawn(_monsterPrefab, position, Quaternion.identity);
                if (spawned == null) throw new InvalidOperationException("몬스터 생성 실패");
                var identity = new BattleMonsterRuntimeIdentity(_executor.RuntimeSession, id, _runningSettings.monsterId,
                    boss ? BattleMonsterLanePolicy.BOSS_SHARED : BattleMonsterLanePolicy.EACH_FIELD, boss ? null : "lab-player", 1, id, boss);
                spawned.GetComponent<BattleMonsterRuntimeContext>().Initialize(identity);
                var movement = spawned.GetComponent<BattleMonsterMovement>();
                if (_runningSettings.monsterSpeed == 0f)
                {
                    // Spawned initializes its path synchronously. Disable subsequent movement before pinning the fixture.
                    movement.enabled = false; movement.Speed = 0f; spawned.transform.position = position;
                }
                else { movement.Lane = lane; movement.Speed = _runningSettings.monsterSpeed; }
                var stat = spawned.GetComponent<MonsterStat>(); stat.InitializeHp(_runningSettings.monsterHp); stat.InitializeBattleContext(lane, false);
                spawned.GetComponent<BattleMonsterNetworkState>().InitializeRuntimeIdentity(identity);
                _measurement.RegisterTarget(id, Elapsed); stat.DevelopmentDamageApplied += ObserveDamage; _observed.Add(stat);
            }
        }
        private void ConfigureArt(GameObject unit, long attacker)
        {
            BattleUnitArtView view = null;
            if (_runningSettings.previewVisual < 0 && _profiles.TryGet(_runningSettings.alienId, _measurement.Result.grade, out UnitPresentationProfile profile))
            {
                view = unit.AddComponent<BattleUnitArtView>();
                if (!view.Configure(profile, _runningSettings.darkBold)) throw new InvalidOperationException("등록 외형의 포즈/DarkBold를 확인하세요.");
            }
            else
            {
                var visual = (BattleUnitVisual)_runningSettings.previewVisual;
                var catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
                bool roster = _runningSettings.previewVisual < 0 && BattleRosterArt.UsesRoster(_runningSettings.alienId);
                if (!roster && _runningSettings.previewVisual < 0 && !BattleUnitArtCatalog.TryGetCanonicalVisual(_runningSettings.alienId, out visual)) return;
                view = unit.AddComponent<BattleUnitArtView>();
                bool configured = roster ? view.ConfigureRoster(catalog, _runningSettings.alienId)
                    : view.Configure(catalog, visual, _runningSettings.darkBold);
                if (!configured) throw new InvalidOperationException("선택한 유닛 외형이 없습니다.");
            }
            if (view != null) _art.Add(attacker, view);
        }
        private void ObserveShot(BattleProjectileNetworkState projectile)
        {
            if (_measurement == null || Elapsed > _measurement.Result.plannedSeconds) return;
            _measurement.Shot(projectile.BattleSessionId.ToString(), projectile.AttackerServerId);
            if (_art.TryGetValue(projectile.AttackerServerId, out BattleUnitArtView view) && view != null)
            {
                if (view.IsRoster)
                {
                    view.PlayRosterAttack(projectile);
                    return;
                }
                var painted = projectile.gameObject.AddComponent<BattlePaintedProjectileView>();
                var shot = view.CaptureShot(projectile);
                _shots[projectile.RuntimeProjectileId] = shot;
                painted.Configure(projectile, view, shot);
            }
        }
        private void ObservePrimaryImpact(BattleProjectileSpawner sender, ulong projectileId, long attacker, Vector3 position)
        {
            if (sender != _spawner || !_shots.TryGetValue(projectileId, out var shot)) return;
            _shots.Remove(projectileId);
            _art.TryGetValue(attacker, out var source);
            shot.PlayImpact(position, source);
        }
        private void ObserveDamage(AppliedDamageObservation hit) => _measurement?.Record(hit, Elapsed);

        private Task StopRun()
        {
            if (_shutdown != null && !_shutdown.IsCompleted) return _shutdown;
            return _shutdown = StopRunCore();
        }
        private async Task StopRunCore()
        {
            _clockStarted = false;
            if (_spawner != null) _spawner.DevelopmentProjectileSpawned -= ObserveShot;
            BattleProjectileSpawner.PresentationPrimaryHit -= ObservePrimaryImpact;
            foreach (MonsterStat stat in _observed) if (stat != null) stat.DevelopmentDamageApplied -= ObserveDamage;
            _observed.Clear();
            foreach (var view in _art.Values) if (view != null) view.ReleaseArtwork();
            foreach (GameObject unit in _units) if (unit != null) { unit.SetActive(false); Destroy(unit); }
            _units.Clear(); _art.Clear(); _shots.Clear();
            NetworkRunner runner = _runner; GameObject session = _session;
            _runner = null; _session = null; _executor = null; _authority = null; _spawner = null;
            if (runner != null && !runner.IsShutdown) await runner.Shutdown(true);
            if (session != null) Destroy(session);
            if (runner != null) Destroy(runner.gameObject);
            await Task.Yield();
        }
        protected override void ResetControls()
        {
            if (_busy || _fetching) return;
            _settings = new BalanceLabSettings { monsterId = _monsters?.monsters?.FirstOrDefault()?.monsterId };
            _preview = null; _textInputs.Clear(); _results.Clear(); _measurement = null; _status = "설정 초기화. 계정 데이터는 변경하지 않았습니다.";
        }
        protected override async void ReturnToHub()
        {
            if (_fetching) { _request?.Abort(); return; }
            if (_busy) { _cancel = true; _status = "실험을 종료 중입니다. 중단 후 Hub를 눌러주세요."; return; }
            await StopRun(); if (this != null) base.ReturnToHub();
        }
        private async void OnDestroy() { _destroying = true; _cancel = true; _request?.Abort(); await StopRun(); }

        private static string OutputFolder => Path.Combine(Application.persistentDataPath, "BalanceLab");
        private void SaveSettings()
        {
            try { if (!_settings.Validate(out string error)) throw new ArgumentException(error); Directory.CreateDirectory(OutputFolder); File.WriteAllText(Path.Combine(OutputFolder, "settings.json"), JsonUtility.ToJson(_settings, true)); _status = "설정 저장: " + OutputFolder; }
            catch (Exception e) { _status = e.Message; }
        }
        private void LoadSettings()
        {
            try { var settings = JsonUtility.FromJson<BalanceLabSettings>(File.ReadAllText(Path.Combine(OutputFolder, "settings.json"))); if (settings == null || !settings.Validate(out string error)) throw new ArgumentException("저장 설정이 유효하지 않습니다."); _settings = settings; _preview = null; _textInputs.Clear(); _status = "설정 불러오기 완료. 실제 수치는 다시 조회하세요."; }
            catch (Exception e) { _status = e.Message; }
        }
        public void ExportResults()
        {
            if (_busy || _results.Count == 0) return;
            try
            {
                Directory.CreateDirectory(OutputFolder);
                string stem = Path.Combine(OutputFolder, "run-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                File.WriteAllText(stem + ".json", JsonUtility.ToJson(new ResultsDocument { unityVersion = Application.unityVersion, results = _results.ToArray(), baseline = _baseline }, true));
                var csv = new StringBuilder("experimentId,run,alienId,level,appliedDamage,appliedRate,appliedRange,completed,seconds,dps,effectiveDamage,overkill,direct,splash,dot,kills,firstKillSeconds,meanTargetTtkSeconds,shots\n");
                foreach (var r in _results) csv.AppendLine(FormattableString.Invariant($"{r.experimentId},{r.run},{r.alienId},{r.level},{r.appliedSnapshot.Damage},{r.appliedSnapshot.AttackRate},{r.appliedSnapshot.Range},{r.completed},{r.elapsedSeconds},{r.actualDps},{r.effectiveDamage},{r.overkill},{r.directDamage},{r.splashDamage},{r.dotDamage},{r.kills},{r.firstKillSeconds},{r.meanTargetTtkSeconds},{r.shots}"));
                File.WriteAllText(stem + ".csv", csv.ToString()); _status = "결과 저장: " + stem;
            }
            catch (Exception e) { _status = e.Message; }
        }
        private void DrawResult(BalanceLabResult r, string label)
        {
            UiLabel($"{label} · {r.elapsedSeconds:0.0}/{r.plannedSeconds:0}초 · DPS {r.Dps:0.###}\n피해 {r.effectiveDamage:0.###} / 초과 {r.overkill:0.###} / 처치 {r.kills}/{r.spawnedTargets}\n일반 {r.directDamage:0.##} · 광역 {r.splashDamage:0.##} · 지속 {r.dotDamage:0.##}\n첫 처치 {(r.firstKillSeconds < 0 ? "미처치" : r.firstKillSeconds.ToString("0.###"))}초 / 평균 TTK {(r.meanTargetTtkSeconds < 0 ? "미처치" : r.meanTargetTtkSeconds.ToString("0.###"))}초\n{r.statsSource} · {r.stopReason}", true);
        }
        private int Selector(int index, string[] options)
        {
            if (options.Length == 0) return -1;
            index = Mathf.Clamp(index, 0, options.Length - 1);
            GUILayout.BeginHorizontal(GUIStyle.none, GUILayout.Width(_contentWidth));
            float arrow = ArrowWidthFor(_contentWidth);
            float center = Mathf.Max(1f, _contentWidth - arrow * 2f - 8f);
            string text = WrapLongTokens(options[index], center, _boxStyle);
            float height = Mathf.Max(30f, _boxStyle.CalcHeight(new GUIContent(text), center));
            if (GUILayout.Button("◀", _buttonStyle, GUILayout.Width(arrow), GUILayout.Height(height))) index = (index + options.Length - 1) % options.Length;
            GUILayout.Space(4f);
            GUILayout.Label(text, _boxStyle, GUILayout.Width(center), GUILayout.Height(height));
            GUILayout.Space(4f);
            if (GUILayout.Button("▶", _buttonStyle, GUILayout.Width(arrow), GUILayout.Height(height))) index = (index + 1) % options.Length;
            GUILayout.EndHorizontal(); return index;
        }
        private float FloatInput(string label, float value)
        {
            GUILayout.BeginHorizontal(GUIStyle.none, GUILayout.Width(_contentWidth));
            float fieldWidth = InputWidthFor(_contentWidth);
            float labelWidth = Mathf.Max(1f, _contentWidth - fieldWidth - 8f);
            string wrapped = WrapLongTokens(label, labelWidth, _labelStyle);
            float height = Mathf.Max(28f, _labelStyle.CalcHeight(new GUIContent(wrapped), labelWidth));
            GUILayout.Label(wrapped, _labelStyle, GUILayout.Width(labelWidth), GUILayout.Height(height));
            GUILayout.Space(8f);
            string text = _textInputs.TryGetValue(label, out string old) ? old : value.ToString(CultureInfo.InvariantCulture);
            string next = GUILayout.TextField(text, 16, _inputStyle, GUILayout.Width(fieldWidth), GUILayout.Height(height)); _textInputs[label] = next;
            GUILayout.EndHorizontal();
            return float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ? parsed : float.NaN;
        }
        private int IntInput(string label, int value)
        {
            float parsed = FloatInput(label, value);
            return BalanceLabSettings.Bound(parsed, int.MinValue + 1f, int.MaxValue - 1f) && parsed == Mathf.Floor(parsed) ? (int)parsed : int.MinValue;
        }
        private static byte GradeCode(string grade) => grade switch { "NORMAL" => 0, "EPIC" => 1, "UNIQUE" => 2, "LEGEND" => 3, "MYTHIC" => 4, _ => throw new ArgumentException("Unknown grade") };
        [Serializable] private sealed class AlienDocument { public AlienRow[] items; }
        [Serializable] private sealed class AlienRow { public long alienId; public string name; public string grade; }
        [Serializable] private sealed class MonsterDocument { public MonsterRow[] monsters; }
        [Serializable] private sealed class MonsterRow { public string monsterId; public string monsterType; }
        [Serializable] private sealed class ResultsDocument { public string schemaVersion = "balance-lab-v1"; public string unityVersion; public string timing = "scaled simulation seconds; fixed full window; TTK spawn-to-kill; no reward submission"; public BalanceLabResult[] results; public BalanceLabResult[] baseline; }
#if UNITY_EDITOR
        public void ConfigureForEditor(GameObject session, GameObject alien, GameObject monster, Vector3[] slots)
        { _sessionTemplate = session; _alienPrefab = alien; _monsterPrefab = monster; _slots = slots; }
#endif
    }
}
#endif
