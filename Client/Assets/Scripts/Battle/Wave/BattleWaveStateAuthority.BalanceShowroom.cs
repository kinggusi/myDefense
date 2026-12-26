#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using System.Text;
using Fusion;
using MyDefense.Battle.Balance.Canonical;
using UnityEngine;

namespace MyDefense.Battle
{
    public sealed partial class BattleWaveStateAuthority
    {
        public bool IsBalanceShowroomSession => IsSpawnedForAccess && HasStateAuthority && Runner != null
            && Runner.GameMode == GameMode.Single && _executor?.RuntimeSession != null
            && _executor.RuntimeSession.BattleSessionId.StartsWith("BALANCE-SHOWROOM-", StringComparison.Ordinal);
        public bool IsBalanceShowroomFreeSession => IsBalanceShowroomSession
            && _executor.RuntimeSession.BattleSessionId.StartsWith("BALANCE-SHOWROOM-FREE-", StringComparison.Ordinal);

#if UNITY_EDITOR
        // Instance-only: each new Single session creates its own authority.
        internal Showroom.BattleBalanceShowroom.UnitDraft CombatDraft { get; set; }
#endif

        public bool TryBalanceShowroomSpawn(int player, int slot, long alienId, string mutation, bool injector = false)
        {
            if (!IsBalanceShowroomFreeSession || MatchState != MyDefense.Shared.Contracts.MatchState.RUNNING || player < 1 || player > 2
                || !IsValidBoardIndex(slot) || IsBoardOccupied(player, slot) || IsMythicChoiceActive(player)) return false;
            byte grade = byte.MaxValue;
            if (!injector && !TryBalanceShowroomGrade(alienId, out grade)) return false;
            bool hasDna = !string.IsNullOrEmpty(mutation) && mutation != "NONE";
            if (hasDna && !_executor.TryGetCanonicalMutationSpec(mutation, out _)) return false;
            if (injector && (!hasDna || mutation == "BLANK")) return false;
            (player == 1 ? Player1BoardOccupied : Player2BoardOccupied).Set(slot, true);
            (player == 1 ? Player1BoardAlienIds : Player2BoardAlienIds).Set(slot, injector ? 0 : alienId);
            (player == 1 ? Player1BoardGrades : Player2BoardGrades).Set(slot, grade);
            (player == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes).Set(slot, hasDna ? mutation : default);
            (player == 1 ? Player1BoardMutationStates : Player2BoardMutationStates).Set(slot,
                injector ? MutationStateInjector : (byte)ResolveAlienMutationState(mutation, grade == 4 && !IsOwnedMythic(player, alienId)));
            (player == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts).Set(slot, 0);
            if (injector) RPC_InjectorApplied(player, slot, mutation); else RPC_KidnapApplied(player, slot, alienId);
            return true;
        }
        public bool TryBalanceShowroomRemove(int player, int slot)
        {
            if (!IsBalanceShowroomFreeSession || player < 1 || player > 2 || !IsValidBoardIndex(slot)
                || IsMythicChoiceActive(player)) return false;
            (player == 1 ? Player1BoardOccupied : Player2BoardOccupied).Set(slot, false);
            (player == 1 ? Player1BoardAlienIds : Player2BoardAlienIds).Set(slot, 0);
            (player == 1 ? Player1BoardGrades : Player2BoardGrades).Set(slot, 0);
            (player == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes).Set(slot, default);
            (player == 1 ? Player1BoardMutationStates : Player2BoardMutationStates).Set(slot, MutationStateNone);
            return true;
        }
        public bool TryBalanceShowroomDna(int player, int slot, string mutation)
        {
            if (!IsBalanceShowroomFreeSession || player < 1 || player > 2 || !IsValidBoardIndex(slot)
                || !IsBoardOccupied(player, slot) || IsBoardInjector(player, slot) || IsBoardMutationSealed(player, slot)
                || IsMythicChoiceActive(player)) return false;
            bool active = mutation != "NONE" && !string.IsNullOrEmpty(mutation);
            if (active && !_executor.TryGetCanonicalMutationSpec(mutation, out _)) return false;
            (player == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes).Set(slot, active ? mutation : default);
            (player == 1 ? Player1BoardMutationStates : Player2BoardMutationStates).Set(slot, active ? MutationStateActive : MutationStateNone);
            RPC_MutationApplied(player, -1, slot, active ? mutation : string.Empty);
            return true;
        }
#if UNITY_EDITOR
        private bool CanRunProgressTrial(int player) => IsBalanceShowroomFreeSession && CanProcessBoardCommand
            && Runner.IsRunning && (player == 1 || player == 2)
            && IsPlayerActionAllowed(player == 1 ? LaneType.Player1Lane : LaneType.Player2Lane);

