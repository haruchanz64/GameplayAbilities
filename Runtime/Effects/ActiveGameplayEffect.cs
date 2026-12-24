using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Engine;

namespace GameplayAbilities.Runtime.Effects
{
    /// <summary>
    /// Live instance of a Duration or Infinite GameplayEffect inside an AbilitySystemRunner.
    /// </summary>
    public sealed class ActiveGameplayEffect
    {
        public int InstanceId;
        public GameplayEffectAsset Definition;
        public int SourceRunnerId;
        public AbilitySystemRunner SourceRunner;
        public float Level = 1f;
        public float RemainingSeconds;
        public float PeriodTimerSeconds;
        public int StackCount = 1;
        public PredictionKey PredictionKey;
        public bool IsInhibited;
        public Dictionary<string, float> SetByCallerMagnitudes;

        public ActiveGameplayEffect Clone()
        {
            return new ActiveGameplayEffect
            {
                InstanceId = InstanceId,
                Definition = Definition,
                SourceRunnerId = SourceRunnerId,
                SourceRunner = SourceRunner,
                Level = Level,
                RemainingSeconds = RemainingSeconds,
                PeriodTimerSeconds = PeriodTimerSeconds,
                StackCount = StackCount,
                PredictionKey = PredictionKey,
                IsInhibited = IsInhibited,
                SetByCallerMagnitudes = SetByCallerMagnitudes != null
                    ? new Dictionary<string, float>(SetByCallerMagnitudes, StringComparer.OrdinalIgnoreCase)
                    : null
            };
        }
    }
}
