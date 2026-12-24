using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;

namespace GameplayAbilities.Runtime.Abilities
{
    /// <summary>
    /// Defines an ability with tag gates, cost/cooldown effects, cancellation rules, and [SerializeReference] behaviors.
    /// </summary>
    [CreateAssetMenu(fileName = "AbilityDefinition", menuName = "GameplayAbilities/Ability Definition", order = 40)]
    public sealed class AbilityDefinitionAsset : ScriptableObject
    {
        public string Id = string.Empty;
        public string DisplayName = string.Empty;
        public GameplayTag AbilityTag;

        [Header("Cost & Cooldown")]
        public GameplayEffectAsset CostEffect;
        public GameplayEffectAsset CooldownEffect;
        public float CooldownSeconds;
        public GameplayTag CooldownTag;

        [Header("Tag Rules")]
        public List<GameplayTag> ActivationOwnedTags = new();
        public List<GameplayTag> ActivationRequiredTags = new();
        public List<GameplayTag> ActivationBlockedTags = new();
        public List<GameplayTag> CancelAbilitiesWithTags = new();
        public List<GameplayTag> BlockAbilitiesWithTags = new();
        public bool CanRetriggerWhileActive;

        [Header("Behaviors")]
        [SerializeReference]
        public List<AbilityBehaviorBase> Behaviors = new();

        public string ResolvedId => string.IsNullOrWhiteSpace(Id) ? name : Id;
        public string ResolvedDisplayName => string.IsNullOrWhiteSpace(DisplayName) ? ResolvedId : DisplayName;
    }
}
