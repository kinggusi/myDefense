using UnityEngine;
using UnityEngine.UI;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using System;
using System.Collections.Generic;
using Unity.Profiling;

namespace MyDefense.Battle.Presentation
{
    /// <summary>
    /// Production Battle UI bridge. It never changes Gold locally; all spending
    /// is requested through BattleWaveStateAuthority and reflected from network state.
    /// </summary>
    public sealed class FusionBattleUiController : MonoBehaviour
    {
        [SerializeField] private Button _kidnapButton;
        [SerializeField] private Text _goldText;
        [SerializeField] private Text _costText;
        [SerializeField] private BattleRunnerLifecycle _runnerLifecycle;
        [SerializeField] private BattleWaveStateAuthority _stateAuthority;
        [SerializeField] private FusionKidnapBoardView _boardView;

        private float _nextAllowedClickTime;
        private float _nextAllowedMutationClickTime;
        private BattleHudPresentation.DisplayState _pendingUnitMutation;
        internal bool DraggingUnit => _boardView != null && _boardView.Interaction != null && _boardView.Interaction.HasPreview;
        private BattleHudPresentation.DisplayState _pendingAugment;
        private bool _pendingReroll;
        private float _nextAllowedResonanceClickTime;
        private GUIStyle _choiceTitleStyle;
        private GUIStyle _choiceButtonStyle;
        private GUIStyle _augmentTitle, _augmentHint, _augmentButton;
        private BattleHudPresentation _presentation;
        private BattleMonsterPresentationCoordinator _monsterPresentation;
        private BattleSoundscape _soundscape;
        private readonly BattlePresentationValueCache<int,(int free,int paid,int cost,int seconds)> _rerollDisplay = new();
        private readonly BattlePresentationValueCache<(int player,int slot,long alien,byte grade,byte state,int rerolls,string mutation),(bool available,bool initial,int cost)> _mutationDisplay = new();
        private float _nextDisplayRefresh;
        private BattleWaveExecutor _displayExecutor;
        private string _displayBalanceHash;
        private static readonly ProfilerMarker DisplayMarker=new("Battle.Hud.Refresh");
        public int DisplayPolicyReadCount=>_rerollDisplay.ReadCount;
        public int DisplayMutationReadCount=>_mutationDisplay.ReadCount;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool _trace;
        private float _traceTime,_traceWorst;
        private int _traceFrames;
#endif

        private void Awake()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _trace=Array.Exists(Environment.GetCommandLineArgs(),arg=>string.Equals(arg,"-battlePresentationTrace",StringComparison.OrdinalIgnoreCase));
#endif
            _runnerLifecycle ??= FindFirstObjectByType<BattleRunnerLifecycle>();
            _stateAuthority ??= FindFirstObjectByType<BattleWaveStateAuthority>();
            _boardView ??= FindFirstObjectByType<FusionKidnapBoardView>();
            _kidnapButton ??= GameObject.Find("Btn_Summon")?.GetComponent<Button>();
            _goldText ??= GameObject.Find("Text_InGame_Gold")?.GetComponent<Text>();
            if (_goldText != null)
            {
                _goldText.horizontalOverflow = HorizontalWrapMode.Overflow;
                _goldText.fontSize = Mathf.Min(42, _goldText.fontSize);
            }
            if (_costText == null && _kidnapButton != null)
                _costText = _kidnapButton.GetComponentInChildren<Text>(true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevelopmentMythicMutationFixturePanel fixturePanel =
                GetComponent<DevelopmentMythicMutationFixturePanel>()
                ?? gameObject.AddComponent<DevelopmentMythicMutationFixturePanel>();
            fixturePanel.Initialize(_stateAuthority);
#endif
            _presentation = GetComponent<BattleHudPresentation>();
            if (_presentation == null) _presentation = gameObject.AddComponent<BattleHudPresentation>();
            _presentation.Initialize(this);
            var framing = GetComponent<BattleFieldFraming>() ?? gameObject.AddComponent<BattleFieldFraming>();
            framing.Initialize(_presentation);
            _soundscape = GetComponent<BattleSoundscape>() ?? gameObject.AddComponent<BattleSoundscape>();
            _monsterPresentation=GetComponent<BattleMonsterPresentationCoordinator>();
            if(_monsterPresentation==null)_monsterPresentation=gameObject.AddComponent<BattleMonsterPresentationCoordinator>();
            _monsterPresentation.Initialize(_runnerLifecycle,_boardView);
        }

