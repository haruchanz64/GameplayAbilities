using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;

namespace GameplayAbilities.Runtime.Engine
{
    /// <summary>
    /// Pure-C# deterministic gameplay ability simulation engine.
    /// Split across partial files by responsibility: core/tick, abilities, effects, and prediction/snapshots.
    /// </summary>
    public sealed partial class AbilitySystemRunner
    {
        private static int s_nextRunnerId = 1;

        public const int DefaultEventBufferCapacity = 256;

        public int RunnerId { get; }
        public string OwnerName { get; set; }
        public uint SimulationTick { get; private set; }
        public bool IsReplaying { get; set; }

        public GameplayTagContainer Tags { get; }
        public AttributeSet Attributes { get; }
        public IGameplayCueDispatcher CueDispatcher { get; set; }

        public IReadOnlyList<ActiveGameplayEffect> ActiveEffects => _activeEffects;
        public IReadOnlyList<GrantedAbilityState> GrantedAbilities => _grantedAbilities;
        public IReadOnlyList<AbilitySystemEventRecord> EventHistory => _eventHistory;

        public event Action<GameplayCueEvent> OnCueDispatched;
        public event Action<AbilitySystemEventRecord> OnEventRecorded;

        private readonly List<ActiveGameplayEffect> _activeEffects = new();
        private readonly List<GrantedAbilityState> _grantedAbilities = new();
        private readonly List<PredictedBaseDelta> _predictedBaseDeltas = new();
        private readonly List<AbilitySystemEventRecord> _eventHistory;
        private readonly int _eventBufferCapacity;

        private int _nextEffectInstanceId = 1;
        private int _nextAbilityHandle = 1;

        public AbilitySystemRunner(
            AttributeSetAsset attributeSetAsset = null,
            GameplayTagRegistry tagRegistry = null,
            string ownerName = "Runner",
            int eventBufferCapacity = DefaultEventBufferCapacity)
        {
            RunnerId = System.Threading.Interlocked.Increment(ref s_nextRunnerId);
            OwnerName = string.IsNullOrWhiteSpace(ownerName) ? $"Runner_{RunnerId}" : ownerName;
            _eventBufferCapacity = Math.Max(16, eventBufferCapacity);
            _eventHistory = new List<AbilitySystemEventRecord>(_eventBufferCapacity);

            GameplayTagRuntimeCache cache = tagRegistry != null
                ? new GameplayTagRuntimeCache(tagRegistry)
                : GameplayTagRuntimeCache.Default;

            Tags = new GameplayTagContainer(cache);
            Attributes = new AttributeSet(attributeSetAsset);
        }

        public AbilitySystemRunner(
            AttributeSetAsset attributeSetAsset,
            GameplayTagRuntimeCache tagCache,
            string ownerName = "Runner",
            int eventBufferCapacity = DefaultEventBufferCapacity)
        {
            RunnerId = System.Threading.Interlocked.Increment(ref s_nextRunnerId);
            OwnerName = string.IsNullOrWhiteSpace(ownerName) ? $"Runner_{RunnerId}" : ownerName;
            _eventBufferCapacity = Math.Max(16, eventBufferCapacity);
            _eventHistory = new List<AbilitySystemEventRecord>(_eventBufferCapacity);

            Tags = new GameplayTagContainer(tagCache ?? GameplayTagRuntimeCache.Default);
            Attributes = new AttributeSet(attributeSetAsset);
        }

        public void InitializeAttributes(AttributeSetAsset asset)
        {
            Attributes.Initialize(asset);
            RebuildModifiersAndTags(raiseEvents: false);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            SimulationTick++;

            // 1. Update ability cooldowns.
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                if (_grantedAbilities[i].CooldownRemaining > 0f)
                {
                    _grantedAbilities[i].CooldownRemaining = Math.Max(0f, _grantedAbilities[i].CooldownRemaining - deltaTime);
                }
            }

            // 2. Tick active effects (duration, periodic execution, expiration).
            bool effectsChanged = false;
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                ActiveGameplayEffect effect = _activeEffects[i];
                GameplayEffectAsset def = effect.Definition;
                if (def == null)
                {
                    _activeEffects.RemoveAt(i);
                    effectsChanged = true;
                    continue;
                }

                bool inhibited = !Tags.HasAll(def.OngoingRequiredTags);
                if (inhibited != effect.IsInhibited)
                {
                    effect.IsInhibited = inhibited;
                    effectsChanged = true;
                }

                if (!effect.IsInhibited && def.PeriodSeconds > 0f)
                {
                    effect.PeriodTimerSeconds -= deltaTime;
                    int safety = 0;
                    while (effect.PeriodTimerSeconds <= 0.0001f && safety < 32)
                    {
                        ExecutePeriodicEffectTick(effect);
                        effect.PeriodTimerSeconds += def.PeriodSeconds;
                        safety++;
                    }
                }

                if (def.DurationPolicy == EffectDurationPolicy.Duration)
                {
                    effect.RemainingSeconds -= deltaTime;
                    if (effect.RemainingSeconds <= 0.0001f)
                    {
                        if (def.StackExpirationPolicy == EffectStackExpirationPolicy.RemoveSingleStackAndRefresh &&
                            effect.StackCount > 1)
                        {
                            effect.StackCount--;
                            effect.RemainingSeconds = Math.Max(0f, def.DurationSeconds);
                            effectsChanged = true;
                        }
                        else
                        {
                            RemoveActiveEffectAt(i);
                            effectsChanged = true;
                        }
                    }
                }
            }

            if (effectsChanged)
            {
                RebuildModifiersAndTags(raiseEvents: true);
            }

            // 3. Tick active abilities.
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                GrantedAbilityState state = _grantedAbilities[i];
                if (!state.IsActive || state.Definition == null)
                {
                    continue;
                }

                state.ActiveElapsed += deltaTime;
                AbilityExecutionContext ctx = new(this, state.CurrentTarget ?? this, state, state.ActivePredictionKey);

                bool anyRunning = false;
                bool anyCancelled = false;

                for (int b = 0; b < state.Definition.Behaviors.Count; b++)
                {
                    AbilityBehaviorBase behavior = state.Definition.Behaviors[b];
                    if (behavior == null)
                    {
                        continue;
                    }

                    AbilityTickStatus status = behavior.OnTick(ctx, deltaTime);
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
        }

        public void DispatchCue(
            GameplayTag cueTag,
            GameplayCuePhase phase,
            float magnitude = 1f,
            PredictionKey predictionKey = default,
            Vector3 position = default)
        {
            if (!cueTag.IsValid || IsReplaying)
            {
                return;
            }

            GameplayCueEvent cue = new(cueTag, phase, position, magnitude, SimulationTick, predictionKey);
            CueDispatcher?.DispatchCue(in cue);
            OnCueDispatched?.Invoke(cue);
            RecordEvent(AbilitySystemEventType.CueDispatched, $"{phase} {cueTag.Path}", predictionKey);
        }

        public void ClearEventHistory()
        {
            _eventHistory.Clear();
        }

        private void RecordEvent(AbilitySystemEventType type, string summary, PredictionKey key)
        {
            AbilitySystemEventRecord record = new(SimulationTick, type, summary, key, ComputeStateHash());
            if (_eventHistory.Count >= _eventBufferCapacity)
            {
                _eventHistory.RemoveAt(0);
            }
            _eventHistory.Add(record);
            OnEventRecorded?.Invoke(record);
        }
    }
}
