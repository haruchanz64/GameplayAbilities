using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Abilities.Behaviors;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using NUnit.Framework;
using UnityEngine;

namespace GameplayAbilities.Tests
{
    public sealed class AbilityLifecycleTests
    {
        [Test]
        public void Ability_EnforcesCost_Cooldown_AndTagGates()
        {
            AttributeSetAsset attrs = ScriptableObject.CreateInstance<AttributeSetAsset>();
            attrs.Attributes = new List<AttributeDefinition> { new("Mana", 30f, true, 0f, true, 100f) };

            GameplayEffectAsset cost = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            cost.DurationPolicy = EffectDurationPolicy.Instant;
            cost.Modifiers.Add(new AttributeModifierDefinition("Mana", ModifierOperation.Add, new FlatMagnitudeCalculator(-20f)));

            AbilityDefinitionAsset spell = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            spell.Id = "Spell";
            spell.CooldownSeconds = 2f;
            spell.CostEffect = cost;
            spell.ActivationBlockedTags.Add(new GameplayTag("State.Debuff.Stun"));

            try
            {
                AbilitySystemRunner runner = new(attrs);
                int handle = runner.GrantAbility(spell);

                Assert.IsTrue(runner.TryActivateAbility(handle, runner, PredictionKey.None, out string err), err);
                Assert.AreEqual(10f, runner.Attributes.GetCurrentValue("Mana"), 0.001f);

                // Blocked by cooldown
                Assert.IsFalse(runner.TryActivateAbility(handle, runner, PredictionKey.None, out _));

                // Clear cooldown -> blocked by insufficient Mana (have 10, need 20)
                runner.Tick(2.1f);
                Assert.IsFalse(runner.TryActivateAbility(handle, runner, PredictionKey.None, out string costErr));
                Assert.IsTrue(costErr.Contains("Insufficient"));

                // Refill Mana -> blocked by Stun tag
                runner.Attributes.SetBaseValue("Mana", 50f);
                runner.Tags.AddLooseTag(new GameplayTag("State.Debuff.Stun"));
                Assert.IsFalse(runner.TryActivateAbility(handle, runner, PredictionKey.None, out _));
            }
            finally
            {
                Object.DestroyImmediate(attrs);
                Object.DestroyImmediate(cost);
                Object.DestroyImmediate(spell);
            }
        }

        [Test]
        public void CancelAbilitiesWithTags_CancelsActiveChannel()
        {
            AbilityDefinitionAsset channel = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            AbilityDefinitionAsset stunCast = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            GameplayEffectAsset completionDmg = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            AttributeSetAsset attrs = ScriptableObject.CreateInstance<AttributeSetAsset>();
            attrs.Attributes = new List<AttributeDefinition> { new("Health", 100f) };

            try
            {
                completionDmg.DurationPolicy = EffectDurationPolicy.Instant;
                completionDmg.Modifiers.Add(new AttributeModifierDefinition("Health", ModifierOperation.Add, new FlatMagnitudeCalculator(-50f)));

                channel.Id = "Channel";
                channel.AbilityTag = new GameplayTag("Ability.Channel.Beam");
                channel.Behaviors.Add(new ChannelDurationBehavior
                {
                    DurationSeconds = 2f,
                    ChannelTag = new GameplayTag("State.Channeling"),
                    CompletionEffect = completionDmg,
                    CompletionTarget = AbilityEffectTarget.Self
                });

                stunCast.Id = "Interrupt";
                stunCast.AbilityTag = new GameplayTag("Ability.Interrupt");
                stunCast.CancelAbilitiesWithTags.Add(new GameplayTag("Ability.Channel"));

                AbilitySystemRunner runner = new(attrs);
                int chHandle = runner.GrantAbility(channel);
                int intHandle = runner.GrantAbility(stunCast);

                Assert.IsTrue(runner.TryActivateAbility(chHandle, runner, PredictionKey.None, out _));
                Assert.IsTrue(runner.FindAbility(chHandle).IsActive);
                Assert.IsTrue(runner.Tags.HasTag(new GameplayTag("State.Channeling")));

                // Interrupt cancels channel so completion damage never fires.
                Assert.IsTrue(runner.TryActivateAbility(intHandle, runner, PredictionKey.None, out _));
                Assert.IsFalse(runner.FindAbility(chHandle).IsActive);
                Assert.IsFalse(runner.Tags.HasTag(new GameplayTag("State.Channeling")));
                Assert.AreEqual(100f, runner.Attributes.GetCurrentValue("Health"), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(channel);
                Object.DestroyImmediate(stunCast);
                Object.DestroyImmediate(completionDmg);
                Object.DestroyImmediate(attrs);
            }
        }
    }
}
