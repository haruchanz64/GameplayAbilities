using System;

namespace GameplayAbilities.Runtime.Attributes
{
    public enum ModifierOperation
    {
        Add = 0,
        Multiply = 1,
        Divide = 2,
        Override = 3
    }

    public enum AttributeCaptureSource
    {
        Source = 0,
        Target = 1
    }

    [Serializable]
    public sealed class AttributeDefinition
    {
        public string Id = "Health";
        public string DisplayName = "Health";
        public float DefaultValue = 100f;
        public bool ClampMin = true;
        public float MinValue;
        public bool ClampMax;
        public float MaxValue = 100f;
        public string MaxValueAttributeId = string.Empty;

        public AttributeDefinition()
        {
        }

        public AttributeDefinition(
            string id,
            float defaultValue,
            bool clampMin = true,
            float minValue = 0f,
            bool clampMax = false,
            float maxValue = 100f,
            string maxValueAttributeId = "",
            string displayName = null)
        {
            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            DefaultValue = defaultValue;
            ClampMin = clampMin;
            MinValue = minValue;
            ClampMax = clampMax;
            MaxValue = maxValue;
            MaxValueAttributeId = maxValueAttributeId ?? string.Empty;
        }
    }
}
