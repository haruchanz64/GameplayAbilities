using System;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Runtime.Abilities.Behaviors
{
    /// <summary>
    /// Keeps an ability active for DurationSeconds and applies an optional CompletionEffect if not cancelled.
    /// </summary>
    [Serializable]
    public sealed class ChannelDurationBehavior : AbilityBehaviorBase
    {
        public float DurationSeconds = 1.5f;
        public GameplayTag ChannelTag;
        public GameplayEffectAsset CompletionEffect;
        public AbilityEffectTarget CompletionTarget = AbilityEffectTarget.Target;

        public override string DisplayName => $"Channel ({DurationSeconds:0.##}s)";

        public override void OnActivate(AbilityExecutionContext context)
        {
            if (ChannelTag.IsValid && context?.Owner != null)
            {
                context.Owner.Tags.AddLooseTag(ChannelTag, 1, context.PredictionKey);
            }
        }

        public override AbilityTickStatus OnTick(AbilityExecutionContext context, float deltaTime)
        {
            if (context == null)
            {
                return AbilityTickStatus.Cancelled;
            }

            return context.ElapsedSeconds >= DurationSeconds
                ? AbilityTickStatus.Completed
                : AbilityTickStatus.Running;
        }

        public override void OnEnd(AbilityExecutionContext context, bool wasCancelled)
        {
            if (context?.Owner == null)
            {
                return;
            }

            if (ChannelTag.IsValid)
            {
                context.Owner.Tags.RemoveLooseTag(ChannelTag, 1, context.PredictionKey);
            }

            if (!wasCancelled && CompletionEffect != null)
            {
                var recipient = CompletionTarget == AbilityEffectTarget.Self ? context.Owner : context.Target;
                recipient ??= context.Owner;
                recipient.ApplyEffectSpec(new GameplayEffectSpec(CompletionEffect, context.Owner, recipient, 1f, context.PredictionKey));
            }
        }
    }
}
