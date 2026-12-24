using System;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Runtime.Abilities.Behaviors
{
    /// <summary>
    /// Grants a temporary loose GameplayTag for the lifetime of the ability activation.
    /// </summary>
    [Serializable]
    public sealed class GrantTemporaryTagBehavior : AbilityBehaviorBase
    {
        public GameplayTag Tag;

        public override string DisplayName => Tag.IsValid ? $"Grant Tag ({Tag.Path})" : "Grant Temporary Tag";

        public override void OnActivate(AbilityExecutionContext context)
        {
            if (Tag.IsValid && context?.Owner != null)
            {
                context.Owner.Tags.AddLooseTag(Tag, 1, context.PredictionKey);
            }
        }

        public override AbilityTickStatus OnTick(AbilityExecutionContext context, float deltaTime)
        {
            return AbilityTickStatus.Running;
        }

        public override void OnEnd(AbilityExecutionContext context, bool wasCancelled)
        {
            if (Tag.IsValid && context?.Owner != null)
            {
                context.Owner.Tags.RemoveLooseTag(Tag, 1, context.PredictionKey);
            }
        }
    }
}
