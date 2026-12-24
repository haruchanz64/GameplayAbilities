using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Engine;
using UnityEngine;

namespace GameplayAbilities.Runtime.Effects
{
    /// <summary>
    /// Runtime payload binding a GameplayEffectAsset with source, target, level, PredictionKey, and SetByCaller values.
    /// </summary>
    public sealed class GameplayEffectSpec
    {
        public GameplayEffectAsset Definition { get; }
        public AbilitySystemRunner Source { get; }
        public AbilitySystemRunner Target { get; }
        public float Level { get; set; }
        public PredictionKey PredictionKey { get; set; }
        public Vector3 CuePosition { get; set; }

        private Dictionary<string, float> _setByCallerMagnitudes;

        public IReadOnlyDictionary<string, float> SetByCallerMagnitudes => _setByCallerMagnitudes;

        public GameplayEffectSpec(
            GameplayEffectAsset definition,
            AbilitySystemRunner source,
            AbilitySystemRunner target = null,
            float level = 1f,
            PredictionKey predictionKey = default,
            Vector3 cuePosition = default)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Source = source;
            Target = target ?? source;
            Level = level;
            PredictionKey = predictionKey;
            CuePosition = cuePosition;
        }

        public GameplayEffectSpec SetMagnitude(string dataKey, float value)
        {
            if (string.IsNullOrWhiteSpace(dataKey))
            {
                return this;
            }

            _setByCallerMagnitudes ??= new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            _setByCallerMagnitudes[dataKey] = value;
            return this;
        }

        public bool TryGetMagnitude(string dataKey, out float value)
        {
            if (_setByCallerMagnitudes != null && !string.IsNullOrWhiteSpace(dataKey))
            {
                return _setByCallerMagnitudes.TryGetValue(dataKey, out value);
            }

            value = 0f;
            return false;
        }

        public Dictionary<string, float> CopySetByCaller()
        {
            return _setByCallerMagnitudes != null
                ? new Dictionary<string, float>(_setByCallerMagnitudes, StringComparer.OrdinalIgnoreCase)
                : null;
        }
    }
}
