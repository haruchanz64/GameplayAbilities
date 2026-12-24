using System;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Runtime.Abilities.Behaviors
{
    /// <summary>
    /// Dispatches a GameplayCueEvent on ability activation and optionally when the ability ends.
    /// </summary>
    [Serializable]
    public sealed class TriggerCueAbilityBehavior : AbilityBehaviorBase
    {
        public GameplayTag CueTag;
        public float Magnitude = 1f;
        public bool TriggerOnEnd;

        public override string DisplayName => CueTag.IsValid ? $"Cue ({CueTag.Path})" : "Trigger Cue";

        public override void OnActivate(AbilityExecutionContext context)
        {
            if (CueTag.IsValid && context?.Owner != null)
            {
                context.Owner.DispatchCue(CueTag, GameplayCuePhase.Executed, Magnitude, context.PredictionKey);
            }
        }

        public override AbilityTickStatus OnTick(AbilityExecutionContext context, float deltaTime)
        {
            return AbilityTickStatus.Completed;
        }

        public override void OnEnd(AbilityExecutionContext context, bool wasCancelled)
        {
            if (TriggerOnEnd && CueTag.IsValid && context?.Owner != null)
            {
                context.Owner.DispatchCue(CueTag, GameplayCuePhase.Removed, Magnitude, context.PredictionKey);
            }
        }
    }
}
