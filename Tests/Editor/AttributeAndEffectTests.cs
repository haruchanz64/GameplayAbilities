using System.Collections.Generic;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using NUnit.Framework;
using UnityEngine;

namespace GameplayAbilities.Tests
{
    public sealed class AttributeAndEffectTests
    {
        private static AttributeSetAsset CreateStandardAttributes()
        {
            AttributeSetAsset asset = ScriptableObject.CreateInstance<AttributeSetAsset>();
            asset.Attributes = new List<AttributeDefinition>
            {
                new("MaxHealth", 100f),
                new("Health", 100f, true, 0f, false, 0f, "MaxHealth"),
                new("Armor", 10f),
                new("AttackPower", 20f)
            };
            return asset;
        }

        [Test]
        public void AttributeSet_AppliesOrder_AndLinkedMaxClamp()
        {
            AttributeSetAsset asset = CreateStandardAttributes();
            try
            {
                AttributeSet set = new(asset);
                set.SetModifiers(new[]
                {
                    new ActiveModifierEntry(1, "BuffA", "Armor", ModifierOperation.Add, 5f),
                    new ActiveModifierEntry(2, "BuffB", "Armor", ModifierOperation.Multiply, 2f)
                });

                // (10 + 5) * 2 = 30
                Assert.AreEqual(30f, set.GetCurrentValue("Armor"), 0.001f);

                set.SetModifiers(new[]
                {
                    new ActiveModifierEntry(1, "BuffA", "Armor", ModifierOperation.Add, 5f),
                    new ActiveModifierEntry(2, "BuffB", "Armor", ModifierOperation.Multiply, 2f),
                    new ActiveModifierEntry(3, "Override", "Armor", ModifierOperation.Override, 42f)
                });
                Assert.AreEqual(42f, set.GetCurrentValue("Armor"), 0.001f);

                set.SetBaseValue("Health", 150f);
                Assert.AreEqual(100f, set.GetCurrentValue("Health"), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void GameplayEffects_SupportSetByCaller_Stacking_Periodic_AndInhibition()
        {
            AttributeSetAsset asset = CreateStandardAttributes();
            GameplayEffectAsset dmg = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            GameplayEffectAsset burn = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            GameplayEffectAsset aura = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            GameplayEffectAsset cleanse = ScriptableObject.CreateInstance<GameplayEffectAsset>();

            try
            {
                AbilitySystemRunner runner = new(asset, ownerName: "Target");

                // SetByCaller instant damage
                dmg.EffectId = "Dmg";
                dmg.DurationPolicy = EffectDurationPolicy.Instant;
                dmg.Modifiers.Add(new AttributeModifierDefinition("Health", ModifierOperation.Add, new SetByCallerMagnitudeCalculator("Amount", -10f)));
                GameplayEffectSpec spec = new(dmg, runner, runner);
                spec.SetMagnitude("Amount", -25f);
                runner.ApplyEffectSpec(spec);
                Assert.AreEqual(75f, runner.Attributes.GetCurrentValue("Health"), 0.001f);

                // Periodic stacking Burn DoT with RemoveSingleStackAndRefresh
                burn.EffectId = "Burn";
                burn.DurationPolicy = EffectDurationPolicy.Duration;
                burn.DurationSeconds = 2f;
                burn.PeriodSeconds = 1f;
                burn.StackingPolicy = EffectStackingPolicy.AggregateByTarget;
                burn.MaxStacks = 2;
                burn.StackExpirationPolicy = EffectStackExpirationPolicy.RemoveSingleStackAndRefresh;
                burn.GrantedTags.Add(new GameplayTag("State.Debuff.Burn"));
                burn.Modifiers.Add(new AttributeModifierDefinition("Health", ModifierOperation.Add, new FlatMagnitudeCalculator(-5f)));

                runner.ApplyEffect(burn);
                runner.ApplyEffect(burn);
                Assert.AreEqual(1, runner.ActiveEffects.Count);
                Assert.AreEqual(2, runner.ActiveEffects[0].StackCount);

                runner.Tick(1f); // 2 stacks * -5 = -10 => Health 65
                Assert.AreEqual(65f, runner.Attributes.GetCurrentValue("Health"), 0.001f);

                runner.Tick(1f); // 2nd tick (-10 => 55), expires 1 stack and refreshes remaining to 2s
                Assert.AreEqual(55f, runner.Attributes.GetCurrentValue("Health"), 0.001f);
                Assert.AreEqual(1, runner.ActiveEffects[0].StackCount);

                // Cleanse removes State.Debuff
                cleanse.EffectId = "Cleanse";
                cleanse.DurationPolicy = EffectDurationPolicy.Instant;
                cleanse.RemoveEffectsWithTags.Add(new GameplayTag("State.Debuff"));
                runner.ApplyEffect(cleanse);
                Assert.AreEqual(0, runner.ActiveEffects.Count);

                // OngoingRequiredTags inhibition
                aura.EffectId = "Aura";
                aura.DurationPolicy = EffectDurationPolicy.Infinite;
                aura.OngoingRequiredTags.Add(new GameplayTag("State.Stance.Combat"));
                aura.Modifiers.Add(new AttributeModifierDefinition("Armor", ModifierOperation.Add, new FlatMagnitudeCalculator(15f)));
                runner.ApplyEffect(aura);
                Assert.AreEqual(10f, runner.Attributes.GetCurrentValue("Armor"), 0.001f);

                runner.Tags.AddLooseTag(new GameplayTag("State.Stance.Combat"));
                runner.Tick(0.1f);
                Assert.AreEqual(25f, runner.Attributes.GetCurrentValue("Armor"), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(asset);
                Object.DestroyImmediate(dmg);
                Object.DestroyImmediate(burn);
                Object.DestroyImmediate(aura);
                Object.DestroyImmediate(cleanse);
            }
        }
    }
}
