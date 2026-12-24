using System;
using GameplayAbilities.Runtime.Effects;

namespace GameplayAbilities.Runtime.Abilities.Behaviors
{
    /// <summary>
    /// Applies a GameplayEffectAsset to self or target when the ability activates.
    /// </summary>
    [Serializable]
    public sealed class ApplyEffectAbilityBehavior : AbilityBehaviorBase
    {
        public GameplayEffectAsset Effect;
        public AbilityEffectTarget ApplyTo = AbilityEffectTarget.Target;
        public float EffectLevel = 1f;
        public string SetByCallerKey = string.Empty;
        public float SetByCallerValue;

        public override string DisplayName => Effect != null
            ? $"Apply {Effect.ResolvedDisplayName} ({ApplyTo})"
            : $"Apply Effect ({ApplyTo})";

        public override bool CanActivate(AbilityExecutionContext context, out string failureReason)
        {
            if (Effect == null)
            {
                failureReason = "Effect asset is missing.";
                return false;
            }

            failureReason = null;
            return true;
        }

        public override void OnActivate(AbilityExecutionContext context)
        {
            if (Effect == null || context?.Owner == null)
            {
                return;
            }

            var recipient = ApplyTo == AbilityEffectTarget.Self ? context.Owner : context.Target;
            if (recipient == null)
            {
                recipient = context.Owner;
            }

            GameplayEffectSpec spec = new(Effect, context.Owner, recipient, EffectLevel, context.PredictionKey);
            if (!string.IsNullOrWhiteSpace(SetByCallerKey))
            {
                spec.SetMagnitude(SetByCallerKey, SetByCallerValue);
            }

            recipient.ApplyEffectSpec(spec);
        }

        public override AbilityTickStatus OnTick(AbilityExecutionContext context, float deltaTime)
        {
            return AbilityTickStatus.Completed;
        }
    }
}
