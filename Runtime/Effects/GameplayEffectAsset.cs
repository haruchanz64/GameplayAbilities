using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;

namespace GameplayAbilities.Runtime.Effects
{
    public enum EffectDurationPolicy
    {
        Instant = 0,
        Duration = 1,
        Infinite = 2
    }

    public enum EffectStackingPolicy
    {
        None = 0,
        AggregateBySource = 1,
        AggregateByTarget = 2
    }

    public enum EffectStackRefreshPolicy
    {
        RefreshOnSuccessfulApplication = 0,
        NeverRefresh = 1
    }

    public enum EffectStackExpirationPolicy
    {
        ClearEntireStack = 0,
        RemoveSingleStackAndRefresh = 1
    }

    [Serializable]
    public sealed class AttributeModifierDefinition
    {
        public string AttributeId = "Health";
        public ModifierOperation Operation = ModifierOperation.Add;

        [SerializeReference]
        public ModifierMagnitudeCalculatorBase Calculator = new FlatMagnitudeCalculator(0f);

        public AttributeModifierDefinition()
        {
        }

        public AttributeModifierDefinition(
            string attributeId,
            ModifierOperation operation,
            ModifierMagnitudeCalculatorBase calculator)
        {
            AttributeId = attributeId;
            Operation = operation;
            Calculator = calculator;
        }
    }

    /// <summary>
    /// Defines an instant, duration, infinite, or periodic GameplayEffect with modifiers, stacking, and tag rules.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplayEffectAsset", menuName = "GameplayAbilities/Gameplay Effect", order = 30)]
    public sealed class GameplayEffectAsset : ScriptableObject
    {
        public string EffectId = string.Empty;
        public string DisplayName = string.Empty;

        [Header("Duration & Period")]
        public EffectDurationPolicy DurationPolicy = EffectDurationPolicy.Instant;
        public float DurationSeconds = 3f;
        public float PeriodSeconds;
        public bool ExecutePeriodicOnApplication;

        [Header("Stacking")]
        public EffectStackingPolicy StackingPolicy = EffectStackingPolicy.None;
        [Min(1)]
        public int MaxStacks = 1;
        public EffectStackRefreshPolicy StackRefreshPolicy = EffectStackRefreshPolicy.RefreshOnSuccessfulApplication;
        public EffectStackExpirationPolicy StackExpirationPolicy = EffectStackExpirationPolicy.ClearEntireStack;

        [Header("Attribute Modifiers")]
        public List<AttributeModifierDefinition> Modifiers = new();

        [Header("Tags")]
        public List<GameplayTag> GrantedTags = new();
        public List<GameplayTag> ApplicationRequiredTags = new();
        public List<GameplayTag> ApplicationBlockedTags = new();
        public List<GameplayTag> OngoingRequiredTags = new();
        public List<GameplayTag> RemoveEffectsWithTags = new();

        [Header("Cue")]
        public GameplayTag CueTag;

        public string ResolvedId => string.IsNullOrWhiteSpace(EffectId) ? name : EffectId;
        public string ResolvedDisplayName => string.IsNullOrWhiteSpace(DisplayName) ? ResolvedId : DisplayName;
    }
}
