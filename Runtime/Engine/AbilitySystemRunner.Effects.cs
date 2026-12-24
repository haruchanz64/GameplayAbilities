using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;

namespace GameplayAbilities.Runtime.Engine
{
    public sealed partial class AbilitySystemRunner
    {
        public bool ApplyEffectSpec(GameplayEffectSpec spec)
        {
            if (spec == null || spec.Definition == null)
            {
                return false;
            }

            GameplayEffectAsset def = spec.Definition;

            if (!Tags.HasAll(def.ApplicationRequiredTags))
            {
                return false;
            }

            if (Tags.HasAny(def.ApplicationBlockedTags))
            {
                return false;
            }

            if (def.RemoveEffectsWithTags.Count > 0)
            {
                RemoveEffectsWithTags(def.RemoveEffectsWithTags);
            }

            if (def.DurationPolicy == EffectDurationPolicy.Instant)
            {
                ExecuteInstantModifiers(spec, stackCount: 1);
                if (def.CueTag.IsValid)
                {
                    DispatchCue(def.CueTag, GameplayCuePhase.Executed, 1f, spec.PredictionKey, spec.CuePosition);
                }
                RecordEvent(AbilitySystemEventType.EffectApplied, $"Instant {def.ResolvedDisplayName}", spec.PredictionKey);
                return true;
            }

            ActiveGameplayEffect existing = FindStackableEffect(def, spec.Source);
            if (existing != null)
            {
                int maxStacks = Math.Max(1, def.MaxStacks);
                if (existing.StackCount < maxStacks)
                {
                    existing.StackCount++;
                }

                if (def.StackRefreshPolicy == EffectStackRefreshPolicy.RefreshOnSuccessfulApplication &&
                    def.DurationPolicy == EffectDurationPolicy.Duration)
                {
                    existing.RemainingSeconds = Math.Max(0f, def.DurationSeconds);
                }

                if (spec.SetByCallerMagnitudes != null)
                {
                    existing.SetByCallerMagnitudes = spec.CopySetByCaller();
                }

                RebuildModifiersAndTags(raiseEvents: true);
                RecordEvent(AbilitySystemEventType.EffectStacked, $"{def.ResolvedDisplayName} x{existing.StackCount}", spec.PredictionKey);
                return true;
            }

            ActiveGameplayEffect instance = new()
            {
                InstanceId = _nextEffectInstanceId++,
                Definition = def,
                SourceRunnerId = spec.Source != null ? spec.Source.RunnerId : RunnerId,
                SourceRunner = spec.Source ?? this,
                Level = spec.Level,
                RemainingSeconds = def.DurationPolicy == EffectDurationPolicy.Duration ? Math.Max(0f, def.DurationSeconds) : -1f,
                PeriodTimerSeconds = def.PeriodSeconds > 0f ? def.PeriodSeconds : 0f,
                StackCount = 1,
                PredictionKey = spec.PredictionKey,
                IsInhibited = !Tags.HasAll(def.OngoingRequiredTags),
                SetByCallerMagnitudes = spec.CopySetByCaller()
            };

            _activeEffects.Add(instance);
            RebuildModifiersAndTags(raiseEvents: true);

            if (def.GrantedTags.Count > 0)
            {
                CancelAbilitiesWithTags(def.GrantedTags);
            }

            if (def.PeriodSeconds > 0f && def.ExecutePeriodicOnApplication && !instance.IsInhibited)
            {
                ExecutePeriodicEffectTick(instance);
            }

            if (def.CueTag.IsValid)
            {
                DispatchCue(def.CueTag, GameplayCuePhase.Added, instance.StackCount, spec.PredictionKey, spec.CuePosition);
            }

            RecordEvent(AbilitySystemEventType.EffectApplied, $"{def.DurationPolicy} {def.ResolvedDisplayName}", spec.PredictionKey);
            return true;
        }

        public bool ApplyEffect(GameplayEffectAsset effect, AbilitySystemRunner source = null, PredictionKey predictionKey = default)
        {
            if (effect == null)
            {
                return false;
            }
            return ApplyEffectSpec(new GameplayEffectSpec(effect, source ?? this, this, 1f, predictionKey));
        }