        private void OnEnable()
        {
            _rerollDisplay.Clear(); _mutationDisplay.Clear(); _nextDisplayRefresh=0;
            _pendingAugment = null;
            if (_presentation != null) _presentation.Show();
            _soundscape?.Bind(_stateAuthority);
            _monsterPresentation?.Resume();
            if (_stateAuthority != null)
            {
                _stateAuthority.KidnapApplied -= HandleKidnapApplied;
                _stateAuthority.KidnapApplied += HandleKidnapApplied;
                _stateAuthority.MutationApplied += OnMutationApplied;
            }
            if (_kidnapButton != null)
            {
                _kidnapButton.onClick.RemoveListener(OnClickKidnap);
                _kidnapButton.onClick.AddListener(OnClickKidnap);
            }
        }

        private void OnDisable()
        {
            if (_presentation != null) _presentation.Hide();
            _soundscape?.Bind(null);
            _monsterPresentation?.Suspend();
            _pendingUnitMutation = null;
            if (_stateAuthority != null)
            {
                _stateAuthority.KidnapApplied -= HandleKidnapApplied;
                _stateAuthority.MutationApplied -= OnMutationApplied;
            }
            if (_kidnapButton != null)
                _kidnapButton.onClick.RemoveListener(OnClickKidnap);
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(_trace)
            {
                _traceTime+=Time.unscaledDeltaTime;_traceFrames++;_traceWorst=Mathf.Max(_traceWorst,Time.unscaledDeltaTime);
                if(_traceTime>=2)
                {
                    Debug.Log($"[BattlePresentation] displayPolicyReads={DisplayPolicyReadCount} mutationReads={DisplayMutationReadCount} picks={_boardView?.Interaction?.PhysicsPickCount??0} cachedPoses={BattleUnitPoseCache.PoseCount} poseCreations={BattleUnitPoseCache.CreatedCount} frameMeanMs={1000*_traceTime/Mathf.Max(1,_traceFrames):F2} frameMaxMs={1000*_traceWorst:F2}");
                    _traceTime=0;_traceFrames=0;_traceWorst=0;
                }
            }
#endif
            if (_pendingUnitMutation != null && Time.unscaledTime > _nextAllowedMutationClickTime + 3f)
                _pendingUnitMutation = null;
            if (_presentation != null && Time.unscaledTime>=_nextDisplayRefresh)
            {
                using(DisplayMarker.Auto()) _presentation.Render(CaptureDisplayState());
                _nextDisplayRefresh=Time.unscaledTime+.05f;
            }
            if (_stateAuthority == null
                || !_stateAuthority.IsSpawnedForAccess
                || _runnerLifecycle == null
                || _goldText == null)
                return;

            int slot = _runnerLifecycle.Runner == null
                ? 0
                : _stateAuthority.GetNetworkedPlayerSlot(_runnerLifecycle.Runner.LocalPlayer);
            bool running = _runnerLifecycle.State == BattleRunnerLifecycleState.RUNNING && slot != 0;
            int kidnapCount = running ? _stateAuthority.GetKidnapCount(slot) : 0;
            int gold = running ? _stateAuthority.GetInGameGoldForPlayerSlot(slot) : 0;
            _goldText.text = $"Gold: {gold:N0}";

            bool mythicChoiceActive = running && _stateAuthority.IsMythicChoiceActive(slot);

            if (_costText != null && _stateAuthority.Executor != null
                && _stateAuthority.Executor.TryGetCanonicalSummonCost(kidnapCount, out int cost))
                _costText.text = $"왹져 소환 ({cost:N0} G)";

            if (_kidnapButton != null)
                _kidnapButton.interactable = TryGetActivePlayer(out _) && !mythicChoiceActive && Time.unscaledTime >= _nextAllowedClickTime;
        }

        private void OnGUI()
        {
            if (_presentation != null && _presentation.IsVisible) return;
            if (!TryGetActivePlayer(out int playerSlot)) return;

            _choiceTitleStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            _choiceButtonStyle ??= new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter
            };

            if (!_stateAuthority.IsMythicChoiceActive(playerSlot))
            {
                DrawResonancePanel(playerSlot);
                DrawMutationPanel(playerSlot);
                if (!string.IsNullOrEmpty(_stateAuthority.LocalMythicNotice))
                    GUI.Box(new Rect(10f, Screen.height * .4f, Screen.width - 20f, 42f), _stateAuthority.LocalMythicNotice);
                return;
            }

