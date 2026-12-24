using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Engine;
using UnityEngine;

namespace GameplayAbilities.Runtime.Attributes
{
    public struct AttributeChangeRequest
    {
        public string AttributeId;
        public float OldValue;
        public float NewValue;
        public bool IsBaseChange;
    }

    public readonly struct AttributeChangeEvent
    {
        public readonly string AttributeId;
        public readonly float OldValue;
        public readonly float NewValue;
        public readonly bool IsBaseChange;

        public AttributeChangeEvent(string attributeId, float oldValue, float newValue, bool isBaseChange)
        {
            AttributeId = attributeId;
            OldValue = oldValue;
            NewValue = newValue;
            IsBaseChange = isBaseChange;
        }
    }

    public readonly struct ActiveModifierEntry
    {
        public readonly int EffectInstanceId;
        public readonly string SourceLabel;
        public readonly string AttributeId;
        public readonly ModifierOperation Operation;
        public readonly float Magnitude;

        public ActiveModifierEntry(
            int effectInstanceId,
            string sourceLabel,
            string attributeId,
            ModifierOperation operation,
            float magnitude)
        {
            EffectInstanceId = effectInstanceId;
            SourceLabel = sourceLabel;
            AttributeId = attributeId;
            Operation = operation;
            Magnitude = magnitude;
        }
    }

    public readonly struct AttributeModifierBreakdown
    {
        public readonly string AttributeId;
        public readonly float BaseValue;
        public readonly float AdditiveSum;
        public readonly float MultiplicativeProduct;
        public readonly bool HasOverride;
        public readonly float OverrideValue;
        public readonly float CurrentValue;

        public AttributeModifierBreakdown(
            string attributeId,
            float baseValue,
            float additiveSum,
            float multiplicativeProduct,
            bool hasOverride,
            float overrideValue,
            float currentValue)
        {
            AttributeId = attributeId;
            BaseValue = baseValue;
            AdditiveSum = additiveSum;
            MultiplicativeProduct = multiplicativeProduct;
            HasOverride = hasOverride;
            OverrideValue = overrideValue;
            CurrentValue = currentValue;
        }
    }

    [Serializable]
    public struct AttributeBaseSnapshot
    {
        public string AttributeId;
        public float BaseValue;
    }

    /// <summary>
    /// Deterministic attribute container applying Base -> Add -> Multiply/Divide -> Override -> Clamp.
    /// </summary>
    public sealed class AttributeSet
    {
        private sealed class AttributeEntry
        {
            public AttributeDefinition Definition;
            public float BaseValue;
            public float CurrentValue;
            public float AdditiveSum;
            public float MultiplicativeProduct = 1f;
            public bool HasOverride;
            public float OverrideValue;
        }

        private readonly Dictionary<string, AttributeEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _orderedIds = new();
        private readonly List<ActiveModifierEntry> _modifiers = new();

        public IReadOnlyList<string> OrderedIds => _orderedIds;
        public IReadOnlyList<ActiveModifierEntry> ActiveModifiers => _modifiers;

        public event Action<AttributeChangeRequest> OnAttributePreChange;
        public event Action<AttributeChangeEvent> OnAttributeChanged;

        public AttributeSet()
        {
        }

        public AttributeSet(AttributeSetAsset asset)
        {
            Initialize(asset);
        }

        public void Initialize(AttributeSetAsset asset)
        {
            _entries.Clear();
            _orderedIds.Clear();
            _modifiers.Clear();

            if (asset == null || asset.Attributes == null)
            {
                return;
            }

            for (int i = 0; i < asset.Attributes.Count; i++)
            {
                AttributeDefinition def = asset.Attributes[i];
                if (def != null && !string.IsNullOrWhiteSpace(def.Id))
                {
                    DefineAttribute(def);
                }
            }

            RecalculateAll(raiseEvents: false);
        }

        public void DefineAttribute(AttributeDefinition definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id))
            {
                return;
            }

            if (!_entries.TryGetValue(definition.Id, out AttributeEntry entry))
            {
                entry = new AttributeEntry
                {
                    Definition = definition,
                    BaseValue = definition.DefaultValue,
                    CurrentValue = definition.DefaultValue
                };
                _entries[definition.Id] = entry;
                _orderedIds.Add(definition.Id);
                _orderedIds.Sort(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                entry.Definition = definition;
                entry.BaseValue = definition.DefaultValue;
                entry.CurrentValue = definition.DefaultValue;
            }
        }

        public bool HasAttribute(string attributeId)
        {
            return !string.IsNullOrWhiteSpace(attributeId) && _entries.ContainsKey(attributeId);
        }

