#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Fusion;
using UnityEngine;
using MyDefense.Battle.Runtime;

namespace MyDefense.Battle
{
    public sealed partial class BattleWaveStateAuthority
    {
        public void RequestDevelopmentMythicFixture(long alienId, string mutationType)
        {
            if (Alpha != null || !IsSpawnedForAccess || Object == null || !Object.IsValid || Runner == null)
                return;

            if (!TryResolvePlayerSlot(Runner.LocalPlayer, out int playerSlot))
                return;

            if (HasStateAuthority)
            {
                ApplyDevelopmentMythicFixture(playerSlot, alienId, mutationType);
                return;
            }

            NetworkString<_16> networkMutation = mutationType;
            RPC_RequestDevelopmentMythicFixture(Runner, Object.Id, alienId, networkMutation);
        }

        // Static fixture RPCs do not consume instance RPC indices. Editor and release
        // peers must have identical BattleWaveStateAuthority layouts and command IDs.
        private static bool TryGetFixtureAuthority(NetworkRunner runner, NetworkId id, PlayerRef source,
            out BattleWaveStateAuthority authority, out int playerSlot)
        {
            authority = null;
            playerSlot = 0;
            if (runner == null || !runner.IsRunning || !runner.IsServer || !source.IsRealPlayer
                || !runner.TryFindObject(id, out var obj) || obj == null || !obj.IsValid
                || !obj.TryGetComponent(out authority) || !authority.IsSpawnedForAccess
                || authority.Runner != runner || !authority.HasStateAuthority || authority.Alpha != null)
                return false;

            var lifecycle = authority.ResolveLocalLifecycle();
            return lifecycle != null && lifecycle.PlayerRoster.TryGet(source, out var identity)
                && authority.TryResolvePlayerSlot(source, out playerSlot) && playerSlot == identity.PlayerSlot;
        }

        [Rpc(InvokeLocal = false)]
        private static void RPC_RequestTestInjector(NetworkRunner runner, NetworkId id, RpcInfo info = default)
        {
            if (TryGetFixtureAuthority(runner, id, info.Source, out var authority, out _))
                authority.ProcessKidnap(info.Source, forceInjector: true);
        }

        [Rpc(InvokeLocal = false)]
        private static void RPC_RequestDevelopmentMythicFixture(
            NetworkRunner runner,
            NetworkId id,
            long alienId,
            NetworkString<_16> mutationType,
            RpcInfo info = default)
        {
            if (TryGetFixtureAuthority(runner, id, info.Source, out var authority, out int playerSlot))
                authority.ApplyDevelopmentMythicFixture(playerSlot, alienId, mutationType.ToString());
        }

        private void ApplyDevelopmentMythicFixture(int playerSlot, long alienId, string mutationType)
        {
            if (!HasStateAuthority || _executor == null || IsMythicChoiceActive(playerSlot))
                return;

            if (!DevelopmentMythicFixtureRules.TryNormalize(
                    alienId, mutationType, out string normalizedMutation, out string reason))
            {
                Debug.LogWarning($"[P1 Fixture] Rejected: {reason}");
                return;
            }

            if (normalizedMutation != DevelopmentMythicFixtureRules.NoneMutation
                && !_executor.TryGetCanonicalMutationSpec(normalizedMutation, out _))
            {
                Debug.LogWarning($"[P1 Fixture] Rejected: canonical Mutation {normalizedMutation} is unavailable.");
                return;
            }

            NetworkArray<NetworkBool> board = playerSlot == 1 ? Player1BoardOccupied : Player2BoardOccupied;
            int slotIndex = FindFirstEmptyBoardSlot(board);
            if (slotIndex < 0)
            {
                Debug.LogWarning($"[P1 Fixture] Rejected: player {playerSlot} board is full.");
                return;
            }

            NetworkArray<long> alienIds = playerSlot == 1 ? Player1BoardAlienIds : Player2BoardAlienIds;
            NetworkArray<byte> grades = playerSlot == 1 ? Player1BoardGrades : Player2BoardGrades;
            NetworkArray<NetworkString<_16>> mutationTypes =
                playerSlot == 1 ? Player1BoardMutationTypes : Player2BoardMutationTypes;
            NetworkArray<byte> mutationStates =
                playerSlot == 1 ? Player1BoardMutationStates : Player2BoardMutationStates;
            NetworkArray<byte> mutationRerolls =
                playerSlot == 1 ? Player1BoardMutationRerollCounts : Player2BoardMutationRerollCounts;

            bool pureMythic = normalizedMutation == DevelopmentMythicFixtureRules.NoneMutation;
            board.Set(slotIndex, true);
            alienIds.Set(slotIndex, alienId);
            grades.Set(slotIndex, 4);
            mutationTypes.Set(slotIndex, pureMythic ? default : normalizedMutation);
            mutationStates.Set(slotIndex, pureMythic ? MutationStateNone : MutationStateActive);
            mutationRerolls.Set(slotIndex, 0);

            InvalidateSaleQuote(playerSlot);
            RPC_KidnapApplied(playerSlot, slotIndex, alienId);
            Debug.Log($"[P1 Fixture] Spawned Mythic: player={playerSlot}, slot={slotIndex}, alienId={alienId}, mutation={normalizedMutation}.");
        }
    }
}
#endif
