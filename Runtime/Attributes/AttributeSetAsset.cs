using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameplayAbilities.Runtime.Attributes
{
    /// <summary>
    /// Data-driven attribute schema asset defining base values and constant or linked-attribute clamping.
    /// </summary>
    [CreateAssetMenu(fileName = "AttributeSetAsset", menuName = "GameplayAbilities/Attribute Set", order = 20)]
    public sealed class AttributeSetAsset : ScriptableObject
    {
        public List<AttributeDefinition> Attributes = new();

        public AttributeDefinition FindDefinition(string attributeId)
        {
            if (string.IsNullOrWhiteSpace(attributeId))
            {
                return null;
            }

            for (int i = 0; i < Attributes.Count; i++)
            {
                if (Attributes[i] != null && string.Equals(Attributes[i].Id, attributeId, StringComparison.OrdinalIgnoreCase))
                {
                    return Attributes[i];
                }
            }

            return null;
        }
    }
}