        public AttributeDefinition GetDefinition(string attributeId)
        {
            return !string.IsNullOrWhiteSpace(attributeId) && _entries.TryGetValue(attributeId, out AttributeEntry e)
                ? e.Definition
                : null;
        }

        public float GetBaseValue(string attributeId, float fallback = 0f)
        {
            return !string.IsNullOrWhiteSpace(attributeId) && _entries.TryGetValue(attributeId, out AttributeEntry e)
                ? e.BaseValue
                : fallback;
        }

        public float GetCurrentValue(string attributeId, float fallback = 0f)
        {
            return !string.IsNullOrWhiteSpace(attributeId) && _entries.TryGetValue(attributeId, out AttributeEntry e)
                ? e.CurrentValue
                : fallback;
        }

        public bool SetBaseValue(string attributeId, float value, bool raiseEvents = true)
        {
            if (string.IsNullOrWhiteSpace(attributeId) || !_entries.TryGetValue(attributeId, out AttributeEntry entry))
            {
                return false;
            }

            float clamped = ClampValue(entry.Definition, value);
            float oldBase = entry.BaseValue;

            if (raiseEvents && OnAttributePreChange != null)
            {
                AttributeChangeRequest request = new()
                {
                    AttributeId = entry.Definition.Id,
                    OldValue = oldBase,
                    NewValue = clamped,
                    IsBaseChange = true
                };
                OnAttributePreChange.Invoke(request);
                clamped = ClampValue(entry.Definition, request.NewValue);
            }

            entry.BaseValue = clamped;
            RecalculateAll(raiseEvents);

            if (raiseEvents && !Mathf.Approximately(oldBase, entry.BaseValue))
            {
                OnAttributeChanged?.Invoke(new AttributeChangeEvent(entry.Definition.Id, oldBase, entry.BaseValue, true));
            }

            return true;
        }

        public bool ModifyBaseValue(string attributeId, ModifierOperation operation, float magnitude, bool raiseEvents = true)
        {
            if (string.IsNullOrWhiteSpace(attributeId) || !_entries.TryGetValue(attributeId, out AttributeEntry entry))
            {
                return false;
            }

            float next = entry.BaseValue;
            switch (operation)
            {
                case ModifierOperation.Add:
                    next += magnitude;
                    break;
                case ModifierOperation.Multiply:
                    next *= magnitude;
                    break;
                case ModifierOperation.Divide:
                    if (!Mathf.Approximately(magnitude, 0f))
                    {
                        next /= magnitude;
                    }
                    break;
                case ModifierOperation.Override:
                    next = magnitude;
                    break;
            }

            return SetBaseValue(attributeId, next, raiseEvents);
        }