        public bool TryProgressKidnap(int player)
        {
            if (!CanRunProgressTrial(player) || IsMythicChoiceActive(player) || ForceNextInjector) return false;
            int count = GetKidnapCount(player), gold = GetInGameGoldForPlayerSlot(player);
            var board = player == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            int empty = FindFirstEmptyBoardSlot(board);
            if (empty < 0 || !_executor.TryGetCanonicalSummonCost(count, out int cost) || cost <= 0 || gold < cost) return false;
            var roster = ResolveLocalLifecycle()?.PlayerRoster;
            if (roster == null) return false;
            if (!roster.TryGetByUserIdForSlot(player, out var identity))
            {
                // The Single runner has only one real connection. Register a local-only second identity.
                if (player != 2 || !roster.TryGetByUserIdForSlot(1, out var first)
                    || first.PlayerRef != Runner.LocalPlayer || first.UserId != "balance-lab-p1") return false;
                var second = PlayerRef.FromIndex(0);
                if (second == Runner.LocalPlayer) second = PlayerRef.FromIndex(1);
                if (roster.TryGet(second, out _) || !roster.TryAdd(second, "balance-lab-p2", out identity)) return false;
            }
            if (identity.PlayerSlot != player || identity.UserId != "balance-lab-p" + player) return false;
            ProcessKidnap(identity.PlayerRef);
            return GetKidnapCount(player) == count + 1 && IsBoardOccupied(player, empty)
                && GetInGameGoldForPlayerSlot(player) == gold - cost;
        }

        public bool TryProgressMerge(int player, int source, int target)
        {
            if (!CanRunProgressTrial(player) || IsMythicChoiceActive(player)
                || !IsValidBoardIndex(source) || !IsValidBoardIndex(target)
                || !CanMerge(source, target, IsBoardOccupied(player, source), IsBoardOccupied(player, target),
                    GetBoardAlienId(player, source), GetBoardAlienId(player, target), GetBoardGrade(player, source), GetBoardGrade(player, target))) return false;
            byte grade = GetBoardGrade(player, source);
            if (grade == 3 && GetOwnedMythics(player) == null) return false;
            ApplyMerge(player, source, target);
            return !IsBoardOccupied(player, source) && IsBoardOccupied(player, target)
                && (grade == 3 ? IsMythicChoiceActive(player) : GetBoardGrade(player, target) == grade + 1);
        }

        public bool CanProgressFreeReroll(int player) =>
            CanRunProgressTrial(player) && IsMythicChoiceActive(player) && HasMythicRerollPool(player)
            && GetMythicFreeRerollsRemaining(player) > 0
            && IsMythicCandidateLocked(player,0) && IsMythicCandidateLocked(player,1) && IsMythicCandidateLocked(player,2);

        public bool TryProgressFreeReroll(int player)
        {
            // ApplyMythicReroll may spend gold after the free limit. Never enter it in that case.
            if (!CanProgressFreeReroll(player)) return false;
            int gold = GetInGameGoldForPlayerSlot(player);
            int free = GetMythicFreeRerolls(player), paid = GetMythicPaidRerolls(player);
            ApplyMythicReroll(player);
            return IsMythicChoiceActive(player) && GetMythicFreeRerolls(player) == free+1
                && GetMythicPaidRerolls(player) == paid && GetInGameGoldForPlayerSlot(player) == gold;
        }

