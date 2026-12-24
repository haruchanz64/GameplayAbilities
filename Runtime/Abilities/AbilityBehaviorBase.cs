using System;
using GameplayAbilities.Runtime.Engine;

namespace GameplayAbilities.Runtime.Abilities
{
    public enum AbilityTickStatus
    {
        Running = 0,
        Completed = 1,
        Cancelled = 2
    }

    public enum AbilityEffectTarget
    {
        Self = 0,
        Target = 1
    }

    public sealed class AbilityExecutionContext
    {
        public AbilitySystemRunner Owner { get; }
        public AbilitySystemRunner Target { get; }
        public GrantedAbilityState AbilityState { get; }
        public PredictionKey PredictionKey { get; }
        public float ElapsedSeconds => AbilityState != null ? AbilityState.ActiveElapsed : 0f;

        public AbilityExecutionContext(
            AbilitySystemRunner owner,
            AbilitySystemRunner target,
            GrantedAbilityState abilityState,
            PredictionKey predictionKey)
        {
            Owner = owner;
            Target = target ?? owner;
            AbilityState = abilityState;
            PredictionKey = predictionKey;
        }
    }

    /// <summary>
    /// Base class for deterministic, tick-driven ability behaviors discovered by TypeCache via [SerializeReference].
    /// Store mutable per-activation state carefully if one AbilityDefinitionAsset is shared across runners.
    /// </summary>
    [Serializable]
    public abstract class AbilityBehaviorBase
    {
        public abstract string DisplayName { get; }

        public virtual bool CanActivate(AbilityExecutionContext context, out string failureReason)
        {
            failureReason = null;
            return true;
        }

        public virtual void OnActivate(AbilityExecutionContext context)
        {
        }

        public virtual AbilityTickStatus OnTick(AbilityExecutionContext context, float deltaTime)
        {
            return AbilityTickStatus.Completed;
        }

        public virtual void OnEnd(AbilityExecutionContext context, bool wasCancelled)
        {
        }
    }
}
