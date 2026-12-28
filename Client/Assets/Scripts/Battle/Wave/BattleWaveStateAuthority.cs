using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using CanonicalResonanceTrack = MyDefense.Battle.Balance.Canonical.CanonicalResonanceTrack;

namespace MyDefense.Battle
{
    public readonly struct DailyBattleWalletInitialization
    {
        public int Player1Current { get; }
        public int Player1Initial { get; }
        public int Player1Earned { get; }
        public int Player1Spent { get; }
        public int Player2Current => 0;
        public int Player2Initial => 0;
        public int Player2Earned => 0;
        public int Player2Spent => 0;
        public int TeamGold => 0;

        public DailyBattleWalletInitialization(int player1StartingGold)
        {
            if (player1StartingGold < 0) throw new ArgumentOutOfRangeException(nameof(player1StartingGold));
            Player1Current = player1StartingGold;
            Player1Initial = player1StartingGold;
            Player1Earned = 0;
            Player1Spent = 0;
        }
    }

    /// <summary>
    /// State-authority boundary for the existing wave executor.
    /// Networked wave fields are introduced by P0-3-2; this component owns
    /// which peer is allowed to invoke the executor in the meantime.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(BattleWaveExecutor))]
    public sealed partial class BattleWaveStateAuthority : NetworkBehaviour
    {
        private const byte MutationStateNone = 0;
        private const byte MutationStateInjector = 1;
        private const byte MutationStatePending = 2;
        private const byte MutationStateActive = 3;
        private const byte MutationStateSealed = 4;

        /// <summary>
        /// A locked Mythic retains inherited DNA but cannot express or change it.
        /// </summary>
        public static BattleMutationState ResolveAlienMutationState(string mutation, bool mutationLocked = false)
            => mutationLocked ? BattleMutationState.SEALED
                : string.IsNullOrWhiteSpace(mutation) || string.Equals(mutation, "NONE", StringComparison.OrdinalIgnoreCase)
                ? BattleMutationState.NONE : BattleMutationState.ACTIVE;

        public static bool CanApplyInjectorToTarget(byte grade, BattleMutationState mutationState)
            => grade <= 4 && (mutationState == BattleMutationState.NONE || mutationState == BattleMutationState.ACTIVE
                || mutationState == BattleMutationState.PENDING);

        public static bool AllowsKidnapInMatch(MyDefense.Shared.Contracts.MatchState state)
            => state == MyDefense.Shared.Contracts.MatchState.RUNNING;

        // Match the standard GameSession wallet. Development showrooms can override explicitly.
        public const int DefaultInitialInGameGold = 500;
        public const float DisconnectRewardGraceSeconds = 120f;
        private BattleWaveExecutor _executor;
        private BattleRunnerLifecycle _localLifecycle;
        private BattleSessionContext _boundSession;
        private readonly BattleKillDeduplicator _killDeduplicator = new();
        private bool _isDailyBattleSession;
        // Entry snapshots stay on the authority. Only the three offers and their mutation locks replicate.
        private readonly Dictionary<int, (BattleSessionContext session, string playerId, long[] pool)> _mythicPools = new();
        private long[] _battleMythics;
        private float _mythicNoticeUntil;
        private string _mythicNotice;
        public string LocalMythicNotice => Time.unscaledTime < _mythicNoticeUntil ? _mythicNotice : null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private long[] _showroomMythicPool;
        private long[][] _showroomOwnedMythics;
#endif

        // Fusion assigns word offsets and instance RPC keys in compiled declaration order.
        // Keep every networked property and instance RPC in this file, not in other
        // partials whose compilation order can vary between Editor and player builds.
        [Networked] public int CurrentWave { get; private set; }
        [Networked] public int HighestClearedWave { get; private set; }
        [Networked] public NetworkString<_32> CurrentWaveId { get; private set; }
        [Networked] public NetworkString<_32> AuthoritativeMapId { get; private set; }
        [Networked] public int CurrentWaveTypeValue { get; private set; }
        [Networked] public NetworkBool IsWaveRunning { get; private set; }
        [Networked] public int MatchStateValue { get; private set; }
        [Networked] public int Player1AliveMonsterCount { get; private set; }
        [Networked] public int Player2AliveMonsterCount { get; private set; }
        [Networked] public int PlayerMonsterLimit { get; private set; }
        [Networked] public NetworkBool Player1WarningReached { get; private set; }
        [Networked] public NetworkBool Player2WarningReached { get; private set; }
        [Networked] public NetworkBool Player1DangerReached { get; private set; }
        [Networked] public NetworkBool Player2DangerReached { get; private set; }
        [Networked] public NetworkBool Player1Eliminated { get; private set; }
        [Networked] public NetworkBool Player2Eliminated { get; private set; }
        [Networked] public int Player1EliminatedWave { get; private set; }
        [Networked] public int Player2EliminatedWave { get; private set; }
        [Networked] public int Player1BattleStateValue { get; private set; }
        [Networked] public int Player2BattleStateValue { get; private set; }
        [Networked] public int Player1InGameGold { get; private set; }
        [Networked] public int Player2InGameGold { get; private set; }
        [Networked] public int Player1InitialInGameGold { get; private set; }
        [Networked] public int Player2InitialInGameGold { get; private set; }
        [Networked] public int Player1InGameGoldEarned { get; private set; }
        [Networked] public int Player2InGameGoldEarned { get; private set; }
        [Networked] public int Player1InGameGoldSpent { get; private set; }
        [Networked] public int Player2InGameGoldSpent { get; private set; }
        [Networked] public int TeamInGameGold { get; private set; }
        [Networked] public int Player1KidnapCount { get; private set; }
        [Networked] public int Player2KidnapCount { get; private set; }
        [Networked] private int Player1SaleRevision { get; set; }
        [Networked] private int Player2SaleRevision { get; set; }
        [Networked] public TickTimer BossTimer { get; private set; }
        [Networked] private TickTimer EmptyBoardsTimer { get; set; }
        [Networked] public PlayerRef Player1Ref { get; private set; }
        [Networked] public PlayerRef Player2Ref { get; private set; }
        // User IDs are replicated because Fusion connection tokens are only
        // available to the State Authority. Remote peers still need the same
        // canonical identity map to initialize their local presentation.
        [Networked] public NetworkString<_64> Player1UserId { get; private set; }
        [Networked] public NetworkString<_64> Player2UserId { get; private set; }
        [Networked] public int Player1ConnectionStateValue { get; private set; }
        [Networked] public int Player2ConnectionStateValue { get; private set; }
        [Networked] public TickTimer Player1DisconnectGraceTimer { get; private set; }
        [Networked] public TickTimer Player2DisconnectGraceTimer { get; private set; }
        [Networked, Capacity(24)] private NetworkArray<NetworkBool> Player1BoardOccupied => default;
        [Networked, Capacity(24)] private NetworkArray<NetworkBool> Player2BoardOccupied => default;
        [Networked, Capacity(24)] private NetworkArray<long> Player1BoardAlienIds => default;
        [Networked, Capacity(24)] private NetworkArray<long> Player2BoardAlienIds => default;
        [Networked, Capacity(24)] private NetworkArray<byte> Player1BoardGrades => default;
        [Networked, Capacity(24)] private NetworkArray<byte> Player2BoardGrades => default;
        [Networked, Capacity(24)] private NetworkArray<NetworkString<_16>> Player1BoardMutationTypes => default;
        [Networked, Capacity(24)] private NetworkArray<NetworkString<_16>> Player2BoardMutationTypes => default;
        [Networked, Capacity(24)] private NetworkArray<byte> Player1BoardMutationStates => default;
        [Networked, Capacity(24)] private NetworkArray<byte> Player2BoardMutationStates => default;
        [Networked, Capacity(24)] private NetworkArray<byte> Player1BoardMutationRerollCounts => default;
        [Networked, Capacity(24)] private NetworkArray<byte> Player2BoardMutationRerollCounts => default;
        // Display only. Guests do not load the account's attack catalog. Store just
        // the final damage/rate/range for occupied slots, not an attack snapshot.
        [Networked, Capacity(48)] private NetworkArray<Vector3> BoardDisplayStats => default;
        [Networked] private NetworkBool Player1MythicChoiceActive { get; set; }
        [Networked] private NetworkBool Player2MythicChoiceActive { get; set; }
        // Board hint: 0 = awaiting entry data, 1..4 = 0..3+ battle candidates, regardless of ownership.
        [Networked] private byte Player1MythicReadiness { get; set; }
        [Networked] private byte Player2MythicReadiness { get; set; }
        // Low three bits: mutation locked for offer 0..2. Bit 3: enough distinct battle candidates to reroll.
        private const byte RerollAvailable = 1 << 3;
        [Networked] private byte Player1ChoiceFlags { get; set; }
        [Networked] private byte Player2ChoiceFlags { get; set; }
        [Networked] private int Player1MythicChoiceSlot { get; set; }
        [Networked] private int Player2MythicChoiceSlot { get; set; }
        [Networked] private int Player1MythicFreeRerolls { get; set; }
        [Networked] private int Player1MythicPaidRerolls { get; set; }
        [Networked] private int Player2MythicFreeRerolls { get; set; }
        [Networked] private int Player2MythicPaidRerolls { get; set; }
        [Networked] private TickTimer Player1MythicChoiceTimer { get; set; }
        [Networked] private TickTimer Player2MythicChoiceTimer { get; set; }
        [Networked, Capacity(3)] private NetworkArray<long> Player1MythicChoiceCandidates => default;
        [Networked, Capacity(3)] private NetworkArray<long> Player2MythicChoiceCandidates => default;
        [Networked] public int Player1NormalResonanceLevel { get; private set; }
        [Networked] public int Player1MythicResonanceLevel { get; private set; }
        [Networked] public int Player2NormalResonanceLevel { get; private set; }
        [Networked] public int Player2MythicResonanceLevel { get; private set; }

        public event Action<int, int, long> KidnapApplied;
        public event Action<int, int, string> InjectorApplied;
        public event Action<int, int, int, string> MutationApplied;
        public event Action<int, int, int, bool, long, byte> BoardChanged;
        public event Action<int, int, int> BoardSwapped;

        public BattleWaveExecutor Executor => _executor;
        public IReadOnlyList<BattleKillAuditRecord> KillAuditRecords => _killDeduplicator.Records;
        public bool IsSpawnedForAccess { get; private set; }
        public bool IsAuthoritative => HasStateAuthority;
        public WaveType CurrentWaveType => (WaveType)CurrentWaveTypeValue;
        public MatchState MatchState => (MatchState)MatchStateValue;
        public PlayerBattleState Player1BattleState => (PlayerBattleState)Player1BattleStateValue;
        public PlayerBattleState Player2BattleState => (PlayerBattleState)Player2BattleStateValue;
        public PlayerConnectionState Player1ConnectionState => (PlayerConnectionState)Player1ConnectionStateValue;
        public PlayerConnectionState Player2ConnectionState => (PlayerConnectionState)Player2ConnectionStateValue;

        public int GetKidnapCount(int playerSlot)
        {
            return playerSlot == 1 ? Player1KidnapCount : playerSlot == 2 ? Player2KidnapCount : 0;
        }

        public int GetInGameGoldForPlayerSlot(int playerSlot)
        {
            return playerSlot == 1 ? Player1InGameGold : playerSlot == 2 ? Player2InGameGold : 0;
        }

        public int GetInitialInGameGoldForPlayerSlot(int playerSlot)
        {
            return playerSlot == 1 ? Player1InitialInGameGold : playerSlot == 2 ? Player2InitialInGameGold : 0;
        }

        public int GetInGameGoldEarnedForPlayerSlot(int playerSlot)
        {
            return playerSlot == 1 ? Player1InGameGoldEarned : playerSlot == 2 ? Player2InGameGoldEarned : 0;
        }

        public int GetInGameGoldSpentForPlayerSlot(int playerSlot)
        {
            return playerSlot == 1 ? Player1InGameGoldSpent : playerSlot == 2 ? Player2InGameGoldSpent : 0;
        }

        public int GetFinalInGameGoldForPlayerSlot(int playerSlot)
        {
            return GetInGameGoldForPlayerSlot(playerSlot);
        }

        /// <summary>
        /// Creates the immutable player seed consumed by BattleSummary at match
        /// end. All four wallet values are read from replicated authority state;
        /// callers never recompute the ledger from UI or kill events.
        /// </summary>
        public bool TryCreatePlayerSummarySeed(
            int playerSlot,
            bool eliminated,
            int? eliminatedWave,
            out BattlePlayerSummarySeed seed)
        {
            seed = null;
            if (!HasStateAuthority || !IsSpawnedForAccess || (playerSlot != 1 && playerSlot != 2))
                return false;

            string playerId = playerSlot == 1 ? Player1UserId.ToString() : Player2UserId.ToString();
            if (string.IsNullOrWhiteSpace(playerId))
                return false;

            seed = new BattlePlayerSummarySeed(
                playerId,
                playerSlot,
                eliminated,
                eliminatedWave,
                GetInitialInGameGoldForPlayerSlot(playerSlot),
                GetInGameGoldEarnedForPlayerSlot(playerSlot),
                GetInGameGoldSpentForPlayerSlot(playerSlot),
                GetFinalInGameGoldForPlayerSlot(playerSlot),
                IsPlayerAbandoned(playerSlot));
            return true;
        }

