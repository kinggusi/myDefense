using System;

namespace MyDefense.Shared.Contracts
{
    [Serializable]
    public struct DamagePayload
    {
        public string BattleSessionId;
        public ulong RuntimeProjectileId;
        public ulong TargetRuntimeId;
        public long AttackerId;
        public float Amount;
        public bool IsCritical;
        public string ActiveMutationType;
        // Local diagnostics only: not a balance input, RPC field or persisted contract.
        [NonSerialized] public DamageObservationKind ObservationKind;

        public bool IsFinitePositive()
        {
            return Amount > 0f && !float.IsNaN(Amount) && !float.IsInfinity(Amount);
        }
    }

    public enum DamageObservationKind { Direct, Splash, DamageOverTime }
}