        public bool TryProgressChoice(int player, int candidateIndex)
        {
            if (!CanRunProgressTrial(player) || !IsMythicChoiceActive(player) || candidateIndex < 0 || candidateIndex >= 3) return false;
            int target = GetMythicChoiceSlot(player);
            long candidate = GetMythicChoiceCandidate(player, candidateIndex);
            if (!IsValidBoardIndex(target) || candidate <= 0 || !IsBoardOccupied(player, target) || GetBoardGrade(player, target) != 3) return false;
            ApplyMythicChoice(player, candidateIndex);
            return !IsMythicChoiceActive(player) && GetBoardAlienId(player, target) == candidate && GetBoardGrade(player, target) == 4;
        }

        public bool TryProgressInjector(int player, int source, int target)
        {
            if (!CanRunProgressTrial(player) || IsMythicChoiceActive(player) || !IsValidBoardIndex(source) || !IsValidBoardIndex(target)
                || source == target || !IsBoardOccupied(player, source) || !IsBoardInjector(player, source)
                || !IsBoardOccupied(player, target) || IsBoardInjector(player, target)) return false;
            string dna = GetBoardMutationType(player, source);
            long targetId = GetBoardAlienId(player, target);
            int gold = GetInGameGoldForPlayerSlot(player);
            if (targetId <= 0 || string.IsNullOrWhiteSpace(dna)) return false;
            ApplyUseInjector(player, source, target);
            return !IsBoardOccupied(player, source) && IsBoardOccupied(player, target)
                && GetBoardAlienId(player, target) == targetId && GetBoardMutationState(player, target) == MutationStateActive
                && string.Equals(GetBoardMutationType(player, target), dna, StringComparison.Ordinal)
                && GetInGameGoldForPlayerSlot(player) == gold;
        }

        public bool TryProgressMutation(int player, int slot)
        {
            if (!CanRunProgressTrial(player) || IsMythicChoiceActive(player)
                || !TryGetMutationAction(player, slot, out var initial, out var cost) || !initial) return false;
            int before = GetInGameGoldForPlayerSlot(player);
            if (before < cost) return false;
            ApplyMutationRequest(player, slot);
            return GetBoardMutationState(player, slot) == MutationStateActive
                && GetInGameGoldForPlayerSlot(player) == before - cost;
        }

        // Restore only in a fresh local session before any waves. The saved balance is the new
        // opening wallet, not an injection of earned gold. Upgrade and summon prices continue.
        public bool TryRestoreTrialEconomy(int player, int balance, int kidnaps, int resonance)
        {
            if (!CanRunGrowthTrial(player) || balance < 0 || kidnaps < 0 || kidnaps > 1000000
                || resonance < 0 || resonance > 5 || GetKidnapCount(player) != 0
                || GetInGameGoldSpentForPlayerSlot(player) != 0 || GetInGameGoldEarnedForPlayerSlot(player) != 0
                || GetResonanceLevel(player, CanonicalResonanceTrack.MYTHIC) != 0
                || (resonance != 0 && !_executor.TryGetCanonicalResonanceLevel(CanonicalResonanceTrack.MYTHIC, resonance, out _)))
                return false;
            for (int slot = 0; slot < 24; slot++) if (IsBoardOccupied(player, slot)) return false;
            if (player == 1)
            {
                Player1InGameGold = Player1InitialInGameGold = balance;
                Player1KidnapCount = kidnaps;
            }
            else
            {
                Player2InGameGold = Player2InitialInGameGold = balance;
                Player2KidnapCount = kidnaps;
            }
            SetResonanceLevel(player, CanonicalResonanceTrack.MYTHIC, resonance);
            return true;
        }

