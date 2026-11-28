using System;

namespace MyDefense.Shared.Contracts
{
    /// <summary>Read-only local evidence of accepted health loss. Never used to decide damage.</summary>
    public readonly struct AppliedDamageObservation
    {
        public readonly DamagePayload Payload;
        public readonly float EffectiveDamage;
        public readonly float Overkill;
        public readonly bool Killed;
        public AppliedDamageObservation(DamagePayload payload, float effectiveDamage, bool killed)
        {
            Payload = payload;
            EffectiveDamage = effectiveDamage;
            Overkill = Math.Max(0f, payload.Amount - effectiveDamage);
            Killed = killed;
        }
    }
}
