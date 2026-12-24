using System;
using GameplayAbilities.Runtime.Engine;

namespace GameplayAbilities.Runtime.Abilities
{
    /// <summary>
    /// Runtime record for an ability granted to an AbilitySystemRunner.
    /// </summary>
    [Serializable]
    public sealed class GrantedAbilityState
    {
        public int Handle;
        public AbilityDefinitionAsset Definition;
        public bool IsActive;
        public float ActiveElapsed;
        public float CooldownRemaining;
        public PredictionKey ActivePredictionKey;
        [NonSerialized]
        public AbilitySystemRunner CurrentTarget;

        public GrantedAbilityState Clone()
        {
            return new GrantedAbilityState
            {
                Handle = Handle,
                Definition = Definition,
                IsActive = IsActive,
                ActiveElapsed = ActiveElapsed,
                CooldownRemaining = CooldownRemaining,
                ActivePredictionKey = ActivePredictionKey,
                CurrentTarget = CurrentTarget
            };
        }
    }
}