        public bool TryProgressResonance(int player, CanonicalResonanceTrack track)
        {
            if (!CanRunProgressTrial(player) || IsMythicChoiceActive(player) || !IsSupportedResonanceTrack(track)) return false;
            int level = GetResonanceLevel(player, track), gold = GetInGameGoldForPlayerSlot(player);
            if (!_executor.TryGetCanonicalResonanceLevel(track, level + 1, out var balance)
                || balance == null || balance.RequiredGold <= 0 || gold < balance.RequiredGold) return false;
            ApplyResonanceUpgrade(player, track);
            return GetResonanceLevel(player, track) == level + 1 && GetInGameGoldForPlayerSlot(player) == gold - balance.RequiredGold;
        }

        private bool CanRunGrowthTrial(int player) => IsBalanceShowroomFreeSession
            && MatchState == MyDefense.Shared.Contracts.MatchState.RUNNING
            && !_executor.BalanceShowroomWavesStarted && (player == 1 || player == 2);

        // Editor validation only: use the real upgrade path, including its Gold cost.
        public bool TryTrialResonance(int player, CanonicalResonanceTrack track)
        {
            if (!CanRunGrowthTrial(player) || !IsSupportedResonanceTrack(track)) return false;
            int beforeLevel = GetResonanceLevel(player, track);
            int beforeGold = GetInGameGoldForPlayerSlot(player);
            if (!_executor.TryGetCanonicalResonanceLevel(track, beforeLevel + 1, out var balance)
                || balance == null || balance.RequiredGold <= 0 || beforeGold < balance.RequiredGold) return false;
            ApplyResonanceUpgrade(player, track);
            return GetResonanceLevel(player, track) == beforeLevel + 1
                && GetInGameGoldForPlayerSlot(player) == beforeGold - balance.RequiredGold;
        }

        // Both local boards can exercise the real consumption/application path before waves start.
        public bool TryTrialInjector(int player, int source, int target)
        {
            if (!CanRunGrowthTrial(player) || !IsValidBoardIndex(source) || !IsValidBoardIndex(target)
                || source == target || !IsBoardOccupied(player, source) || !IsBoardInjector(player, source)
                || !IsBoardOccupied(player, target) || IsBoardInjector(player, target)) return false;
            string dna = GetBoardMutationType(player, source);
            long targetId = GetBoardAlienId(player, target);
            int beforeGold = GetInGameGoldForPlayerSlot(player);
            if (targetId <= 0 || string.IsNullOrWhiteSpace(dna)) return false;
            ApplyUseInjector(player, source, target);
            return !IsBoardOccupied(player, source) && IsBoardOccupied(player, target)
                && GetBoardAlienId(player, target) == targetId
                && GetBoardMutationState(player, target) == MutationStateActive
                && string.Equals(GetBoardMutationType(player, target), dna, StringComparison.Ordinal)
                && GetInGameGoldForPlayerSlot(player) == beforeGold;
        }
#endif
        public static bool TryBalanceShowroomGrade(long id, out byte grade)
        {
            grade = 0;
            var source = new StreamingAssetsCanonicalBalanceFileSource();
            if (!source.TryReadAllBytes("alien-spec.json", out byte[] bytes)) return false;
            var rows = JsonUtility.FromJson<ShowroomAlienRows>("{\"items\":" + Encoding.UTF8.GetString(bytes) + "}");
            var row = rows?.items?.FirstOrDefault(x => x.alienId == id);
            if (row == null) return false;
            int index = Array.IndexOf(new[] { "NORMAL", "EPIC", "UNIQUE", "LEGEND", "MYTHIC" }, row.grade);
            if (index < 0) return false;
            grade = (byte)index; return true;
        }
        [Serializable] private sealed class ShowroomAlienRows { public ShowroomAlienRow[] items; }
        [Serializable] private sealed class ShowroomAlienRow { public long alienId; public string grade; }
    }
}
#endif
