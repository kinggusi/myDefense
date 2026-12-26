#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Presentation;
using MyDefense.Shared.Contracts;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Runtime;
using UnityEngine;

namespace MyDefense.Battle.Showroom
{
    public sealed partial class BattleBalanceShowroom
    {
        private GUIStyle _titleStyle, _headingStyle, _textStyle, _mutedStyle, _buttonStyle, _inputStyle, _smallStyle, _rowStyle;
        private Texture2D _buttonTexture, _activeTexture, _inputTexture;
        private readonly Dictionary<string, string> _inputs = new();
        private readonly Dictionary<string, string> _inputErrors = new();
        private Vector2 _leftScroll, _rightScroll, _resultsScroll;
        private int _leftTab, _narrowTab, _growthTab;
        private bool _showUnlocks;
        private bool _browseUnits, _showArtOptions;
        private string _unitQuery = "";
        private int _gradeFilter, _unitPage;
        private static readonly string[] GradeFilters = { "", "NORMAL", "EPIC", "UNIQUE", "LEGEND", "MYTHIC" };
        private static readonly string[] GradeTitles = { "전체", "노말", "에픽", "유니크", "레전드", "신화" };
        private Rect _viewportPixels;
        private static readonly Color Background = new(.025f, .041f, .075f);
        private static readonly Color Panel = new(.055f, .082f, .135f);
        private static readonly Color Edge = new(.16f, .24f, .34f);
        private static readonly Color Cyan = new(.25f, .89f, .94f);
        public static Rect BattleRect(float width, float height)
        {
            float top = 106, bottom = Mathf.Clamp(height * .24f, 150, 230);
            float side = Mathf.Clamp(width * .225f, 230, 350);
            bool narrow = width < 1150;
            return new Rect(side + 16, top, Mathf.Max(100, width - side - (narrow ? 24 : side + 32)), Mathf.Max(100, height - top - bottom - 12));
        }
        private void UpdateViewport()
        {
            _viewportPixels = BattleRect(Screen.width, Screen.height);
            var camera = Camera.main;
            if (camera == null) return;
            camera.pixelRect = new Rect(_viewportPixels.x, Screen.height - _viewportPixels.yMax, _viewportPixels.width, _viewportPixels.height);
        }
        private void EnsureStyles()
        {
            if (_textStyle != null) return;
            _buttonTexture = Solid(new Color(.14f, .21f, .32f)); _activeTexture = Solid(new Color(.1f, .42f, .49f)); _inputTexture = Solid(new Color(.025f, .045f, .08f));
            GUIStyle Text(int size, Color color, FontStyle weight = FontStyle.Normal) => new(GUI.skin.label) { font = _font, fontSize = size, fontStyle = weight, wordWrap = true, normal = { textColor = color } };
            _titleStyle = Text(24, Color.white, FontStyle.Bold); _headingStyle = Text(17, Color.white, FontStyle.Bold);
            _textStyle = Text(14, new Color(.88f, .93f, 1)); _mutedStyle = Text(12, new Color(.57f, .67f, .8f)); _smallStyle = Text(11, new Color(.66f, .76f, .86f));
            _rowStyle = new GUIStyle(_textStyle) { fontSize = 13, margin = new RectOffset(), padding = new RectOffset(), fixedHeight = 19, wordWrap = false };
            _buttonStyle = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 13, wordWrap = true, padding = new RectOffset(8, 8, 5, 5),
                normal = { background = _buttonTexture, textColor = Color.white }, hover = { background = _activeTexture, textColor = Color.white },
                active = { background = _activeTexture, textColor = Cyan }, margin = new RectOffset(2, 2, 3, 3) };
            _buttonStyle.onNormal.background = _activeTexture; _buttonStyle.onNormal.textColor = Cyan;
            _buttonStyle.onHover.background = _activeTexture; _buttonStyle.onHover.textColor = Color.white;
            _buttonStyle.onActive.background = _activeTexture; _buttonStyle.onActive.textColor = Cyan;
            _inputStyle = new GUIStyle(GUI.skin.textField) { font = _font, fontSize = 14, alignment = TextAnchor.MiddleRight,
                normal = { background = _inputTexture, textColor = Color.white }, focused = { background = _inputTexture, textColor = Cyan },
                padding = new RectOffset(6, 6, 3, 3), margin = new RectOffset(2, 2, 3, 3) };
        }
        private static Texture2D Solid(Color color) { var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, color); t.Apply(); return t; }
        private static void Fill(Rect rect, Color color) { Color old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = old; }
        private void PanelBox(Rect rect) { Fill(rect, Edge); Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), Panel); }
        private void OnGUI()
        {
            EnsureStyles(); UpdateViewport();
#if UNITY_EDITOR
            if (GrowthTrialActive)
            {
                GUI.Box(new Rect(8,8,Screen.width-16,62),
                    $"성장 비교 중  ·  {_settings.mapId}  {LevelSummary(_settings)}  ·  {Elapsed:0.0}초\n{_status}", _textStyle);
                return;
            }
#endif
            bool oldEnabled = GUI.enabled;
            Fill(new Rect(0, 0, Screen.width, 102), Background);
            GUI.Label(new Rect(18, 10, 240, 34), "밸런스 쇼룸", _titleStyle);
            if (_inputErrors.Count == 0)
            {
                string current = Ready ? $"현재: {SessionName(_appliedSettings)} · {LevelSummary(_appliedSettings)}" : "로컬 전투 준비";
                string next = SessionChangesPending ? $"    →    다음: {SessionName(_settings)} · {LevelSummary(_settings)}" : "";
#if UNITY_EDITOR
                if (Draft != null) current = Draft.Label;
#endif
                GUI.Label(new Rect(193, 9, Screen.width - 206, 38), current + next, _textStyle);
            }
            else
            {
                GUI.Label(new Rect(190, 10, Screen.width - 326, 37), _inputErrors.Values.First(), _textStyle);
                if (GUI.Button(new Rect(Screen.width - 126, 10, 110, 31), "오류 입력 복원", _buttonStyle))
                {
                    GUI.FocusControl(null);
                    foreach (string key in _inputErrors.Keys) _inputs.Remove(key);
                    _inputErrors.Clear();
                    _status = "오류가 있던 입력만 마지막 유효 값으로 복원했습니다.";
                }
            }
            GUILayout.BeginArea(new Rect(16, 49, Screen.width - 32, 44)); GUILayout.BeginHorizontal();
            GUI.enabled = !_busy;
            ModeButton("자유 실험", false); ModeButton("실전 규칙 검증 (로컬)", true);
            int map = Mathf.Max(0, Array.IndexOf(BattleBalanceShowroomSettings.Maps, _settings.mapId));
            if (GUILayout.Button("‹", _buttonStyle, GUILayout.Width(30), GUILayout.Height(32))) map = (map + 8) % 9;
            GUILayout.Label(BattleBalanceShowroomSettings.MapNames[map], _headingStyle, GUILayout.Width(70), GUILayout.Height(32));
            if (GUILayout.Button("›", _buttonStyle, GUILayout.Width(30), GUILayout.Height(32))) map = (map + 1) % 9;
            _settings.mapId = BattleBalanceShowroomSettings.Maps[map];
            GUI.enabled = !_busy && !_fetching;
            if (GUILayout.Button(SessionChangesPending ? "변경 후 새 세션" : "새 세션 준비", _buttonStyle, GUILayout.Width(116), GUILayout.Height(32))) _ = RebuildSession();
            GUI.enabled = !_busy;
            if (Screen.width > 1000)
            {
                if (GUILayout.Button("설정 저장", _buttonStyle, GUILayout.Width(85), GUILayout.Height(32))) SaveSettings();
                if (GUILayout.Button("불러오기", _buttonStyle, GUILayout.Width(80), GUILayout.Height(32))) LoadSettings();
                if (GUILayout.Button("Hub", _buttonStyle, GUILayout.Width(55), GUILayout.Height(32))) ReturnHub();
            }
            GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.EndArea();
            float left = _viewportPixels.x - 24, bottom = _viewportPixels.yMax + 10;
            Rect leftRect = new(8, 106, left, _viewportPixels.height);
            PanelBox(leftRect);
            GUILayout.BeginArea(new Rect(leftRect.x + 10, leftRect.y + 10, leftRect.width - 20, leftRect.height - 20));
            if (Screen.width < 1150) _narrowTab = GUILayout.SelectionGrid(_narrowTab, new[] { "유닛", "적 / 조건" }, 2, _buttonStyle, GUILayout.Height(34));
            _leftScroll = GUILayout.BeginScrollView(_leftScroll, false, true);
            if (Screen.width < 1150 && _narrowTab == 1) DrawEnemyPanel(); else DrawUnitPanel();
            GUILayout.EndScrollView(); GUILayout.EndArea();
            if (Screen.width >= 1150)
            {
                Rect right = new(_viewportPixels.xMax + 8, 106, Screen.width - _viewportPixels.xMax - 16, _viewportPixels.height); PanelBox(right);
                GUILayout.BeginArea(new Rect(right.x + 10, right.y + 10, right.width - 20, right.height - 20));
                _rightScroll = GUILayout.BeginScrollView(_rightScroll, false, true); DrawEnemyPanel(); GUILayout.EndScrollView(); GUILayout.EndArea();
            }
            GUI.enabled = true;
            Fill(new Rect(_viewportPixels.x, _viewportPixels.y, _viewportPixels.width, 28), new Color(.02f, .04f, .08f, .88f));
            GUI.Label(new Rect(_viewportPixels.x + 8, _viewportPixels.y + 3, _viewportPixels.width - 16, 24),
                Ready ? $"위: 상대 보드   |   아래: 내 보드   ·   Wave {_authority.CurrentWave}   ·   {_authority.MatchState}" : _status, _mutedStyle);
            Fill(new Rect(_viewportPixels.x, _viewportPixels.yMax - 24, _viewportPixels.width, 24), new Color(.02f, .04f, .08f, .88f));
            GUI.Label(new Rect(_viewportPixels.x + 8, _viewportPixels.yMax - 23, _viewportPixels.width - 16, 22), "클릭: 선택 / 빈칸 지정   ·   내 보드 드래그: 이동·합성·인젝터", _smallStyle);
            DrawBottom(new Rect(8, bottom, Screen.width - 16, Screen.height - bottom - 8));
            GUI.enabled = oldEnabled;
        }
        private static string SessionName(BattleBalanceShowroomSettings settings)
        {
            int index = Array.IndexOf(BattleBalanceShowroomSettings.Maps, settings.mapId);
            string map = index >= 0 ? BattleBalanceShowroomSettings.MapNames[index] : settings.mapId;
            return $"{(settings.realRules ? "실전 규칙" : "자유 실험")} / {map} / 시작 {settings.EffectiveStartingGold:N0} G";
        }
        private string LevelSummary(BattleBalanceShowroomSettings settings)
        {
            if (settings.useGrowthProfiles)
            {
                string Describe(ShowroomGrowthProfile p) =>
                    (p.IsAccount ? "계정" : $"Lv.{p.level}") + $" · {p.unlockedMythicIds.Length}종";
                return $"P1 {Describe(settings.Growth(1))} / P2 {Describe(settings.Growth(2))}";
            }
            if (settings == _appliedSettings) return SourceText(_sessionLevel == null ? ShowroomUnitTuning.Local : ShowroomUnitTuning.Server, settings.accountLevel);
            return HasLevel(settings.accountLevel) ? $"서버 Lv.{settings.accountLevel}" : settings.realRules ? "서버 조회 필요" : "로컬 Lv.1";
        }
        private bool Switch(bool value, string title) =>
            GUILayout.Toggle(value, (value ? "켜짐  |  " : "꺼짐  |  ") + title, _buttonStyle, GUILayout.MinHeight(30));
        private void ModeButton(string text, bool real)
        {
            Color old = GUI.backgroundColor; GUI.backgroundColor = _settings.realRules == real ? Cyan : Color.white;
            if (GUILayout.Button(text, _buttonStyle, GUILayout.Width(real ? 170 : 90), GUILayout.Height(32)))
            { _settings.realRules = real; if (real) ForgetInput("gold"); _status = "모드 변경 대기: 새 세션 준비 시 보드·수치·Gold가 모두 초기화됩니다."; }
            GUI.backgroundColor = old;
        }
        private void Header(string text) { GUILayout.Space(7); GUILayout.Label(text, _headingStyle); GUILayout.Space(3); }
        private void Note(string text) => GUILayout.Label(text, _mutedStyle);
        private bool Button(string text, bool enabled = true)
        { bool old = GUI.enabled; GUI.enabled = old && enabled; bool result = GUILayout.Button(text, _buttonStyle, GUILayout.MinHeight(32)); GUI.enabled = old; return result; }
        public static bool TryParseInput(string input, float min, float max, bool integer, out float value)
        {
            value = 0;
            if (integer)
            {
                if (!int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)) return false;
                value = parsed;
            }
            else if (!float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            return BalanceLabSettings.Bound(value, min, max);
        }
        private bool InputsValid()
        {
            if (_inputErrors.Count == 0) return true;
            _status = _inputErrors.Values.First() + " · 상단에서 오류 입력을 복원할 수 있습니다.";
            return false;
        }
        private void ForgetInput(string key) { _inputs.Remove(key); _inputErrors.Remove(key); }
        private float Number(string key, string label, float value, float min, float max, bool integer = false)
        {
            Color original = GUI.contentColor;
            if (_inputErrors.ContainsKey(key)) GUI.contentColor = new Color(1f, .55f, .45f);
            GUILayout.BeginHorizontal(); GUILayout.Label(label, _textStyle, GUILayout.MinWidth(75));
            if (!_inputs.TryGetValue(key, out string text)) text = value.ToString("R", CultureInfo.InvariantCulture);
            string next = GUILayout.TextField(text, _inputStyle, GUILayout.Width(Mathf.Clamp((_viewportPixels.x - 50) * .42f, 80, 120)), GUILayout.Height(29));
            _inputs[key] = next;
            if (!TryParseInput(next, min, max, integer, out float parsed))
                _inputErrors[key] = $"{label}: {min}~{max} 범위의 {(integer ? "정수" : "숫자")}를 입력하세요.";
            else if (key == "id" && _aliens?.items != null && !_aliens.items.Any(row => row.alienId == (long)parsed))
                _inputErrors[key] = "등록된 유닛 ID를 입력하세요.";
            else { _inputErrors.Remove(key); value = parsed; }
            GUILayout.EndHorizontal(); GUI.contentColor = original;
            return value;
        }
        private static string SourceText(string source, int level) => source switch
        {
            ShowroomUnitTuning.Local => "로컬 공식 Lv.1",
            ShowroomUnitTuning.Server => $"서버 Lv.{level}",
            ShowroomUnitTuning.Manual => "임시 조정",
            _ => "—"
        };
        private void DrawUnitPicker()
        {
            _settings.spawnId = (long)Number("id", "객체 ID", _settings.spawnId, 1, 100000, true);
            string name = _inputErrors.ContainsKey("id") ? "ID 확인 필요" : NameFor(_settings.spawnId);
            if (Button(_browseUnits ? "목록 접기" : name + "  /  찾기")) _browseUnits = !_browseUnits;
            if (!_browseUnits || _aliens?.items == null) return;
            Note("이름 또는 ID 검색");
            string query = GUILayout.TextField(_unitQuery, 40, _inputStyle, GUILayout.Height(29));
            int grade = GUILayout.SelectionGrid(_gradeFilter, GradeTitles, 3, _buttonStyle, GUILayout.Height(64));
            if (query != _unitQuery || grade != _gradeFilter) { _unitPage = 0; _unitQuery = query; _gradeFilter = grade; }
            string term = query.Trim();
            var matches = _aliens.items.Where(a => (grade == 0 || a.grade == GradeFilters[grade]) &&
                (a.alienId.ToString(CultureInfo.InvariantCulture).Contains(term) || (a.name ?? "").IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            if (matches.Length == 0) { Note("일치하는 유닛이 없습니다."); return; }
            const int perPage = 4;
            int pages = (matches.Length + perPage - 1) / perPage;
            GUILayout.BeginHorizontal();
            if (Button("이전", _unitPage > 0)) _unitPage--;
            GUILayout.Label($"{_unitPage + 1} / {pages}", _textStyle, GUILayout.Width(52));
            if (Button("다음", _unitPage + 1 < pages)) _unitPage++;
            GUILayout.EndHorizontal();
            foreach (var row in matches.Skip(_unitPage * perPage).Take(perPage))
                if (Button($"#{row.alienId}   {row.name}"))
                {
                    _settings.spawnId = row.alienId; ForgetInput("id"); GUI.FocusControl(null);
                    _browseUnits = false;
                }
        }
        private void DrawSelection()
        {
            if (!Ready || _selectedSlot < 0) { Note("타일을 눌러 선택하세요."); return; }
            string tile = $"P{_selectedPlayer} · {_selectedSlot + 1}번";
            if (!_authority.IsBoardOccupied(_selectedPlayer, _selectedSlot)) { Note(tile + " · 빈칸"); return; }
            string dna = _authority.GetBoardMutationType(_selectedPlayer, _selectedSlot);
            if (_authority.IsBoardInjector(_selectedPlayer, _selectedSlot)) { Note($"{tile} · 인젝터 {dna}"); return; }
            if (_authority.IsBoardSlotLockedForMythicChoice(_selectedPlayer, _selectedSlot)) { Note(tile + " · 신화 선택 대기"); return; }
            if (!_tuning.TryGetValue(Key(_selectedPlayer, _selectedSlot), out var tune)) return;
            GUILayout.Label($"{tile} · {NameFor(tune.alienId)}", _textStyle);
            Note($"{SourceText(tune.statsSource, tune.level)} · DNA {(string.IsNullOrEmpty(dna) ? "없음" : dna)}\n기본 공격 {tune.damage:G5} · 초당 {tune.rate:G5} · 거리 {tune.range:G5}");
            if (_authority.IsBoardMutationSealed(_selectedPlayer, _selectedSlot)) Note("미해금 신화 · DNA 봉인 / 인젝터 및 변이 불가");
        }
        private void DrawUnitPanel()
        {
            DrawSelection();
            _leftTab = GUILayout.SelectionGrid(_leftTab, new[] { "소환", "강화", "성장" }, 3, _buttonStyle, GUILayout.Height(34));
            if (_leftTab == 2) { DrawGrowthPanel(); return; }
            if (_leftTab == 0)
            {
                DrawUnitPicker();
                _settings.spawnPlayer = GUILayout.SelectionGrid(_settings.spawnPlayer - 1, new[] { "내 보드 (아래)", "상대 (위)" }, 2, _buttonStyle, GUILayout.Height(34)) + 1;
                if (Button("＋  선택 ID 1마리 소환", Free && CommandsAllowed)) SpawnUnit();
                Note("선택한 빈칸 우선 · 없으면 첫 빈칸\n직접 소환은 자유 실험 전용");
                _settings.showRange = Switch(_settings.showRange, "사거리 표시");
                Note("원은 수평 투영 · 실제 공격은 3D 거리 판정");
#if UNITY_EDITOR
                if (Draft?.Active?.Recipe != null && !_finished)
                {
                    SkillFxVisible = Switch(SkillFxVisible, "특수기 연출 / 상태 표시");
                    Note("초록 기포: 중독  ·  얼음: 감속\nDNA 포함 · 끄더라도 피해는 동일");
                }
#endif
                Header("생체변이 / 인젝터"); DrawDna();
                if (Button("인젝터 1개 배치", Editable && _settings.dna != "NONE" && _settings.dna != "BLANK")) SpawnUnit(true);
                if (Button("선택 유닛 DNA 직접 적용", Editable && _selectedSlot >= 0 && !_authority.IsBoardMutationSealed(_selectedPlayer, _selectedSlot))) ApplyDna();
                Note("직접 적용 = 실험 전용. 실제 인젝터는 유닛 위로 드래그하세요.");
                if (Button("선택 유닛 제거", Editable && _selectedSlot >= 0)) RemoveSelected();
                if (Button("보드만 비우기", Editable)) ClearBoard();
                if (Button(_showArtOptions ? "외형 설정 접기" : _settings.previewVisual < 0 ? "미등록 외형 미리보기" : "임시 외형 사용 중")) _showArtOptions = !_showArtOptions;
                if (_showArtOptions)
                {
                    _settings.previewVisual = GUILayout.SelectionGrid(_settings.previewVisual + 1,
                        new[] { "실제 등록", "디아드", "메카론", "퍼펫티어 1", "퍼펫티어 2" }, 2, _buttonStyle, GUILayout.Height(96)) - 1;
                    Note("미등록 종의 그림만 변경합니다. 종·스킬·수치는 그대로입니다.");
                }
            }
            else
            {
                Header("아웃강화 · 서버 조회");
                _settings.accountLevel = (int)Number("level", "레벨", _settings.accountLevel, 1, 1000, true);
                _settings.serverPort = (int)Number("port", "서버 포트", _settings.serverPort, 1, 65535, true);
                if (Button(_fetching ? "조회 중…" : "서버 실제 능력치 조회", !_fetching && !_busy)) FetchLevel();
                Note(_settings.useGrowthProfiles ? "성장 모드에서는 선택 유닛만 변경합니다." :
                    HasLevel(_settings.accountLevel) ? "조회 완료 · 전체 적용은 새 세션" : "미조회: 자유 실험은 공식 Lv.1\n실전 규칙은 서버 조회가 필요합니다.");
                if (Button("선택 유닛에 실제 레벨 적용", Editable && HasLevel(_settings.accountLevel))) ApplySelected(true);
                Header("임시 수치");
                _settings.damage = Number("damage", "공격력", _settings.damage, .001f, 1000000);
                _settings.attackRate = Number("rate", "초당 공격", _settings.attackRate, .01f, 50);
                _settings.range = Number("range", "사거리", _settings.range, .1f, 100);
                float range = GUILayout.HorizontalSlider(_settings.range, .1f, 100); if (Mathf.Abs(range - _settings.range) > .01f) { _settings.range = range; ForgetInput("range"); }
                Note("사거리 0.1~100 · 수치는 선택 유닛의 강화/변이 전 기본값");
                _settings.sameSpecies = Switch(_settings.sameSpecies, "같은 보드 동일 종 일괄 적용");
                if (Button("임시 수치 적용", Editable && _selectedSlot >= 0)) ApplySelected(false);
                Header("인게임 공명 (실제 비용)");
                if (Ready) Note($"일반 {_authority.GetResonanceLevel(1, CanonicalResonanceTrack.NORMAL)}/5   신화 {_authority.GetResonanceLevel(1, CanonicalResonanceTrack.MYTHIC)}/5");
                if (Button("일반 공명 +1", CommandsAllowed)) _authority.RequestResonanceUpgrade(CanonicalResonanceTrack.NORMAL);
                if (Button("신화 공명 +1", CommandsAllowed)) _authority.RequestResonanceUpgrade(CanonicalResonanceTrack.MYTHIC);
            }
            Header("실제 Battle 명령");
            if (Button("납치 (실제 Gold 소비)", CommandsAllowed)) _authority.RequestKidnap();
            if (Button("선택 신화 랜덤 변이", CommandsAllowed && _selectedPlayer == 1 && _selectedSlot >= 0
                && _authority.TryGetMutationAction(1, _selectedSlot, out _, out _))) _authority.RequestMutation(_selectedSlot);
            if (Ready && _authority.IsMythicChoiceActive(1))
            {
                Header("신화 후보 선택");
                for (int i = 0; i < 3; i++)
                {
                    string label = NameFor(_authority.GetMythicChoiceCandidate(1, i));
                    if (_authority.IsMythicCandidateLocked(1, i)) label += " · 변이 잠금";
                    if (Button(label, CommandsAllowed)) _authority.RequestMythicChoice(i);
                }
                if (Button("후보 리롤 (실제 규칙)", CommandsAllowed)) _authority.RequestMythicReroll();
            }
        }
        private void DrawGrowthPanel()
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !_busy && !_fetching;
            bool profiles = Switch(_settings.useGrowthProfiles, "P1·P2 개별 성장");
            if (_settings.useGrowthProfiles != profiles)
            {
                _settings.useGrowthProfiles = profiles;
                ForgetInput("growth1"); ForgetInput("growth2");
            }
            if (!profiles) Note("공통 레벨 · 신화 전체 해금 상태입니다. 개별 성장을 켜고 새 세션을 준비하세요.");
            else
            {
                _growthTab = GUILayout.SelectionGrid(_growthTab, new[] { "P1 아래", "P2 위" }, 2, _buttonStyle, GUILayout.Height(34));
                int player = _growthTab + 1;
                var profile = _settings.Growth(player);
                string key = "growth" + player;
                Header($"P{player} · 성장 조건");
                int preset = GUILayout.SelectionGrid(-1, new[] { "신규", "초반", "중반", "후반", "최종", "직접" }, 3, _buttonStyle, GUILayout.Height(68));
                if (preset >= 0)
                {
                    int level = new[] { 1, 10, 20, 40, _growthMaxLevel, profile.level }[preset];
                    int count = new[] { 2, 4, 8, 12, _growthMythicIds.Length, 0 }[preset];
                    if (preset == 5) profile.accountDigest = "";
                    else profile.SetPreset(Math.Min(level, _growthMaxLevel), _growthMythicIds, count);
                    ForgetInput(key);
                }
                if (profile.IsAccount) Note("계정 · 유닛별 강화 적용. 직접을 누르면 공통 Lv.1로 전환합니다.");
                else profile.level = (int)Number(key, "영구 레벨", profile.level, 1, _growthMaxLevel, true);
                if (Button($"신화 해금 {profile.unlockedMythicIds.Length}/{_growthMythicIds.Length}  " + (_showUnlocks ? "접기" : "편집")))
                    _showUnlocks = !_showUnlocks;
                if (_showUnlocks)
                {
                    bool edit = GUI.enabled;
                    GUI.enabled = edit && !profile.IsAccount;
                    int all = GUILayout.SelectionGrid(-1, new[] { "전체", "해제", "튜토" }, 3, _buttonStyle, GUILayout.Height(34));
                    if (all >= 0) profile.SetPreset(profile.level, _growthMythicIds, all == 0 ? _growthMythicIds.Length : all == 1 ? 0 : 2);
                    for (int i = 0; i < _growthMythicIds.Length; i++)
                    {
                        if (i % 2 == 0) GUILayout.BeginHorizontal();
                        long id = _growthMythicIds[i];
                        bool owned = profile.Owns(id);
                        string name = BattleRosterArt.Label(id) ?? $"#{id}";
                        if (GUILayout.Toggle(owned, name + (owned ? " ✓" : ""), _buttonStyle, GUILayout.MinHeight(35)) != owned) profile.SetOwned(id, !owned);
                        if (i % 2 == 1 || i == _growthMythicIds.Length - 1) GUILayout.EndHorizontal();
                    }
                    GUI.enabled = edit;
                    Note("합성 후보는 공통입니다. 미해금 신화는 Lv.1 · 변이 봉인, 교배 전용은 후보 제외.");
                }
                if (Button("계정 불러오기 · 읽기 전용"))
                {
                    ForgetInput(key);
                    StartCoroutine(ReadGrowthAccount(profile, false));
                }
#if UNITY_EDITOR
                Note("로그인한 로비 → MyDefense / Balance Lab / 로그인 계정 성장 전달 후 사용 가능 (30분)");
#endif
                _settings.serverPort = (int)Number("port", "서버 포트", _settings.serverPort, 1, 65535, true);
                if (Button(_fetching ? "조회 중…" : "P1·P2 공식 수치 조회")) FetchGrowthLevels();
                bool ready = GrowthReady(out string reason);
                Note(ready ? "준비됨 · 새 세션 적용 시 기존 보드는 초기화됩니다." : reason);
                if (Button("새 세션에 적용", ready)) _ = RebuildSession();
            }
#if UNITY_EDITOR
            if (Button("반복 전투 · 결과 분석"))
                UnityEditor.EditorApplication.ExecuteMenuItem("MyDefense/Balance Lab/성장 시뮬레이터");
#endif
            GUI.enabled = enabled;
        }
        private void DrawDna()
        {
            int dna = Mathf.Max(0, Array.IndexOf(BattleBalanceShowroomSettings.Dnas, _settings.dna));
            dna = GUILayout.SelectionGrid(dna, BattleBalanceShowroomSettings.DnaNames, 3, _buttonStyle, GUILayout.Height(96));
            _settings.dna = BattleBalanceShowroomSettings.Dnas[dna];
        }
        private void DrawEnemyPanel()
        {
            Header("몬스터 / 보스");
            if (_monsters?.monsters != null)
            {
                int index = Math.Max(0, Array.FindIndex(_monsters.monsters, m => m.monsterId == _settings.monsterId));
                GUILayout.BeginHorizontal(); if (GUILayout.Button("‹", _buttonStyle, GUILayout.Width(30))) index = (index + _monsters.monsters.Length - 1) % _monsters.monsters.Length;
                string id = _monsters.monsters[index].monsterId;
                string name = id switch { "NORMAL_MONSTER" => "일반", "ELITE_MONSTER" => "정예", "WAVE_BOSS" => "보스", _ => id };
                GUILayout.Label(name + "  ·  총 생존 " + AliveCount, _textStyle);
                if (GUILayout.Button("›", _buttonStyle, GUILayout.Width(30))) index = (index + 1) % _monsters.monsters.Length;
                GUILayout.EndHorizontal(); _settings.monsterId = _monsters.monsters[index].monsterId;
            }
            _settings.monsterHp = Number("hp", "HP", _settings.monsterHp, 1, 10000000);
            _settings.monsterSpeed = Number("speed", "이동 속도", _settings.monsterSpeed, 0, 30);
            _settings.monsterCount = (int)Number("count", "개체 수", _settings.monsterCount, 1, 100, true);
            _settings.spawnInterval = Number("interval", "간격 (초)", _settings.spawnInterval, 0, 30);
            _settings.bossSeconds = Number("timer", "Boss 실험 시간", _settings.bossSeconds, 1, 3600);
            _settings.stationary = Switch(_settings.stationary, "정지 표적 (선택 타일 앞)");
            if (Button("적 생성", Free && !CanonicalWavesStarted && CommandsAllowed)) SpawnEnemies();
            if (Button("적만 제거", Editable && !CanonicalWavesStarted)) ClearEnemies();
            if (CanonicalWavesStarted) Note("연속 Wave 실행 중: 임시 적 혼합/제거 불가. 초기화는 새 세션 준비.");
            if (_bossDeadline > 0) Note("자유 실험 Boss 타이머 " + Mathf.Max(0, _bossDeadline - Time.time).ToString("0.0") + "초 (패배 판정 없음)");
            Header("행성 클리어 조건");
            if (_settings.realRules) Note($"실전 시작 Gold: {_settings.EffectiveStartingGold:N0} G (고정)");
            else
            {
                _settings.startingGold = (int)Number("gold", "시작 Gold", _settings.startingGold, 0, 1000000, true);
                Note("자유 실험 시작 조건입니다. 새 세션에만 적용됩니다.");
            }
            if (Free) DrawWaveComparison();
            if (Button(Free ? "선택한 연속 Wave 시작" : "실제 연속 Wave 시작", CommandsAllowed && !CanonicalWavesStarted)) StartWaves();
            if (Free) Note("자유 실험의 양쪽 배치/임시 능력치로 행성 Wave를 시험합니다. 시작 시 임시 적과 측정 구간을 초기화합니다.");
            if (Ready && _executor.IsBossActive) Note("실제 Boss 제한시간 " + _authority.GetBossRemainingSeconds() + "초");
            Note(Limitations);
            Header("저장 / 재현");
            if (Button("실험 설정 저장", !_busy)) SaveSettings();
            if (Button("설정 불러오기", !_busy)) LoadSettings();
            DrawBoardPresets();
            if (Button("Feature Test Hub", !_busy)) ReturnHub();
        }
        private void DrawWaveComparison()
        {
            Header("웨이브 비교 (개발용)");
            bool old = GUI.enabled;
            GUI.enabled = old && CanConfigureWaves;
            int selected = GUILayout.SelectionGrid(_compactWaves ? 1 : 0, new[] { "원본 (기본)", "단축안" }, 2,
                _buttonStyle, GUILayout.Height(34));
            int wave = (int)Number("startingWave", "시작 Wave", _startingWave, 1, 80, true);
            if (CanConfigureWaves && (wave != _startingWave || (selected == 1) != _compactWaves))
                ConfigureWaves(wave, selected == 1);
            GUI.enabled = old;
            Note(CanonicalWavesStarted ? "시작한 선택은 고정됩니다. 변경하려면 새 세션을 준비하세요."
                : "선택은 저장 제외 · 새 세션/보드 복원 시 원본, Wave 1로 초기화됩니다.");
            RefreshWavePreview();
            int index = Array.IndexOf(BattleBalanceShowroomSettings.Maps, _appliedSettings.mapId);
            string map = index >= 0 ? BattleBalanceShowroomSettings.MapNames[index] : _appliedSettings.mapId;
            Note($"현재 적용: {map} · 시작 Wave {_startingWave}");
            Note("양쪽 생존 기준 · HP는 적 전체 합계");
            if (SessionChangesPending) Note("상단 변경 대기값이 아닌 현재 세션 기준입니다.");
            if (!_wavePreviewAvailable) { Note("웨이브 비교 데이터를 확인할 수 없습니다."); return; }
            void Summary(string title, ShowroomWavePreview preview)
            {
                Note($"{title} · 적 HP {preview.TeamHp:N0} / {preview.Count}마리\n등장 {preview.SpawnSeconds:0.##}초");
                if (preview.BossSeconds > 0)
                    Note($"보스 요구 팀 DPS {preview.TeamHp / preview.BossSeconds:N1} (제한 {preview.BossSeconds:0.##}초)");
            }
            Summary("원본", _originalWavePreview);
            Summary("단축안", _compactWavePreview);
            Note($"전체 1~80 최소 시간\n원본 {_originalWavePreview.MinimumSeconds / 60:0.0}분 / 단축 {_compactWavePreview.MinimumSeconds / 60:0.0}분");
            Note("계산상 최소 시간이며 실제 클리어 시간과 다릅니다.");
        }
        private void DrawBoardPresets()
        {
            Header("보드 프리셋");
            Note("양쪽 배치·수치·DNA와 적용 중인 시작 설정만 저장합니다. 적·Wave·골드 소비·공명·측정 결과는 제외됩니다.");
            if (Button("현재 보드 새 파일로 저장", BoardActionAllowed && Free)) SaveBoardPreset();
            if (Button("저장한 보드 목록", BoardActionAllowed))
            {
                CancelBoardPreset();
                try
                {
                    _boardFiles = Directory.Exists(BoardFolder) ? Directory.GetFiles(BoardFolder, "board-*.json")
                        .Select(path => Path.GetFileName(path)).OrderByDescending(name => name, StringComparer.Ordinal).ToArray()
                        : Array.Empty<string>();
                    _boardIndex = 0;
                    if (_boardFiles.Length == 0) _status = "저장한 보드가 없습니다.";
                }
                catch (Exception e) { _status = "보드 목록 오류: " + e.Message; }
            }
            if (_boardFiles.Length == 0) return;
            if (_preparedBoard == null)
            {
                GUILayout.BeginHorizontal();
                if (Button("이전", _boardIndex > 0)) _boardIndex--;
                GUILayout.Label($"{_boardIndex + 1}/{_boardFiles.Length}", _textStyle);
                if (Button("다음", _boardIndex + 1 < _boardFiles.Length)) _boardIndex++;
                GUILayout.EndHorizontal();
                var name = _boardFiles[_boardIndex];
                Note(name.Substring(0, Math.Min(26, name.Length)));
                if (Button("선택 파일 검증", BoardActionAllowed)) PrepareBoardPreset(name);
            }
            else
            {
                int p1 = _preparedBoard.slots.Count(r => r.player == 1);
                Note($"{SessionName(_preparedBoard.settings)}\n아래 {p1}칸 · 위 {_preparedBoard.slots.Length - p1}칸\n현재 세션이 종료됩니다.");
                if (Button("새 자유 실험으로 복원 확정", BoardActionAllowed)) _ = RestoreBoardPreset();
                if (Button("취소")) CancelBoardPreset();
            }
        }
        private void DrawBottom(Rect area)
        {
            PanelBox(area);
            GUILayout.BeginArea(new Rect(area.x + 12, area.y + 3, area.width - 24, area.height - 6));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"측정 {Elapsed:0.0}s", _headingStyle, GUILayout.Width(130));
            GUI.enabled = CommandsAllowed;
            if (GUILayout.Button(_finished ? "측정 종료" : _measuring ? "측정 일시정지" : "측정 재개", _buttonStyle, GUILayout.Width(115), GUILayout.Height(28))) ToggleMeasurement();
            if (GUILayout.Button("측정 초기화", _buttonStyle, GUILayout.Width(100), GUILayout.Height(28))) ResetMeasurement();
            GUI.enabled = Ready;
            if (GUILayout.Button("비교 기준 고정", _buttonStyle, GUILayout.Width(110), GUILayout.Height(28))) _baseline = JsonUtility.FromJson<ShowroomMetricsExport>(JsonUtility.ToJson(ExportSnapshot()));
            if (GUILayout.Button("JSON / CSV", _buttonStyle, GUILayout.Width(100), GUILayout.Height(28))) Export();
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (Screen.width >= 960)
            {
                string ttk = _metrics?.Kills > 0 ? (_metrics.TtkSum / _metrics.Kills).ToString("0.00") + "초" : "—";
                GUILayout.Label($"생존 {AliveCount}   ·   평균 처치 {ttk}", _textStyle, GUILayout.Width(212), GUILayout.Height(28));
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            float damage = _metrics?.Damage ?? 0, dps = Elapsed > 0 ? damage / Elapsed : 0;
            GUILayout.Label($"팀 DPS {dps:N1}   피해 {damage:N0} (독성 {_metrics?.DotDamage ?? 0:N0})   초과 {_metrics?.Overkill ?? 0:N0}   처치 {_metrics?.Kills ?? 0}", Screen.width >= 960 ? _headingStyle : _rowStyle);
            if (Ready && Screen.width >= 840) GUILayout.Label($"Gold {_authority.GetInGameGoldForPlayerSlot(1):N0}  / 소비 {_authority.GetInGameGoldSpentForPlayerSlot(1):N0}", _textStyle, GUILayout.Width(226));
            GUILayout.EndHorizontal();
            if (_baseline != null) GUILayout.Label($"비교 기준 DPS {(_baseline.seconds > 0 ? _baseline.damage / _baseline.seconds : 0):N1} · {_baseline.mapId} · {_baseline.seconds:0.0}s", _rowStyle);
            _resultsScroll = GUILayout.BeginScrollView(_resultsScroll, GUILayout.ExpandHeight(true));
            if (_metrics != null) foreach (var row in _metrics.Rows.OrderByDescending(r => r.damage))
            {
                string active = row.ActiveSeconds(Elapsed) > 0 ? $"{row.ActiveDps(Elapsed):N1} ({row.ActiveSeconds(Elapsed):0.0}초)" : "—";
                string detail = $"{row.label} · {SourceText(row.statsSource, row.level)}    활동 DPS {active}    구간 DPS {row.IntervalDps(Elapsed):N1}    기여 {row.SharePercent(damage):0.0}%";
                string totals = $"피해 {row.damage:N0} (독성 {row.dotDamage:N0})    처치 {row.kills}";
                GUILayout.Label(detail + "    " + totals, Screen.width >= 1060 ? _rowStyle : _textStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.Label(_status, _rowStyle);
            GUILayout.Label(_warning + " · 활동: 배치 시간 / 구간: 전체 측정 시간 · 이전 구간 탄·독성 제외", _smallStyle);
            GUILayout.EndArea();
        }
        private void DrawRange()
        {
            bool show = Ready && _settings.showRange && _selectedSlot >= 0 && _authority.IsBoardOccupied(_selectedPlayer, _selectedSlot) && !_authority.IsBoardInjector(_selectedPlayer, _selectedSlot);
            if (_rangeLine != null) _rangeLine.enabled = show;
            if (!show) return;
            if (_rangeLine == null)
            {
                var shader = Shader.Find("Sprites/Default"); if (shader == null) { _status = "사거리 표시 Shader가 없습니다."; return; }
                _rangeMaterial = new Material(shader); _rangeMaterial.color = new Color(.2f, 1, 1, .7f);
                _rangeLine = new GameObject("Showroom selected range").AddComponent<LineRenderer>(); _rangeLine.sharedMaterial = _rangeMaterial;
                _rangeLine.useWorldSpace = true; _rangeLine.loop = true; _rangeLine.widthMultiplier = .035f; _rangeLine.positionCount = 96;
            }
            long alien = _authority.GetBoardAlienId(_selectedPlayer, _selectedSlot);
            var entry = ResolveStats(_selectedPlayer, _selectedSlot, alien); if (entry == null) { _rangeLine.enabled = false; return; }
            var snapshot = AlienAttackSnapshot.FromCalculatedStats(Key(_selectedPlayer, _selectedSlot), entry.damage, entry.attackRate, entry.range,
                _authority.GetBoardMutationType(_selectedPlayer, _selectedSlot));
            if (_authority.GetBoardMutationState(_selectedPlayer, _selectedSlot) == 3 && _executor.TryGetCanonicalMutationSpec(_authority.GetBoardMutationType(_selectedPlayer, _selectedSlot), out var mutation))
                snapshot = MutationAttackSnapshotCalculator.Apply(snapshot, mutation);
            Vector3 center = _board.TileAt(_selectedPlayer, _selectedSlot).position + Vector3.up * .2f;
            for (int i = 0; i < 96; i++) { float a = i * Mathf.PI * 2 / 96; _rangeLine.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * snapshot.Range); }
        }
        private async void ReturnHub() { if (_busy) return; _busy = true; await StopSession(); if (this) BattleShowroomScenes.OpenInPlayMode(BattleShowroomScenes.Hub); }
    }

#if UNITY_EDITOR
    /// <summary>Passive, session-owned overlay. No physics, targeting, status timers or gameplay RNG.</summary>
    internal sealed class ShowroomSkillFx : IDisposable
    {
        private const int MaxLines = 448;
        private struct Pulse
        {
            public Vector3 From, To;
            public float Radius, Start;
            public int Hop; // -1 is an impact, otherwise a zero-based chain step.
        }

        private readonly Pulse[] _pulses = new Pulse[96];
        private readonly List<LineRenderer> _pool = new();
        private readonly GameObject _root;
        private readonly Material _ink;
        private int _pending, _previous;
        private Vector3 _right, _up, _front;
        private float _time;
        internal int ActiveLineCount { get; private set; }
        internal int ChainCount { get; private set; }
        internal int ImpactCount { get; private set; }
        internal int PoisonCount { get; private set; }
        internal int FrozenCount { get; private set; }

        internal ShowroomSkillFx(Transform parent)
        {
            _root = new GameObject("Showroom skill effects");
            _root.transform.SetParent(parent, false);
            // A sprite-less carrier shares Unity's sprite material with every stroke.
            _ink = _root.AddComponent<SpriteRenderer>().sharedMaterial;
            if (_ink == null) Debug.LogWarning("스킬 연출용 스프라이트 머티리얼이 없어 표시를 건너뜁니다.");
        }

        internal void Impact(Vector3 position, float splashRadius)
            => Queue(new Pulse { From = position, Radius = splashRadius, Hop = -1, Start = -1 });

        internal void Chain(Vector3 from, Vector3 to, int hop = 0)
            => Queue(new Pulse { From = from, To = to, Hop = hop, Start = -1 });

        private void Queue(Pulse pulse)
        {
            if (_root == null || _ink == null) return;
            // Bound presentation cost even at the minimum cooldown on a full board.
            if (_pending < _pulses.Length) _pulses[_pending++] = pulse;
            else
            {
                int oldest = -1;
                for (int i = 0; i < _pending; i++)
                    if (_pulses[i].Start >= 0 && (oldest < 0 || _pulses[i].Start < _pulses[oldest].Start)) oldest = i;
                if (oldest >= 0) _pulses[oldest] = pulse;
            }
        }

        internal void BeginFrame()
        {
            _previous = ActiveLineCount;
            ActiveLineCount = ImpactCount = ChainCount = PoisonCount = FrozenCount = 0;
            if (_root == null || _ink == null) return;
            var camera = Camera.main;
            var facing = camera != null ? camera.transform.rotation : BattleSpriteGeometry.ViewRotation;
            _right = facing * Vector3.right;
            _up = facing * Vector3.up;
            _front = facing * Vector3.back;
            _time = Time.unscaledTime;
            for (int i = _pending - 1; i >= 0; i--)
            {
                // Start on the first render, not during a possibly very long simulation tick.
                ref Pulse pulse = ref _pulses[i];
                if (pulse.Start < 0) pulse.Start = _time;
                float age = (_time - pulse.Start) / (pulse.Hop < 0 ? .34f : .24f);
                if (age >= 1) { _pulses[i] = _pulses[--_pending]; continue; }
                if (pulse.Hop < 0) { DrawImpact(pulse, age); ImpactCount++; }
                else { DrawBolt(pulse, age); ChainCount++; }
            }
        }

        private static Vector3 Ground(Vector3 position)
            => new(position.x, BattleMonsterArtView.FootHeight + .045f, position.z);

        private Vector3 Center(Vector3 position) => Ground(position) + _up * .32f + _front * .3f;

        private void DrawImpact(Pulse pulse, float age)
        {
            float fade = 1 - age;
            var center = Center(pulse.From);
            var star = Stroke(8, .026f, new Color(1, .95f, .72f, fade), true);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4 + age * .6f + .22f;
                float radius = (i % 2 == 0 ? .32f : .058f) * fade;
                star.SetPosition(i, center + (_right * Mathf.Cos(a) + _up * Mathf.Sin(a)) * radius);
            }
            if (pulse.Radius <= 0) return;
            float wave = pulse.Radius * (1 - .86f * fade * fade);
            var ground = Ground(pulse.From);
            Ring(ground, Vector3.right, Vector3.forward, wave, 64, .115f, new Color(.44f, .25f, 1, .34f * fade));
            Ring(ground, Vector3.right, Vector3.forward, wave, 64, .026f, new Color(.88f, .81f, 1, fade));
            Ring(ground, Vector3.right, Vector3.forward, wave * .87f, 64, .013f, new Color(.57f, .83f, 1, .6f * fade));
        }

        private void DrawBolt(Pulse pulse, float age)
        {
            var start = Center(pulse.From);
            var end = Center(pulse.To);
            var side = Vector3.Cross(_front, end - start);
            bool stacked = side.sqrMagnitude < .12f;
            side = stacked ? _right : side.normalized;
            float fade = 1 - age;
            int steps = Mathf.Clamp(Mathf.CeilToInt((end - start).magnitude * 4), 8, 24);
            var halo = Stroke(steps + 1, .155f * fade, new Color(.21f, .32f, 1, .24f * fade));
            var glow = Stroke(steps + 1, .075f * fade, new Color(.08f, .71f, 1, .75f * fade));
            var core = Stroke(steps + 1, .028f * fade, new Color(.94f, 1, 1, fade));
            var fork = Stroke(4, .017f * fade, new Color(.55f, .91f, 1, fade));
            Vector3 along = stacked ? _up : (end - start).normalized;
            for (int i = 0; i <= steps; ++i)
            {
                float u = (float)i / steps;
                Vector3 p = Vector3.Lerp(start, end, u);
                if (i > 0 && i < steps)
                {
                    float seed = i * 2.37f + pulse.Hop * 5.1f + age * 8;
                    p += side * (.115f * Mathf.Sin(seed) + .07f * Mathf.Cos(i * 5.2f + pulse.Hop))
                        + along * (.067f * Mathf.Sin(i * 4.9f));
                    // Fixed test targets can share the same tile. Draw a short return arc.
                    if (stacked) p += (_up * (.48f + .08f * pulse.Hop) + _right * (.9f * u - .45f)) * Mathf.Sin(u * Mathf.PI);
                }
                if (i == steps / 2)
                {
                    Vector3 outward = side * ((pulse.Hop & 1) == 0 ? 1 : -1);
                    fork.SetPosition(0, p);
                    fork.SetPosition(1, p + outward * .18f + along * .18f);
                    fork.SetPosition(2, p + outward * .24f + along * .12f);
                    fork.SetPosition(3, p + outward * .4f + along * .44f);
                }
                halo.SetPosition(i, p);
                glow.SetPosition(i, p);
                core.SetPosition(i, p);
            }
        }

        // Called only for live statuses in this frame. No second duration or target cache.
        internal void Status(Vector3 position, bool poison, bool frozen)
        {
            if (_root == null || _ink == null || (!poison && !frozen)) return;
            var center = Center(position);
            if (frozen && ActiveLineCount + 2 <= MaxLines)
            {
                FrozenCount++;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var ice = Stroke(7, .031f, new Color(.54f, .95f, 1, .94f), true);
                    var side = _right * sign;
                    var foot = center - _up * .55f + side * .33f;
                    ice.SetPosition(0, foot);
                    ice.SetPosition(1, foot + side * .01f + _up * .16f);
                    ice.SetPosition(2, foot + side * .14f + _up * .39f);
                    ice.SetPosition(3, foot + side * .165f + _up * .18f);
                    ice.SetPosition(4, foot + side * .29f + _up * .24f);
                    ice.SetPosition(5, foot + side * .19f + _up * .045f);
                    ice.SetPosition(6, foot + side * .14f + _up * .01f);
                }
            }
            if (poison && ActiveLineCount + 3 <= MaxLines)
            {
                PoisonCount++;
                Ring(center - _up * .5f, _right, _up * .26f, .44f, 24, .028f, new Color(.38f, 1, .18f, .75f));
                for (int i = 0; i < 2; i++)
                {
                    float phase = Mathf.Repeat(_time * 1.3f + i * .5f + position.x * .17f, 1);
                    var p = center + _right * ((i == 0 ? -1 : 1) * (.32f + phase * .1f)) + _up * (phase * .58f - .1f);
                    Ring(p, _right, _up, .045f + .055f * phase, 9, .036f, new Color(.63f, 1, .23f, 1 - phase * phase));
                }
            }
        }

        private void Ring(Vector3 center, Vector3 x, Vector3 y, float radius, int count, float width, Color color)
        {
            var line = Stroke(count, width, color, true);
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count;
                line.SetPosition(i, center + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius);
            }
        }

        private LineRenderer Stroke(int count, float width, Color color, bool loop = false)
        {
            if (ActiveLineCount == _pool.Count)
            {
                var line = new GameObject("Skill stroke").AddComponent<LineRenderer>();
                line.transform.SetParent(_root.transform, false);
                line.sharedMaterial = _ink;
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCornerVertices = 1;
                line.sortingOrder = 14;
                _pool.Add(line);
            }
            var stroke = _pool[ActiveLineCount++];
            stroke.enabled = true;
            stroke.positionCount = count;
            stroke.loop = loop;
            stroke.widthMultiplier = width;
            stroke.startColor = stroke.endColor = color;
            return stroke;
        }

        internal void EndFrame()
        {
            for (int i = ActiveLineCount; i < _previous; i++)
                if (_pool[i] != null) _pool[i].enabled = false;
            _previous = ActiveLineCount;
        }

        internal void Clear()
        {
            _pending = ActiveLineCount = ImpactCount = ChainCount = PoisonCount = FrozenCount = 0;
            foreach (var line in _pool) if (line != null) line.enabled = false;
            _previous = 0;
        }

        public void Dispose()
        {
            Clear();
            _pool.Clear();
            BattleSpriteGeometry.Release(_root);
        }
    }
#endif
}
#endif
