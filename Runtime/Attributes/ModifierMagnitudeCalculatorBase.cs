using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameplayAbilities.Runtime.Attributes
{
    public readonly struct AttributeCalculationContext
    {
        public readonly AttributeSet SourceAttributes;
        public readonly AttributeSet TargetAttributes;
        public readonly float EffectLevel;
        public readonly int StackCount;
        public readonly IReadOnlyDictionary<string, float> SetByCallerMagnitudes;

        public AttributeCalculationContext(
            AttributeSet sourceAttributes,
            AttributeSet targetAttributes,
            float effectLevel,
            int stackCount,
            IReadOnlyDictionary<string, float> setByCallerMagnitudes)
        {
            SourceAttributes = sourceAttributes;
            TargetAttributes = targetAttributes;
            EffectLevel = effectLevel;
            StackCount = Math.Max(1, stackCount);
            SetByCallerMagnitudes = setByCallerMagnitudes;
        }
    }

    /// <summary>
    /// Base class for [SerializeReference] modifier magnitude calculators discovered automatically by TypeCache.
    /// </summary>
    [Serializable]
    public abstract class ModifierMagnitudeCalculatorBase
    {
        public abstract string DisplayName { get; }
        public abstract float Evaluate(in AttributeCalculationContext context);
    }

    [Serializable]
    public sealed class FlatMagnitudeCalculator : ModifierMagnitudeCalculatorBase
    {
        public float Value;

        public override string DisplayName => $"Flat ({Value:0.##})";

        public FlatMagnitudeCalculator()
        {
        }

        public FlatMagnitudeCalculator(float value)
        {
            Value = value;
        }

        public override float Evaluate(in AttributeCalculationContext context)
        {
            return Value;
        }
    }

    [Serializable]
    public sealed class AttributeScaledMagnitudeCalculator : ModifierMagnitudeCalculatorBase
    {
        public string AttributeId = "AttackPower";
        public AttributeCaptureSource CaptureSource = AttributeCaptureSource.Source;
        public float Coefficient = 1f;
        public float PreAdd;
        public float PostAdd;
        public bool ClampResult;
        public float Min;
        public float Max = 100f;

        public override string DisplayName => $"Scaled ({CaptureSource}.{AttributeId} * {Coefficient:0.##})";

        public AttributeScaledMagnitudeCalculator()
        {
        }

        public AttributeScaledMagnitudeCalculator(
            string attributeId,
            float coefficient = 1f,
            AttributeCaptureSource captureSource = AttributeCaptureSource.Source,
            float preAdd = 0f,
            float postAdd = 0f)
        {
            AttributeId = attributeId;
            Coefficient = coefficient;
            CaptureSource = captureSource;
            PreAdd = preAdd;
            PostAdd = postAdd;
        }

        public override float Evaluate(in AttributeCalculationContext context)
        {
            AttributeSet set = CaptureSource == AttributeCaptureSource.Source
                ? context.SourceAttributes
                : context.TargetAttributes;

            float attrValue = set != null ? set.GetCurrentValue(AttributeId) : 0f;
            float result = (attrValue + PreAdd) * Coefficient + PostAdd;

            if (ClampResult)
            {
                result = Mathf.Clamp(result, Min, Max);
            }

            return result;
        }
    }

    [Serializable]
    public sealed class SetByCallerMagnitudeCalculator : ModifierMagnitudeCalculatorBase
    {
        public string DataKey = "Damage";
        public float FallbackValue;

        public override string DisplayName => $"SetByCaller ({DataKey})";

        public SetByCallerMagnitudeCalculator()
        {
        }

        public SetByCallerMagnitudeCalculator(string dataKey, float fallbackValue = 0f)
        {
            DataKey = dataKey;
            FallbackValue = fallbackValue;
        }

        public override float Evaluate(in AttributeCalculationContext context)
        {
            if (context.SetByCallerMagnitudes != null &&
                !string.IsNullOrWhiteSpace(DataKey) &&
                context.SetByCallerMagnitudes.TryGetValue(DataKey, out float value))
            {
                return value;
            }

            return FallbackValue;
        }
    }
}
