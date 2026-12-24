using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Runtime.Engine
{
    public sealed partial class AbilitySystemRunner
    {
        public void ConfirmPrediction(PredictionKey key)
        {
            if (!key.IsPredicted)
            {
                return;
            }

            for (int i = 0; i < _activeEffects.Count; i++)
            {
                if (_activeEffects[i].PredictionKey == key)
                {
                    _activeEffects[i].PredictionKey = PredictionKey.None;
                }
            }

            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                if (_grantedAbilities[i].ActivePredictionKey == key)
                {
                    _grantedAbilities[i].ActivePredictionKey = PredictionKey.None;
                }
            }

            _predictedBaseDeltas.RemoveAll(d => d.PredictionKey == key);
            Tags.ConfirmPrediction(key);

            RecordEvent(AbilitySystemEventType.PredictionConfirmed, $"Confirmed {key}", key);
        }

        public void RejectPrediction(PredictionKey key)
        {
            if (!key.IsPredicted)
            {
                return;
            }

            bool previousReplay = IsReplaying;
            IsReplaying = true;
            try
            {
                for (int i = 0; i < _grantedAbilities.Count; i++)
                {
                    if (_grantedAbilities[i].IsActive && _grantedAbilities[i].ActivePredictionKey == key)
                    {
                        EndAbilityInternal(_grantedAbilities[i], wasCancelled: true);
                    }
                }

                bool removedEffect = false;
                for (int i = _activeEffects.Count - 1; i >= 0; i--)
                {
                    if (_activeEffects[i].PredictionKey == key)
                    {
                        _activeEffects.RemoveAt(i);
                        removedEffect = true;
                    }
                }

                for (int i = _predictedBaseDeltas.Count - 1; i >= 0; i--)
                {
                    PredictedBaseDelta delta = _predictedBaseDeltas[i];
                    if (delta.PredictionKey == key)
                    {
                        float currentBase = Attributes.GetBaseValue(delta.AttributeId);
                        Attributes.SetBaseValue(delta.AttributeId, currentBase - delta.Delta, raiseEvents: false);
                        _predictedBaseDeltas.RemoveAt(i);
                    }
                }

                Tags.RejectPrediction(key);

                if (removedEffect)
                {
                    RebuildModifiersAndTags(raiseEvents: false);
                }
                else
                {
                    Attributes.RecalculateAll(raiseEvents: false);
                }
            }
            finally
            {
                IsReplaying = previousReplay;
            }

            RecordEvent(AbilitySystemEventType.PredictionRejected, $"Rolled back {key}", key);
        }

        public AbilitySystemStateSnapshot CaptureSnapshot()
        {
            List<ActiveGameplayEffect> effectsCopy = new(_activeEffects.Count);
            for (int i = 0; i < _activeEffects.Count; i++)
            {
                effectsCopy.Add(_activeEffects[i].Clone());
            }

            List<GrantedAbilityState> abilitiesCopy = new(_grantedAbilities.Count);
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                abilitiesCopy.Add(_grantedAbilities[i].Clone());
            }

            return new AbilitySystemStateSnapshot
            {
                SimulationTick = SimulationTick,
                NextEffectInstanceId = _nextEffectInstanceId,
                NextAbilityHandle = _nextAbilityHandle,
                AttributeBases = Attributes.CaptureBaseSnapshot(),
                ActiveEffects = effectsCopy,
                GrantedAbilities = abilitiesCopy,
                LooseTagGrants = Tags.CaptureLooseGrantsSnapshot(),
                PredictedBaseDeltas = new List<PredictedBaseDelta>(_predictedBaseDeltas),
                StateHash = ComputeStateHash()
            };
        }

        public void RestoreSnapshot(AbilitySystemStateSnapshot snapshot, bool suppressCues = true)
        {
            if (snapshot == null)
            {
                return;
            }

            bool previousReplay = IsReplaying;
            if (suppressCues)
            {
                IsReplaying = true;
            }

            try
            {
                SimulationTick = snapshot.SimulationTick;
                _nextEffectInstanceId = snapshot.NextEffectInstanceId;
                _nextAbilityHandle = snapshot.NextAbilityHandle;

                _activeEffects.Clear();
                if (snapshot.ActiveEffects != null)
                {
                    for (int i = 0; i < snapshot.ActiveEffects.Count; i++)
                    {
                        _activeEffects.Add(snapshot.ActiveEffects[i].Clone());
                    }
                }

                _grantedAbilities.Clear();
                if (snapshot.GrantedAbilities != null)
                {
                    for (int i = 0; i < snapshot.GrantedAbilities.Count; i++)
                    {
                        _grantedAbilities.Add(snapshot.GrantedAbilities[i].Clone());
                    }
                }

                _predictedBaseDeltas.Clear();
                if (snapshot.PredictedBaseDeltas != null)
                {
                    _predictedBaseDeltas.AddRange(snapshot.PredictedBaseDeltas);
                }

                List<KeyValuePair<int, List<GameplayTag>>> effectGrants = BuildEffectTagGrantList();
                Tags.RebuildFromGrants(snapshot.LooseTagGrants, effectGrants);

                Attributes.RestoreBaseSnapshot(snapshot.AttributeBases);
                RebuildModifiersOnly(raiseEvents: false);
            }
            finally
            {
                IsReplaying = previousReplay;
            }

            RecordEvent(AbilitySystemEventType.SnapshotRestored, $"Restored tick {SimulationTick}", PredictionKey.None);
        }

        public ulong ComputeStateHash()
        {
            ulong hash = DeterministicHash.FnvOffsetBasis;
            hash = DeterministicHash.Combine(hash, SimulationTick);
            hash = Attributes.ComputeHash(hash);
            hash = Tags.ComputeHash(hash);

            hash = DeterministicHash.Combine(hash, _activeEffects.Count);
            for (int i = 0; i < _activeEffects.Count; i++)
            {
                ActiveGameplayEffect e = _activeEffects[i];
                hash = DeterministicHash.Combine(hash, e.InstanceId);
                hash = DeterministicHash.Combine(hash, e.Definition != null ? DeterministicHash.HashStringOrdinalIgnoreCase(e.Definition.ResolvedId) : 0UL);
                hash = DeterministicHash.CombineFloat(hash, e.RemainingSeconds);
                hash = DeterministicHash.CombineFloat(hash, e.PeriodTimerSeconds);
                hash = DeterministicHash.Combine(hash, e.StackCount);
                hash = DeterministicHash.Combine(hash, e.IsInhibited);
                hash = DeterministicHash.Combine(hash, e.PredictionKey.Id);
            }

            hash = DeterministicHash.Combine(hash, _grantedAbilities.Count);
            for (int i = 0; i < _grantedAbilities.Count; i++)
            {
                GrantedAbilityState a = _grantedAbilities[i];
                hash = DeterministicHash.Combine(hash, a.Handle);
                hash = DeterministicHash.Combine(hash, a.IsActive);
                hash = DeterministicHash.CombineFloat(hash, a.ActiveElapsed);
                hash = DeterministicHash.CombineFloat(hash, a.CooldownRemaining);
                hash = DeterministicHash.Combine(hash, a.ActivePredictionKey.Id);
            }

            return hash;
        }
    }
}