            // The legacy panels below still need a general font for English text.
            // Keep the Korean HUD subset confined to the augment window.
            if (_augmentTitle == null)
            {
                Font face = Resources.Load<Font>("Battle/Presentation/WakjeoDisplay");
                _augmentTitle = new GUIStyle(_choiceTitleStyle) { font = face, fontStyle = FontStyle.Normal };
                _augmentHint = new GUIStyle(GUI.skin.label) { font = face, alignment = TextAnchor.MiddleCenter };
                _augmentButton = new GUIStyle(_choiceButtonStyle) { font = face };
            }
            // Fallback for legacy scenes without a canvas. Use the same candidate and cost checks.
            var state = CaptureDisplayState();
            float width = Mathf.Min(500f, Screen.width - 20f), height = Mathf.Min(364f, Screen.height - 16f);
            var panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x, panel.y + 6, width, 36), $"미스틱 증강   {state.ChoiceSeconds}초", _augmentTitle);
            GUI.Label(new Rect(panel.x + 12, panel.y + 44, width - 24, 28), state.ActiveChoiceHint, _augmentHint);
            float row = (height - 80) / 4;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && state.CanChoose;
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(panel.x + 12, panel.y + 72 + row * i, width - 24, row - 4),
                        $"{i+1}    {state.ChoiceName(i)}    ·    {state.ChoiceMutationHint(i)}", _augmentButton))
                    SubmitAugment(i, state);
            GUI.enabled = enabled && state.CanReroll;
            if (GUI.Button(new Rect(panel.x + 12, panel.y + 72 + row * 3, width - 24, row - 4), state.Reroll, _augmentButton))
                SubmitAugment(-1, state);
            GUI.enabled = enabled;
        }

        private void DrawResonancePanel(int playerSlot)
        {
            BattleWaveExecutor executor = _stateAuthority.Executor;
            if (executor == null)
                return;

            const float width = 360f;
            const float height = 145f;
            Rect panel = new Rect(Screen.width - width - 20f, Screen.height - height - 20f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 15f, panel.y + 10f, width - 30f, 28f), "BATTLE RESONANCE", _choiceTitleStyle);

            DrawResonanceButton(executor, playerSlot, CanonicalResonanceTrack.NORMAL,
                new Rect(panel.x + 15f, panel.y + 48f, width - 30f, 38f), "Normal~Legendary");
            DrawResonanceButton(executor, playerSlot, CanonicalResonanceTrack.MYTHIC,
                new Rect(panel.x + 15f, panel.y + 94f, width - 30f, 38f), "Mythic");
        }

        private void DrawResonanceButton(
            BattleWaveExecutor executor,
            int playerSlot,
            CanonicalResonanceTrack track,
            Rect rect,
            string label)
        {
            int currentLevel = _stateAuthority.GetResonanceLevel(playerSlot, track);
            bool hasNext = executor.TryGetCanonicalResonanceLevel(track, currentLevel + 1, out CanonicalResonanceLevel next);
            int gold = _stateAuthority.GetInGameGoldForPlayerSlot(playerSlot);
            string buttonLabel = hasNext
                ? $"{label} Lv.{currentLevel} -> {currentLevel + 1} ({next.RequiredGold:N0} G)"
                : $"{label} Lv.{currentLevel} MAX";

            bool previousEnabled = GUI.enabled;
            GUI.enabled = hasNext && gold >= next.RequiredGold && Time.unscaledTime >= _nextAllowedResonanceClickTime;
            if (GUI.Button(rect, buttonLabel, _choiceButtonStyle))
            {
                _nextAllowedResonanceClickTime = Time.unscaledTime + 0.25f;
                _stateAuthority.RequestResonanceUpgrade(track);
                Event.current.Use();
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawMutationPanel(int playerSlot)
        {
            if (_boardView == null)
                return;
            int slotIndex = _boardView.EnsureSelectedLocalMythicSlot(playerSlot);
            if (slotIndex < 0)
                return;

            string mutationType = _stateAuthority.GetBoardMutationType(playerSlot, slotIndex);
            byte mutationState = _stateAuthority.GetBoardMutationState(playerSlot, slotIndex);
            int rerollCount = _stateAuthority.GetBoardMutationRerollCount(playerSlot, slotIndex);
            bool canAct = _stateAuthority.TryGetMutationAction(playerSlot, slotIndex, out bool initialActivation, out int cost);
            int gold = _stateAuthority.GetInGameGoldForPlayerSlot(playerSlot);

            const float width = 360f;
            const float height = 190f;
            Rect panel = new Rect(20f, Screen.height - height - 20f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 15f, panel.y + 10f, width - 30f, 28f), "MYTHIC MUTATION", _choiceTitleStyle);

            if (GUI.Button(new Rect(panel.x + 15f, panel.y + 48f, 42f, 30f), "<"))
                slotIndex = _boardView.SelectNextLocalMythicSlot(playerSlot, -1);
            GUI.Label(new Rect(panel.x + 68f, panel.y + 50f, 220f, 26f), $"Slot {slotIndex + 1} / Alien {_stateAuthority.GetBoardAlienId(playerSlot, slotIndex)}");
            if (GUI.Button(new Rect(panel.x + width - 57f, panel.y + 48f, 42f, 30f), ">"))
                slotIndex = _boardView.SelectNextLocalMythicSlot(playerSlot, 1);

            string stateLabel = mutationState == 4 ? "SEALED" : mutationState == 3 ? "ACTIVE" : "PURE";
            GUI.Label(new Rect(panel.x + 15f, panel.y + 85f, width - 30f, 26f),
                $"State: {stateLabel}   Type: {(string.IsNullOrWhiteSpace(mutationType) ? "NONE" : mutationType)}   Rerolls: {rerollCount}");

            string actionLabel = mutationState == 4 ? "미해금 · 인젝터/변이 잠금"
                : initialActivation ? $"Activate Mutation ({cost:N0} G)" : $"Reroll Mutation ({cost:N0} G)";
            bool previousEnabled = GUI.enabled;
            GUI.enabled = canAct && gold >= cost && Time.unscaledTime >= _nextAllowedMutationClickTime;
            if (GUI.Button(new Rect(panel.x + 15f, panel.y + 125f, width - 30f, 48f), actionLabel, _choiceButtonStyle))
            {
                _nextAllowedMutationClickTime = Time.unscaledTime + 0.25f;
                _stateAuthority.RequestMutation(slotIndex);
                Event.current.Use();
            }
            GUI.enabled = previousEnabled;
        }

        public void OnClickKidnap()
        {
            if (!TryGetActivePlayer(out int slot) || _stateAuthority.IsMythicChoiceActive(slot) ||
                Time.unscaledTime < _nextAllowedClickTime)
                return;

            _nextAllowedClickTime = Time.unscaledTime + 0.25f;
            _stateAuthority.RequestKidnap();
            _nextDisplayRefresh=0;
        }

        // Presentation adapters: every command still uses the original State Authority request.
        public void SelectMythic(int direction)
        {
            if (!TryGetActivePlayer(out int slot)) return;
            _boardView?.SelectNextLocalMythicSlot(slot, direction);
            _nextDisplayRefresh = 0;
        }

        internal void CloseUnitSelection(BattleHudPresentation.DisplayState shown)
        {
            var interaction = _boardView?.Interaction;
            if (interaction == null || interaction.HasPreview || interaction.SelectedSlot != shown.SaleSlot) return;
            interaction.CancelAll();
            _presentation?.Render(CaptureDisplayState());
        }

        internal void OnConfirmSale(BattleHudPresentation.DisplayState shown)
        {
            if (!TryGetActivePlayer(out _) || _boardView == null) return;
            var current = CaptureDisplayState();
            _nextDisplayRefresh = 0;
            if (!current.SameSale(shown)) return;
            _stateAuthority.RequestSale(current.SaleSlot, current.SelectionAlienId, current.SaleGrade, current.SaleRevision);
            _boardView.Interaction.CancelAll();
        }

        internal void OnUnitMutation(BattleHudPresentation.DisplayState shown)
        {
            if (!TryGetActivePlayer(out _) || _boardView == null || !shown.CanMutateUnit) return;
            var current = CaptureDisplayState();
            _nextDisplayRefresh = 0;
            // Never follow a drawer's fallback Mythic or a replacement unit in the same cell.
            if (!current.CanMutateUnit || !current.SameSale(shown) || !current.MatchesMutation(shown)) return;
            _pendingUnitMutation = current;
            _nextAllowedMutationClickTime = Time.unscaledTime + .25f;
            _stateAuthority.RequestMutation(current.SaleSlot);
        }

        private void OnMutationApplied(int player, int source, int target, string mutation)
        {
            var sent = _pendingUnitMutation;
            if (sent == null || source != -1 || player != sent.SalePlayer || target != sent.SaleSlot) return;
            _pendingUnitMutation = null;
            _nextDisplayRefresh = 0;
            _presentation?.ShowUnitSpend(sent);
        }

        public void OnClickMutation()
        {
            if (!TryGetActivePlayer(out _) || _boardView == null) return;
            var shown = _presentation?.VisibleDrawer(true);
            var current = CaptureDisplayState();
            _nextDisplayRefresh = 0;
            if (!current.MatchesMutation(shown)) return;
            int slot = current.MutationSlot;
            _nextAllowedMutationClickTime = Time.unscaledTime + .25f;
            _stateAuthority.RequestMutation(slot);
        }

        public void OnClickResonance(CanonicalResonanceTrack track)
        {
            if (!TryGetActivePlayer(out _)) return;
            BattleHudPresentation.DisplayState state = CaptureDisplayState();
            _nextDisplayRefresh = 0;
            if (!state.MatchesUpgrade(_presentation?.VisibleDrawer(false), track)) return;
            _nextAllowedResonanceClickTime = Time.unscaledTime + .25f;
            _stateAuthority.RequestResonanceUpgrade(track);
        }

        public void OnClickMythicChoice(int index)
        {
            if (index >= 0 && index < 3) SubmitAugment(index, _presentation?.VisibleAugment);
        }

        public void OnClickMythicReroll() => SubmitAugment(-1, _presentation?.VisibleAugment);

        // A tap is valid only for the specific reveal the player saw. Do not allow a
        // second RPC (especially a paid reroll) until the replicated choice changes.
        private void SubmitAugment(int index, BattleHudPresentation.DisplayState shown)
        {
            if (shown == null || !shown.CanChoose || index < -1 || index > 2) return;
            var current = CaptureDisplayState();
            if (!current.CanChoose || !current.SameChoice(shown)) return;
            if (index == -1 && (!shown.CanReroll || !current.CanReroll || shown.RerollPrice != current.RerollPrice)) return;
            _pendingAugment = current;
            _pendingReroll = index == -1;
            _nextDisplayRefresh = 0;
            if (index == -1) _stateAuthority.RequestMythicReroll();
            else _stateAuthority.RequestMythicChoice(index);
        }

        private bool TryGetActivePlayer(out int slot)
        {
            slot = 0;
            if (_stateAuthority == null || !_stateAuthority.IsSpawnedForAccess || _runnerLifecycle?.Runner == null) return false;
            slot = _stateAuthority.GetNetworkedPlayerSlot(_runnerLifecycle.Runner.LocalPlayer);
            if (slot != 1 && slot != 2) return false;
            PlayerBattleState player = slot == 1 ? _stateAuthority.Player1BattleState : _stateAuthority.Player2BattleState;
            return BattleHudPresentation.AllowsCommands(_runnerLifecycle.State == BattleRunnerLifecycleState.RUNNING,
                _stateAuthority.MatchState,player);
        }

        public BattleHudPresentation.DisplayState CaptureDisplayState()
        {
            var display = new BattleHudPresentation.DisplayState { Map = _runnerLifecycle?.MapId ?? string.Empty };
            if (_stateAuthority == null || !_stateAuthority.IsSpawnedForAccess || _runnerLifecycle?.Runner == null) return display;
            int local = _stateAuthority.GetNetworkedPlayerSlot(_runnerLifecycle.Runner.LocalPlayer);
            if (local != 1 && local != 2) return display;
            BattleWaveExecutor executor=_stateAuthority.Executor;
            string balanceHash=executor?.BattleBalanceContentHash;
            if(_displayExecutor!=executor||_displayBalanceHash!=balanceHash)
            {_displayExecutor=executor;_displayBalanceHash=balanceHash;_rerollDisplay.Clear();_mutationDisplay.Clear();}
            string map = _stateAuthority.AuthoritativeMapId.ToString();
            if (!string.IsNullOrWhiteSpace(map)) display.Map = map;
            display.Wave = _stateAuthority.CurrentWave;
            display.Gold = _stateAuthority.GetInGameGoldForPlayerSlot(local);
            var interaction = _boardView?.Interaction;
            display.SelectionAlienId = interaction?.SelectionAlienId ?? 0;
            display.SelectionDetail = interaction?.SelectionDetail ?? string.Empty;
            display.SelectionDna = interaction?.SelectionDna ?? string.Empty;
            if (interaction != null && interaction.HasPreview && executor != null &&
                !string.IsNullOrEmpty(interaction.ActiveDnaType) &&
                executor.TryGetCanonicalMutationSpec(interaction.ActiveDnaType, out var selectedSpec))
                display.SelectionSpec = selectedSpec;
            display.SelectionAction = interaction?.SelectionAction ?? string.Empty;
            display.BossActive = _stateAuthority.BossTimer.IsRunning;
            display.Match = _stateAuthority.MatchState;
            display.SessionId = _runnerLifecycle.SessionContext?.BattleSessionId;
            if (display.BossActive && display.Match == MatchState.RUNNING && _monsterPresentation != null)
                display.BossHpPercent = _monsterPresentation.BossHealthPercent(display.SessionId, display.Wave);
            if (display.SelectionAlienId > 0)
            {
                display.SelectionLocked = interaction.SelectedSlot >= 0 && _stateAuthority.IsBoardMutationSealed(local, interaction.SelectedSlot);
                (display.Skill, display.SkillDetail) = SkillCaption(executor, display.SelectionAlienId);
            }
            // Reached flags are sticky audit facts. Recover the current warning display
            // from replicated counts and the same canonical thresholds on either peer.
            int warningThreshold=_stateAuthority.Executor == null ? int.MaxValue : _stateAuthority.Executor.MonsterWarningThreshold;
            int dangerThreshold=_stateAuthority.Executor == null ? int.MaxValue : _stateAuthority.Executor.MonsterDangerThreshold;
            BattleHudPresentation.AssignPlayerDisplays(display,local,display.Map.StartsWith("DAILY_",System.StringComparison.Ordinal),_stateAuthority.PlayerMonsterLimit,
                BattleHudPresentation.PlayerDisplay.FromReplicatedCount(_stateAuthority.Player1UserId.ToString(),_stateAuthority.Player1AliveMonsterCount,
                    _stateAuthority.Player1BattleState,warningThreshold,dangerThreshold),
                BattleHudPresentation.PlayerDisplay.FromReplicatedCount(_stateAuthority.Player2UserId.ToString(),_stateAuthority.Player2AliveMonsterCount,
                    _stateAuthority.Player2BattleState,warningThreshold,dangerThreshold));
            PlayerBattleState playerState = local == 1 ? _stateAuthority.Player1BattleState : _stateAuthority.Player2BattleState;
            display.IsSpectating = playerState == PlayerBattleState.ELIMINATED || playerState == PlayerBattleState.SPECTATING;
            display.Status = _stateAuthority.MatchState == MatchState.CLEARED ? "전투 클리어"
                : _stateAuthority.MatchState == MatchState.FAILED ? "전투 종료 · 실패"
                : playerState != PlayerBattleState.ACTIVE ? "탈락 · 동료 필드 관전 중"
                : display.BossHpPercent > 0 ? $"BOSS {display.BossHpPercent}% · {_stateAuthority.GetBossRemainingSeconds()}초"
                : display.BossActive ? $"BOSS · 남은 시간 {_stateAuthority.GetBossRemainingSeconds()}초"
                : display.Map.StartsWith("DAILY_",System.StringComparison.Ordinal) ? "솔로 전투 진행 중" : "협동 전투 진행 중";
            bool canAct = TryGetActivePlayer(out _);
            display.ChoiceActive = canAct && _stateAuthority.IsMythicChoiceActive(local);
            if (canAct && !display.ChoiceActive && display.SelectionAlienId > 0 &&
                interaction != null && !interaction.HasPreview && interaction.SelectedSlot is >= 0 and < 24)
            {
                int slot = interaction.SelectedSlot;
                if (_stateAuthority.IsBoardOccupied(local, slot) && !_stateAuthority.IsBoardInjector(local, slot)
                    && _stateAuthority.GetBoardAlienId(local, slot) == display.SelectionAlienId)
                {
                    display.SaleSlot = slot;
                    display.SalePlayer = local;
                    display.SaleGrade = _stateAuthority.GetBoardGrade(local, slot);
                    display.SaleRevision = _stateAuthority.GetSaleRevision(local);
                    display.SaleGold = BattleWaveStateAuthority.SalePrice(display.SaleGrade);
                    _stateAuthority.TryGetBoardDisplayStats(local, slot, display.SelectionAlienId, out display.SelectionStats);
                    interaction.MeasureSelection(local, slot, out display.SelectionBounds, out display.SelectionClearance);
                    // A network update can precede the next frame of board artwork.
                    var type = _stateAuthority.GetBoardMutationType(local, slot);
                    display.SelectionDna = BattleBoardInteractionPresentation.DnaCaption(type);
                    display.SelectionSpec = _stateAuthority.GetBoardMutationState(local, slot) == 3 &&
                        executor != null && executor.TryGetCanonicalMutationSpec(type, out var active) ? active : null;
                }
            }
            if (canAct && !display.ChoiceActive && !string.IsNullOrEmpty(_stateAuthority.LocalMythicNotice)
                && (string.IsNullOrEmpty(display.SelectionDetail) || display.SelectionAlienId == 0))
                display.SelectionAction = _stateAuthority.LocalMythicNotice;
            if (display.ChoiceActive)
            {
                display.ChoiceSlot = _stateAuthority.GetMythicChoiceSlot(local);
                display.ChoiceSeconds = _stateAuthority.GetMythicChoiceRemainingSeconds(local);
                for (int i = 0; i < 3; i++)
                {
                    display.ChoiceIds[i] = _stateAuthority.GetMythicChoiceCandidate(local, i);
                    display.ChoiceMutationLocked[i] = _stateAuthority.IsMythicCandidateLocked(local, i);
                }
                if (!display.AwaitingChoice(_pendingAugment, _pendingReroll)) _pendingAugment = null;
                display.CanChoose = display.ChoiceSeconds > 0 && display.HasThreeChoices && _pendingAugment == null;
                if (_pendingAugment != null) display.ChoiceHint = "선택 요청을 처리하고 있어요";
                else if (!display.HasThreeChoices) display.ChoiceHint = "후보를 불러오고 있어요";
            }
            else _pendingAugment = null;
            bool hasEmpty = false;
            for (int i = 0; i < 24; i++) if (!_stateAuthority.IsBoardOccupied(local,i)) { hasEmpty = true; break; }
            bool hasCost = _stateAuthority.Executor != null && _stateAuthority.Executor.TryGetCanonicalSummonCost(_stateAuthority.GetKidnapCount(local), out display.KidnapCost);
            display.SetKidnapAvailability(canAct, hasEmpty, hasCost, Time.unscaledTime < _nextAllowedClickTime);
            int free = _stateAuthority.GetMythicFreeRerolls(local), paid = _stateAuthority.GetMythicPaidRerolls(local);
            object session=(object)_runnerLifecycle.SessionContext ?? _runnerLifecycle.Runner;
            var policy=_rerollDisplay.Get(session,0,()=>
            {
                BattleMergeResultResolver.TryGetMythicRerollPolicy(out int f,out int p,out int c,out int seconds);
                return (f,p,c,seconds);
            });
            display.ChoiceDuration = policy.seconds;
            if (display.ChoiceActive)
                display.SetReroll(_stateAuthority.HasMythicRerollPool(local), policy.free - free, policy.paid - paid, policy.cost);
            FillResonance(display,local,CanonicalResonanceTrack.NORMAL,canAct && !display.ChoiceActive);
            FillResonance(display,local,CanonicalResonanceTrack.MYTHIC,canAct && !display.ChoiceActive);
            bool targetUnit = display.CanSell && display.SaleGrade == 4 && _presentation?.VisibleDrawer(true) == null;
            int selected = targetUnit ? display.SaleSlot : _boardView == null ? -1 : _boardView.EnsureSelectedLocalMythicSlot(local);
            if (selected >= 0)
            {
                display.CanSelectMythic = canAct && !display.ChoiceActive;
                string mutation = _stateAuthority.GetBoardMutationType(local,selected);
                byte mutationState = _stateAuthority.GetBoardMutationState(local,selected);
                display.MutationAlienId = _stateAuthority.GetBoardAlienId(local, selected);
                display.MutationLocked = mutationState == 4;
                string name = BattleRosterArt.Label(display.MutationAlienId) ?? $"미스틱 {display.MutationAlienId}";
                string dna = BattleBoardInteractionPresentation.DnaCaption(mutation);
                var mutationKey=(local,selected,_stateAuthority.GetBoardAlienId(local,selected),_stateAuthority.GetBoardGrade(local,selected),mutationState,_stateAuthority.GetBoardMutationRerollCount(local,selected),mutation);
                var mutationAction=_mutationDisplay.Get(session,mutationKey,()=>
                {
                    bool available=_stateAuthority.TryGetMutationAction(local,selected,out bool activate,out int value);
                    return (available,activate,value);
                });
                bool action=mutationAction.available,initial=mutationAction.initial;int cost=mutationAction.cost;
                display.MutationSlot = selected;
                display.MutationType = mutation;
                display.MutationRolls = _stateAuthority.GetBoardMutationRerollCount(local, selected);
                display.MutationPrice = cost;
                display.MutationInitial = initial;
                display.MutationDetail = $"{name}  ·  {selected+1}번 칸\n{dna}";
                if (display.MutationLocked)
                {
                    display.MutationEffect = string.IsNullOrEmpty(mutation) || mutation == "NONE"
                        ? "미해금  ·  변이 불가" : "계승 DNA 봉인  ·  효과 미적용";
                    display.MutationAction = "인젝터 · 골드 변이 잠김";
                }
                else
                {
                    if (mutationState == 3 && executor != null && executor.TryGetCanonicalMutationSpec(mutation, out var spec))
                        display.MutationEffect = BattleHudPresentation.MutationHighlights(spec);
                    else display.MutationEffect = "무작위 DNA  ·  꽝 포함";
                    display.MutationAction = !action ? "현재 변이 불가" :
                        $"{(initial ? "무작위 변이" : "재변이")}   {cost:N0} G";
                }
                display.CanMutate = canAct && !display.ChoiceActive && action && display.Gold >= cost && Time.unscaledTime >= _nextAllowedMutationClickTime;
                display.HoldPendingMutation(_pendingUnitMutation);
            }
            return display;
        }

        private static (string name, string detail) SkillCaption(BattleWaveExecutor executor, long id)
        {
            if (executor == null) return ("기본 공격", "정보 대기");
            if (executor.TryGetCanonicalUnitSkill(id, 1, out var special) && special?.Skill != null)
            {
                string name = special.Skill.SkillId switch
                {
                    "DIAD_SEVER" => "의식의 절단", "MECHARON_MISSILES" => "확산 미사일",
                    "PUPPETEER_DETONATE" => "연계 폭발", "PUPPETEER_AIRBURST" => "공중 폭발",
                    _ => "특수 공격"
                };
                return (name, $"재사용 {special.Skill.CooldownSeconds:0.#}초");
            }
            if (!executor.TryGetCanonicalUnitSkill(id, 0, out var basic) || basic?.Skill == null)
                return ("기본 공격", "정보 대기");
            return ("기본 공격", basic.Skill.MaxTargetCount > 1 ? $"최대 {basic.Skill.MaxTargetCount}대상" : "단일 대상");
        }

        private void FillResonance(BattleHudPresentation.DisplayState display, int player, CanonicalResonanceTrack track, bool canAct)
        {
            int level = _stateAuthority.GetResonanceLevel(player,track);
            bool nextExists = false; CanonicalResonanceLevel next = default;
            if (_stateAuthority.Executor != null) nextExists = _stateAuthority.Executor.TryGetCanonicalResonanceLevel(track,level+1,out next);
            string name = track == CanonicalResonanceTrack.NORMAL ? "일반 강화" : "신화 강화";
            string text = nextExists ? $"{next.RequiredGold:N0} G" : "MAX";
            string title = nextExists ? $"{name}   Lv.{level} → {level+1}" : $"{name}   Lv.{level}";
            string preview = nextExists
                ? $"공격 {next.AttackMultiplier:0.##}배   공속 {next.AttackSpeedMultiplier:0.##}배   사거리 {next.RangeMultiplier:0.##}배"
                : "최대 단계";
            if (track == CanonicalResonanceTrack.NORMAL)
            {
                display.NormalPreview = title + "\n" + preview;
                display.NormalLevel = level;
                display.NormalPrice = next?.RequiredGold ?? 0;
            }
            else
            {
                display.MythicPreview = title + "\n" + preview;
                display.MythicLevel = level;
                display.MythicPrice = next?.RequiredGold ?? 0;
            }
            bool enabled = canAct && nextExists && display.Gold >= next.RequiredGold && Time.unscaledTime >= _nextAllowedResonanceClickTime;
            if (track == CanonicalResonanceTrack.NORMAL) { display.NormalResonance = text; display.CanNormalResonance = enabled; }
            else { display.MythicResonance = text; display.CanMythicResonance = enabled; }
        }

        private void HandleKidnapApplied(int playerSlot, int _, long __)
        {
            _nextDisplayRefresh=0;
            if (_runnerLifecycle?.Runner != null
                && _stateAuthority.GetNetworkedPlayerSlot(_runnerLifecycle.Runner.LocalPlayer) == playerSlot)
                _nextAllowedClickTime = Time.unscaledTime + 0.1f;
        }
    }

    /// <summary>One presentation query per immutable session/key. It never caches command approval.</summary>
    public sealed class BattlePresentationValueCache<TKey,TValue>
    {
        private bool _hasValue; private object _session;private TKey _key;private TValue _value;
        public int ReadCount {get;private set;}
        public TValue Get(object session,TKey key,Func<TValue> read)
        {
            if(_hasValue && ReferenceEquals(_session,session) && EqualityComparer<TKey>.Default.Equals(_key,key))return _value;
            _value=read();ReadCount++;_key=key;_session=session;_hasValue=true;return _value;
        }
        public void Clear(){_hasValue=false;_session=null;_key=default;_value=default;}
    }
}