        public int RemoveEffectsWithTags(IReadOnlyList<GameplayTag> tagsToRemove)
        {
            if (tagsToRemove == null || tagsToRemove.Count == 0)
            {
                return 0;
            }

            int removed = 0;
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                ActiveGameplayEffect effect = _activeEffects[i];
                if (effect.Definition == null)
                {
                    continue;
                }

                if (HasAnyMatchingTag(effect.Definition.GrantedTags, tagsToRemove))
                {
                    RemoveActiveEffectAt(i);
                    removed++;
                }
            }

            if (removed > 0)
            {
                RebuildModifiersAndTags(raiseEvents: true);
            }

            return removed;
        }

        public bool RemoveEffectById(int effectInstanceId)
        {
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                if (_activeEffects[i].InstanceId == effectInstanceId)
                {
                    RemoveActiveEffectAt(i);
                    RebuildModifiersAndTags(raiseEvents: true);
                    return true;
                }
            }
            return false;
        }

        private void ExecuteInstantModifiers(GameplayEffectSpec spec, int stackCount)
        {
            GameplayEffectAsset def = spec.Definition;
            AttributeSet sourceAttrs = spec.Source != null ? spec.Source.Attributes : Attributes;
            AttributeCalculationContext ctx = new(sourceAttrs, Attributes, spec.Level, stackCount, spec.SetByCallerMagnitudes);
            ApplyModifiersToBase(def, in ctx, scale: 1f, spec.PredictionKey);
        }

        private void ExecutePeriodicEffectTick(ActiveGameplayEffect effect)
        {
            GameplayEffectAsset def = effect.Definition;
            if (def == null)
            {
                return;
            }

            AttributeSet sourceAttrs = effect.SourceRunner != null ? effect.SourceRunner.Attributes : Attributes;
            AttributeCalculationContext ctx = new(sourceAttrs, Attributes, effect.Level, effect.StackCount, effect.SetByCallerMagnitudes);
            ApplyModifiersToBase(def, in ctx, scale: effect.StackCount, effect.PredictionKey);

            if (def.CueTag.IsValid)
            {
                DispatchCue(def.CueTag, GameplayCuePhase.Executed, effect.StackCount, effect.PredictionKey);
            }

            RecordEvent(AbilitySystemEventType.EffectPeriodicTick, $"{def.ResolvedDisplayName} x{effect.StackCount}", effect.PredictionKey);
        }

        private void ApplyModifiersToBase(
            GameplayEffectAsset def,
            in AttributeCalculationContext ctx,
            float scale,
            PredictionKey predictionKey)
        {
            for (int i = 0; i < def.Modifiers.Count; i++)
            {
                AttributeModifierDefinition mod = def.Modifiers[i];
                if (mod == null || string.IsNullOrWhiteSpace(mod.AttributeId) || mod.Calculator == null)
                {
                    continue;
                }

                float oldBase = Attributes.GetBaseValue(mod.AttributeId);
                float magnitude = mod.Calculator.Evaluate(in ctx) * scale;
                Attributes.ModifyBaseValue(mod.AttributeId, mod.Operation, magnitude, raiseEvents: true);
                float newBase = Attributes.GetBaseValue(mod.AttributeId);

                if (predictionKey.IsPredicted)
                {
                    float appliedDelta = newBase - oldBase;
                    if (!Mathf.Approximately(appliedDelta, 0f))
                    {
                        _predictedBaseDeltas.Add(new PredictedBaseDelta
                        {
                            PredictionKey = predictionKey,
                            AttributeId = mod.AttributeId,
                            Delta = appliedDelta
                        });
                    }
                }
            }
        }

        private ActiveGameplayEffect FindStackableEffect(GameplayEffectAsset def, AbilitySystemRunner source)
        {
            if (def.StackingPolicy == EffectStackingPolicy.None)
            {
                return null;
            }

            int sourceId = source != null ? source.RunnerId : RunnerId;
            for (int i = 0; i < _activeEffects.Count; i++)
            {
                ActiveGameplayEffect existing = _activeEffects[i];
                if (existing.Definition != def)
                {
                    continue;
                }

                if (def.StackingPolicy == EffectStackingPolicy.AggregateByTarget)
                {
                    return existing;
                }

                if (def.StackingPolicy == EffectStackingPolicy.AggregateBySource && existing.SourceRunnerId == sourceId)
                {
                    return existing;
                }
            }
            return null;
        }

        private void RemoveActiveEffectAt(int index)
        {
            ActiveGameplayEffect effect = _activeEffects[index];
            _activeEffects.RemoveAt(index);

            if (effect.Definition != null && effect.Definition.CueTag.IsValid)
            {
                DispatchCue(effect.Definition.CueTag, GameplayCuePhase.Removed, effect.StackCount, effect.PredictionKey);
            }

            RecordEvent(
                AbilitySystemEventType.EffectRemoved,
                effect.Definition != null ? effect.Definition.ResolvedDisplayName : $"Effect#{effect.InstanceId}",
                effect.PredictionKey);
        }

        private void RebuildModifiersAndTags(bool raiseEvents)
        {
            List<LooseTagGrantRecord> loose = Tags.CaptureLooseGrantsSnapshot();
            List<KeyValuePair<int, List<GameplayTag>>> effectGrants = BuildEffectTagGrantList();
            Tags.RebuildFromGrants(loose, effectGrants);

            RebuildModifiersOnly(raiseEvents);
        }

        private List<KeyValuePair<int, List<GameplayTag>>> BuildEffectTagGrantList()
        {
            List<KeyValuePair<int, List<GameplayTag>>> list = new(_activeEffects.Count);
            for (int i = 0; i < _activeEffects.Count; i++)
            {
                ActiveGameplayEffect effect = _activeEffects[i];
                if (effect.IsInhibited || effect.Definition == null || effect.Definition.GrantedTags.Count == 0)
                {
                    continue;
                }

                list.Add(new KeyValuePair<int, List<GameplayTag>>(effect.InstanceId, effect.Definition.GrantedTags));
            }
            return list;
        }

        private void RebuildModifiersOnly(bool raiseEvents)
        {
            List<ActiveModifierEntry> activeMods = new();
            for (int i = 0; i < _activeEffects.Count; i++)
            {
                ActiveGameplayEffect effect = _activeEffects[i];
                GameplayEffectAsset def = effect.Definition;
                if (def == null || effect.IsInhibited || def.PeriodSeconds > 0f)
                {
                    continue;
                }

                AttributeSet sourceAttrs = effect.SourceRunner != null ? effect.SourceRunner.Attributes : Attributes;
                AttributeCalculationContext ctx = new(sourceAttrs, Attributes, effect.Level, effect.StackCount, effect.SetByCallerMagnitudes);

                for (int m = 0; m < def.Modifiers.Count; m++)
                {
                    AttributeModifierDefinition mod = def.Modifiers[m];
                    if (mod == null || string.IsNullOrWhiteSpace(mod.AttributeId) || mod.Calculator == null)
                    {
                        continue;
                    }

                    float baseMag = mod.Calculator.Evaluate(in ctx);
                    float finalMag = mod.Operation == ModifierOperation.Add
                        ? baseMag * effect.StackCount
                        : baseMag;

                    activeMods.Add(new ActiveModifierEntry(
                        effect.InstanceId,
                        def.ResolvedDisplayName,
                        mod.AttributeId,
                        mod.Operation,
                        finalMag));
                }
            }

            Attributes.SetModifiers(activeMods, raiseEvents);
        }

        private bool HasAnyMatchingTag(IReadOnlyList<GameplayTag> granted, IReadOnlyList<GameplayTag> queryTags)
        {
            for (int g = 0; g < granted.Count; g++)
            {
                if (!granted[g].IsValid)
                {
                    continue;
                }

                for (int q = 0; q < queryTags.Count; q++)
                {
                    if (queryTags[q].IsValid && Tags.Cache.Matches(granted[g], queryTags[q]))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