        public bool IsPlayerAbandoned(int playerSlot)
        {
            if (playerSlot == 2 && Alpha?.ClientAbandoned == true) return true;
            if (GetPlayerConnectionState(playerSlot) != PlayerConnectionState.DISCONNECTED
                || Runner == null || !Runner.IsRunning)
                return false;
            TickTimer timer = playerSlot == 1 ? Player1DisconnectGraceTimer
                : playerSlot == 2 ? Player2DisconnectGraceTimer
                : default;
            return timer.Expired(Runner);
        }

        public PlayerConnectionState GetPlayerConnectionState(int playerSlot)
            => playerSlot == 1 ? Player1ConnectionState
                : playerSlot == 2 ? Player2ConnectionState
                : PlayerConnectionState.DISCONNECTED;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryForceDevelopmentPartialSettlementFailure(out string reason)
        {
            if (_executor == null)
            {
                reason = "BattleWaveExecutor is unavailable.";
                return false;
            }

            var currentWaveSpawns = new HashSet<BattleRuntimeMonsterKey>();
            foreach (BattleSpawnAuditRecord spawn in _executor.SpawnAuditRecords)
            {
                if (spawn != null && spawn.SpawnWave == CurrentWave)
                    currentWaveSpawns.Add(spawn.RuntimeKey);
            }

            var currentWaveKills = new HashSet<BattleRuntimeMonsterKey>();
            bool evidenceConsistent = true;
            foreach (BattleKillAuditRecord kill in _killDeduplicator.Records)
            {
                if (kill == null || kill.SpawnWave != CurrentWave)
                    continue;
                if (!currentWaveSpawns.Contains(kill.RuntimeKey))
                {
                    evidenceConsistent = false;
                    continue;
                }
                currentWaveKills.Add(kill.RuntimeKey);
            }

            int unresolvedSpawnCount = currentWaveSpawns.Count - currentWaveKills.Count;
            if (!DevelopmentPartialSettlementFixtureRules.TryValidate(
                    IsSpawnedForAccess,
                    HasStateAuthority,
                    _executor.IsP1ValidationArmed,
                    MatchState,
                    IsWaveRunning,
                    CurrentWave,
                    HighestClearedWave,
                    currentWaveSpawns.Count,
                    currentWaveKills.Count,
                    unresolvedSpawnCount,
                    evidenceConsistent,
                    out reason))
                return false;

            if (!_executor.TryForceDevelopmentPartialSettlementFailureFromAuthority())
            {
                reason = "BattleWaveExecutor rejected the Development terminal transition.";
                return false;
            }

            reason = string.Empty;
            Debug.Log(
                $"[P2QuestFixture] Forced FAILED at Wave {CurrentWave} with "
                + $"spawnFacts={currentWaveSpawns.Count}, partialKills={currentWaveKills.Count}.");
            return true;
        }
#endif

        public bool SetPlayerConnectionState(
            int playerSlot,
            string userId,
            PlayerRef playerRef,
            bool connected)
        {
            if (!HasStateAuthority || (playerSlot != 1 && playerSlot != 2) || string.IsNullOrWhiteSpace(userId))
                return false;

            NetworkString<_64> storedUserId = playerSlot == 1 ? Player1UserId : Player2UserId;
            if (!string.IsNullOrWhiteSpace(storedUserId.ToString())
                && !string.Equals(storedUserId.ToString(), userId.Trim(), StringComparison.Ordinal))
                return false;

            int state = (int)(connected ? PlayerConnectionState.CONNECTED : PlayerConnectionState.DISCONNECTED);
            if (playerSlot == 1)
            {
                Player1UserId = userId.Trim();
                Player1Ref = connected ? playerRef : default;
                Player1ConnectionStateValue = state;
                Player1DisconnectGraceTimer = connected || Runner == null
                    ? default
                    : TickTimer.CreateFromSeconds(Runner, DisconnectRewardGraceSeconds);
            }
            else
            {
                Player2UserId = userId.Trim();
                Player2Ref = connected ? playerRef : default;
                Player2ConnectionStateValue = state;
                Player2DisconnectGraceTimer = connected || Runner == null
                    ? default
                    : TickTimer.CreateFromSeconds(Runner, DisconnectRewardGraceSeconds);
            }
            return true;
        }

        public int GetTeamInGameGold() => TeamInGameGold;

        /// <summary>
        /// Awards an authority-calculated Mutation economy hit. The projectile
        /// carries only canonical GoldPerHit and this method owns the replicated ledger.
        /// </summary>
        public bool TryAwardMutationHitGold(int playerSlot, int amount)
        {
            if (!HasStateAuthority || !IsSpawnedForAccess || amount <= 0 || (playerSlot != 1 && playerSlot != 2))
                return false;
            if (playerSlot == 1)
            {
                Player1InGameGold = AddGoldSafely(Player1InGameGold, amount);
                Player1InGameGoldEarned = AddGoldSafely(Player1InGameGoldEarned, amount);
            }
            else
            {
                Player2InGameGold = AddGoldSafely(Player2InGameGold, amount);
                Player2InGameGoldEarned = AddGoldSafely(Player2InGameGoldEarned, amount);
            }
            return true;
        }

        public bool IsBoardOccupied(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex))
                return false;
            return playerSlot == 1 ? Player1BoardOccupied[slotIndex]
                : playerSlot == 2 && Player2BoardOccupied[slotIndex];
        }

        public long GetBoardAlienId(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex)) return 0;
            return playerSlot == 1 ? Player1BoardAlienIds[slotIndex]
                : playerSlot == 2 ? Player2BoardAlienIds[slotIndex] : 0;
        }

        public byte GetBoardGrade(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex)) return 0;
            return playerSlot == 1 ? Player1BoardGrades[slotIndex]
                : playerSlot == 2 ? Player2BoardGrades[slotIndex] : (byte)0;
        }

        public bool IsBoardInjector(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex)) return false;
            return GetBoardMutationState(playerSlot, slotIndex) == MutationStateInjector;
        }

        public string GetBoardMutationType(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex)) return null;
            return playerSlot == 1 ? Player1BoardMutationTypes[slotIndex].ToString()
                : playerSlot == 2 ? Player2BoardMutationTypes[slotIndex].ToString() : null;
        }

        public byte GetBoardMutationState(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex)) return MutationStateNone;
            byte state = playerSlot == 1 ? Player1BoardMutationStates[slotIndex]
                : playerSlot == 2 ? Player2BoardMutationStates[slotIndex] : MutationStateNone;
            // Do not reactivate a locked Mythic on reconnect or after moving its tile.
            return state == MutationStatePending
                ? (byte)ResolveAlienMutationState(GetBoardMutationType(playerSlot, slotIndex))
                : state;
        }

        public bool IsBoardMutationSealed(int playerSlot, int slotIndex)
            => GetBoardMutationState(playerSlot, slotIndex) == MutationStateSealed;

        public int GetBoardMutationRerollCount(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex)) return 0;
            return playerSlot == 1 ? Player1BoardMutationRerollCounts[slotIndex]
                : playerSlot == 2 ? Player2BoardMutationRerollCounts[slotIndex] : 0;
        }

        public bool TryGetMutationAction(int playerSlot, int slotIndex, out bool initialActivation, out int cost)
        {
            initialActivation = false;
            cost = 0;
            if (_executor == null || !IsValidBoardIndex(slotIndex) || !IsBoardOccupied(playerSlot, slotIndex)
                || IsBoardInjector(playerSlot, slotIndex) || GetBoardGrade(playerSlot, slotIndex) != 4
                || GetBoardAlienId(playerSlot, slotIndex) <= 0)
                return false;

            byte state = GetBoardMutationState(playerSlot, slotIndex);
            if (state == MutationStateNone)
                initialActivation = true;
            else if (state != MutationStateActive || string.IsNullOrWhiteSpace(GetBoardMutationType(playerSlot, slotIndex)))
                return false;

            return _executor.TryGetCanonicalMutationCost(
                initialActivation,
                GetBoardMutationRerollCount(playerSlot, slotIndex),
                out cost);
        }

        private BattleRunnerLifecycle ResolveLocalLifecycle()
        {
            if (!IsSpawnedForAccess || Runner == null || _localLifecycle == null) return null;
            if (_localLifecycle.Runner == Runner) return _localLifecycle;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Isolated showrooms attach their own Single runner to the local session template.
            if (Runner.GameMode == GameMode.Single && _localLifecycle.Runner == null) return _localLifecycle;
#endif
            return null;
        }

        public int GetNetworkedPlayerSlot(PlayerRef playerRef)
        {
            if (!playerRef.IsRealPlayer)
                return 0;
            if (IsSpawnedForAccess)
            {
                if (playerRef == Player1Ref)
                    return 1;
                if (playerRef == Player2Ref)
                    return 2;
            }

            // The local roster is populated from Fusion player callbacks before
            // the replicated Player1Ref/Player2Ref fields necessarily arrive on
            // every peer. Use that authoritative identity mapping as a short
            // synchronization fallback so the local UI and host input are not
            // rejected during that window.
            BattleRunnerLifecycle lifecycle = ResolveLocalLifecycle();
            if (lifecycle != null && lifecycle.PlayerRoster.TryGet(playerRef, out BattlePlayerIdentity identity))
                return identity.PlayerSlot;
            return 0;
        }

        public bool IsMythicChoiceActive(int playerSlot) => playerSlot == 1 ? Player1MythicChoiceActive : playerSlot == 2 && Player2MythicChoiceActive;
        private byte ChoiceFlags(int playerSlot) => playerSlot == 1 ? Player1ChoiceFlags : playerSlot == 2 ? Player2ChoiceFlags : (byte)0;
        public bool HasMythicRerollPool(int playerSlot) => (ChoiceFlags(playerSlot) & RerollAvailable) != 0;
        public bool IsMythicCandidateLocked(int playerSlot, int index)
            => index >= 0 && index < 3 && IsMythicChoiceActive(playerSlot) && (ChoiceFlags(playerSlot) & (1 << index)) != 0;

        public int MythicChoicesForHint(int playerSlot)
        {
            if (playerSlot != 1 && playerSlot != 2) return -1;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_showroomMythicPool != null) return Math.Min(3, _showroomMythicPool.Length);
#endif
            return (playerSlot == 1 ? Player1MythicReadiness : Player2MythicReadiness) - 1;
        }

        private void ResetMythicPools()
        {
            _mythicPools.Clear();
            _mythicNoticeUntil = 0;
            Player1MythicReadiness = Player2MythicReadiness = 0;
            _battleMythics = null;
            Player1ChoiceFlags = Player2ChoiceFlags = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _showroomMythicPool = null;
            _showroomOwnedMythics = null;
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool EnableShowroomMythicPool(Showroom.BattleBalanceShowroomSettings settings = null)
        {
            if (!IsSpawnedForAccess || !HasStateAuthority || Runner.GameMode != GameMode.Single
                || _executor?.RuntimeSession == null || !BattleMergeResultResolver.TryReadMythicPool(out _showroomMythicPool))
                return false;
            // Keep the complete selection pool. Only mutation permissions depend on the simulated owner.
            _showroomOwnedMythics = settings?.useGrowthProfiles == true
                ? new[] { (long[])settings.Growth(1).unlockedMythicIds.Clone(), (long[])settings.Growth(2).unlockedMythicIds.Clone() }
                : null;
            return true;
        }
#endif

        internal bool MatchesEntryPlayer(BattleSessionContext session, int slot, string playerId)
        {
            if (!IsSpawnedForAccess || !HasStateAuthority || session == null || session != _boundSession
                || session != _executor?.RuntimeSession || ResolveLocalLifecycle() == null
                || string.IsNullOrWhiteSpace(playerId) || (slot != 1 && slot != 2) || (_isDailyBattleSession && slot == 2))
                return false;
            return playerId == (slot == 1 ? Player1UserId.ToString() : Player2UserId.ToString())
                && session.CanonicalBalanceVersion == _executor.CanonicalBalanceVersion
                && string.Equals(session.CanonicalContentHash, _executor.CanonicalContentHash, StringComparison.OrdinalIgnoreCase);
        }

        internal bool BindMythicUnlocks(BattleSessionContext session, int slot, string playerId, long[] unlockedIds,
            IReadOnlyCollection<long> validAttackIds)
        {
            if (!MatchesEntryPlayer(session, slot, playerId) || unlockedIds == null
                || !BattleMergeResultResolver.TryGetBattleMythicPool(validAttackIds, out var canonical)) return false;
            _battleMythics ??= canonical;
            // A reconnect cannot change the mutation permissions captured on entry.
            if (_mythicPools.TryGetValue(slot, out var existing)
                && existing.session == session && existing.playerId == playerId) return true;
            long[] pool = BattleMergeResultResolver.FilterOwnedMythics(_battleMythics, unlockedIds);
            _mythicPools[slot] = (session, playerId, pool);
            byte readiness = (byte)(1 + Math.Min(3, _battleMythics.Length));
            if (slot == 1) Player1MythicReadiness = readiness;
            else Player2MythicReadiness = readiness;
            return true;
        }

        private long[] GetOwnedMythics(int slot)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_showroomMythicPool != null && (slot == 1 || slot == 2))
                return _showroomOwnedMythics == null ? _showroomMythicPool : _showroomOwnedMythics[slot - 1];
