using System;
using System.Collections.Generic;
using MyDefense.Shared.Contracts;
using MyDefense.Battle.Balance.Canonical;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Actual Battle presentation only. Commands remain owned by FusionBattleUiController.</summary>
    [DefaultExecutionOrder(1100)]
    public sealed partial class BattleHudPresentation : MonoBehaviour
    {
        private static string GoldAmount(int value) =>
            value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        public sealed class DisplayState
        {
            public string Map = "", Status = "연결 대기", LocalIdentity = "참가자 확인 중", OtherIdentity = "참가자 확인 중";
            public int LocalProfile = -1, OtherProfile = -1;
            public string LocalCount = "—", OtherCount = "—", MutationDetail = "신화 유닛이 없습니다", MutationAction = "생체변이";
            public string NormalResonance = "일반 강화", MythicResonance = "신화 강화", Reroll = "후보 리롤";
            public string ChoiceHint = "시간 종료 시 1번 후보 자동 선택";
            private bool _hasFreeReroll;
            public string ActiveChoiceHint => ChoiceActive && CanChoose && ChoiceSeconds > 0 &&
                HasThreeChoices && CanReroll && _hasFreeReroll &&
                ChoiceMutationLocked[0] && ChoiceMutationLocked[1] && ChoiceMutationLocked[2]
                    ? "무료 리롤 가능 · 종료 시 1번 선택" : ChoiceHint;
            public int ChoiceSeconds, ChoiceDuration, ChoiceSlot;
            public int RerollPrice { get; private set; }
            public string RerollDetail { get; private set; } = "";
            public long SelectionAlienId, MutationAlienId;
            public int SaleSlot = -1, SaleRevision = -1, SalePlayer, SaleGold;
            public byte SaleGrade;
            public bool CanSell => Match == MatchState.RUNNING && !IsSpectating && !ChoiceActive &&
                SelectionAlienId > 0 && SalePlayer is 1 or 2 && SaleSlot is >= 0 and < 24 &&
                SaleGold > 0 && SaleRevision >= 0 && !string.IsNullOrEmpty(SessionId);

            public bool SameSale(DisplayState other) => CanSell && other != null && other.CanSell &&
                SessionId == other.SessionId && SalePlayer == other.SalePlayer && SaleSlot == other.SaleSlot &&
                SelectionAlienId == other.SelectionAlienId && SaleGrade == other.SaleGrade &&
                SaleRevision == other.SaleRevision && SaleGold == other.SaleGold;
            public string Skill = "", SkillDetail = "", MutationEffect = "", NormalPreview = "", MythicPreview = "";
            public Rect SelectionBounds;
            public float SelectionClearance;
            public Vector3 SelectionStats;
            public bool MutationInitial;
            public bool HasUnitMutation => CanSell && SaleGrade == 4 && MutationSlot == SaleSlot
                && MutationAlienId == SelectionAlienId && !SelectionLocked && !MutationLocked;
            public bool CanMutateUnit => HasUnitMutation && CanMutate && MutationPrice > 0 && Gold >= MutationPrice;
            public bool MutationLocked, SelectionLocked, BossActive;
            public int BossHpPercent = -1;
            public int MutationSlot = -1, MutationPrice, MutationRolls;
            public string MutationType;
            public int NormalLevel, MythicLevel, NormalPrice, MythicPrice;

            public bool MatchesMutation(DisplayState shown) => shown != null && SessionId == shown.SessionId
                && CanMutate && shown.CanMutate && !MutationLocked && !shown.MutationLocked
                && MutationSlot >= 0 && MutationSlot == shown.MutationSlot && MutationAlienId == shown.MutationAlienId
                && MutationPrice == shown.MutationPrice && MutationType == shown.MutationType && MutationRolls == shown.MutationRolls;

            // Suppress only the submitted action. A different unit or a fresh reroll quote stays usable.
            public void HoldPendingMutation(DisplayState pending)
            {
                if (MatchesMutation(pending)) CanMutate = false;
            }

            public bool MatchesUpgrade(DisplayState shown, CanonicalResonanceTrack track) =>
                shown != null && SessionId == shown.SessionId && (track == CanonicalResonanceTrack.NORMAL
                ? CanNormalResonance && shown.CanNormalResonance && NormalLevel == shown.NormalLevel && NormalPrice == shown.NormalPrice
                : track == CanonicalResonanceTrack.MYTHIC && CanMythicResonance && shown.CanMythicResonance
                    && MythicLevel == shown.MythicLevel && MythicPrice == shown.MythicPrice);
            public MatchState Match;
            public string SessionId;
            public readonly long[] ChoiceIds = new long[3];
            public readonly bool[] ChoiceMutationLocked = new bool[3];
            public string ChoiceMutationHint(int i) => ChoiceIds[i] <= 0 ? ""
                : ChoiceMutationLocked[i] ? "변이 미해금" : "변이 가능";

            public bool HasThreeChoices => ChoiceIds[0] > 0 && ChoiceIds[1] > 0 && ChoiceIds[2] > 0
                && ChoiceIds[0] != ChoiceIds[1] && ChoiceIds[0] != ChoiceIds[2] && ChoiceIds[1] != ChoiceIds[2];
            public string ChoiceName(int i) => BattleRosterArt.Label(ChoiceIds[i]) ?? $"미스틱 {ChoiceIds[i]}";
            public bool SameChoice(DisplayState other) => other != null && ChoiceActive && other.ChoiceActive
                && ChoiceSlot == other.ChoiceSlot && ChoiceIds[0] == other.ChoiceIds[0]
                && ChoiceIds[1] == other.ChoiceIds[1] && ChoiceIds[2] == other.ChoiceIds[2];

            // If a previous spend arrives after a paid tap, authority rejects that reroll.
            // Unlock the unchanged cards, without ever resending the spend on a timer.
            public bool AwaitingChoice(DisplayState sent, bool reroll) =>
                SameChoice(sent) && (!reroll || Gold >= sent.RerollPrice);

            public void SetReroll(bool sufficientPool, int freeLeft, int paidLeft, int cost)
            {
                _hasFreeReroll = freeLeft > 0;
                RerollPrice = freeLeft > 0 ? 0 : cost;
                CanReroll = CanChoose && sufficientPool && (freeLeft > 0 || paidLeft > 0 && Gold >= cost);
                RerollDetail = !sufficientPool ? "후보 부족"
                    : freeLeft > 0 ? $"무료 {freeLeft}회 남음"
                    : paidLeft <= 0 ? "횟수 소진"
                    : Gold < cost ? $"골드 부족 · {GoldAmount(cost)} G"
                    : $"{GoldAmount(cost)} G  ·  {paidLeft}회 남음";
                Reroll = "후보 리롤   ·   " + RerollDetail;
            }

            public string SelectionDetail = "", SelectionDna = "", SelectionAction = "";
            public CanonicalMutationSpec SelectionSpec;
            public int LocalAlive, OtherAlive, MonsterLimit;
            public Color LocalCountColor = BattleHudGraphic.Cyan, OtherCountColor = BattleHudGraphic.Cyan;
            public bool OtherInactive, IsSpectating;
            public int Wave, Gold, KidnapCost;
            public bool CanKidnap, CanMutate, CanSelectMythic, CanNormalResonance, CanMythicResonance, CanReroll, ChoiceActive, CanChoose;
            public bool KidnapBoardFull { get; private set; }
            public bool KidnapGoldShort { get; private set; }
            public bool KidnapCoolingDown { get; private set; }

            public void SetKidnapAvailability(bool canAct, bool hasEmpty, bool hasCost, bool cooldown)
            {
                bool active = canAct && !IsSpectating && !ChoiceActive;
                KidnapBoardFull = active && !hasEmpty;
                KidnapGoldShort = active && hasCost && Gold < KidnapCost;
                bool affordable = active && hasEmpty && hasCost && !KidnapGoldShort;
                KidnapCoolingDown = affordable && cooldown;
                CanKidnap = affordable && !cooldown;
            }
        }

        /// <summary>Current replicated counts interpreted using the existing canonical display thresholds.</summary>
        public readonly struct PlayerDisplay
        {
            public readonly string Identity;
            public readonly int Count;
            public readonly PlayerBattleState State;
            public readonly bool Warning, Danger;
            public PlayerDisplay(string identity,int count,PlayerBattleState state,bool warning,bool danger)
            { Identity=identity; Count=count; State=state; Warning=warning; Danger=danger; }
            public static PlayerDisplay FromReplicatedCount(string identity,int count,PlayerBattleState state,int warningThreshold,int dangerThreshold)
                => new(identity,count,state,count>=warningThreshold,count>=dangerThreshold);
            public Color CountColor => State != PlayerBattleState.ACTIVE ? new Color(1f,.30f,.35f)
                : Danger ? new Color(1f,.54f,.24f) : Warning ? new Color(1f,.84f,.31f) : BattleHudGraphic.Cyan;
            public string CountText(int limit)
            {
                string status=State==PlayerBattleState.SPECTATING?"관전":State==PlayerBattleState.ELIMINATED?"탈락":Danger?"위험":Warning?"경고":"몬스터";
                if (State != PlayerBattleState.ACTIVE) return status + "  " + Count + " / " + limit;
                return $"{status}  <color=#FFFFFF><b>{Count}</b></color><color=#ADC6E7> / {limit}</color>";
            }
        }

        // The battle roster currently supplies account IDs, not a selected portrait.
        // Use the same fallback on both peers even when their HUDs have opposite orders.
        private static int DefaultProfile(string identity)
        {
            if (string.IsNullOrWhiteSpace(identity)) return -1;
            uint key = 0;
            foreach (char ch in identity) key = unchecked(key * 31 + ch);
            return (int)((key & 1) | ((key >> 2) & 2));
        }

        public static void AssignPlayerDisplays(DisplayState display,int localSlot,bool solo,int limit,PlayerDisplay player1,PlayerDisplay player2)
        {
            PlayerDisplay local=localSlot==2?player2:player1, other=localSlot==2?player1:player2;
            display.LocalProfile = DefaultProfile(local.Identity);
            display.OtherProfile = solo ? -1 : DefaultProfile(other.Identity);
            display.LocalIdentity=string.IsNullOrWhiteSpace(local.Identity)?"참가자 확인 중":local.Identity;
            display.LocalCount=local.CountText(limit); display.LocalCountColor=local.CountColor;
            display.LocalAlive=local.Count; display.OtherAlive=solo?0:other.Count; display.MonsterLimit=limit;
            display.OtherInactive=solo;
            display.OtherIdentity=solo?"솔로 콘텐츠 · 비활성":string.IsNullOrWhiteSpace(other.Identity)?"참가자 확인 중":other.Identity;
            display.OtherCount=solo?"—":other.CountText(limit);
            display.OtherCountColor=solo?new Color(.42f,.52f,.59f):other.CountColor;
        }

        private static readonly List<BattleHudPresentation> Active = new();
        private static readonly List<RaycastResult> UiHits = new();
        private static PointerEventData _uiPointer;
        private static EventSystem _uiEvents;
        private readonly List<(Graphic graphic, bool enabled)> _legacyGraphics = new();
        private readonly List<(Selectable selectable, bool enabled)> _legacySelectables = new();
        private readonly Dictionary<Renderer, bool> _debugLabels = new();
        private FusionBattleUiController _controller;
        private RectTransform _root, _header, _footer, _worldFrame, _drawer, _modal, _shade;
        private RectTransform _localCard, _otherCard, _wallet;
        private RawImage _bridge, _mergeIcon, _localProfile, _otherProfile;
        private BattleHudMeter _localMeter, _otherMeter, _bossMeter;
        private Font _displayFont;
        private CanonicalMutationSpec _selectionSpec;
        private RectTransform _drawerClose;
        private Text _drawerTitle, _mutationEffect, _normalPreview, _mythicPreview;
        private Image _drawerPortrait;
        private RectTransform _drawerWell;
        private Text _drawerNumber, _selectionNumber;
        private Sprite _mutationSprite;
        private long _mutationPortraitId;
        private RectTransform _signal;
        private Text _signalText;
        private CanvasGroup _signalFade;
        private float _signalStart = -100f;
        private int _lastWave;
        private bool _lastBoss;
        private string _lastSession;
        private MatchState _lastMatch;
        private Text _map, _wave, _status, _localIdentity, _otherIdentity, _localCount, _otherCount, _gold, _mutationDetail;
        private RectTransform _selectionCard, _portraitWell;
        private Image _selectionPortrait;
        private long _portraitId;
        private Sprite _portraitSprite;
        private Text _selectionDetail, _selectionDna, _selectionAction, _selectionEffects;
        private BattlePresentationQuality _quality;
        private Button _kidnap, _reroll, _previous, _next;
        private BattleDrawerButton _mutation, _normal, _mythic;
        private BattleDrawerButton _sell, _unitMutation;
        private float _confirmSaleUntil;
        private readonly AugmentCard[] _choices = new AugmentCard[3];
        private Text _choiceTitle, _choiceHint, _timer, _rerollTitle, _rerollLabel, _choiceGold;
        private BattleHudMeter _timeBar;
        private readonly List<Button> _buttons = new();
        private Button _mutationTab, _resonanceTab;
        private Camera _camera;
        private Rect _originalCameraRect;
        private bool _cameraCaptured, _built, _visible, _drawerOpen, _mutationTabSelected = true, _modalOpen;
        private GameObject _ownedEventSystem;
        private BattleHudLayout _layout;
        private DisplayState _state = new();
        private Font _font;
        private Font _numberFont;
        private Text _kidnapTitle, _kidnapPrice, _mutationLabel, _resonanceLabel;
        private RawImage _kidnapIdle, _kidnapReady, _priceCoin, _goldCoin;
        private RectTransform _walletLineLeft, _walletLineRight;
        private float _readyBlend;
        private bool _showReady;
        private const float ReadySeconds = .2f;
        private bool _ownsFont;
        private static int _developmentDrawer = -1;
        private static Rect _developmentInputRect;
        private int _layoutWidth, _layoutHeight;
        private Rect _layoutSafeArea;
        private bool _layoutReady, _noticeOnly;
        public bool IsVisible => _visible;
        public bool IsModalOpen => _modalOpen;
        internal DisplayState VisibleAugment => _visible && _modalOpen ? _state : null;
        internal DisplayState VisibleDrawer(bool mutation) =>
            _visible && _drawerOpen && !_modalOpen && _mutationTabSelected == mutation ? _state : null;
        public BattleHudLayout Layout => _layout;
        public static bool HasActiveHud => Active.Exists(hud => hud != null && hud._visible);
        public static bool HasActiveModal => Active.Exists(hud => hud != null && hud._visible && hud._modalOpen);

        public void Initialize(FusionBattleUiController controller)
        {
            _controller = controller;
            if (!_built) Build();
            Show();
        }

        private void OnEnable() { if (_built) Show(); }
        private void OnDisable() { Hide(); }
        private void OnDestroy()
        {
            Hide();
            Release(_portraitSprite);
            Release(_mutationSprite);
            foreach (var card in _choices)
                if (card?.Portrait != null) Release(card.Portrait.sprite);
            Release(_root == null ? null : _root.gameObject);
            Release(_ownedEventSystem);
            if (_ownsFont) Release(_font);
        }

        public void Show()
        {
            if (!_built || _visible || !isActiveAndEnabled) return;
            _visible = true;
            if (!Active.Contains(this)) Active.Add(this);
            HideLegacyGraphics();
            foreach(UnitData unit in FindObjectsByType<UnitData>(FindObjectsSortMode.None))
                if(unit.gameObject.scene==gameObject.scene)
                    foreach(string marker in new[]{"GradeLabel","MutationLabel"})
                        SuppressWorldMarker(unit.transform.Find(marker)?.GetComponent<Renderer>());
            _root.gameObject.SetActive(true);
            if(_ownedEventSystem!=null)_ownedEventSystem.SetActive(true);
            ApplyLayoutForScreen(Screen.width, Screen.height, Screen.safeArea, SceneCamera());
        }

        public void Hide()
        {
            _quality?.EndScope();
            _visible = false; Active.Remove(this);
            ResetUnitCard();
            _drawerOpen = false;
            _signalStart = -100f;
            if (_signal != null) _signal.gameObject.SetActive(false);
            if (_root != null) _root.gameObject.SetActive(false);
            if(_ownedEventSystem!=null)_ownedEventSystem.SetActive(false);
            foreach (var entry in _legacyGraphics) if (entry.graphic != null) entry.graphic.enabled = entry.enabled;
            _legacyGraphics.Clear();
            foreach (var entry in _legacySelectables) if (entry.selectable != null) entry.selectable.enabled = entry.enabled;
            _legacySelectables.Clear();
            foreach (var entry in _debugLabels) if (entry.Key != null) entry.Key.enabled = entry.Value;
            _debugLabels.Clear();
            if (_cameraCaptured && _camera != null)
            {
                _camera.rect = _originalCameraRect;
            }
            _cameraCaptured = false;
            if (Active.Count == 0) { _developmentDrawer = -1; _developmentInputRect = default; }
        }

        private void LateUpdate()
        {
            if (!_visible) return;
            ApplyLayoutForScreen(Screen.width, Screen.height, Screen.safeArea, SceneCamera());
            AnimateSignal();
            if (_unitCard.gameObject.activeSelf && _controller != null && _controller.DraggingUnit)
                ResetUnitCard();
            if (_showReady && _readyBlend < 1f)
            {
                _readyBlend = Mathf.MoveTowards(_readyBlend, 1f, Time.unscaledDeltaTime / ReadySeconds);
                PaintKidnap();
            }
        }

        private void HideLegacyGraphics()
        {
            Scene scene = gameObject.scene;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name != "UI_Coop_HUD" && child.name != "P1MonsterCountText" && child.name != "P2MonsterCountText") continue;
                foreach (Graphic graphic in child.GetComponentsInChildren<Graphic>(true))
                {
                    if (_legacyGraphics.Exists(saved => saved.graphic == graphic)) continue;
                    _legacyGraphics.Add((graphic, graphic.enabled)); graphic.enabled = false;
                }
                foreach (Selectable selectable in child.GetComponentsInChildren<Selectable>(true))
                {
                    if (_legacySelectables.Exists(saved => saved.selectable == selectable)) continue;
                    _legacySelectables.Add((selectable,selectable.enabled)); selectable.enabled=false;
                }
            }
        }

        private Camera SceneCamera()
        {
            Camera main=Camera.main;
            if(main!=null && main.gameObject.scene==gameObject.scene)return main;
            foreach(GameObject root in gameObject.scene.GetRootGameObjects())
                foreach(Camera candidate in root.GetComponentsInChildren<Camera>(true))
                    if(candidate.CompareTag("MainCamera"))return candidate;
            return null;
        }

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (string family in Font.GetOSInstalledFontNames())
            {
                if (!string.Equals(family,"Malgun Gothic",StringComparison.OrdinalIgnoreCase) && family != "맑은 고딕") continue;
                _font = Font.CreateDynamicFontFromOSFont(family,24); _ownsFont = _font != null;
                break;
            }
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var style=Resources.Load<BattleHudStyleCatalog>(BattleHudStyleCatalog.ResourcePath);
            if(style!=null&&style.Korean!=null&&style.Numbers!=null){if(_ownsFont)Release(_font);_ownsFont=false;_font=style.Korean;_numberFont=style.Numbers;}
            else _numberFont=_font;
            _displayFont = Resources.Load<Font>("Battle/Presentation/WakjeoDisplay");
            if (_displayFont == null) Debug.LogWarning("[BattleHud] Missing WakjeoDisplay. Using body font.", this);
            GameObject canvasObject = new("BattleHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
            _root = (RectTransform)canvasObject.transform;
            Canvas canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 60;
            canvas.pixelPerfect = true;
            canvasObject.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            if (EventSystem.current == null)
            {
                _ownedEventSystem = new GameObject("BattleHudEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(_ownedEventSystem, gameObject.scene);
            }
            _header = Container(_root, "MissionHeader");
            _bridge = ConsoleArt(_header, "MissionChip", "Orbit/HudCommandBridge");
            _localProfile = ConsoleArt(_header, "LocalProfile", "Orbit/PilotProfiles");
            _otherProfile = ConsoleArt(_header, "OtherProfile", "Orbit/PilotProfiles");
            _map = Label(_header, "Planet", 13, new Color32(136,250,255,255), TextAnchor.MiddleCenter);
            _wave = Label(_header, "Wave", 18, Color.white, TextAnchor.MiddleCenter);
            _wave.font = _displayFont != null ? _displayFont : _font;
            _status = Label(_header, "BattleStatus", 12, new Color32(183,210,232,255), TextAnchor.MiddleCenter);
            _localCard = Container(_header, "LocalPlayer");
            _otherCard = Container(_header, "OtherPlayer");
            _localIdentity = Label(_localCard, "Identity", 15, Color.white, TextAnchor.MiddleCenter);
            _otherIdentity = Label(_otherCard, "Identity", 15, Color.white, TextAnchor.MiddleCenter);
            _localCount = Label(_localCard, "Count", 14, BattleHudGraphic.Cyan, TextAnchor.MiddleCenter);
            _otherCount = Label(_otherCard, "Count", 14, BattleHudGraphic.Cyan, TextAnchor.MiddleCenter);
            // Only the generated counters contain markup. Roster names stay plain text.
            _localCount.supportRichText = _otherCount.supportRichText = true;
            _localMeter = Meter(_localCard);
            _otherMeter = Meter(_otherCard);
            _localMeter.FitInside = _otherMeter.FitInside = true;
            _bossMeter = Meter(_header, "BossHealth");
            _bossMeter.FitInside = true;
            _bossMeter.gameObject.SetActive(false);
            _wave.color = _map.color = _status.color = new Color32(255, 244, 224, 255);
            _worldFrame = Container(_root, "TacticalFrame");
            _selectionCard = ConsoleArt(_worldFrame, "SelectedUnit", "HudDnaPanel").rectTransform;
            _portraitWell = Panel(_selectionCard, "PortraitWell", false);
            _portraitWell.GetComponent<BattleHudGraphic>().PortraitWell = true;
            _selectionPortrait = Container(_portraitWell, "Portrait").gameObject.AddComponent<Image>();
            _selectionPortrait.raycastTarget = false;
            _selectionPortrait.preserveAspect = true;
            _selectionPortrait.enabled = false;
            _selectionNumber = Label(_portraitWell, "ReserveNumber", 22, BattleHudGraphic.Cyan, TextAnchor.MiddleCenter);
            _portraitWell.gameObject.SetActive(false);
            _selectionDetail = Label(_selectionCard, "SelectedUnitDetail", 15, Color.white);
            _selectionDna = Label(_selectionCard, "SelectedDna", 14, new Color32(224,186,255,255));
            _selectionEffects = Label(_selectionCard, "SelectedEffects", 13, new Color32(210,230,252,255));
            _selectionEffects.supportRichText = true;
            _selectionAction = Label(_selectionCard, "SelectionAction", 14, new Color32(255, 222, 144, 255), TextAnchor.MiddleRight);
            _mergeIcon = ConsoleArt(_selectionCard, "MergeIcon", "HudMerge");
            _mergeIcon.enabled = false;
            _signal = Panel(_root, "WaveSignal", false);
            _signalFade = _signal.gameObject.AddComponent<CanvasGroup>();
            _signalFade.blocksRaycasts = false;
            _signalText = Label(_signal, "Message", 18, BattleHudGraphic.Cyan, TextAnchor.MiddleCenter);
            _signal.gameObject.SetActive(false);
            _quality=GetComponent<BattlePresentationQuality>();if(_quality==null)_quality=gameObject.AddComponent<BattlePresentationQuality>();
            BuildConsole();
            BuildUnitCard();
            _drawer = Panel(_root, "UnitUpgradeDrawer");
            _drawer.GetComponent<BattleHudGraphic>().SetPanel("Drawer");
            _drawerTitle = Label(_drawer, "Heading", 19, Color.white, TextAnchor.MiddleCenter);
            _drawerTitle.font = _displayFont != null ? _displayFont : _font;
            _drawerClose = Container(_drawer, "CloseDrawer");
            var closeHit = _drawerClose.gameObject.AddComponent<Image>();
            closeHit.color = Color.clear;
            var close = _drawerClose.gameObject.AddComponent<Button>();
            close.targetGraphic = closeHit;
            close.onClick.AddListener(() => { _drawerOpen = false; RefreshDrawer(); });
            _drawerWell = Panel(_drawer, "ReserveWell", false);
            _drawerWell.GetComponent<BattleHudGraphic>().PortraitWell = true;
            _drawerNumber = Label(_drawerWell, "ReserveNumber", 24, BattleHudGraphic.Cyan, TextAnchor.MiddleCenter);
            _drawerPortrait = Container(_drawer, "UnitPortrait").gameObject.AddComponent<Image>();
            _drawerPortrait.preserveAspect = true;
            _drawerPortrait.raycastTarget = false;
            _mutationEffect = Label(_drawer, "DnaEffect", 13, BattleHudGraphic.Cyan);
            _mutationEffect.supportRichText = true;
            _normalPreview = Label(_drawer, "NormalPreview", 15, Color.white);
            _mythicPreview = Label(_drawer, "MythicPreview", 15, new Color32(255,206,235,255));
            _mutationDetail = Label(_drawer, "MutationDetail", 15, Color.white);
            _previous = MakeButton(_drawer, "PreviousMythic", () => _controller?.SelectMythic(-1)); Caption(_previous, "‹");
            _next = MakeButton(_drawer, "NextMythic", () => _controller?.SelectMythic(1)); Caption(_next, "›");
            _mutation = MakeButton(_drawer, "MutationAction", () => _controller?.OnClickMutation());
            _normal = MakeButton(_drawer, "NormalResonance", () => _controller?.OnClickResonance(CanonicalResonanceTrack.NORMAL));
            _mythic = MakeButton(_drawer, "MythicResonance", () => _controller?.OnClickResonance(CanonicalResonanceTrack.MYTHIC));
            BuildAugment();
            _built = true;
            Render(_state);
        }

        // Reserve IDs remain playable. Never borrow a different unit's face or imply a DNA lock.
        private static string ReserveNumber(long id) => id switch { 45 => "45", 46 => "46", _ => "" };

        private void BindSelectionPortrait(long id)
        {
            if (id == _portraitId) return;
            _portraitId = id;
            var previous = _portraitSprite;
            _portraitSprite = id is >= 1 and <= 28 ? BattleRosterArt.CreatePreview(id)
                : BattleRosterArt.CreateAugmentPortrait(id);
            _selectionPortrait.sprite = _portraitSprite;
            _selectionPortrait.enabled = _portraitSprite != null;
            _selectionNumber.text = _portraitSprite == null ? ReserveNumber(id) : "";
            _portraitWell.gameObject.SetActive(_portraitSprite != null || _selectionNumber.text.Length > 0);
            Release(previous);
        }

        public void Render(DisplayState state)
        {
            var previous = _state;
            _state = state ?? new DisplayState(); if (!_built) return;
            CheckUnitSelection(previous);
            if (!_state.MatchesMutation(previous)) _mutation.CancelPress();
            if (!_state.MatchesUpgrade(previous, CanonicalResonanceTrack.NORMAL)) _normal.CancelPress();
            if (!_state.MatchesUpgrade(previous, CanonicalResonanceTrack.MYTHIC)) _mythic.CancelPress();
            _map.text = MapCaption(_state.Map);
            // The display face only contains the approved fixed labels, never arbitrary names.
            _map.font = _map.text == "해왕성" && _displayFont != null ? _displayFont : _font;
            BindSelectionPortrait(string.IsNullOrEmpty(_state.SelectionDetail) ? 0 : _state.SelectionAlienId);
            _selectionDetail.text = _state.SelectionDetail;
            _selectionDna.text = _state.SelectionDna;
            bool actionChanged = _selectionAction.text != _state.SelectionAction;
            _selectionAction.text = _state.SelectionAction;
            bool noticeOnly = string.IsNullOrEmpty(_state.SelectionDetail) && !string.IsNullOrEmpty(_state.SelectionAction);
            if (actionChanged || _noticeOnly != noticeOnly)
            {
                _noticeOnly = noticeOnly;
                if (_layoutReady) LayoutSelection();
            }
            if (_selectionSpec != _state.SelectionSpec)
            {
                _selectionSpec = _state.SelectionSpec;
                _highlights = MutationHighlights(_selectionSpec);
            }
            _selectionEffects.text = _state.SelectionLocked ? "봉인 · 효과 미적용" :
                _selectionSpec != null ? _highlights : "";
            _wave.text = "WAVE " + _state.Wave.ToString("00"); _status.text = _state.Status;
            bool bossVisible = _state.Match == MatchState.RUNNING && _state.BossActive && _state.BossHpPercent > 0;
            if (_bossMeter.gameObject.activeSelf != bossVisible) _bossMeter.gameObject.SetActive(bossVisible);
            if (bossVisible) _bossMeter.SetCount(_state.BossHpPercent, 100, new Color32(255,159,84,255));
            _wave.color = _state.BossActive ? new Color32(255,181,106,255) : new Color32(255,244,224,255);
            _status.color = _state.BossActive ? new Color32(255,216,143,255) : new Color32(177,217,230,255);
            UpdateSignal();
            BindProfile(_localProfile, _state.LocalProfile);
            BindProfile(_otherProfile, _state.OtherInactive ? -1 : _state.OtherProfile);
            _localIdentity.text = _state.LocalIdentity; _otherIdentity.text = _state.OtherIdentity;
            _localCount.text = _state.LocalCount; _otherCount.text = _state.OtherCount;
            _localCount.color=_state.LocalCountColor; _otherCount.color=_state.OtherCountColor;
            _localMeter.SetCount(_state.LocalAlive, _state.MonsterLimit, _state.LocalCountColor);
            _otherMeter.SetCount(_state.OtherInactive ? 0 : _state.OtherAlive, _state.MonsterLimit, _state.OtherCountColor);
            _otherIdentity.color=_state.OtherInactive?new Color(.42f,.52f,.59f):new Color(.79f,.85f,.88f);
            RenderConsole();
            _mutationDetail.text = _state.MutationDetail;
            _mutationEffect.text = _state.MutationEffect;
            _mutationEffect.color = _state.MutationLocked ? new Color32(255,191,138,255) : BattleHudGraphic.Cyan;
            _normalPreview.text = _state.NormalPreview;
            _mythicPreview.text = _state.MythicPreview;
            Caption(_mutation, _state.MutationAction); _mutation.interactable = _state.CanMutate;
            _previous.interactable = _next.interactable = _state.CanSelectMythic;
            Caption(_normal, _state.NormalResonance); _normal.interactable = _state.CanNormalResonance;
            Caption(_mythic, _state.MythicResonance); _mythic.interactable = _state.CanMythicResonance;
            if (_state.IsSpectating || _state.Match != MatchState.RUNNING || _state.ChoiceActive)
                _drawerOpen = false;
            RenderAugment();
            _mutationTab.interactable = _resonanceTab.interactable = CanOpenDrawer;
            RefreshDrawer();
            foreach(Button button in _buttons)
                button.GetComponentInChildren<Text>(true).color = !button.interactable ? new Color(.43f,.55f,.62f) : Color.white;
        }

        // The approved strip shows at most two highlights. Values come from the current battle snapshot.
        public static string MutationHighlights(CanonicalMutationSpec spec)
        {
            if (spec == null || !spec.Enabled) return string.Empty;
            static string Delta(float multiplier)
            {
                int percent = Mathf.RoundToInt((multiplier - 1f) * 100);
                if (percent == 0) return "0%";
                return percent > 0 ? $"<color=#72F7DE>+{percent}%</color>" : $"<color=#FFABA7>-{-percent}%</color>";
            }
            return spec.MutationType switch
            {
                "OBESE" => $"사거리 {Delta(spec.RangeMultiplier)}   공격속도 {Delta(spec.AttackSpeedMultiplier)}",
                "GIANT" => $"공격력 {Delta(spec.AttackMultiplier)}   광역 {spec.SplashDamageMultiplier:0%}",
                "BERSERK" => $"공격력 {Delta(spec.AttackMultiplier)}   보스 {spec.BossDamageMultiplier:0.##}배",
                "SWIFT" => $"공격속도 {Delta(spec.AttackSpeedMultiplier)}",
                "TOXIC" => $"독 피해 {spec.DotDamageMultiplier:0%} × {spec.DotTickCount}회",
                "GREEDY" => $"적중 시 +{spec.GoldPerHit} G",
                "FROZEN" => $"감속 {1f - spec.SlowMultiplier:0%}   {spec.SlowDurationSeconds:0.##}초",
                "BLANK" => "효과 없음",
                _ => string.Empty
            };
        }

        private string _highlights = "";
        private void UpdateSignal()
        {
            bool session = _state.SessionId != _lastSession;
            bool result = _state.Match is MatchState.CLEARED or MatchState.FAILED;
            string message = null;
            if (!session && result && _state.Match != _lastMatch)
                message = _state.Match == MatchState.CLEARED ? "전투 클리어" : "전투 실패";
            else if (_state.Match == MatchState.RUNNING && !_state.IsSpectating)
            {
                if (session && _state.Wave == 1) message = "WAVE  01   /   전투 시작";
                else if (!session && _state.BossActive && !_lastBoss) message = "BOSS   /   보스 등장";
                else if (!session && _state.Wave > _lastWave && (_lastWave > 0 || _state.Wave == 1))
                    message = _state.Wave == 1 ? "WAVE  01   /   전투 시작" : $"WAVE  {_state.Wave:00}";
            }
            _lastWave = _state.Wave;
            _lastMatch = _state.Match;
            _lastBoss = _state.BossActive;
            _lastSession = _state.SessionId;
            if (_state.ChoiceActive || (session && message == null) || _state.IsSpectating && !result)
            {
                _signal.gameObject.SetActive(false);
                return;
            }
            if (message == null) return;
            _signalText.text = message;
            _signalText.color = _state.Match == MatchState.FAILED || _state.BossActive
                ? new Color32(255,169,107,255) : BattleHudGraphic.Cyan;
            _signalStart = Time.unscaledTime;
            PositionSignal();
            _signal.gameObject.SetActive(true);
            AnimateSignal();
        }

        private void PositionSignal()
        {
            _signal.anchoredPosition = _lastMatch is MatchState.CLEARED or MatchState.FAILED
                ? _layout.World.center : _layout.Selection.center;
        }

        private void AnimateSignal()
        {
            if (!_signal.gameObject.activeSelf) return;
            float t = (Time.unscaledTime - _signalStart) / 1.18f;
            if (t >= 1f) { _signal.gameObject.SetActive(false); return; }
            _signalFade.alpha = Mathf.SmoothStep(0f, 1f, t * 9f) * Mathf.SmoothStep(1f, 0f, (t-.65f)/.35f);
            _signal.localScale = Vector3.one * Mathf.SmoothStep(.92f, 1f, t*6f);
        }

        private bool CanOpenDrawer => _state.Match == MatchState.RUNNING &&
            !_state.IsSpectating && !_state.ChoiceActive && !_modalOpen;

        private void ToggleDrawer(bool mutation)
        {
            if (!CanOpenDrawer) return;
            _developmentDrawer=-1; _developmentInputRect=default;
            _drawerOpen = !_drawerOpen || _mutationTabSelected != mutation;
            _mutationTabSelected = mutation; RefreshDrawer();
        }

        private static string MapCaption(string map) => map switch
        {
            "NEPTUNE" => "해왕성", "URANUS" => "천왕성", "SATURN" => "토성",
            "JUPITER" => "목성", "MARS" => "화성", "EARTH" => "지구",
            "VENUS" => "금성", "MERCURY" => "수성", "SUN" => "태양",
            "DAILY_CULTIVATION_ZONE" => "배양 구역", "DAILY_MUTATION_LAB" => "변이 연구소",
            null or "" => "행성 확인 중", _ => map
        };

        private void RefreshDrawer()
        {
            _drawer.gameObject.SetActive(_drawerOpen && !_modalOpen);
            _selectionCard.gameObject.SetActive(!_drawerOpen && !_state.ChoiceActive && !_state.IsSpectating
                && (!string.IsNullOrEmpty(_state.SelectionDetail) || !string.IsNullOrEmpty(_state.SelectionAction)));
            // Consume the transition even when its strip is busy. Closing a drawer must not replay it.
            if (_signal.gameObject.activeSelf && _lastMatch == MatchState.RUNNING
                && (_selectionCard.gameObject.activeSelf || _drawerOpen || _modalOpen || _developmentDrawer >= 0))
                _signal.gameObject.SetActive(false);
            RefreshUnitCard();
            bool dna = _mutationTabSelected, enhance = !dna;
            _drawerTitle.text = dna ? "생체변이" : "전투 강화";
            if (_drawerOpen && dna && _mutationPortraitId != _state.MutationAlienId)
            {
                Release(_mutationSprite);
                _mutationPortraitId = _state.MutationAlienId;
                _mutationSprite = BattleRosterArt.CreateAugmentPortrait(_mutationPortraitId);
            }
            _drawerPortrait.sprite = dna ? _mutationSprite : null;
            _drawerPortrait.enabled = _drawerPortrait.sprite != null;
            long drawerId = dna ? _state.MutationAlienId : 0;
            _drawerNumber.text = _drawerPortrait.enabled ? "" : ReserveNumber(drawerId);
            _drawerWell.gameObject.SetActive(_drawerNumber.text.Length > 0);
            _normalPreview.gameObject.SetActive(enhance);
            _mythicPreview.gameObject.SetActive(enhance);
            _mutationEffect.gameObject.SetActive(dna);
            Color inactive = _state.IsSpectating ? new Color(.43f,.55f,.62f) : Color.white;
            _mutationLabel.color = _drawer.gameObject.activeSelf && dna ? BattleHudGraphic.Cyan : inactive;
            _resonanceLabel.color = _drawer.gameObject.activeSelf && enhance ? BattleHudGraphic.Cyan : inactive;
            _mutationDetail.gameObject.SetActive(dna); _previous.gameObject.SetActive(dna); _next.gameObject.SetActive(dna);
            _mutation.gameObject.SetActive(dna); _normal.gameObject.SetActive(enhance); _mythic.gameObject.SetActive(enhance);
        }

        public void ApplyLayoutForScreen(int width, int height, Rect safeArea, Camera camera)
        {
            if (!_built || !_visible) return;
            if(_layoutReady && _layoutWidth==width && _layoutHeight==height && _layoutSafeArea==safeArea)
            { ApplyCameraViewport(camera); return; }
            _layoutWidth=width; _layoutHeight=height; _layoutSafeArea=safeArea; _layoutReady=true;
            _layout = BattleHudLayout.Calculate(width, height, safeArea);
            Place(_header, _layout.Header); Place(_footer, _layout.Footer); Place(_worldFrame, _layout.World);
            Place(_drawer, _layout.Drawer); Place(_modal, _layout.Modal); Place(_shade, new Rect(0,0,width,height));
            float s = _layout.Scale;
            LayoutBridge();
            float dw = _layout.Drawer.width, dh = _layout.Drawer.height;
            Local(_drawerTitle.rectTransform, dw*.37f, dh*.78f, dw*.26f, dh*.17f);
            Local(_drawerClose, dw*.85f, dh*.74f, dw*.13f, dh*.26f);
            Local(_drawerPortrait.rectTransform, dw*.196f, dh*.39f, dw*.158f, dh*.34f);
            float badge = Mathf.Min(dw*.158f, dh*.34f);
            Local(_drawerWell, dw*.275f - badge*.5f, dh*.56f - badge*.5f, badge, badge);
            Local(_drawerNumber.rectTransform, 0, 0, badge, badge);
            Local(_mutationDetail.rectTransform, dw*.369f, dh*.504f, dw*.435f, dh*.24f);
            Local(_mutationEffect.rectTransform, dw*.369f, dh*.37f, dw*.44f, dh*.14f);
            float sw = Mathf.Min(240*s, _layout.Selection.width*.76f);
            Local(_signal, 0, 0, sw, 36*s);
            _signal.pivot = new Vector2(.5f, .5f);
            PositionSignal();
            Local(_signalText.rectTransform, 4*s, 0, sw-8*s, 36*s);
            Local(_previous.transform as RectTransform, dw*.06f, dh*.427f, dw*.13f, dh*.25f);
            Local(_next.transform as RectTransform, dw*.81f, dh*.427f, dw*.13f, dh*.25f);
            Local(_mutation.transform as RectTransform, dw*.15f, dh*.125f, dw*.7f, dh*.235f);
            Local(_normalPreview.rectTransform, dw*.074f, dh*.435f, dw*.578f, dh*.278f);
            Local(_mythicPreview.rectTransform, dw*.074f, dh*.127f, dw*.578f, dh*.278f);
            Local(_normal.transform as RectTransform, dw*.665f, dh*.454f, dw*.272f, dh*.235f);
            Local(_mythic.transform as RectTransform, dw*.665f, dh*.146f, dw*.272f, dh*.235f);
            LayoutAugment(s);
            foreach (Text text in _root.GetComponentsInChildren<Text>(true))
            {
                if (text.transform.IsChildOf(_unitCard)) continue;
                text.resizeTextForBestFit=true;
                text.resizeTextMinSize=Mathf.Max(8, Mathf.RoundToInt(9*s));
                text.resizeTextMaxSize=Mathf.Max(text.resizeTextMinSize, Mathf.RoundToInt(text.fontSize*s));
            }
            // Longer player IDs and Korean warning prefixes need the full width of their wells.
            int minimum = Mathf.Max(6, Mathf.FloorToInt(7*s));
            _localIdentity.resizeTextMinSize = _otherIdentity.resizeTextMinSize = minimum;
            _localCount.resizeTextMinSize = _otherCount.resizeTextMinSize = minimum;
            LayoutSelection();
            LayoutConsole();
            ApplyCameraViewport(camera);
            RefreshUnitCard();
        }

        private void LayoutSelection()
        {
            Rect area = _layout.Selection;
            Local(_selectionCard, area.x - _layout.World.x, area.y - _layout.World.y, area.width, area.height);
            float x = area.width / 390f, y = area.height / 62f;
            Local(_portraitWell, 14*x, 8*y, 46*x, 46*y);
            Local(_selectionPortrait.rectTransform, -2*x, -2*y, 50*x, 50*y);
            Local(_selectionNumber.rectTransform, 0, 0, 46*x, 46*y);
            Local(_selectionDetail.rectTransform, 73*x, 32*y, 153*x, 23*y);
            _selectionAction.alignment = _noticeOnly ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            Local(_selectionAction.rectTransform, (_noticeOnly ? 73 : 228)*x, 32*y, (_noticeOnly ? 294 : 139)*x, 23*y);
            _mergeIcon.enabled = !_noticeOnly && _mergeIcon.texture != null
                && _selectionAction.text.StartsWith("합성 가능 ", StringComparison.Ordinal);
            if (_mergeIcon.enabled)
            {
                float labelWidth = AmountWidth(_selectionAction, 120*x);
                Local(_mergeIcon.rectTransform, 349*x - labelWidth, 36.5f*y, 15*x, 14*y);
            }
            Local(_selectionDna.rectTransform, 73*x, 7*y, 77*x, 22*y);
            Local(_selectionEffects.rectTransform, 154*x, 7*y, 213*x, 22*y);
        }

        private static BattleHudMeter Meter(Transform parent, string name = "MonsterMeter")
        {
            var meter = Container(parent, name).gameObject.AddComponent<BattleHudMeter>();
            meter.raycastTarget = false;
            return meter;
        }

        private static void BindProfile(RawImage image, int index)
        {
            image.enabled = image.texture != null && (uint)index < 4u;
            if (!image.enabled) return;
            image.uvRect = new Rect((index % 2) * .5f, (1 - index / 2) * .5f, .5f, .5f);
        }

        private void LayoutBridge()
        {
            // The art has 504 x 116 design units. Reserve the portrait wells for the two team badges.
            float width = Mathf.Min(_layout.Header.width, 390 * _layout.Scale);
            float dx = (_layout.Header.width - width) * .5f;
            float x = width / 504f, y = _layout.Header.height / 116f;
            Local(_bridge.rectTransform, dx, 0, width, _layout.Header.height);
            float side = Mathf.Min(41*x, 41*y);
            Local(_localProfile.rectTransform, dx + 42*x - side*.5f, 54*y - side*.5f, side, side);
            Local(_otherProfile.rectTransform, dx + 462*x - side*.5f, 54*y - side*.5f, side, side);
            Local(_map.rectTransform, dx + 187*x, 72*y, 130*x, 25*y);
            Local(_wave.rectTransform, dx + 191*x, 40*y, 122*x, 31*y);
            Local(_status.rectTransform, dx + 182*x, 15*y, 140*x, 24*y);
            Local(_bossMeter.rectTransform, dx + 200*x, 11*y, 104*x, 4*y);
            PlacePlayer(_localCard, _localIdentity, _localCount, _localMeter, 76);
            PlacePlayer(_otherCard, _otherIdentity, _otherCount, _otherMeter, 343);

            void PlacePlayer(RectTransform card, Text identity, Text count, BattleHudMeter meter, float start)
            {
                Local(card, dx + start*x, 22*y, 85*x, 65*y);
                Local(identity.rectTransform, 0, 39*y, 85*x, 25*y);
                Local(count.rectTransform, 0, 14*y, 85*x, 23*y);
                Local(meter.rectTransform, 2*x, 5*y, 81*x, 6*y);
            }
        }

        private void ApplyCameraViewport(Camera camera)
        {
            if (camera == null || !camera.orthographic) return;
            if(Application.isPlaying)_quality?.BeginScope(camera);
            if (_cameraCaptured && _camera != camera)
            {
                if (_camera != null) _camera.rect = _originalCameraRect;
                _cameraCaptured = false;
            }
            if (!_cameraCaptured)
            { _camera = camera; _originalCameraRect = camera.rect; _cameraCaptured = true; }
            Rect fullScreen = new(0,0,1,1);
            if(camera.rect!=fullScreen)camera.rect=fullScreen;
        }

        public static bool BlocksWorldInput(Vector2 screenPosition)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Vector2 guiPosition = new(screenPosition.x,Screen.height-screenPosition.y);
            if(HasActiveHud && (DevelopmentToggleRect(0).Contains(guiPosition) || DevelopmentToggleRect(1).Contains(guiPosition))) return true;
            if (_developmentDrawer >= 0 && _developmentInputRect.Contains(guiPosition)) return true;
#endif
            foreach (BattleHudPresentation hud in Active)
                if (hud != null && hud._visible && (hud._layout.BlocksWorld(screenPosition, hud._drawerOpen, hud._modalOpen)
                    || hud._unitCard.gameObject.activeSelf && hud._unitRect.Contains(screenPosition))) return true;
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            if(_uiEvents!=events||_uiPointer==null){_uiEvents=events;_uiPointer=new PointerEventData(events);}
            _uiPointer.Reset();_uiPointer.position=screenPosition;UiHits.Clear();
            foreach(BaseRaycaster raycaster in RaycasterManager.GetRaycasters())
                if(raycaster is GraphicRaycaster graphic && graphic.isActiveAndEnabled)
                { graphic.Raycast(_uiPointer,UiHits);if(UiHits.Count>0)return true; }
            return false;
        }

        public static bool AllowsCommands(bool runnerRunning, MatchState match, PlayerBattleState player)
            => runnerRunning && match == MatchState.RUNNING && player == PlayerBattleState.ACTIVE;

        public static void SuppressWorldMarker(Renderer renderer)
        {
            if(renderer==null)return;
            foreach(BattleHudPresentation hud in Active)
            {
                if(hud==null || !hud._visible || renderer.gameObject.scene!=hud.gameObject.scene)continue;
                if(!hud._debugLabels.ContainsKey(renderer))hud._debugLabels.Add(renderer,renderer.enabled);
                renderer.enabled=false;
                return;
            }
        }

        public static Rect DevelopmentToggleRect(int index)
        {
            foreach (BattleHudPresentation hud in Active)
                if (hud != null && hud._visible) return new Rect(hud._layout.World.x+12+index*154, Screen.height-hud._layout.World.yMax+8, 148, 28);
            return new Rect(12+index*154, 12, 148, 28);
        }
        public static Rect DevelopmentDrawerRect(float preferredWidth, float preferredHeight)
        {
            Rect toggle = DevelopmentToggleRect(0);
            float height = Mathf.Min(preferredHeight,Screen.height-toggle.yMax-24);
            foreach(BattleHudPresentation hud in Active) if(hud!=null && hud._visible) height=Mathf.Min(height,hud._layout.World.height-50);
            return new Rect(toggle.x,toggle.yMax+8,Mathf.Min(preferredWidth,Screen.width-toggle.x-12),Mathf.Max(80,height));
        }
        public static bool ToggleDevelopmentDrawer(int index)
        {
            _developmentDrawer = _developmentDrawer == index ? -1 : index;
            _developmentInputRect=default;
            if(_developmentDrawer>=0)
                foreach(BattleHudPresentation hud in Active)
                    if(hud!=null && hud._visible) { hud._drawerOpen=false; hud.RefreshDrawer(); }
            return _developmentDrawer==index;
        }
        public static bool IsDevelopmentDrawerOpen(int index) => _developmentDrawer == index;
        public static void RegisterDevelopmentInput(Rect rect) { _developmentInputRect=rect; }

        private RectTransform Panel(Transform parent, string name, bool blocks = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(BattleHudGraphic)); go.transform.SetParent(parent,false);
            var frame = go.GetComponent<BattleHudGraphic>(); frame.raycastTarget = blocks; frame.color = Color.white;
            frame.Flat=name!="TacticalFrame";
            return (RectTransform)go.transform;
        }
        private static RectTransform Container(Transform parent,string name)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            return (RectTransform)go.transform;
        }
        private Text Label(Transform parent, string name, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)); go.transform.SetParent(parent,false);
            Text text = go.GetComponent<Text>(); text.font = _font; text.fontSize = size; text.fontStyle = FontStyle.Normal;
            text.color = color; text.alignment = anchor; text.raycastTarget = false; text.supportRichText = false;
            return text;
        }
        private void BuildConsole()
        {
            _footer = Container(_root, "BattleControls");
            _kidnapIdle = ConsoleArt(_footer, "KidnapIdle", "Orbit/KidnapIdle");
            _kidnapReady = ConsoleArt(_footer, "KidnapReady", "Orbit/KidnapReady");
            // Upper strip is the console. The middle swatch supplies the augment keys.
            _kidnapIdle.uvRect = _kidnapReady.uvRect = new Rect(0, 232f / 320f, 1, 88f / 320f);
            _wallet = WalletPart("WalletChip", 68, 184);
            _walletLineLeft = WalletPart("GoldRuleLeft", 0, 68);
            _walletLineRight = WalletPart("GoldRuleRight", 252, 68);
            _goldCoin = ConsoleArt(_footer, "GoldCoin", "KidnapCoin");
            _gold = Label(_footer, "BattleGold", 19, new Color32(255,243,217,255), TextAnchor.MiddleCenter);
            _gold.font = _displayFont != null ? _displayFont : _numberFont;
            _gold.fontSize = 16;
            _kidnap = ConsoleButton("Kidnap", BattleConsoleHitArea.Region.Kidnap,
                () => _controller?.OnClickKidnap(), "왹져 납치", out _kidnapTitle);
            _kidnapTitle.font = _displayFont != null ? _displayFont : _font;
            _kidnapTitle.fontSize = 26;
            _kidnapPrice = Label(_kidnap.transform, "Price", 16, Color.white, TextAnchor.MiddleCenter);
            _priceCoin = ConsoleArt(_kidnap.transform, "PriceCoin", "KidnapCoin");
            _mutationTab = ConsoleButton("MutationTab", BattleConsoleHitArea.Region.Mutation,
                () => ToggleDrawer(true), "생체변이", out _mutationLabel);
            _resonanceTab = ConsoleButton("ResonanceTab", BattleConsoleHitArea.Region.Upgrade,
                () => ToggleDrawer(false), "강화", out _resonanceLabel);
            if (_displayFont != null) _mutationLabel.font = _resonanceLabel.font = _displayFont;
        }

        private static RawImage ConsoleArt(Transform parent, string name, string resource)
        {
            RawImage image = Container(parent, name).gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("Battle/Presentation/" + resource);
            image.raycastTarget = false;
            if (image.texture == null)
            {
                image.enabled = false;
                Debug.LogWarning("[BattleHud] Missing console art: " + resource);
            }
            return image;
        }

        private RectTransform WalletPart(string name, float start, float width)
        {
            RawImage part = ConsoleArt(_footer, name, "Orbit/HudWallet");
            part.uvRect = new Rect(start / 320f, 0, width / 320f, 1);
            return part.rectTransform;
        }

        private Button ConsoleButton(string name, BattleConsoleHitArea.Region region, Action click, string caption, out Text label)
        {
            RectTransform rect = Container(_footer, name);
            var hit = rect.gameObject.AddComponent<BattleConsoleHitArea>();
            hit.Bind(_kidnapIdle.rectTransform, region);
            label = Label(rect, "Label", 14, Color.white, TextAnchor.MiddleCenter);
            label.text = caption;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            button.onClick.AddListener(() => click());
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.selectedColor = colors.disabledColor = Color.white;
            colors.pressedColor = new Color(.62f,.82f,.92f);
            colors.fadeDuration = .06f;
            button.colors = colors;
            return button;
        }

        private void RenderConsole()
        {
            bool showPrice = _state.KidnapCost > 0 || _state.CanKidnap || _state.KidnapCoolingDown;
            string price = showPrice ? _state.KidnapCost.ToString("N0") + " G" : "—";
            string gold = GoldAmount(_state.Gold);
            if (_kidnapPrice.text != price || _gold.text != gold)
            {
                _gold.text = gold;
                _kidnapPrice.font = showPrice ? _numberFont : _font;
                _kidnapPrice.text = price;
                _priceCoin.enabled = showPrice && _priceCoin.texture != null;
                if (_layoutReady) LayoutAmounts();
            }

            // A brief input cooldown is not a change in affordability. Never restart the
            // transition on the controller's periodic refresh. All real locks act immediately.
            bool available = !_state.IsSpectating && !_state.ChoiceActive;
            _kidnap.interactable = available && _state.CanKidnap;
            _showReady = available && (_state.CanKidnap || _state.KidnapCoolingDown) && _kidnapReady.texture != null;
            if (!_showReady || !Application.isPlaying) _readyBlend = _showReady ? 1f : 0f;
            PaintKidnap();
        }

        private static Color ConsoleInk(bool bright) =>
            bright ? new Color32(4,24,44,255) : new Color32(241,255,255,255);

        private void PaintKidnap()
        {
            float fill = Mathf.SmoothStep(0f, 1f, _readyBlend);
            _kidnapReady.color = new Color(1,1,1,fill);
            bool bright = fill >= .44f;
            _kidnapTitle.color = bright ? new Color32(255,245,225,255) : new Color32(180,198,214,255);
            _kidnapPrice.color = bright ? new Color32(255,221,133,255)
                : _state.KidnapGoldShort ? new Color32(255,172,167,255) : new Color32(255,227,158,255);
        }

        private void LayoutConsole()
        {
            float s = _layout.Scale;
            float width = Mathf.Min(_layout.Footer.width, 378 * s);
            float height = Mathf.Max(44, width * 88 / 496);
            float x = (_layout.Footer.width - width) * .5f;
            Local(_kidnapIdle.rectTransform, x, 0, width, height);
            Local(_kidnapReady.rectTransform, x, 0, width, height);
            float wing = width * .27f;
            Local((RectTransform)_mutationTab.transform, x, 0, wing, height);
            Local((RectTransform)_kidnap.transform, x + wing, 0, width - wing * 2, height);
            Local((RectTransform)_resonanceTab.transform, x + width - wing, 0, wing, height);
            _mutationTab.GetComponent<BattleConsoleHitArea>().Fit(width);
            _kidnap.GetComponent<BattleConsoleHitArea>().Fit(width);
            _resonanceTab.GetComponent<BattleConsoleHitArea>().Fit(width);
            Local(_mutationLabel.rectTransform, width * .066f, height * .105f, width * .194f, height * .303f);
            Local(_resonanceLabel.rectTransform, width * .012f, height * .105f, width * .19f, height * .303f);
            Local(_kidnapTitle.rectTransform, width * .05f, height * .42f, width * .36f, height * .415f);
            LayoutAmounts();
        }

        private void LayoutAmounts()
        {
            float s = _layout.Scale;
            float mid = _layout.Footer.width * .5f;
            float walletY = _layout.Footer.height - 29*s;
            float goldWidth = AmountWidth(_gold, 152*s);
            float coinAndGap = _goldCoin.enabled ? 26*s : 0;
            float walletWidth = Mathf.Min(_layout.Footer.width, Mathf.Max(134*s, goldWidth + coinAndGap + 20*s));
            float walletX = mid - walletWidth * .5f;
            float lineWidth = Mathf.Clamp(walletX, 0, 54*s);
            Local(_wallet, walletX, walletY, walletWidth, 29*s);
            Local(_walletLineLeft, walletX - lineWidth, walletY, lineWidth, 29*s);
            Local(_walletLineRight, walletX + walletWidth, walletY, lineWidth, 29*s);
            Local(_goldCoin.rectTransform, mid - (goldWidth + coinAndGap) * .5f, walletY + 4*s, 21*s, 21*s);
            Local(_gold.rectTransform, mid - (goldWidth - coinAndGap) * .5f, walletY, goldWidth, 29*s);

            Rect face = ((RectTransform)_kidnap.transform).rect;
            coinAndGap = _priceCoin.enabled ? 20*s : 0;
            float priceWidth = AmountWidth(_kidnapPrice, face.width * .9f - coinAndGap);
            float left = (face.width - priceWidth - coinAndGap) * .5f;
            Local(_priceCoin.rectTransform, left, face.height * .254f - 8*s, 16*s, 16*s);
            Local(_kidnapPrice.rectTransform, left + coinAndGap, face.height * .094f, priceWidth, face.height * .32f);
        }

        private static float AmountWidth(Text label, float limit)
        {
            var settings = label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.fontSize = label.resizeTextMaxSize;
            float width = label.cachedTextGeneratorForLayout.GetPreferredWidth(label.text, settings) / label.pixelsPerUnit;
            return Mathf.Min(limit, Mathf.Ceil(width) + 2);
        }

        private sealed class AugmentCard
        {
            public Button Button;
            public RectTransform Bay;
            public Image Portrait;
            public RectTransform ReserveWell;
            public Text Name, Emblem, Number, Concept, Action;
            public long Id;
            public bool MutationLocked;
        }

        private Button AugmentButton(string key, int index)
        {
            var rect = Container(_modal, key);
            var plate = rect.gameObject.AddComponent<BattleAugmentPlate>();
            plate.IsReroll = index < 0;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = colors.disabledColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.58f,.76f,.95f);
            colors.fadeDuration = .05f;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (!plate.AcceptRelease || !button.interactable) return;
                if (index == -1) _controller?.OnClickMythicReroll();
                else _controller?.OnClickMythicChoice(index);
            });
            return button;
        }

        private void BuildAugment()
        {
            _shade = Panel(_root, "ChoiceInputBlocker");
            _shade.GetComponent<BattleHudGraphic>().color = new Color(.18f,.20f,.4f,.77f);
            _modal = Panel(_root, "MythicChoiceModal");
            _modal.GetComponent<BattleHudGraphic>().Augment = BattleHudGraphic.AugmentSurface.Window;
            _modal.GetComponent<BattleHudGraphic>().SetPanel("Window");
            for (int i = 0; i < _choices.Length; i++)
            {
                var bay = Panel(_modal, "Bay"+i, false);
                bay.GetComponent<BattleHudGraphic>().Augment = BattleHudGraphic.AugmentSurface.Bay;
                bay.GetComponent<BattleHudGraphic>().SetPanel("Bay");
                _choices[i] = new AugmentCard { Bay = bay };
            }
            _choiceTitle = Label(_modal,"Title",22,Color.white,TextAnchor.MiddleCenter);
            _choiceTitle.text = "미스틱 증강";
            _choiceHint = Label(_modal,"Hint",13,new Color32(195,218,246,255));
            _timer = Label(_modal,"Countdown",19,Color.white,TextAnchor.MiddleRight);
            _timeBar = Meter(_modal);
            _timeBar.name = "CountdownTrack";
            _timeBar.FitInside = true;
            for (int i = 0; i < 3; i++)
            {
                var card = _choices[i];
                card.Button = AugmentButton("Choice"+i, i);
                Transform root = card.Button.transform;
                card.Number = Label(root,"Order",13,new Color32(151,231,255,255),TextAnchor.MiddleCenter);
                card.Number.text = $"0{i+1}";
                card.Portrait = Container(root,"Portrait").gameObject.AddComponent<Image>();
                card.Portrait.raycastTarget = false;
                card.Portrait.preserveAspect = true;
                card.Portrait.enabled = false;
                card.ReserveWell = Panel(root, "ReserveWell", false);
                card.ReserveWell.GetComponent<BattleHudGraphic>().PortraitWell = true;
                card.ReserveWell.gameObject.SetActive(false);
                card.Emblem = Label(root,"Emblem",34,BattleHudGraphic.Cyan,TextAnchor.MiddleCenter);
                card.Name = Label(root,"Name",16,Color.white,TextAnchor.MiddleCenter);
                card.Concept = Label(root,"Concept",13,new Color32(175,206,240,255),TextAnchor.MiddleCenter);
                card.Action = Label(root,"Action",17,ConsoleInk(true),TextAnchor.MiddleCenter);
                card.Action.text = "선택";
            }
            _reroll = AugmentButton("Reroll", -1);
            _rerollTitle = Label(_reroll.transform, "Command", 16, Color.white, TextAnchor.MiddleCenter);
            _rerollTitle.text = "후보 리롤";
            _rerollLabel = Label(_reroll.transform, "Label", 15, Color.white, TextAnchor.MiddleCenter);
            _choiceGold = Label(_modal,"Gold",14,new Color32(255,225,168,255),TextAnchor.MiddleCenter);
            // One display face for Korean, numerals and fallback IDs, set once at construction.
            foreach (Text label in _modal.GetComponentsInChildren<Text>(true))
            {
                label.font = _displayFont != null ? _displayFont : _font;
                label.fontStyle = FontStyle.Normal;
            }
        }

        // The subhead is a visual identity from the roster, never a promise of a skill effect.
        private static string AugmentConcept(long id) => id switch
        {
            29 => "의식의 절단", 30 => "집중 포격", 31 => "군단 조종", 32 => "귀환 조종",
            33 => "약점 해석", 34 => "달잠", 35 => "독성 전염", 36 => "궤도 칼날",
            37 => "지진 충격파", 38 => "자력 집결", 39 => "비단 봉합", 40 => "중력 지배",
            41 => "오로라 환생", 42 => "일광 집속", 43 => "염동 충돌", 44 => "관통 포탄",
            45 or 46 => "단일 타격",
            _ => ""
        };

        private static void BindChoice(AugmentCard card, long id)
        {
            if (card.Id == id) return;
            card.Id = id;
            var old = card.Portrait.sprite;
            Sprite portrait = id is >= 29 and <= BattleRosterArt.Count ? BattleRosterArt.CreateAugmentPortrait(id) : null;
            card.Portrait.sprite = portrait;
            card.Portrait.enabled = portrait != null;
            Release(old);
            card.Name.text = id switch
            {
                0 => "",
                31 or 32 => "퍼펫티어",
                _ => BattleRosterArt.Label(id) ?? $"미스틱 {id}"
            };
            card.Emblem.text = portrait == null && id > 0 ? id.ToString() : "";
            card.ReserveWell.gameObject.SetActive(portrait == null && ReserveNumber(id).Length > 0);
            card.Concept.text = AugmentConcept(id);
            // The same button object is reused after a reroll. Discard any press on the old unit.
            ((BattleAugmentPlate)card.Button.targetGraphic).CancelPress();
        }

        private void PaintChoiceButton(Button button, Text caption, bool available)
        {
            button.interactable = available;
            var face = (BattleAugmentPlate)button.targetGraphic;
            // The underlying Kidnap control is locked while the reveal is up.
            // Share its art, but select the texture independently for each action.
            face.SetAvailable(available);
            face.texture = available ? _kidnapReady.texture : _kidnapIdle.texture;
            face.color = face.texture != null ? Color.white
                : available ? BattleHudGraphic.Cyan : BattleHudGraphic.Ink;
            caption.color = ConsoleInk(available);
        }

        private void RenderAugment()
        {
            bool open = _state.ChoiceActive && !_state.IsSpectating;
            if (!open && !_modalOpen && !_modal.gameObject.activeSelf) return;
            _modalOpen = open;
            _modal.gameObject.SetActive(open);
            _shade.gameObject.SetActive(open);
            bool available = open && _state.CanChoose && _state.HasThreeChoices && _state.ChoiceSeconds > 0;
            for (int i = 0; i < 3; i++)
            {
                var card = _choices[i];
                if (open && (card.Id != _state.ChoiceIds[i] || card.MutationLocked != _state.ChoiceMutationLocked[i]))
                {
                    card.MutationLocked = _state.ChoiceMutationLocked[i];
                    card.Number.text = _state.ChoiceIds[i] > 0 ? $"0{i+1} · {_state.ChoiceMutationHint(i)}" : $"0{i+1}";
                    card.Number.color = card.MutationLocked ? new Color32(255,220,143,255) : new Color32(151,231,255,255);
                }
                BindChoice(card, open ? _state.ChoiceIds[i] : 0);
                PaintChoiceButton(card.Button, card.Action, available);
            }
            if (!open)
            {
                _reroll.interactable = false;
                ((BattleAugmentPlate)_reroll.targetGraphic).CancelPress();
                return;
            }
            _choiceHint.text = _state.ActiveChoiceHint;
            _timer.text = $"{_state.ChoiceSeconds}초";
            _timer.color = _state.ChoiceSeconds <= 3 ? new Color32(255,153,133,255) : new Color32(117,239,255,255);
            _timeBar.SetCount(_state.ChoiceSeconds, _state.ChoiceDuration, _timer.color);
            _choiceGold.text = $"보유 골드   {GoldAmount(_state.Gold)} G";
            var rerollFace = (BattleAugmentPlate)_reroll.targetGraphic;
            bool canReroll = available && _state.CanReroll;
            if (_rerollLabel.text != _state.RerollDetail || !canReroll) rerollFace.CancelPress();
            _rerollLabel.text = _state.RerollDetail;
            _reroll.interactable = canReroll;
            rerollFace.SetAvailable(canReroll);
            _rerollTitle.color = canReroll ? Color.white : new Color32(151,176,197,255);
            _rerollLabel.color = !canReroll ? new Color32(173,190,209,255)
                : _state.RerollPrice > 0 ? new Color32(255,220,143,255) : new Color32(115,249,234,255);
        }

        private void LayoutAugment(float s)
        {
            float w = _layout.Modal.width, h = _layout.Modal.height;
            float gap = 6*s, pad = 20*s, cardWidth = (w-2*pad-2*gap)/3;
            float header = Mathf.Min(h*.23f, 99*s), footer = Mathf.Min(h*.23f, 98*s);
            float cardHeight = h-header-footer;
            Local(_choiceTitle.rectTransform,(w-144*s)*.5f,h-header*.49f,144*s,header*.39f);
            Local(_timer.rectTransform,w-pad-57*s,h-header*.818f,54*s,header*.30f);
            Local(_choiceHint.rectTransform,pad+3*s,h-header*.818f,w-2*pad-61*s,header*.30f);
            Local(_timeBar.rectTransform,pad+2*s,h-header*.926f,w-2*pad-4*s,4*s);
            for (int i=0;i<3;i++)
            {
                var card = _choices[i];
                var area = new Rect(pad+i*(cardWidth+gap),footer,cardWidth,cardHeight);
                Place(card.Bay,area);
                Place((RectTransform)card.Button.transform,area);
                void InCard(RectTransform rect, float y, float height, float margin)
                    => Local(rect,margin*s,y*cardHeight,cardWidth-2*margin*s,height*cardHeight);
                InCard(card.Number.rectTransform,.889f,.083f,11);
                float side = Mathf.Min(cardWidth - 10*s, .437f*cardHeight);
                float portraitY = .492f * cardHeight;
                Local(card.Portrait.rectTransform, (cardWidth-side)*.5f, portraitY, side, side);
                float well = side * .78f;
                Local(card.ReserveWell, (cardWidth-well)*.5f, portraitY+side*.11f, well, well);
                Local(card.Emblem.rectTransform, (cardWidth-well)*.5f, portraitY+side*.11f, well, well);
                InCard(card.Name.rectTransform,.379f,.105f,3);
                InCard(card.Concept.rectTransform,.257f,.106f,11);
                float offset = BattleAugmentPlate.ChoiceTextOffset*s;
                Local(card.Action.rectTransform,6*s,.031f*cardHeight,cardWidth-12*s-2*offset,.148f*cardHeight);
            }
            float actionWidth = w-2*pad, actionHeight = footer*.478f;
            float split = actionWidth*AugmentFrameMesh.RerollSplit;
            Local((RectTransform)_reroll.transform,pad,footer*.426f,actionWidth,actionHeight);
            Local(_rerollTitle.rectTransform,actionHeight*.74f,0,split-actionHeight,actionHeight);
            Local(_rerollLabel.rectTransform,split+12*s,actionHeight*.22f,actionWidth-split-24*s,actionHeight*.56f);
            Local(_choiceGold.rectTransform,(w-152*s)*.5f,footer*.168f,152*s,footer*.23f);
        }

        private BattleDrawerButton MakeButton(Transform parent, string name, Action click)
        {
            RectTransform rect = Panel(parent,name);
            rect.GetComponent<BattleHudGraphic>().SetPanel("PanelAction");
            var button = rect.gameObject.AddComponent<BattleDrawerButton>();
            button.targetGraphic = rect.GetComponent<BattleHudGraphic>();
            button.onClick.AddListener(() => click());
            _buttons.Add(button);
            ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1,1,1,1); colors.pressedColor = new Color(.7f,.9f,.95f); colors.disabledColor = new Color(.40f,.48f,.52f,.8f); button.colors = colors;
            Text text = Label(rect,"Label",18,Color.white,TextAnchor.MiddleCenter);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one; text.rectTransform.offsetMin = new Vector2(8,4); text.rectTransform.offsetMax = new Vector2(-8,-4);
            return button;
        }
        private static void Caption(Button button, string caption) { button.GetComponentInChildren<Text>(true).text = caption; }
        private static void Place(RectTransform rect, Rect pixelRect) { rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero; rect.anchoredPosition=pixelRect.position; rect.sizeDelta=pixelRect.size; }
        private static void Local(RectTransform rect, float x, float y, float width, float height) { if(rect!=null) Place(rect,new Rect(x,y,width,height)); }
        private static void Release(UnityEngine.Object owned) { if(owned==null)return; if(Application.isPlaying)Destroy(owned);else DestroyImmediate(owned); }
    }
}
