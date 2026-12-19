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
                injector ? MutationStateInjector : hasDna ? MutationStateActive : MutationStateNone);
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
                || !IsBoardOccupied(player, slot) || IsBoardInjector(player, slot) || IsMythicChoiceActive(player)) return false;
            bool active = mutation != "NONE" && !string.IsNullOrEmpty(mutation);
            if (active && !_executor.TryGetCanonicalMutationSpec(mutation, out _)) return false;
            (player == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes).Set(slot, active ? mutation : default);
            (player == 1 ? Player1BoardMutationStates : Player2BoardMutationStates).Set(slot, active ? MutationStateActive : MutationStateNone);
            RPC_MutationApplied(player, -1, slot, active ? mutation : string.Empty);
            return true;
        }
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
