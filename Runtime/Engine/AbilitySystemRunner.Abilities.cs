using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Runtime.Engine
{
    public sealed partial class AbilitySystemRunner
    {
        public int GrantAbility(AbilityDefinitionAsset definition)
        {
            if (definition == null)
            {
                return -1;
            }

            GrantedAbilityState state = new()
            {
                Handle = _nextAbilityHandle++,
                Definition = definition,
                IsActive = false,
                ActiveElapsed = 0f,
                CooldownRemaining = 0f,
                ActivePredictionKey = PredictionKey.None
            };
            _grantedAbilities.Add(state);
            return state.Handle;
        }

        public bool RemoveAbility(int handle)
        {
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                if (_grantedAbilities[i].Handle == handle)
                {
                    if (_grantedAbilities[i].IsActive)
                    {
                        EndAbilityInternal(_grantedAbilities[i], wasCancelled: true);
                    }
                    _grantedAbilities.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public GrantedAbilityState FindAbility(int handle)
        {
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                if (_grantedAbilities[i].Handle == handle)
                {
                    return _grantedAbilities[i];
                }
            }
            return null;
        }

        public GrantedAbilityState FindAbilityById(string abilityId)
        {
            if (string.IsNullOrWhiteSpace(abilityId))
            {
                return null;
            }

            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                AbilityDefinitionAsset def = _grantedAbilities[i].Definition;
                if (def != null && string.Equals(def.ResolvedId, abilityId, StringComparison.OrdinalIgnoreCase))
                {
                    return _grantedAbilities[i];
                }
            }
            return null;
        }

        public bool CanActivateAbility(int handle, out string failureReason)
        {
            GrantedAbilityState state = FindAbility(handle);
            if (state == null || state.Definition == null)
            {
                failureReason = "Ability not granted.";
                return false;
            }

            AbilityDefinitionAsset def = state.Definition;

            if (state.IsActive && !def.CanRetriggerWhileActive)
            {
                failureReason = "Ability is already active.";
                return false;
            }

            if (state.CooldownRemaining > 0.0001f)
            {
                failureReason = $"On cooldown ({state.CooldownRemaining:0.00}s).";
                return false;
            }

            if (def.CooldownTag.IsValid && Tags.HasTag(def.CooldownTag))
            {
                failureReason = $"Blocked by cooldown tag ({def.CooldownTag.Path}).";
                return false;
            }

            if (!Tags.HasAll(def.ActivationRequiredTags))
            {
                failureReason = "Missing required activation tags.";
                return false;
            }

            if (Tags.HasAny(def.ActivationBlockedTags))
            {
                failureReason = "Blocked by active tags.";
                return false;
            }

            if (def.AbilityTag.IsValid)
            {
                for (int i = 0; i < _grantedAbilities.Count; i++)
                {
                    GrantedAbilityState other = _grantedAbilities[i];
                    if (!other.IsActive || other.Definition == null || other.Handle == state.Handle)
                    {
                        continue;
                    }

                    for (int b = 0; b < other.Definition.BlockAbilitiesWithTags.Count; b++)
                    {
                        GameplayTag blockedTag = other.Definition.BlockAbilitiesWithTags[b];
                        if (blockedTag.IsValid && Tags.Cache.Matches(def.AbilityTag, blockedTag))
                        {
                            failureReason = $"Blocked by active ability ({other.Definition.ResolvedDisplayName}).";
                            return false;
                        }
                    }
                }
            }

            if (def.CostEffect != null && !CanAffordCost(def.CostEffect, out string costReason))
            {
                failureReason = costReason;
                return false;
            }

            AbilityExecutionContext ctx = new(this, state.CurrentTarget ?? this, state, PredictionKey.None);
            for (int i = 0; i < def.Behaviors.Count; i++)
            {
                AbilityBehaviorBase behavior = def.Behaviors[i];
                if (behavior != null && !behavior.CanActivate(ctx, out string behaviorReason))
                {
                    failureReason = behaviorReason ?? $"Behavior {behavior.DisplayName} rejected activation.";
                    return false;
                }
            }

            failureReason = null;
            return true;
        }

        public bool TryActivateAbility(
            int handle,
            AbilitySystemRunner target,
            PredictionKey predictionKey,
            out string failureReason)
        {
            GrantedAbilityState state = FindAbility(handle);
            if (state == null || state.Definition == null)
            {
                failureReason = "Ability not granted.";
                RecordEvent(AbilitySystemEventType.AbilityFailed, failureReason, predictionKey);
                return false;
            }

            state.CurrentTarget = target ?? this;
            if (!CanActivateAbility(handle, out failureReason))
            {
                RecordEvent(AbilitySystemEventType.AbilityFailed, $"{state.Definition.ResolvedDisplayName}: {failureReason}", predictionKey);
                return false;
            }

            AbilityDefinitionAsset def = state.Definition;

            if (def.CancelAbilitiesWithTags.Count > 0)
            {
                CancelAbilitiesWithTags(def.CancelAbilitiesWithTags, excludeHandle: state.Handle);
            }

            if (def.CostEffect != null)
            {
                ApplyEffectSpec(new GameplayEffectSpec(def.CostEffect, this, this, 1f, predictionKey));
            }

            if (def.CooldownEffect != null)
            {
                ApplyEffectSpec(new GameplayEffectSpec(def.CooldownEffect, this, this, 1f, predictionKey));
            }

            if (def.CooldownSeconds > 0f)
            {
                state.CooldownRemaining = Math.Max(state.CooldownRemaining, def.CooldownSeconds);
            }

            state.IsActive = true;
            state.ActiveElapsed = 0f;
            state.ActivePredictionKey = predictionKey;

            for (int i = 0; i < def.ActivationOwnedTags.Count; i++)
            {
                if (def.ActivationOwnedTags[i].IsValid)
                {
                    Tags.AddLooseTag(def.ActivationOwnedTags[i], 1, predictionKey);
                }
            }

            RecordEvent(AbilitySystemEventType.AbilityActivated, def.ResolvedDisplayName, predictionKey);

            AbilityExecutionContext ctx = new(this, state.CurrentTarget, state, predictionKey);
            bool allImmediateCompleted = def.Behaviors.Count == 0;

            for (int i = 0; i < def.Behaviors.Count; i++)
            {
                def.Behaviors[i]?.OnActivate(ctx);
            }

            if (!allImmediateCompleted && state.IsActive)
            {
                bool anyRunning = false;
                bool anyCancelled = false;
                for (int i = 0; i < def.Behaviors.Count; i++)
                {
                    AbilityBehaviorBase behavior = def.Behaviors[i];
                    if (behavior == null)
                    {
                        continue;
                    }

                    AbilityTickStatus status = behavior.OnTick(ctx, 0f);
                    if (status == AbilityTickStatus.Cancelled)
                    {
                        anyCancelled = true;
                        break;
                    }
                    if (status == AbilityTickStatus.Running)
                    {
                        anyRunning = true;
                    }
                }

                if (anyCancelled)
                {
                    EndAbilityInternal(state, wasCancelled: true);
                }
                else if (!anyRunning)
                {
                    EndAbilityInternal(state, wasCancelled: false);
                }
            }
            else if (allImmediateCompleted && state.IsActive)
            {
                EndAbilityInternal(state, wasCancelled: false);
            }

            failureReason = null;
            return true;
        }

        public bool TryActivateAbilityById(string abilityId, AbilitySystemRunner target, out string failureReason)
        {
            GrantedAbilityState state = FindAbilityById(abilityId);
            if (state == null)
            {
                failureReason = $"Ability '{abilityId}' not found.";
                return false;
            }
            return TryActivateAbility(state.Handle, target, PredictionKey.None, out failureReason);
        }

        public int CancelAbilitiesWithTags(IReadOnlyList<GameplayTag> cancelTags, int excludeHandle = -1)
        {
            if (cancelTags == null || cancelTags.Count == 0)
            {
                return 0;
            }

            int cancelled = 0;
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                GrantedAbilityState state = _grantedAbilities[i];
                if (!state.IsActive || state.Handle == excludeHandle || state.Definition == null)
                {
                    continue;
                }

                GameplayTag abilityTag = state.Definition.AbilityTag;
                if (!abilityTag.IsValid)
                {
                    continue;
                }

                for (int t = 0; t < cancelTags.Count; t++)
                {
                    if (cancelTags[t].IsValid && Tags.Cache.Matches(abilityTag, cancelTags[t]))
                    {
                        EndAbilityInternal(state, wasCancelled: true);
                        cancelled++;
                        break;
                    }
                }
            }
            return cancelled;
        }

        public void CancelAllActiveAbilities()
        {
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                if (_grantedAbilities[i].IsActive)
                {
                    EndAbilityInternal(_grantedAbilities[i], wasCancelled: true);
                }
            }
        }

        private bool CanAffordCost(GameplayEffectAsset costEffect, out string reason)
        {
            AttributeCalculationContext ctx = new(Attributes, Attributes, 1f, 1, null);
            for (int i = 0; i < costEffect.Modifiers.Count; i++)
            {
                AttributeModifierDefinition mod = costEffect.Modifiers[i];
                if (mod == null || mod.Operation != ModifierOperation.Add || mod.Calculator == null)
                {
                    continue;
                }

                float delta = mod.Calculator.Evaluate(in ctx);
                if (delta < 0f)
                {
                    float available = Attributes.GetCurrentValue(mod.AttributeId);
                    if (available + delta < -0.0001f)
                    {
                        reason = $"Insufficient {mod.AttributeId} (need {-delta:0.#}, have {available:0.#}).";
                        return false;
                    }
                }
            }

            reason = null;
            return true;
        }

        private void EndAbilityInternal(GrantedAbilityState state, bool wasCancelled)
        {
            if (!state.IsActive)
            {
                return;
            }

            AbilityDefinitionAsset def = state.Definition;
            PredictionKey key = state.ActivePredictionKey;
            AbilityExecutionContext ctx = new(this, state.CurrentTarget ?? this, state, key);

            state.IsActive = false;
            state.ActiveElapsed = 0f;
            state.ActivePredictionKey = PredictionKey.None;

            if (def != null)
            {
                for (int i = 0; i < def.Behaviors.Count; i++)
                {
                    def.Behaviors[i]?.OnEnd(ctx, wasCancelled);
                }

                for (int i = 0; i < def.ActivationOwnedTags.Count; i++)
                {
                    if (def.ActivationOwnedTags[i].IsValid)
                    {
                        Tags.RemoveLooseTag(def.ActivationOwnedTags[i], 1, key);
                    }
                }

                RecordEvent(
                    wasCancelled ? AbilitySystemEventType.AbilityCancelled : AbilitySystemEventType.AbilityEnded,
                    def.ResolvedDisplayName,
                    key);
            }
        }
    }
}