        public void SetModifiers(IReadOnlyList<ActiveModifierEntry> modifiers, bool raiseEvents = true)
        {
            _modifiers.Clear();
            if (modifiers != null)
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    _modifiers.Add(modifiers[i]);
                }
            }

            RecalculateAll(raiseEvents);
        }

        public void RecalculateAll(bool raiseEvents = true)
        {
            Dictionary<string, float> previousCurrent = raiseEvents && OnAttributeChanged != null
                ? new Dictionary<string, float>(_entries.Count, StringComparer.OrdinalIgnoreCase)
                : null;

            for (int i = 0; i < _orderedIds.Count; i++)
            {
                AttributeEntry entry = _entries[_orderedIds[i]];
                if (previousCurrent != null)
                {
                    previousCurrent[entry.Definition.Id] = entry.CurrentValue;
                }

                entry.AdditiveSum = 0f;
                entry.MultiplicativeProduct = 1f;
                entry.HasOverride = false;
                entry.OverrideValue = 0f;
            }

            // Apply modifiers in registration order, grouped by stage.
            for (int i = 0; i < _modifiers.Count; i++)
            {
                ActiveModifierEntry mod = _modifiers[i];
                if (string.IsNullOrWhiteSpace(mod.AttributeId) || !_entries.TryGetValue(mod.AttributeId, out AttributeEntry entry))
                {
                    continue;
                }

                switch (mod.Operation)
                {
                    case ModifierOperation.Add:
                        entry.AdditiveSum += mod.Magnitude;
                        break;
                    case ModifierOperation.Multiply:
                        entry.MultiplicativeProduct *= mod.Magnitude;
                        break;
                    case ModifierOperation.Divide:
                        if (!Mathf.Approximately(mod.Magnitude, 0f))
                        {
                            entry.MultiplicativeProduct /= mod.Magnitude;
                        }
                        break;
                    case ModifierOperation.Override:
                        entry.HasOverride = true;
                        entry.OverrideValue = mod.Magnitude;
                        break;
                }
            }

            // First pass: calculate unclamped -> constant-clamped CurrentValue.
            for (int i = 0; i < _orderedIds.Count; i++)
            {
                AttributeEntry entry = _entries[_orderedIds[i]];
                float raw = entry.HasOverride
                    ? entry.OverrideValue
                    : (entry.BaseValue + entry.AdditiveSum) * entry.MultiplicativeProduct;
                entry.CurrentValue = ClampConstantOnly(entry.Definition, raw);
            }

            // Second pass: enforce linked-attribute clamps (e.g., Health <= MaxHealth).
            for (int i = 0; i < _orderedIds.Count; i++)
            {
                AttributeEntry entry = _entries[_orderedIds[i]];
                float clampedCurrent = ClampValue(entry.Definition, entry.CurrentValue);
                entry.CurrentValue = clampedCurrent;

                // Keep base value inside linked upper bound when no modifier pushes it over.
                if (!string.IsNullOrWhiteSpace(entry.Definition.MaxValueAttributeId) &&
                    _entries.TryGetValue(entry.Definition.MaxValueAttributeId, out AttributeEntry maxEntry))
                {
                    if (entry.BaseValue > maxEntry.CurrentValue)
                    {
                        entry.BaseValue = maxEntry.CurrentValue;
                    }
                }

                if (previousCurrent != null &&
                    previousCurrent.TryGetValue(entry.Definition.Id, out float oldVal) &&
                    !Mathf.Approximately(oldVal, entry.CurrentValue))
                {
                    OnAttributeChanged?.Invoke(new AttributeChangeEvent(entry.Definition.Id, oldVal, entry.CurrentValue, false));
                }
            }
        }

        public AttributeModifierBreakdown CaptureModifierBreakdown(string attributeId)
        {
            if (string.IsNullOrWhiteSpace(attributeId) || !_entries.TryGetValue(attributeId, out AttributeEntry entry))
            {
                return default;
            }

            return new AttributeModifierBreakdown(
                entry.Definition.Id,
                entry.BaseValue,
                entry.AdditiveSum,
                entry.MultiplicativeProduct,
                entry.HasOverride,
                entry.OverrideValue,
                entry.CurrentValue);
        }

        public List<AttributeBaseSnapshot> CaptureBaseSnapshot()
        {
            List<AttributeBaseSnapshot> snapshot = new(_orderedIds.Count);
            for (int i = 0; i < _orderedIds.Count; i++)
            {
                AttributeEntry entry = _entries[_orderedIds[i]];
                snapshot.Add(new AttributeBaseSnapshot
                {
                    AttributeId = entry.Definition.Id,
                    BaseValue = entry.BaseValue
                });
            }
            return snapshot;
        }

        public void RestoreBaseSnapshot(IReadOnlyList<AttributeBaseSnapshot> snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            for (int i = 0; i < snapshot.Count; i++)
            {
                if (_entries.TryGetValue(snapshot[i].AttributeId, out AttributeEntry entry))
                {
                    entry.BaseValue = snapshot[i].BaseValue;
                }
            }

            RecalculateAll(raiseEvents: false);
        }

        public ulong ComputeHash(ulong hash)
        {
            hash = DeterministicHash.Combine(hash, _orderedIds.Count);
            for (int i = 0; i < _orderedIds.Count; i++)
            {
                AttributeEntry entry = _entries[_orderedIds[i]];
                hash = DeterministicHash.Combine(hash, DeterministicHash.HashStringOrdinalIgnoreCase(entry.Definition.Id));
                hash = DeterministicHash.CombineFloat(hash, entry.BaseValue);
                hash = DeterministicHash.CombineFloat(hash, entry.CurrentValue);
            }
            return hash;
        }

        private float ClampValue(AttributeDefinition def, float value)
        {
            float result = ClampConstantOnly(def, value);

            if (!string.IsNullOrWhiteSpace(def.MaxValueAttributeId) &&
                _entries.TryGetValue(def.MaxValueAttributeId, out AttributeEntry maxEntry))
            {
                if (result > maxEntry.CurrentValue)
                {
                    result = maxEntry.CurrentValue;
                }
            }

            return result;
        }

        private static float ClampConstantOnly(AttributeDefinition def, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                value = def.DefaultValue;
            }

            if (def.ClampMin && value < def.MinValue)
            {
                value = def.MinValue;
            }

            if (def.ClampMax && value > def.MaxValue)
            {
                value = def.MaxValue;
            }

            return value;
        }
    }
}
