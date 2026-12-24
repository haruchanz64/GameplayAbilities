using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Runtime.Engine
{
    [Serializable]
    public struct PredictedBaseDelta
    {
        public PredictionKey PredictionKey;
        public string AttributeId;
        public float Delta;
    }

    /// <summary>
    /// Deep-copy deterministic snapshot of an AbilitySystemRunner state for rollback and replay verification.
    /// </summary>
    public sealed class AbilitySystemStateSnapshot
    {
        public uint SimulationTick;
        public int NextEffectInstanceId;
        public int NextAbilityHandle;
        public List<AttributeBaseSnapshot> AttributeBases;
        public List<ActiveGameplayEffect> ActiveEffects;
        public List<GrantedAbilityState> GrantedAbilities;
        public List<LooseTagGrantRecord> LooseTagGrants;
        public List<PredictedBaseDelta> PredictedBaseDeltas;
        public ulong StateHash;
    }
}
