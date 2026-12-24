using System.Collections.Generic;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using NUnit.Framework;
using UnityEngine;

namespace GameplayAbilities.Tests
{
    public sealed class PredictionAndSnapshotTests
    {
        [Test]
        public void Snapshot_CaptureAndRestore_ProducesIdenticalStateHash()
        {
            AttributeSetAsset attrs = ScriptableObject.CreateInstance<AttributeSetAsset>();
            attrs.Attributes = new List<AttributeDefinition>
            {
                new("Health", 100f),
                new("Mana", 80f),
                new("Armor", 10f)
            };

            GameplayEffectAsset buff = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            buff.EffectId = "ArmorBuff";
            buff.DurationPolicy = EffectDurationPolicy.Duration;
            buff.DurationSeconds = 5f;
            buff.GrantedTags.Add(new GameplayTag("State.Buff.Shielded"));
            buff.Modifiers.Add(new AttributeModifierDefinition("Armor", ModifierOperation.Add, new FlatMagnitudeCalculator(20f)));

            try
            {
                AbilitySystemRunner runner = new(attrs);
                runner.ApplyEffect(buff);
                runner.Tick(1f);

                AbilitySystemStateSnapshot snap = runner.CaptureSnapshot();
                ulong originalHash = runner.ComputeStateHash();

                // Mutate state heavily
                runner.Attributes.SetBaseValue("Health", 10f);
                runner.Tags.AddLooseTag(new GameplayTag("State.Debuff.Stun"));
                runner.Tick(6f); // expires buff
                Assert.AreNotEqual(originalHash, runner.ComputeStateHash());

                // Restore and verify cues are suppressed during RestoreSnapshot and while IsReplaying is true.
                int cueCount = 0;
                runner.OnCueDispatched += _ => cueCount++;
                runner.RestoreSnapshot(snap, suppressCues: true);
                Assert.AreEqual(0, cueCount);

                runner.IsReplaying = true;
                runner.DispatchCue(new GameplayTag("Cue.Test"), GameplayCuePhase.Executed);
                Assert.AreEqual(0, cueCount);
                runner.IsReplaying = false;

                runner.DispatchCue(new GameplayTag("Cue.Test"), GameplayCuePhase.Executed);
                Assert.AreEqual(1, cueCount);

                Assert.AreEqual(originalHash, runner.ComputeStateHash());
                Assert.AreEqual(100f, runner.Attributes.GetCurrentValue("Health"), 0.001f);
                Assert.AreEqual(30f, runner.Attributes.GetCurrentValue("Armor"), 0.001f);
                Assert.IsTrue(runner.Tags.HasTag(new GameplayTag("State.Buff.Shielded")));
                Assert.IsFalse(runner.Tags.HasTag(new GameplayTag("State.Debuff.Stun")));
            }
            finally
            {
                Object.DestroyImmediate(attrs);
                Object.DestroyImmediate(buff);
            }
        }

        [Test]
        public void RejectPrediction_RevertsInstantDelta_DurationEffect_AndLooseTag()
        {
            AttributeSetAsset attrs = ScriptableObject.CreateInstance<AttributeSetAsset>();
            attrs.Attributes = new List<AttributeDefinition>
            {
                new("Mana", 100f),
                new("Armor", 10f)
            };

            GameplayEffectAsset manaCost = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            manaCost.DurationPolicy = EffectDurationPolicy.Instant;
            manaCost.Modifiers.Add(new AttributeModifierDefinition("Mana", ModifierOperation.Add, new FlatMagnitudeCalculator(-25f)));

            GameplayEffectAsset shield = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            shield.EffectId = "Shield";
            shield.DurationPolicy = EffectDurationPolicy.Duration;
            shield.DurationSeconds = 4f;
            shield.GrantedTags.Add(new GameplayTag("State.Buff.Shielded"));
            shield.Modifiers.Add(new AttributeModifierDefinition("Armor", ModifierOperation.Multiply, new FlatMagnitudeCalculator(2f)));

            try
            {
                AbilitySystemRunner runner = new(attrs);
                ulong preHash = runner.ComputeStateHash();

                PredictionKey key = PredictionKey.CreateNext();
                runner.ApplyEffect(manaCost, runner, key);
                runner.ApplyEffect(shield, runner, key);
                runner.Tags.AddLooseTag(new GameplayTag("State.Predicted.Dash"), 1, key);

                Assert.AreEqual(75f, runner.Attributes.GetCurrentValue("Mana"), 0.001f);
                Assert.AreEqual(20f, runner.Attributes.GetCurrentValue("Armor"), 0.001f);
                Assert.IsTrue(runner.Tags.HasTag(new GameplayTag("State.Predicted.Dash")));

                runner.RejectPrediction(key);

                Assert.AreEqual(preHash, runner.ComputeStateHash());
                Assert.AreEqual(100f, runner.Attributes.GetCurrentValue("Mana"), 0.001f);
                Assert.AreEqual(10f, runner.Attributes.GetCurrentValue("Armor"), 0.001f);
                Assert.IsFalse(runner.Tags.HasTag(new GameplayTag("State.Buff.Shielded")));
                Assert.IsFalse(runner.Tags.HasTag(new GameplayTag("State.Predicted.Dash")));
                Assert.AreEqual(0, runner.ActiveEffects.Count);
            }
            finally
            {
                Object.DestroyImmediate(attrs);
                Object.DestroyImmediate(manaCost);
                Object.DestroyImmediate(shield);
            }
        }
    }
}