#endif
            return _mythicPools.TryGetValue(slot, out var entry) && MatchesEntryPlayer(entry.session, slot, entry.playerId)
                ? entry.pool : null;
        }

        private bool IsOwnedMythic(int slot, long id)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Free placement can also exercise development-only Mythics excluded from choices.
            if (_showroomMythicPool != null && _showroomOwnedMythics == null) return true;
#endif
            long[] owned = GetOwnedMythics(slot);
            return owned != null && Array.IndexOf(owned, id) >= 0;
        }

        internal bool BothEntrySnapshotsReady => GetOwnedMythics(1) != null && GetOwnedMythics(2) != null;
        internal AlphaBattleSession Alpha => _localLifecycle != null ? _localLifecycle.Alpha : null;

        public event Action<int, int, int> LocalMythicMergeRejected;

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_MythicMergeRejected(int playerSlot, int source, int target, int available)
        {
            if (GetNetworkedPlayerSlot(Runner.LocalPlayer) != playerSlot) return;
            _mythicNotice = available < 0 ? "신화 해금 정보 미수신 · 합성 보류"
                : "신화 후보 정보 오류 · 합성 보류";
            _mythicNoticeUntil = Time.unscaledTime + 4f;
            LocalMythicMergeRejected?.Invoke(playerSlot, source, target);
        }

        /// <summary>
        /// Returns whether the Legendary material currently holding the pending
        /// Mythic result is locked while the player chooses a candidate. The
        /// State Authority remains the final gate; this query is also used by
        /// local presentation to avoid dragging a visually locked unit.
        /// </summary>
        public bool IsBoardSlotLockedForMythicChoice(int playerSlot, int slotIndex)
        {
            if (!IsValidBoardIndex(slotIndex) || !IsMythicChoiceActive(playerSlot))
                return false;
            int choiceSlot = playerSlot == 1 ? Player1MythicChoiceSlot : playerSlot == 2 ? Player2MythicChoiceSlot : -1;
            return choiceSlot == slotIndex;
        }

        public long GetMythicChoiceCandidate(int playerSlot, int index)
        {
            if (index < 0 || index >= 3) return 0;
            return playerSlot == 1 ? Player1MythicChoiceCandidates[index] : playerSlot == 2 ? Player2MythicChoiceCandidates[index] : 0;
        }

        public int GetMythicFreeRerolls(int playerSlot) => playerSlot == 1 ? Player1MythicFreeRerolls : playerSlot == 2 ? Player2MythicFreeRerolls : 0;
        public int GetMythicPaidRerolls(int playerSlot) => playerSlot == 1 ? Player1MythicPaidRerolls : playerSlot == 2 ? Player2MythicPaidRerolls : 0;
        public int GetMythicFreeRerollsRemaining(int playerSlot)
        {
            return BattleMergeResultResolver.TryGetMythicRerollPolicy(out int freeLimit, out _, out _, out _)
                ? RemainingRerolls(freeLimit, GetMythicFreeRerolls(playerSlot))
                : 0;
        }

        public int GetMythicPaidRerollsRemaining(int playerSlot)
        {
            return BattleMergeResultResolver.TryGetMythicRerollPolicy(out _, out int paidLimit, out _, out _)
                ? RemainingRerolls(paidLimit, GetMythicPaidRerolls(playerSlot))
                : 0;
        }

        public static int RemainingRerolls(int limit, int used)
            => Math.Max(0, limit - used);
        public int GetMythicChoiceSlot(int playerSlot)
            => playerSlot == 1 ? Player1MythicChoiceSlot : playerSlot == 2 ? Player2MythicChoiceSlot : -1;

        public int GetMythicChoiceRemainingSeconds(int playerSlot)
        {
            if (Runner == null || !Runner.IsRunning || !IsMythicChoiceActive(playerSlot))
                return 0;
            TickTimer timer = playerSlot == 1 ? Player1MythicChoiceTimer : Player2MythicChoiceTimer;
            return Mathf.Max(0, Mathf.CeilToInt(timer.RemainingTime(Runner) ?? 0f));
        }

        public int GetBossRemainingSeconds()
        {
            if (Runner == null || !Runner.IsRunning || !BossTimer.IsRunning)
                return 0;
            return Mathf.Max(0, Mathf.CeilToInt(BossTimer.RemainingTime(Runner) ?? 0f));
        }

        // Check again on receipt, including RPCs sent before the terminal transition.
        private bool CanProcessBoardCommand => HasStateAuthority && _executor != null
            && MatchState == MatchState.RUNNING && _executor.MatchState == MatchState.RUNNING;

        public bool IsPlayerActionAllowed(LaneType lane)
        {
            if (lane == LaneType.Player2Lane && Alpha?.ClientAbandoned == true) return false;
            if (Alpha != null && (!Alpha.IsRegistered || !AllowsKidnapInMatch(MatchState))) return false;
            if (_isDailyBattleSession && lane != LaneType.Player1Lane)
                return false;
            return lane switch
            {
                LaneType.Player1Lane => Player1BattleState == PlayerBattleState.ACTIVE,
                LaneType.Player2Lane => Player2BattleState == PlayerBattleState.ACTIVE,
                _ => false
            };
        }

        public override void Spawned()
        {
            ResetPresentationEvents();
            _boundSession = null;
            _localLifecycle = GetComponent<BattleRunnerLifecycle>();
            IsSpawnedForAccess = true;
            _executor = GetComponent<BattleWaveExecutor>();
            if (_executor == null)
                throw new InvalidOperationException("BattleWaveStateAuthority requires BattleWaveExecutor on the same NetworkObject.");

            _executor.OnRegularWaveCompleted += HandleRegularWaveCompleted;
            _executor.OnBossDefeated += HandleWaveCompleted;
            _executor.OnBossTimeout += HandleBossTimeout;
            _executor.OnRoundChanged += HandleRoundChanged;
            _executor.OnMatchStateChanged += HandleMatchStateChanged;
            _executor.OnPlayerMonsterCountChanged += HandlePlayerMonsterCountChanged;
            _executor.OnPlayerBattleStateChanged += HandlePlayerBattleStateChanged;
            _executor.OnPlayerMonsterWarningReached += HandlePlayerMonsterWarningReached;
            _executor.OnPlayerMonsterDangerReached += HandlePlayerMonsterDangerReached;
            _executor.OnPlayerMonsterLimitReached += HandlePlayerMonsterLimitReached;
            if (HasStateAuthority)
            {
                MatchStateValue = (int)MyDefense.Shared.Contracts.MatchState.RUNNING;
                HighestClearedWave = 0;
                IsWaveRunning = false;
                ResetFieldLimitEvents();
                SyncPlayerBattleStates();
                SyncAliveMonsterCounts();
                InitializeInGameGold(DefaultInitialInGameGold, DefaultInitialInGameGold);
                TeamInGameGold = 0;
                _killDeduplicator.Clear();
                Player1KidnapCount = 0;
                Player2KidnapCount = 0;
                Player1ConnectionStateValue = (int)PlayerConnectionState.DISCONNECTED;
                Player2ConnectionStateValue = (int)PlayerConnectionState.DISCONNECTED;
                Player1DisconnectGraceTimer = default;
                Player2DisconnectGraceTimer = default;
                BossTimer = default;
                EmptyBoardsTimer = default;
                ResetBoardOccupancy();
                ResetMythicPools();
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            UpdateBossTimer();
            if (Alpha != null) UpdateEmptyBoardsTimer();
            UpdateMythicChoiceTimers();

            BattleRunnerLifecycle lifecycle = ResolveLocalLifecycle();
            if (lifecycle == null || lifecycle.Runner == null)
                return;

            if (lifecycle.PlayerRoster.TryGetByUserIdForSlot(1, out BattlePlayerIdentity player1))
            {
                Player1Ref = player1.PlayerRef;
                Player1UserId = player1.UserId;
                Player1ConnectionStateValue = (int)PlayerConnectionState.CONNECTED;
                Player1DisconnectGraceTimer = default;
            }
            else
            {
                Player1Ref = default;
                if (!string.IsNullOrWhiteSpace(Player1UserId.ToString()))
                {
                    if (Player1ConnectionState != PlayerConnectionState.DISCONNECTED)
                        Player1DisconnectGraceTimer = TickTimer.CreateFromSeconds(Runner, DisconnectRewardGraceSeconds);
                    Player1ConnectionStateValue = (int)PlayerConnectionState.DISCONNECTED;
                }
            }
            if (lifecycle.PlayerRoster.TryGetByUserIdForSlot(2, out BattlePlayerIdentity player2))
            {
                Player2Ref = player2.PlayerRef;
                Player2UserId = player2.UserId;
                Player2ConnectionStateValue = (int)PlayerConnectionState.CONNECTED;
                Player2DisconnectGraceTimer = default;
            }
            else
            {
                Player2Ref = default;
                if (!string.IsNullOrWhiteSpace(Player2UserId.ToString()))
                {
                    if (Player2ConnectionState != PlayerConnectionState.DISCONNECTED)
                        Player2DisconnectGraceTimer = TickTimer.CreateFromSeconds(Runner, DisconnectRewardGraceSeconds);
                    Player2ConnectionStateValue = (int)PlayerConnectionState.DISCONNECTED;
                }
            }
        }

        internal const int NoUnitTimeoutSeconds = 120;

        internal static bool IsCombatUnit(bool occupied, bool injector, long alienId)
            => occupied && !injector && alienId > 0;

        private bool AnyCombatUnit()
        {
            // Disconnected players' units and temporarily locked materials still count.
            for (int player = 1; player <= 2; player++)
                for (int index = 0; IsValidBoardIndex(index); index++)
                    if (IsCombatUnit(IsBoardOccupied(player, index), IsBoardInjector(player, index), GetBoardAlienId(player, index)))
                        return true;
            return false;
        }

        internal bool EmptyBoardsExpired => EmptyBoardsTimer.Expired(Runner) && !AnyCombatUnit();

        internal static int NoUnitWarningSeconds(float remaining) =>
            remaining > 0 && remaining <= 30 ? Mathf.CeilToInt(remaining) : 0;

        internal int GetNoUnitWarningSeconds() =>
            NoUnitWarningSeconds(EmptyBoardsTimer.RemainingTime(Runner) ?? 0f);

        private void UpdateEmptyBoardsTimer()
        {
            if (!Alpha.IsRegistered || !_executor.WaitingForRegularCleanup || AnyCombatUnit())
                EmptyBoardsTimer = default;
            else if (!EmptyBoardsTimer.IsRunning)
                EmptyBoardsTimer = TickTimer.CreateFromSeconds(Runner, NoUnitTimeoutSeconds);
            else if (EmptyBoardsTimer.Expired(Runner))
                _executor.ResolveEmptyAlphaBoards(this);
        }

        private void UpdateBossTimer()
        {
            if (_executor == null || Runner == null || !Runner.IsRunning)
                return;

            if (!_executor.IsBossActive)
            {
                BossTimer = default;
                return;
            }

            if (!BossTimer.IsRunning)
            {
                float duration = _executor.ActiveBossTimeLimitSeconds;
                if (duration > 0f)
                    BossTimer = TickTimer.CreateFromSeconds(Runner, duration);
                return;
            }

            if (!BossTimer.Expired(Runner))
                return;

            BossTimer = default;
            _executor.TryResolveBossTimeoutFromAuthority();
        }

        public void RequestKidnap()
        {
            if (Object == null || !Object.IsValid) return;
            int playerSlot = GetNetworkedPlayerSlot(Runner.LocalPlayer);
            if (playerSlot <= 0 || IsMythicChoiceActive(playerSlot)) return;
            if (HasStateAuthority) ProcessKidnap(Runner.LocalPlayer);
            else RPC_RequestKidnap();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void RequestTestInjectorKidnap()
        {
            if (Alpha != null || !IsSpawnedForAccess || Object == null || !Object.IsValid || Runner == null
                || !TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot)
                || IsMythicChoiceActive(playerSlot)) return;
            if (HasStateAuthority)
                ProcessKidnap(Runner.LocalPlayer, forceInjector: true);
            else
                RPC_RequestTestInjector(Runner, Object.Id);
        }
#endif

        public void RequestMove(int fromSlotIndex, int toSlotIndex)
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid)
                return;

            // A host is already the State Authority. Applying its local input
            // directly avoids relying on a self-targeted RPC, while remote
            // clients continue to use the authoritative RPC path below.
            if (HasStateAuthority)
            {
                if (TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot))
                    if (!IsMythicChoiceActive(playerSlot)) ApplyMove(playerSlot, fromSlotIndex, toSlotIndex);
                return;
            }

            RPC_RequestMove(fromSlotIndex, toSlotIndex);
        }

        public void RequestMerge(int sourceSlotIndex, int targetSlotIndex)
            => RequestMergeOrSwap(sourceSlotIndex, targetSlotIndex);

        public void RequestMergeOrSwap(int sourceSlotIndex, int targetSlotIndex)
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid)
                return;
            if (HasStateAuthority)
            {
                if (TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot))
                    if (!IsMythicChoiceActive(playerSlot)) ApplyMergeOrSwap(playerSlot, sourceSlotIndex, targetSlotIndex);
                return;
            }
            RPC_RequestMergeOrSwap(sourceSlotIndex, targetSlotIndex);
        }

        public void RequestUseInjector(int sourceSlotIndex, int targetSlotIndex)
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid) return;
            if (HasStateAuthority)
            {
                if (TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot)) ApplyUseInjector(playerSlot, sourceSlotIndex, targetSlotIndex);
                return;
            }
            int local = GetNetworkedPlayerSlot(Runner.LocalPlayer);
            if (local > 0 && IsValidBoardIndex(targetSlotIndex) && IsBoardMutationSealed(local, targetSlotIndex))
            {
                NotifyInjectorLocked(local, sourceSlotIndex, targetSlotIndex);
                return;
            }
            RPC_RequestUseInjector(sourceSlotIndex, targetSlotIndex);
        }

        public void RequestMythicChoice(int candidateIndex)
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid || candidateIndex < 0 || candidateIndex >= 3)
                return;
            if (HasStateAuthority)
            {
                if (TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot))
                    ApplyMythicChoice(playerSlot, candidateIndex);
                return;
            }
            RPC_RequestMythicChoice(candidateIndex);
        }

        public void RequestMythicReroll()
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid) return;
            if (HasStateAuthority)
            {
                if (TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot)) ApplyMythicReroll(playerSlot);
                return;
            }
            RPC_RequestMythicReroll();
        }

        // A sale quote is valid only for the seller's exact board snapshot, including DNA.
        public static int SalePrice(byte grade) => grade <= 4 ? 25 << grade : 0;

        public int GetSaleRevision(int playerSlot) =>
            playerSlot == 1 ? Player1SaleRevision : playerSlot == 2 ? Player2SaleRevision : -1;

        private static int DisplayIndex(int player, int slot) => (player - 1) * 24 + slot;

        private bool MatchesDisplaySlot(int player, int slot, long alienId) =>
            IsSpawnedForAccess && Object != null && Object.IsValid && player is 1 or 2 &&
            IsValidBoardIndex(slot) && alienId > 0 && IsBoardOccupied(player, slot) &&
            !IsBoardInjector(player, slot) && GetBoardAlienId(player, slot) == alienId;

        public bool TryGetBoardDisplayStats(int player, int slot, long alienId, out Vector3 stats)
        {
            stats = default;
            if (!MatchesDisplaySlot(player, slot, alienId) || IsBoardSlotLockedForMythicChoice(player, slot)) return false;
            stats = BoardDisplayStats[DisplayIndex(player, slot)];
            return stats.x > 0f && stats.y > 0f && stats.z > 0f;
        }

        internal void SetBoardDisplayStats(int player, int slot, long alienId, Vector3 stats)
        {
            if (!MatchesDisplaySlot(player, slot, alienId) || !HasStateAuthority) return;
            int index = DisplayIndex(player, slot);
            if (!BoardDisplayStats[index].Equals(stats)) BoardDisplayStats.Set(index, stats);
        }

        // Clear changed cells before their view callbacks. Never present the old
        // occupant's stats if the unit/catalog isn't ready during reconciliation.
        private void BoardSlotsChanged(int player, int slot, int otherSlot = -1)
        {
            BoardDisplayStats.Set(DisplayIndex(player, slot), default);
            if (otherSlot >= 0) BoardDisplayStats.Set(DisplayIndex(player, otherSlot), default);
            InvalidateSaleQuote(player);
        }

        private void InvalidateSaleQuote(int playerSlot)
        {
            if (playerSlot == 1) Player1SaleRevision++;
            else if (playerSlot == 2) Player2SaleRevision++;
        }

        public void RequestSale(int slotIndex, long expectedAlienId, byte expectedGrade, int expectedRevision)
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid || !IsValidBoardIndex(slotIndex)) return;
            if (HasStateAuthority) ApplySale(Runner.LocalPlayer, slotIndex, expectedAlienId, expectedGrade, expectedRevision);
            else RPC_RequestSale(slotIndex, expectedAlienId, expectedGrade, expectedRevision);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestSale(int slotIndex, long expectedAlienId, byte expectedGrade, int expectedRevision, RpcInfo info = default)
        {
            if (info.Source.IsRealPlayer) ApplySale(info.Source, slotIndex, expectedAlienId, expectedGrade, expectedRevision);
        }

        private void ApplySale(PlayerRef source, int slot, long expectedId, byte expectedGrade, int expectedRevision)
        {
            if (!CanProcessBoardCommand || !IsValidBoardIndex(slot) || !TryResolvePlayerSlot(source, out int player)
                || GetPlayerConnectionState(player) != PlayerConnectionState.CONNECTED
                || source != (player == 1 ? Player1Ref : Player2Ref)
                || IsMythicChoiceActive(player) || expectedRevision != GetSaleRevision(player)
                || !IsBoardOccupied(player, slot) || IsBoardInjector(player, slot)
                || expectedId <= 0 || GetBoardAlienId(player, slot) != expectedId
                || GetBoardGrade(player, slot) != expectedGrade) return;

            LaneType lane = player == 1 ? LaneType.Player1Lane : LaneType.Player2Lane;
            int amount = SalePrice(expectedGrade);
            // Do not allow either counter to saturate and invalidate the settlement equation.
            if (amount <= 0 || !IsPlayerActionAllowed(lane)
                || GetInGameGoldForPlayerSlot(player) > int.MaxValue - amount
                || GetInGameGoldEarnedForPlayerSlot(player) > int.MaxValue - amount
                || !TryAwardGold(lane, amount)) return;

            ClearSoldSlot(player, slot);
        }

        private void ClearSoldSlot(int player, int slot)
        {
            (player == 1 ? Player1BoardOccupied : Player2BoardOccupied).Set(slot, false);
            (player == 1 ? Player1BoardAlienIds : Player2BoardAlienIds).Set(slot, 0);
            (player == 1 ? Player1BoardGrades : Player2BoardGrades).Set(slot, 0);
            (player == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes).Set(slot, default);
            (player == 1 ? Player1BoardMutationStates : Player2BoardMutationStates).Set(slot, MutationStateNone);
            (player == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts).Set(slot, 0);
            BoardSlotsChanged(player, slot);
        }

        public void RequestMutation(int slotIndex)
        {
            if (!IsSpawnedForAccess || Object == null || !Object.IsValid || !IsValidBoardIndex(slotIndex))
                return;
            if (HasStateAuthority)
            {
                if (TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot))
                    ApplyMutationRequest(playerSlot, slotIndex);
                return;
            }
            int local = GetNetworkedPlayerSlot(Runner.LocalPlayer);
            if (local is 1 or 2) RPC_RequestMutation(slotIndex, GetSaleRevision(local));
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestMergeOrSwap(int sourceSlotIndex, int targetSlotIndex, RpcInfo info = default)
        {
            if (TryResolvePlayerSlot(info.Source, out int playerSlot))
                ApplyMergeOrSwap(playerSlot, sourceSlotIndex, targetSlotIndex);
        }

        private void ApplyMergeOrSwap(int playerSlot, int sourceSlotIndex, int targetSlotIndex)
        {
            if (!CanProcessBoardCommand || !IsValidBoardIndex(sourceSlotIndex) || !IsValidBoardIndex(targetSlotIndex)
                || sourceSlotIndex == targetSlotIndex || IsMythicChoiceActive(playerSlot)) return;

            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            if (!board[sourceSlotIndex] || !board[targetSlotIndex])
            {
                ApplyMove(playerSlot, sourceSlotIndex, targetSlotIndex);
                return;
            }

            if (CanMerge(sourceSlotIndex, targetSlotIndex, board[sourceSlotIndex], board[targetSlotIndex],
                    alienIds[sourceSlotIndex], alienIds[targetSlotIndex], grades[sourceSlotIndex], grades[targetSlotIndex]))
                ApplyMerge(playerSlot, sourceSlotIndex, targetSlotIndex);
            else
                ApplySwap(playerSlot, sourceSlotIndex, targetSlotIndex);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestUseInjector(int sourceSlotIndex, int targetSlotIndex, RpcInfo info = default)
        {
            if (TryResolvePlayerSlot(info.Source, out int playerSlot)) ApplyUseInjector(playerSlot, sourceSlotIndex, targetSlotIndex);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_InjectorLocked(int player, int source, int target)
        {
            if (GetNetworkedPlayerSlot(Runner.LocalPlayer) == player) NotifyInjectorLocked(player, source, target);
        }

        private void NotifyInjectorLocked(int player, int source, int target)
        {
            _mythicNotice = "미해금 미스틱 · 인젝터 잠김";
            _mythicNoticeUntil = Time.unscaledTime + 2.5f;
            LocalMythicMergeRejected?.Invoke(player, source, target);
        }

        private void ApplyUseInjector(int playerSlot, int sourceSlotIndex, int targetSlotIndex)
        {
            if (!CanProcessBoardCommand || !IsValidBoardIndex(sourceSlotIndex)
                || !IsValidBoardIndex(targetSlotIndex) || sourceSlotIndex == targetSlotIndex) return;
            LaneType lane = playerSlot == 1 ? LaneType.Player1Lane : playerSlot == 2 ? LaneType.Player2Lane : (LaneType)(-1);
            if (!IsPlayerActionAllowed(lane) || IsMythicChoiceActive(playerSlot)) return;
            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            NetworkArray<NetworkString<_16>> mutations = playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates = playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls = playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            string mutationType = mutations[sourceSlotIndex].ToString();
            var targetMutationState = (BattleMutationState)GetBoardMutationState(playerSlot, targetSlotIndex);
            if (!board[sourceSlotIndex] || mutationStates[sourceSlotIndex] != MutationStateInjector
                || string.IsNullOrWhiteSpace(mutationType) || !board[targetSlotIndex]
                || alienIds[targetSlotIndex] <= 0) return;
            if (targetMutationState == BattleMutationState.SEALED
                || (grades[targetSlotIndex] == 4 && !IsOwnedMythic(playerSlot, alienIds[targetSlotIndex])))
            {
                RPC_InjectorLocked(playerSlot, sourceSlotIndex, targetSlotIndex);
                return;
            }
            if (!CanApplyInjectorToTarget(grades[targetSlotIndex], targetMutationState)) return;
            board.Set(sourceSlotIndex, false);
            alienIds.Set(sourceSlotIndex, 0);
            grades.Set(sourceSlotIndex, 0);
            mutations.Set(sourceSlotIndex, default);
            mutationStates.Set(sourceSlotIndex, MutationStateNone);
            mutationRerolls.Set(sourceSlotIndex, 0);
            mutations.Set(targetSlotIndex, mutationType);
            mutationStates.Set(targetSlotIndex, MutationStateActive);
            BoardSlotsChanged(playerSlot, sourceSlotIndex, targetSlotIndex);
            RPC_MutationApplied(playerSlot, sourceSlotIndex, targetSlotIndex, mutationType);
            Debug.Log($"[Fusion] Mutation Injector applied: player={playerSlot}, source={sourceSlotIndex}, target={targetSlotIndex}, mutation={mutationType}.");
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_MutationApplied(int playerSlot, int sourceSlotIndex, int targetSlotIndex, NetworkString<_16> mutationType)
        {
            MutationApplied?.Invoke(playerSlot, sourceSlotIndex, targetSlotIndex, mutationType.ToString());
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestMythicChoice(int candidateIndex, RpcInfo info = default)
        {
            if (TryResolvePlayerSlot(info.Source, out int playerSlot))
                ApplyMythicChoice(playerSlot, candidateIndex);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestMythicReroll(RpcInfo info = default)
        {
            if (TryResolvePlayerSlot(info.Source, out int playerSlot)) ApplyMythicReroll(playerSlot);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestMutation(int slotIndex, int expectedRevision, RpcInfo info = default)
        {
            // A delayed second activation must not purchase the next, more expensive reroll.
            if (info.Source.IsRealPlayer && TryResolvePlayerSlot(info.Source, out int playerSlot)
                && GetPlayerConnectionState(playerSlot) == PlayerConnectionState.CONNECTED
                && info.Source == (playerSlot == 1 ? Player1Ref : Player2Ref)
                && expectedRevision == GetSaleRevision(playerSlot))
                ApplyMutationRequest(playerSlot, slotIndex);
        }

        private void ApplyMutationRequest(int playerSlot, int slotIndex)
        {
            if (!CanProcessBoardCommand || IsMythicChoiceActive(playerSlot)
                || !TryGetMutationAction(playerSlot, slotIndex, out bool initialActivation, out int cost)
                || !IsOwnedMythic(playerSlot, GetBoardAlienId(playerSlot, slotIndex)))
                return;

            LaneType lane = playerSlot == 1 ? LaneType.Player1Lane : playerSlot == 2 ? LaneType.Player2Lane : (LaneType)(-1);
            if (!IsPlayerActionAllowed(lane))
                return;

            string currentMutation = initialActivation ? null : GetBoardMutationType(playerSlot, slotIndex);
            int rerollCount = GetBoardMutationRerollCount(playerSlot, slotIndex);
            ulong tick = Runner == null ? 0UL : (ulong)Runner.Tick.Raw;
            ulong seed = tick ^ (ulong)(playerSlot * 1009 + slotIndex * 131 + rerollCount * 8191 + (initialActivation ? 17 : 37));
            if (!_executor.TryResolveCanonicalMutation(seed, currentMutation, out string nextMutation)
                || string.IsNullOrWhiteSpace(nextMutation)
                || (!initialActivation && string.Equals(nextMutation, currentMutation, StringComparison.OrdinalIgnoreCase))
                || !TrySpendGold(lane, cost, out int remainingGold))
                return;

            NetworkArray<NetworkString<_16>> mutations = playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> states = playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> rerolls = playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            mutations.Set(slotIndex, nextMutation);
            states.Set(slotIndex, MutationStateActive);
            rerolls.Set(slotIndex, initialActivation ? (byte)0 : (byte)Math.Min(byte.MaxValue, rerollCount + 1));
            BoardSlotsChanged(playerSlot, slotIndex);
            RPC_MutationApplied(playerSlot, -1, slotIndex, nextMutation);
            Debug.Log($"[Fusion] Mythic Mutation {(initialActivation ? "activated" : "rerolled")}: player={playerSlot}, slot={slotIndex}, mutation={nextMutation}, cost={cost}, remaining={remainingGold}.");
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestMove(int fromSlotIndex, int toSlotIndex, RpcInfo info = default)
        {
            if (!TryResolvePlayerSlot(info.Source, out int playerSlot)
                || !IsValidBoardIndex(fromSlotIndex) || !IsValidBoardIndex(toSlotIndex)
                || fromSlotIndex == toSlotIndex)
                return;

            ApplyMove(playerSlot, fromSlotIndex, toSlotIndex);
        }

        private void ApplyMove(int playerSlot, int fromSlotIndex, int toSlotIndex)
        {
            if (!CanProcessBoardCommand || !IsValidBoardIndex(fromSlotIndex) || !IsValidBoardIndex(toSlotIndex)
                || fromSlotIndex == toSlotIndex
                || !IsPlayerActionAllowed(playerSlot == 1 ? LaneType.Player1Lane : playerSlot == 2 ? LaneType.Player2Lane : (LaneType)(-1))
                || IsMythicChoiceActive(playerSlot))
                return;

            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            NetworkArray<NetworkString<_16>> mutations = playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates = playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls = playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            if (!board[fromSlotIndex] || board[toSlotIndex])
                return;

            long alienId = alienIds[fromSlotIndex];
            board.Set(fromSlotIndex, false);
            board.Set(toSlotIndex, true);
            alienIds.Set(fromSlotIndex, 0);
            alienIds.Set(toSlotIndex, alienId);
            byte grade = grades[fromSlotIndex];
            grades.Set(fromSlotIndex, 0);
            grades.Set(toSlotIndex, grade);
            mutations.Set(toSlotIndex, mutations[fromSlotIndex]);
            mutations.Set(fromSlotIndex, default);
            mutationStates.Set(toSlotIndex, mutationStates[fromSlotIndex]);
            mutationStates.Set(fromSlotIndex, MutationStateNone);
            mutationRerolls.Set(toSlotIndex, mutationRerolls[fromSlotIndex]);
            mutationRerolls.Set(fromSlotIndex, 0);
            BoardSlotsChanged(playerSlot, fromSlotIndex, toSlotIndex);
            RPC_BoardChanged(playerSlot, fromSlotIndex, toSlotIndex, false, alienId, grade);
        }

        private void ApplySwap(int playerSlot, int sourceSlotIndex, int targetSlotIndex)
        {
            if (!IsValidBoardIndex(sourceSlotIndex) || !IsValidBoardIndex(targetSlotIndex)
                || sourceSlotIndex == targetSlotIndex
                || !IsPlayerActionAllowed(playerSlot == 1 ? LaneType.Player1Lane : playerSlot == 2 ? LaneType.Player2Lane : (LaneType)(-1))
                || IsMythicChoiceActive(playerSlot)) return;

            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            NetworkArray<NetworkString<_16>> mutations = playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates = playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls = playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            if (!board[sourceSlotIndex] || !board[targetSlotIndex]) return;

            long sourceAlienId = alienIds[sourceSlotIndex];
            long targetAlienId = alienIds[targetSlotIndex];
            byte sourceGrade = grades[sourceSlotIndex];
            byte targetGrade = grades[targetSlotIndex];
            NetworkString<_16> sourceMutation = mutations[sourceSlotIndex];
            NetworkString<_16> targetMutation = mutations[targetSlotIndex];
            alienIds.Set(sourceSlotIndex, targetAlienId);
            alienIds.Set(targetSlotIndex, sourceAlienId);
            grades.Set(sourceSlotIndex, targetGrade);
            grades.Set(targetSlotIndex, sourceGrade);
            mutations.Set(sourceSlotIndex, targetMutation);
            mutations.Set(targetSlotIndex, sourceMutation);
            byte sourceMutationState = mutationStates[sourceSlotIndex];
            mutationStates.Set(sourceSlotIndex, mutationStates[targetSlotIndex]);
            mutationStates.Set(targetSlotIndex, sourceMutationState);
            byte sourceMutationRerolls = mutationRerolls[sourceSlotIndex];
            mutationRerolls.Set(sourceSlotIndex, mutationRerolls[targetSlotIndex]);
            mutationRerolls.Set(targetSlotIndex, sourceMutationRerolls);
            BoardSlotsChanged(playerSlot, sourceSlotIndex, targetSlotIndex);
            RPC_BoardSwapped(playerSlot, sourceSlotIndex, targetSlotIndex);
        }

        private void ApplyMerge(int playerSlot, int sourceSlotIndex, int targetSlotIndex)
        {
            if (!IsValidBoardIndex(sourceSlotIndex) || !IsValidBoardIndex(targetSlotIndex)
                || sourceSlotIndex == targetSlotIndex
                || !IsPlayerActionAllowed(playerSlot == 1 ? LaneType.Player1Lane : playerSlot == 2 ? LaneType.Player2Lane : (LaneType)(-1))
                || IsMythicChoiceActive(playerSlot))
                return;

            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            NetworkArray<NetworkString<_16>> mutations = playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates = playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls = playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            if (!CanMerge(
                    sourceSlotIndex,
                    targetSlotIndex,
                    board[sourceSlotIndex],
                    board[targetSlotIndex],
                    alienIds[sourceSlotIndex],
                    alienIds[targetSlotIndex],
                    grades[sourceSlotIndex],
                    grades[targetSlotIndex]))
                return;

            string sourceMutation = mutations[sourceSlotIndex].ToString();
            string targetMutation = mutations[targetSlotIndex].ToString();

            ulong seed = (ulong)Runner.Tick.Raw ^ (ulong)(playerSlot * 397 + sourceSlotIndex * 17 + targetSlotIndex);
            string inheritedMutation = ResolveInheritedMutation(sourceMutation, targetMutation, seed);
            byte inheritedState = (byte)ResolveAlienMutationState(inheritedMutation);
            if (grades[sourceSlotIndex] == 3)
            {
                long[] owned = GetOwnedMythics(playerSlot);
                if (owned == null
                    || (_battleMythics == null && !BattleMergeResultResolver.TryReadMythicPool(out _battleMythics))
                    || !BattleMergeResultResolver.TryPickMythics(seed, _battleMythics, null, out long[] candidates))
                {
                    int available = owned == null ? -1 : (_battleMythics?.Length ?? 0);
                    Debug.Log($"[Fusion] Mythic merge rejected: player={playerSlot}, source={sourceSlotIndex}, target={targetSlotIndex}, eligible={available}.");
                    RPC_MythicMergeRejected(playerSlot, sourceSlotIndex, targetSlotIndex, available);
                    return;
                }
                SetMythicChoice(playerSlot, targetSlotIndex, candidates, owned);
                mutations.Set(targetSlotIndex, inheritedMutation);
                mutationStates.Set(targetSlotIndex, inheritedState);
                mutationRerolls.Set(targetSlotIndex, 0);
                board.Set(sourceSlotIndex, false);
                alienIds.Set(sourceSlotIndex, 0);
                grades.Set(sourceSlotIndex, 0);
                mutations.Set(sourceSlotIndex, default);
                mutationStates.Set(sourceSlotIndex, MutationStateNone);
                mutationRerolls.Set(sourceSlotIndex, 0);
                BoardSlotsChanged(playerSlot, sourceSlotIndex, targetSlotIndex);
                RPC_BoardChanged(playerSlot, sourceSlotIndex, targetSlotIndex, true, 0, 3);
                Debug.Log($"[Fusion] Mythic choice opened: slot={playerSlot}, target={targetSlotIndex}, candidates={string.Join(",", candidates)}.");
                return;
            }

            if (!BattleMergeResultResolver.TryResolveRandomNextGrade(grades[sourceSlotIndex], seed, out long resultAlienId, out byte resultGrade)) return;

            board.Set(sourceSlotIndex, false);
            alienIds.Set(sourceSlotIndex, 0);
            grades.Set(sourceSlotIndex, 0);
            mutations.Set(sourceSlotIndex, default);
            mutationStates.Set(sourceSlotIndex, MutationStateNone);
            mutationRerolls.Set(sourceSlotIndex, 0);
            alienIds.Set(targetSlotIndex, resultAlienId);
            grades.Set(targetSlotIndex, resultGrade);
            mutations.Set(targetSlotIndex, inheritedMutation);
            mutationStates.Set(targetSlotIndex, inheritedState);
            mutationRerolls.Set(targetSlotIndex, 0);
            BoardSlotsChanged(playerSlot, sourceSlotIndex, targetSlotIndex);
            RPC_BoardChanged(playerSlot, sourceSlotIndex, targetSlotIndex, true, resultAlienId, resultGrade);
            Debug.Log($"[Fusion] Merge request authorized: slot={playerSlot}, source={sourceSlotIndex}, target={targetSlotIndex}, alienId={alienIds[targetSlotIndex]}, grade={grades[targetSlotIndex]}.");
        }

        private void WriteMythicCandidates(int playerSlot, long[] candidates, long[] owned)
        {
            NetworkArray<long> target = playerSlot == 1 ? Player1MythicChoiceCandidates : Player2MythicChoiceCandidates;
            // Three different replacements must remain after excluding the current choices.
            byte flags = _battleMythics.Length >= 6 ? RerollAvailable : (byte)0;
            for (int index = 0; index < 3; index++)
            {
                target.Set(index, candidates[index]);
                if (Array.IndexOf(owned, candidates[index]) < 0) flags |= (byte)(1 << index);
            }
            if (playerSlot == 1) Player1ChoiceFlags = flags;
            else Player2ChoiceFlags = flags;
        }

        private void SetMythicChoice(int playerSlot, int targetSlotIndex, long[] candidates, long[] owned)
        {
            WriteMythicCandidates(playerSlot, candidates, owned);
            if (playerSlot == 1)
            {
                Player1MythicChoiceSlot = targetSlotIndex;
                Player1MythicChoiceActive = true;
                Player1MythicFreeRerolls = 0;
                Player1MythicPaidRerolls = 0;
                Player1MythicChoiceTimer = CreateMythicChoiceTimer();
            }
            else
            {
                Player2MythicChoiceSlot = targetSlotIndex;
                Player2MythicChoiceActive = true;
                Player2MythicFreeRerolls = 0;
                Player2MythicPaidRerolls = 0;
                Player2MythicChoiceTimer = CreateMythicChoiceTimer();
            }
        }

        private TickTimer CreateMythicChoiceTimer()
        {
            if (Runner == null || !Runner.IsRunning || !BattleMergeResultResolver.TryGetMythicRerollPolicy(
                    out _, out _, out _, out int timeoutSeconds) || timeoutSeconds <= 0)
                return default;
            return TickTimer.CreateFromSeconds(Runner, timeoutSeconds);
        }

        private bool CanChangeMythicChoice(int playerSlot)
        {
            return CanProcessBoardCommand && (playerSlot == 1
                ? IsPlayerActionAllowed(LaneType.Player1Lane)
                : playerSlot == 2 && IsPlayerActionAllowed(LaneType.Player2Lane));
        }

        private void UpdateMythicChoiceTimers()
        {
            if (Runner == null || !Runner.IsRunning || !CanProcessBoardCommand) return;
            if (Player1MythicChoiceActive)
            {
                if (Player1MythicChoiceTimer.IsRunning && Player1MythicChoiceTimer.Expired(Runner))
                    ApplyMythicChoice(1, 0);
            }
            else
            {
                Player1MythicChoiceTimer = default;
            }

            if (Player2MythicChoiceActive)
            {
                if (Player2MythicChoiceTimer.IsRunning && Player2MythicChoiceTimer.Expired(Runner))
                    ApplyMythicChoice(2, 0);
            }
            else
            {
                Player2MythicChoiceTimer = default;
            }
        }

        private void ApplyMythicChoice(int playerSlot, int candidateIndex)
        {
            if (!CanChangeMythicChoice(playerSlot))
                return;
            if (candidateIndex < 0 || candidateIndex >= 3) return;
            NetworkArray<long> candidates = playerSlot == 1 ? Player1MythicChoiceCandidates : Player2MythicChoiceCandidates;
            bool active = playerSlot == 1 ? Player1MythicChoiceActive : Player2MythicChoiceActive;
            int targetSlot = playerSlot == 1 ? Player1MythicChoiceSlot : Player2MythicChoiceSlot;
            if (!active || !IsValidBoardIndex(targetSlot) || candidates[candidateIndex] <= 0) return;
            long[] owned = GetOwnedMythics(playerSlot);
            if (owned == null || _battleMythics == null || Array.IndexOf(_battleMythics, candidates[candidateIndex]) < 0) return;
            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            NetworkArray<NetworkString<_16>> mutations = playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates = playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls = playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            if (!board[targetSlot] || grades[targetSlot] != 3) return;
            alienIds.Set(targetSlot, candidates[candidateIndex]);
            grades.Set(targetSlot, 4);
            string inheritedMutation = mutations[targetSlot].ToString();
            bool mutationLocked = Array.IndexOf(owned, candidates[candidateIndex]) < 0;
            mutationStates.Set(targetSlot, (byte)ResolveAlienMutationState(inheritedMutation, mutationLocked));
            mutationRerolls.Set(targetSlot, 0);
            if (playerSlot == 1)
            {
                Player1MythicChoiceActive = false;
                Player1MythicChoiceTimer = default;
            }
            else
            {
                Player2MythicChoiceActive = false;
                Player2MythicChoiceTimer = default;
            }
            BoardSlotsChanged(playerSlot, targetSlot);
            RPC_BoardChanged(playerSlot, targetSlot, targetSlot, true, candidates[candidateIndex], 4);
            Debug.Log($"[Fusion] Mythic choice selected: slot={playerSlot}, target={targetSlot}, alienId={candidates[candidateIndex]}.");
        }

        private void ApplyMythicReroll(int playerSlot)
        {
            if (!CanChangeMythicChoice(playerSlot))
                return;
            if (!BattleMergeResultResolver.TryGetMythicRerollPolicy(out int freeLimit, out int paidLimit, out int paidCost, out _)) return;
            if (!IsMythicChoiceActive(playerSlot) || !HasMythicRerollPool(playerSlot)) return;
            int freeUsed = GetMythicFreeRerolls(playerSlot);
            int paidUsed = GetMythicPaidRerolls(playerSlot);
            if (freeUsed >= freeLimit && paidUsed >= paidLimit) return;
            long[] previous = new long[3];
            for (int index = 0; index < 3; index++) previous[index] = GetMythicChoiceCandidate(playerSlot, index);
            ulong seed = (ulong)Runner.Tick.Raw ^ (ulong)(playerSlot * 997 + freeUsed * 31 + paidUsed * 131);
            long[] owned = GetOwnedMythics(playerSlot);
            if (owned == null || !BattleMergeResultResolver.TryPickMythics(seed, _battleMythics, previous, out long[] next)) return;
            if (freeUsed >= freeLimit && !TrySpendGold(playerSlot == 1 ? LaneType.Player1Lane : LaneType.Player2Lane, paidCost, out _)) return;
            WriteMythicCandidates(playerSlot, next, owned);
            if (playerSlot == 1)
            {
                if (freeUsed < freeLimit) Player1MythicFreeRerolls++;
                else Player1MythicPaidRerolls++;
            }
            else
            {
                if (freeUsed < freeLimit) Player2MythicFreeRerolls++;
                else Player2MythicPaidRerolls++;
            }
            // A successful reroll grants a fresh canonical selection window.
            // The duration is read from mythic-choice-balance.json, so the
            // current balance (10 seconds) is applied consistently on both
            // State Authority and clients.
            if (playerSlot == 1)
                Player1MythicChoiceTimer = CreateMythicChoiceTimer();
            else
                Player2MythicChoiceTimer = CreateMythicChoiceTimer();
            Debug.Log($"[Fusion] Mythic choice rerolled: player={playerSlot}, free={GetMythicFreeRerolls(playerSlot)}, paid={GetMythicPaidRerolls(playerSlot)}.");
        }

        public static bool CanMerge(
            int sourceSlotIndex,
            int targetSlotIndex,
            bool sourceOccupied,
            bool targetOccupied,
            long sourceAlienId,
            long targetAlienId,
            byte sourceGrade,
            byte targetGrade)
        {
            return IsValidBoardIndex(sourceSlotIndex)
                && IsValidBoardIndex(targetSlotIndex)
                && sourceSlotIndex != targetSlotIndex
                && sourceOccupied
                && targetOccupied
                && sourceAlienId > 0
                && sourceAlienId == targetAlienId
                && sourceGrade == targetGrade
                && sourceGrade <= 3;
        }

        /// <summary>
        /// Carries Mutation DNA through a merge. When both materials
        /// carry different DNA, the State Authority chooses one deterministically
        /// from the merge seed (50/50) so peers never diverge.
        /// </summary>
        public static string ResolveInheritedMutation(string sourceMutation, string targetMutation, ulong seed)
        {
            bool hasSource = ResolveAlienMutationState(sourceMutation) == BattleMutationState.ACTIVE;
            bool hasTarget = ResolveAlienMutationState(targetMutation) == BattleMutationState.ACTIVE;
            if (!hasSource) return hasTarget ? targetMutation : string.Empty;
            if (!hasTarget || string.Equals(sourceMutation, targetMutation, System.StringComparison.Ordinal)) return sourceMutation;
            return (seed & 1UL) == 0UL ? sourceMutation : targetMutation;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_BoardChanged(int playerSlot, int fromSlotIndex, int toSlotIndex, bool merged, long resultAlienId, byte resultGrade)
        {
            BoardChanged?.Invoke(playerSlot, fromSlotIndex, toSlotIndex, merged, resultAlienId, resultGrade);
            if(merged&&fromSlotIndex!=toSlotIndex)PublishMergePresentation(playerSlot,fromSlotIndex,toSlotIndex);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_BoardSwapped(int playerSlot, int sourceSlotIndex, int targetSlotIndex)
        {
            BoardSwapped?.Invoke(playerSlot, sourceSlotIndex, targetSlotIndex);
        }

        private bool TryResolvePlayerSlot(PlayerRef playerRef, out int playerSlot)
        {
            // The RPC source must be resolved from replicated Fusion identity
            // first. The local roster can still be initializing on the host or
            // on a late-joining peer when the move request arrives.
            if (IsSpawnedForAccess && playerRef == Player1Ref)
            {
                playerSlot = 1;
                return true;
            }

            if (IsSpawnedForAccess && playerRef == Player2Ref)
            {
                playerSlot = 2;
                return true;
            }

            BattleRunnerLifecycle lifecycle = ResolveLocalLifecycle();
            if (lifecycle != null && lifecycle.PlayerRoster.TryGet(playerRef, out BattlePlayerIdentity identity))
            {
                playerSlot = identity.PlayerSlot;
                return playerSlot == 1 || playerSlot == 2;
            }

            playerSlot = 0;
            return false;
        }

        public static bool IsValidBoardIndex(int index) => index >= 0 && index < 24;

        public static int FindFirstEmptyBoardSlot(IReadOnlyList<bool> occupied)
        {
            if (occupied == null || occupied.Count < 24)
                return -1;

            for (int index = 0; index < 24; index++)
            {
                if (!occupied[index])
                    return index;
            }

            return -1;
        }

        private static int FindFirstEmptyBoardSlot(NetworkArray<NetworkBool> board)
        {
            bool[] occupied = new bool[24];
            for (int index = 0; index < 24; index++)
                occupied[index] = board[index];
            return FindFirstEmptyBoardSlot(occupied);
        }

        private void ResetBoardOccupancy()
        {
            BoardDisplayStats.Clear();
            InvalidateSaleQuote(1);
            InvalidateSaleQuote(2);
            Player1MythicChoiceActive = false;
            Player2MythicChoiceActive = false;
            Player1MythicChoiceSlot = -1;
            Player2MythicChoiceSlot = -1;
            Player1MythicFreeRerolls = 0;
            Player1MythicPaidRerolls = 0;
            Player2MythicFreeRerolls = 0;
            Player2MythicPaidRerolls = 0;
            Player1MythicChoiceTimer = default;
            Player2MythicChoiceTimer = default;
            for (int index = 0; index < 24; index++)
            {
                Player1BoardOccupied.Set(index, false);
                Player2BoardOccupied.Set(index, false);
                Player1BoardAlienIds.Set(index, 0);
                Player2BoardAlienIds.Set(index, 0);
                Player1BoardGrades.Set(index, 0);
                Player2BoardGrades.Set(index, 0);
                Player1BoardMutationTypes.Set(index, default);
                Player2BoardMutationTypes.Set(index, default);
                Player1BoardMutationStates.Set(index, MutationStateNone);
                Player2BoardMutationStates.Set(index, MutationStateNone);
                Player1BoardMutationRerollCounts.Set(index, 0);
                Player2BoardMutationRerollCounts.Set(index, 0);
            }
            for (int index = 0; index < 3; index++)
            {
                Player1MythicChoiceCandidates.Set(index, 0);
                Player2MythicChoiceCandidates.Set(index, 0);
            }
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestKidnap(RpcInfo info = default)
        {
            if (!HasStateAuthority) return;
            ProcessKidnap(info.Source.IsRealPlayer ? info.Source : Runner.LocalPlayer);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // A fixture applies to this one attempt only, even if validation rejects it.
        private void ProcessKidnap(PlayerRef source, bool forceInjector = false)
#else
        private void ProcessKidnap(PlayerRef source)
#endif
        {
            // Host calls and Client RPC share this guard before any wallet, counter or board mutation.
            if (!HasStateAuthority || _executor == null || !AllowsKidnapInMatch(MatchState)) return;

            BattleRunnerLifecycle lifecycle = ResolveLocalLifecycle();
            if (lifecycle == null)
                return;
            if (!lifecycle.PlayerRoster.TryGet(source, out BattlePlayerIdentity identity))
                return;

            if (identity.PlayerSlot != 1 && identity.PlayerSlot != 2)
                return;
            if (!CanProcessBoardCommand)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log(
                    $"[Fusion] Kidnap rejected: MatchState must be RUNNING for slot {identity.PlayerSlot}. "
                    + $"authority={MatchState}, executor={_executor.MatchState}, "
                    + $"gold={GetInGameGoldForPlayerSlot(identity.PlayerSlot)}, "
                    + $"kidnapCount={GetKidnapCount(identity.PlayerSlot)}.");
#endif
                return;
            }
            if (IsMythicChoiceActive(identity.PlayerSlot))
                return;
            LaneType lane = identity.PlayerSlot == 1 ? LaneType.Player1Lane : LaneType.Player2Lane;
            int useCount = identity.PlayerSlot == 1 ? Player1KidnapCount : Player2KidnapCount;
            if (!IsPlayerActionAllowed(lane) || !_executor.TryGetCanonicalSummonCost(useCount, out int cost))
                return;

            NetworkArray<NetworkBool> board = identity.PlayerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            NetworkArray<long> alienIds = identity.PlayerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<NetworkString<_16>> mutationTypes = identity.PlayerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates = identity.PlayerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls = identity.PlayerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;
            int slotIndex = FindFirstEmptyBoardSlot(board);
            if (slotIndex < 0)
            {
                Debug.Log($"[Fusion] Kidnap rejected: board is full for slot {identity.PlayerSlot}.");
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            bool resolved = forceInjector
                ? _executor.TryGetCanonicalTestInjectorResult(identity.PlayerSlot, useCount, slotIndex, out BattleKidnapPoolResolver.KidnapResult kidnapResult)
                : _executor.TryGetCanonicalKidnapResult(identity.PlayerSlot, useCount, slotIndex, out kidnapResult);
#else
            bool resolved = _executor.TryGetCanonicalKidnapResult(identity.PlayerSlot, useCount, slotIndex, out BattleKidnapPoolResolver.KidnapResult kidnapResult);
#endif
            if (!resolved || !kidnapResult.IsValidKidnap)
            {
                Debug.LogError("[Fusion] Kidnap rejected: expected a Normal Alien or Mutation Injector.");
                return;
            }

            if (!TrySpendGold(lane, cost, out int remainingGold))
            {
                Debug.Log($"[Fusion] Kidnap rejected: insufficient gold for slot {identity.PlayerSlot}.");
                return;
            }

            if (identity.PlayerSlot == 1) Player1KidnapCount++;
            else Player2KidnapCount++;
            board.Set(slotIndex, true);
            alienIds.Set(slotIndex, kidnapResult.AlienId);
            mutationTypes.Set(slotIndex, kidnapResult.MutationType ?? default);
            mutationStates.Set(slotIndex, kidnapResult.IsInjector ? MutationStateInjector : MutationStateNone);
            mutationRerolls.Set(slotIndex, 0);
            byte gradeCode = kidnapResult.IsInjector ? byte.MaxValue : kidnapResult.GradeCode;
            if (identity.PlayerSlot == 1) Player1BoardGrades.Set(slotIndex, gradeCode);
            else Player2BoardGrades.Set(slotIndex, gradeCode);
            BoardSlotsChanged(identity.PlayerSlot, slotIndex);
            if (kidnapResult.IsInjector) RPC_InjectorApplied(identity.PlayerSlot, slotIndex, kidnapResult.MutationType);
            else RPC_KidnapApplied(identity.PlayerSlot, slotIndex, kidnapResult.AlienId);
            Debug.Log($"[Fusion] Kidnap request authorized: slot={identity.PlayerSlot}, result={(kidnapResult.IsInjector ? kidnapResult.MutationType : kidnapResult.AlienId.ToString())}, cost={cost}, remaining={remainingGold}.");
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_KidnapApplied(int playerSlot, int slotIndex, long alienId)
        {
            KidnapApplied?.Invoke(playerSlot, slotIndex, alienId);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_InjectorApplied(int playerSlot, int slotIndex, NetworkString<_16> mutationType)
        {
            InjectorApplied?.Invoke(playerSlot, slotIndex, mutationType.ToString());
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Reliable)]
        private void RPC_PresentationMerge(string session, ulong sequence, int player, int source, int target)
        {
            try { PresentationMergeAccepted?.Invoke(this, session, sequence, player, source, target); }
            catch (Exception error) { Debug.LogException(error); }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Reliable)]
        private void RPC_PresentationSpawn(string session, ulong sequence, NetworkId objectId, ulong runtimeId, int spawnedAtTick)
        {
            try { PresentationSpawnAccepted?.Invoke(this, session, sequence, objectId, runtimeId, spawnedAtTick); }
            catch (Exception error) { Debug.LogException(error); }
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestResonanceUpgrade(int trackValue, RpcInfo info = default)
        {
            CanonicalResonanceTrack track = (CanonicalResonanceTrack)trackValue;
            if (IsSupportedResonanceTrack(track) && TryResolvePlayerSlot(info.Source, out int playerSlot))
                ApplyResonanceUpgrade(playerSlot, track);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_ResonanceUpgraded(int playerSlot, int trackValue, int level, int remainingGold)
        {
            ResonanceUpgraded?.Invoke(playerSlot, (CanonicalResonanceTrack)trackValue, level, remainingGold);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ResetPresentationEvents();
            IsSpawnedForAccess = false;
            _boundSession = null;
            _localLifecycle = null;
            _killDeduplicator.Clear();
            if (_executor == null)
                return;

            _executor.OnRegularWaveCompleted -= HandleRegularWaveCompleted;
            _executor.OnBossDefeated -= HandleWaveCompleted;
            _executor.OnBossTimeout -= HandleBossTimeout;
            _executor.OnRoundChanged -= HandleRoundChanged;
            _executor.OnMatchStateChanged -= HandleMatchStateChanged;
            _executor.OnPlayerMonsterCountChanged -= HandlePlayerMonsterCountChanged;
            _executor.OnPlayerBattleStateChanged -= HandlePlayerBattleStateChanged;
            _executor.OnPlayerMonsterWarningReached -= HandlePlayerMonsterWarningReached;
            _executor.OnPlayerMonsterDangerReached -= HandlePlayerMonsterDangerReached;
            _executor.OnPlayerMonsterLimitReached -= HandlePlayerMonsterLimitReached;
            _executor = null;
        }

        public bool InitializeSession(
            BattleSessionContext sessionContext,
            IBattlePlayerIdentityProvider playerIdentityProvider)
        {
            // Reconnects keep the active board. A different session needs a fresh Spawn.
            if (!HasStateAuthority || _executor == null || _boundSession != null)
                return false;
            if (!TryResolveMapForInitialization(
                    sessionContext?.MapId,
                    out _,
                    out _,
                    out string mapReason))
            {
                Debug.LogError("[BattleMap] " + mapReason);
                return false;
            }
            _isDailyBattleSession = false;
            HighestClearedWave = 0;
            _executor.InitializeSession(sessionContext, playerIdentityProvider);
            _boundSession = sessionContext;
            ResetMythicPools();
            InitializeInGameGold(DefaultInitialInGameGold, DefaultInitialInGameGold);
            ResetFieldLimitEvents();
            SyncPlayerBattleStates();
            SyncAliveMonsterCounts();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool InitializeDailySession(
            BattleSessionContext sessionContext,
            IBattlePlayerIdentityProvider playerIdentityProvider,
            DailyBattleExecutionPlan executionPlan)
        {
            if (!HasStateAuthority || _executor == null || _boundSession != null || executionPlan == null)
                return false;
            if (!TryResolveMapForInitialization(
                    sessionContext?.MapId,
                    out _,
                    out _,
                    out string mapReason))
            {
                Debug.LogError("[DailyBattle] " + mapReason);
                return false;
            }
            _isDailyBattleSession = true;
            HighestClearedWave = 0;
            _executor.InitializeDailySession(sessionContext, playerIdentityProvider, executionPlan);
            _boundSession = sessionContext;
            ResetMythicPools();
            var wallet = new DailyBattleWalletInitialization(DefaultInitialInGameGold);
            Player1InGameGold = wallet.Player1Current;
            Player1InitialInGameGold = wallet.Player1Initial;
            Player1InGameGoldEarned = wallet.Player1Earned;
            Player1InGameGoldSpent = wallet.Player1Spent;
            Player2InGameGold = wallet.Player2Current;
            Player2InitialInGameGold = wallet.Player2Initial;
            Player2InGameGoldEarned = wallet.Player2Earned;
            Player2InGameGoldSpent = wallet.Player2Spent;
            TeamInGameGold = wallet.TeamGold;
            Player2KidnapCount = 0;
            ResetFieldLimitEvents();
            SyncPlayerBattleStates();
            SyncAliveMonsterCounts();
            return true;
        }
#endif

        public bool TryResolveMapForInitialization(
            string localSessionMapId,
            out string authoritativeMapId,
            out bool shouldRetry,
            out string reason)
        {
            authoritativeMapId = null;
            shouldRetry = false;
            reason = null;
            if (!IsSpawnedForAccess)
            {
                authoritativeMapId = localSessionMapId;
                return !string.IsNullOrWhiteSpace(authoritativeMapId);
            }

            string replicatedMapId = AuthoritativeMapId.ToString();
            if (!TryResolveAuthoritativeMapBinding(
                    HasStateAuthority,
                    localSessionMapId,
                    replicatedMapId,
                    out authoritativeMapId,
                    out shouldRetry,
                    out reason))
                return false;

            if (HasStateAuthority && string.IsNullOrWhiteSpace(replicatedMapId))
                AuthoritativeMapId = authoritativeMapId;
            return true;
        }

        public static bool TryResolveAuthoritativeMapBinding(
            bool isStateAuthority,
            string localSessionMapId,
            string replicatedMapId,
            out string authoritativeMapId,
            out bool shouldRetry,
            out string reason)
        {
            authoritativeMapId = null;
            shouldRetry = false;
            reason = null;
            if (string.IsNullOrWhiteSpace(localSessionMapId))
            {
                reason = "Local BattleSessionContext.MapId is required.";
                return false;
            }

            string local = localSessionMapId;
            if (!string.Equals(local, local.Trim(), StringComparison.Ordinal))
            {
                reason = "Local BattleSessionContext.MapId must match canonical text exactly.";
                return false;
            }
            string replicated = string.IsNullOrWhiteSpace(replicatedMapId) ? null : replicatedMapId;
            if (replicated != null && !string.Equals(replicated, replicated.Trim(), StringComparison.Ordinal))
            {
                reason = "Replicated authoritative mapId is not canonical exact text.";
                return false;
            }
            if (isStateAuthority)
            {
                if (replicated != null && !string.Equals(replicated, local, StringComparison.Ordinal))
                {
                    reason = "State Authority mapId is already fixed to '" + replicated
                        + "' and cannot change to '" + local + "'.";
                    return false;
                }
                authoritativeMapId = replicated ?? local;
                return true;
            }

            if (replicated == null)
            {
                shouldRetry = true;
                reason = "Waiting for replicated authoritative mapId.";
                return false;
            }
            if (!string.Equals(replicated, local, StringComparison.Ordinal))
            {
                reason = "Local BattleSessionContext.MapId '" + local
                    + "' does not match replicated authoritative mapId '" + replicated + "'.";
                return false;
            }

            authoritativeMapId = replicated;
            return true;
        }

        public bool ValidateWaveStart(out string reason)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_executor != null && _executor.IsP1ValidationArmed && _executor.IsP1ValidationStartConsumed)
                return FailValidation("The one allowed P1 validation Wave has already started.", out reason);
#endif
            if (!HasStateAuthority)
                return FailValidation("Only State Authority may start a wave.", out reason);
            if (_executor == null)
                return FailValidation("BattleWaveExecutor is unavailable.", out reason);
            if (MatchState != MatchState.RUNNING)
                return FailValidation("MatchState must be RUNNING to start a wave.", out reason);
            if (IsWaveRunning)
                return FailValidation("A wave is already running.", out reason);
            if (_executor.IsBossActive)
                return FailValidation("The current Boss is still active.", out reason);
            if (_executor.SpawnedMonsterCount > 0)
                return FailValidation("Alive monsters remain from the previous wave.", out reason);
            if (_executor.AreAllPlayersEliminated)
                return FailValidation("All players are eliminated.", out reason);

            reason = string.Empty;
            return true;
        }

        public bool ValidateWaveEnd(out string reason)
        {
            if (!HasStateAuthority)
                return FailValidation("Only State Authority may validate wave completion.", out reason);
            if (_executor == null)
                return FailValidation("BattleWaveExecutor is unavailable.", out reason);
            if (CurrentWave <= 0)
                return FailValidation("No wave has started.", out reason);
            if (MatchState != MatchState.RUNNING)
                return FailValidation("MatchState is already terminal.", out reason);
            if (IsWaveRunning || _executor.IsBossActive)
                return FailValidation("The current wave is still running.", out reason);

            reason = string.Empty;
            return true;
        }

        public bool ValidateMatchState(MatchState expected)
        {
            return MatchState == expected;
        }

        public int GetInGameGold(LaneType lane)
        {
            return lane switch
            {
                LaneType.Player1Lane => Player1InGameGold,
                LaneType.Player2Lane => Player2InGameGold,
                _ => 0
            };
        }

        public bool InitializeInGameGold(int player1Gold, int player2Gold)
        {
            if (!HasStateAuthority || player1Gold < 0 || player2Gold < 0)
                return false;

            Player1InGameGold = player1Gold;
            Player2InGameGold = player2Gold;
            Player1InitialInGameGold = player1Gold;
            Player2InitialInGameGold = player2Gold;
            Player1InGameGoldEarned = 0;
            Player2InGameGoldEarned = 0;
            Player1InGameGoldSpent = 0;
            Player2InGameGoldSpent = 0;
            return true;
        }

        public bool TrySpendGold(LaneType lane, int amount, out int remainingGold)
        {
            remainingGold = GetInGameGold(lane);
            if (!HasStateAuthority || amount <= 0
                || (_isDailyBattleSession && lane == LaneType.Player2Lane))
                return false;

            if (lane == LaneType.Player1Lane)
            {
                if (Player1InGameGold < amount) return false;
                Player1InGameGold -= amount;
                Player1InGameGoldSpent = AddGoldSafely(Player1InGameGoldSpent, amount);
                remainingGold = Player1InGameGold;
                return true;
            }

            if (lane == LaneType.Player2Lane)
            {
                if (Player2InGameGold < amount) return false;
                Player2InGameGold -= amount;
                Player2InGameGoldSpent = AddGoldSafely(Player2InGameGoldSpent, amount);
                remainingGold = Player2InGameGold;
                return true;
            }

            return false;
        }

        public bool TryAwardGold(LaneType lane, int amount)
        {
            if (!HasStateAuthority || amount < 0
                || (_isDailyBattleSession && lane == LaneType.Player2Lane))
                return false;

            if (lane == LaneType.Player1Lane)
            {
                Player1InGameGold = AddGoldSafely(Player1InGameGold, amount);
                Player1InGameGoldEarned = AddGoldSafely(Player1InGameGoldEarned, amount);
                return true;
            }

            if (lane == LaneType.Player2Lane)
            {
                Player2InGameGold = AddGoldSafely(Player2InGameGold, amount);
                Player2InGameGoldEarned = AddGoldSafely(Player2InGameGoldEarned, amount);
                return true;
            }

            return false;
        }

        public bool TryAwardTeamGold(int amount)
        {
            if (!HasStateAuthority || amount < 0 || _isDailyBattleSession)
                return false;

            TeamInGameGold = AddGoldSafely(TeamInGameGold, amount);
            return true;
        }

        public static bool TryApplyCooperativeKillGold(
            BattleMonsterLanePolicy lanePolicy,
            int canonicalKillGold,
            ref int player1Gold,
            ref int player2Gold,
            ref int player1Earned,
            ref int player2Earned)
        {
            if (canonicalKillGold <= 0
                || (lanePolicy != BattleMonsterLanePolicy.EACH_FIELD
                    && lanePolicy != BattleMonsterLanePolicy.BOSS_SHARED))
                return false;

            player1Gold = AddGoldSafely(player1Gold, canonicalKillGold);
            player2Gold = AddGoldSafely(player2Gold, canonicalKillGold);
            player1Earned = AddGoldSafely(player1Earned, canonicalKillGold);
            player2Earned = AddGoldSafely(player2Earned, canonicalKillGold);
            return true;
        }

        public bool TryAwardCooperativeKillGold(BattleMonsterLanePolicy lanePolicy, int canonicalKillGold)
        {
            if (!HasStateAuthority)
                return false;

            int player1Gold = Player1InGameGold;
            int player2Gold = Player2InGameGold;
            int player1Earned = Player1InGameGoldEarned;
            int player2Earned = Player2InGameGoldEarned;
            bool applied = _isDailyBattleSession
                ? TryApplyDailyKillGold(
                    lanePolicy,
                    canonicalKillGold,
                    ref player1Gold,
                    ref player2Gold,
                    ref player1Earned,
                    ref player2Earned)
                : TryApplyCooperativeKillGold(
                    lanePolicy,
                    canonicalKillGold,
                    ref player1Gold,
                    ref player2Gold,
                    ref player1Earned,
                    ref player2Earned);
            if (!applied)
                return false;

            Player1InGameGold = player1Gold;
            Player2InGameGold = player2Gold;
            Player1InGameGoldEarned = player1Earned;
            Player2InGameGoldEarned = player2Earned;
            return true;
        }

        public static bool TryApplyDailyKillGold(
            BattleMonsterLanePolicy lanePolicy,
            int canonicalKillGold,
            ref int player1Gold,
            ref int player2Gold,
            ref int player1Earned,
            ref int player2Earned)
        {
            if (lanePolicy != BattleMonsterLanePolicy.EACH_FIELD || canonicalKillGold <= 0)
                return false;
            player1Gold = AddGoldSafely(player1Gold, canonicalKillGold);
            player1Earned = AddGoldSafely(player1Earned, canonicalKillGold);
            return true;
        }

        public bool TryAwardMonsterKill(BattleMonsterNetworkState monster)
        {
            MonsterStat stat = monster == null ? null : monster.GetComponent<MonsterStat>();
            if (!HasStateAuthority || stat == null || !stat.IsDead || !monster.IsInitialized || _executor == null)
                return false;

            if (!_executor.TryGetCanonicalMonsterDefinition(monster.MonsterId.ToString(), out BattleMonsterDefinition definition)
                || definition.KillGold <= 0)
            {
                Debug.LogError($"[Battle] Cannot award killGold: unknown or disabled monster '{monster.MonsterId}'.");
                return false;
            }
            int killGold = definition.KillGold;

            string sessionId = monster.BattleSessionId.ToString();
            if (string.IsNullOrWhiteSpace(sessionId) || monster.RuntimeMonsterId == 0)
                return false;

            BattleRuntimeMonsterKey key;
            try
            {
                key = new BattleRuntimeMonsterKey(sessionId, monster.RuntimeMonsterId);
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (!_killDeduplicator.TryReserve(key))
                return false;

            bool awarded;
            if (monster.LanePolicy == BattleMonsterLanePolicy.BOSS_SHARED)
            {
                if (!_executor.TryResolveBossDefeatFromAuthority(monster))
                {
                    _killDeduplicator.Release(key);
                    return false;
                }
                awarded = TryAwardCooperativeKillGold(monster.LanePolicy, killGold);
            }
            else if (monster.LanePolicy == BattleMonsterLanePolicy.EACH_FIELD)
            {
                awarded = TryAwardCooperativeKillGold(monster.LanePolicy, killGold);
            }
            else
            {
                _killDeduplicator.Release(key);
                awarded = false;
            }

            if (!awarded)
            {
                _killDeduplicator.Release(key);
                return false;
            }

            TryRegisterKillAudit(monster, stat, key, killGold);
            foreach (long attackerId in stat.DamageAttackerIds)
            {
                if (attackerId == stat.LastDamageAttackerId)
                    continue;
                if (TryResolvePlayerUserIdFromAttacker(attackerId, out string supportPlayerId))
                {
                    _killDeduplicator.TryAttachSupport(key, supportPlayerId);
                    break;
                }
            }
            return awarded;
        }

        /// <summary>
        /// Records one assist for an already accepted kill. Assist statistics do
        /// not award Gold and can never reserve a second kill key.
        /// </summary>
        public bool TryRegisterSupportKill(BattleMonsterNetworkState monster, long supportPlayerId)
        {
            if (!HasStateAuthority || monster == null || !monster.IsInitialized || supportPlayerId <= 0)
                return false;

            BattleRuntimeMonsterKey key;
            try
            {
                key = new BattleRuntimeMonsterKey(monster.BattleSessionId.ToString(), monster.RuntimeMonsterId);
            }
            catch (ArgumentException)
            {
                return false;
            }

            return TryResolvePlayerUserIdFromAttacker(supportPlayerId, out string userId)
                && _killDeduplicator.TryAttachSupport(key, userId);
        }

        private void TryRegisterKillAudit(
            BattleMonsterNetworkState monster,
            MonsterStat stat,
            BattleRuntimeMonsterKey key,
            int killGold)
        {
            if (monster == null || stat == null || stat.LastDamageAttackerId <= 0)
                return;

            if (!TryResolvePlayerUserIdFromAttacker(stat.LastDamageAttackerId, out string killerPlayerId))
                return;
            string ownerPlayerId = monster.LanePolicy == BattleMonsterLanePolicy.EACH_FIELD
                ? monster.FieldOwnerPlayerId.ToString()
                : null;
            long killedAtTick = Runner == null ? 0L : (long)Runner.Tick;
            try
            {
                _killDeduplicator.TryAttachAudit(new BattleKillAuditRecord(
                    key,
                    monster.MonsterId.ToString(),
                    killerPlayerId,
                    ownerPlayerId,
                    monster.LanePolicy,
                    monster.SpawnWave,
                    killedAtTick,
                    killGold: killGold,
                    isBoss: monster.IsBoss));
            }
            catch (ArgumentException)
            {
                Debug.LogWarning($"[Battle] Kill audit skipped for runtime monster '{key}'.");
            }
        }

        private bool TryResolvePlayerUserIdFromAttacker(long attackerId, out string playerUserId)
        {
            playerUserId = null;
            if (attackerId <= 0)
                return false;

            int playerSlot = (int)(attackerId >> 32);
            playerUserId = playerSlot == 1 ? Player1UserId.ToString()
                : playerSlot == 2 ? Player2UserId.ToString()
                : null;
            return !string.IsNullOrWhiteSpace(playerUserId);
        }

        /// <summary>
        /// Handles a Boss death from the State Authority's MonsterStat callback.
        /// The runtime key and executor BossState both make this path one-shot;
        /// duplicate death callbacks cannot advance the wave or award Gold twice.
        /// </summary>
        public bool TryHandleAuthoritativeBossDefeat(BattleMonsterNetworkState monster)
        {
            MonsterStat stat = monster == null ? null : monster.GetComponent<MonsterStat>();
            if (stat == null || !stat.IsDead || monster.LanePolicy != BattleMonsterLanePolicy.BOSS_SHARED)
                return false;

            return TryAwardMonsterKill(monster);
        }

        private static int AddGoldSafely(int current, int amount)
        {
            long total = (long)current + amount;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        public bool TryStartNextWave()
        {
            string reason;
            if (!ValidateWaveStart(out reason))
                return false;
            _executor.StartNextWave();
            CurrentWave = _executor.CurrentRound;
            CurrentWaveId = _executor.CurrentWaveId ?? string.Empty;
            CurrentWaveTypeValue = _executor.IsCurrentWaveBoss ? (int)WaveType.BOSS : (int)WaveType.REGULAR;
            IsWaveRunning = _executor.IsWaveRunning;
            return true;
        }

        private static bool FailValidation(string message, out string reason)
        {
            reason = message;
            return false;
        }

        private void HandleRegularWaveCompleted(int completedWave)
        {
            HighestClearedWave = Math.Max(HighestClearedWave, completedWave);
            HandleWaveCompleted();
        }

        private void HandleRoundChanged(int round)
        {
            if (!HasStateAuthority)
                return;

            CurrentWave = round;
            EmptyBoardsTimer = default;
            if (_executor == null)
                return;

            CurrentWaveId = _executor.CurrentWaveId ?? string.Empty;
            CurrentWaveTypeValue = _executor.IsCurrentWaveBoss ? (int)WaveType.BOSS : (int)WaveType.REGULAR;
            IsWaveRunning = _executor.IsWaveRunning;
        }

        private void HandleWaveCompleted()
        {
            if (!HasStateAuthority)
                return;
            HighestClearedWave = Math.Max(HighestClearedWave, CurrentWave);
            BossTimer = default;
            IsWaveRunning = false;
        }

        private void HandleBossTimeout()
        {
            if (!HasStateAuthority)
                return;
            BossTimer = default;
            IsWaveRunning = false;
        }

        private void HandleMatchStateChanged(MatchState state)
        {
            if (!HasStateAuthority)
                return;
            MatchStateValue = (int)state;
            IsWaveRunning = state == MatchState.RUNNING && _executor != null && _executor.IsWaveRunning;
        }

        private void HandlePlayerMonsterCountChanged(LaneType lane, int count, int limit)
        {
            if (!HasStateAuthority)
                return;

            PlayerMonsterLimit = limit;
            if (lane == LaneType.Player1Lane)
                Player1AliveMonsterCount = count;
            else if (lane == LaneType.Player2Lane)
                Player2AliveMonsterCount = count;
        }

        private void HandlePlayerBattleStateChanged(LaneType lane, PlayerBattleState state)
        {
            if (!HasStateAuthority)
                return;
            if (lane == LaneType.Player1Lane)
            {
                Player1BattleStateValue = (int)state;
                if (state == PlayerBattleState.ELIMINATED)
                {
                    Player1Eliminated = true;
                    Player1EliminatedWave = Math.Max(1, CurrentWave);
                }
            }
            else if (lane == LaneType.Player2Lane)
            {
                Player2BattleStateValue = (int)state;
                if (state == PlayerBattleState.ELIMINATED)
                {
                    Player2Eliminated = true;
                    Player2EliminatedWave = Math.Max(1, CurrentWave);
                }
            }
        }

        private void HandlePlayerMonsterWarningReached(LaneType lane, int _)
        {
            if (!HasStateAuthority)
                return;
            if (lane == LaneType.Player1Lane)
                Player1WarningReached = true;
            else if (lane == LaneType.Player2Lane)
                Player2WarningReached = true;
        }

        private void HandlePlayerMonsterDangerReached(LaneType lane, int _)
        {
            if (!HasStateAuthority)
                return;
            if (lane == LaneType.Player1Lane)
                Player1DangerReached = true;
            else if (lane == LaneType.Player2Lane)
                Player2DangerReached = true;
        }

        private void HandlePlayerMonsterLimitReached(LaneType lane)
        {
            if (!HasStateAuthority)
                return;
            if (lane == LaneType.Player1Lane)
            {
                Player1Eliminated = true;
                Player1EliminatedWave = Math.Max(1, CurrentWave);
            }
            else if (lane == LaneType.Player2Lane)
            {
                Player2Eliminated = true;
                Player2EliminatedWave = Math.Max(1, CurrentWave);
            }
        }

        private void ResetFieldLimitEvents()
        {
            if (!HasStateAuthority)
                return;
            Player1WarningReached = false;
            Player2WarningReached = false;
            Player1DangerReached = false;
            Player2DangerReached = false;
            Player1Eliminated = false;
            Player2Eliminated = false;
            Player1EliminatedWave = 0;
            Player2EliminatedWave = 0;
        }

        private void SyncAliveMonsterCounts()
        {
            if (!HasStateAuthority || _executor == null)
                return;

            Player1AliveMonsterCount = _executor.Player1AliveMonsterCount;
            Player2AliveMonsterCount = _executor.Player2AliveMonsterCount;
            PlayerMonsterLimit = _executor.MonsterLimit;
        }

        private void SyncPlayerBattleStates()
        {
            if (!HasStateAuthority || _executor == null)
                return;

            Player1BattleStateValue = (int)_executor.Player1BattleState;
            Player2BattleStateValue = (int)_executor.Player2BattleState;
        }
    }
}
