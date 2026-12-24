using GameplayAbilities.Editor.Export;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using NUnit.Framework;
using UnityEngine;

namespace GameplayAbilities.Tests
{
    public sealed class TagCodeGeneratorAndExporterTests
    {
        [Test]
        public void CodeGenerator_EmitsStaticGameplayTagFields()
        {
            GameplayTagRegistry registry = ScriptableObject.CreateInstance<GameplayTagRegistry>();
            try
            {
                registry.AddTag("State.Debuff.Stun");
                registry.AddTag("Ability.Fireball");

                string code = GameplayTagCodeGenerator.GenerateSource(registry, "Test.Generated", "Tags");
                Assert.IsTrue(code.Contains("namespace Test.Generated"));
                Assert.IsTrue(code.Contains("public static class Tags"));
                Assert.IsTrue(code.Contains("public static readonly GameplayTag State_Debuff_Stun = new(\"State.Debuff.Stun\");"));
                Assert.IsTrue(code.Contains("public static readonly GameplayTag Ability_Fireball = new(\"Ability.Fireball\");"));
            }
            finally
            {
                Object.DestroyImmediate(registry);
            }
        }

        [Test]
        public void TraceExporter_ProducesValidJsonAndCsv()
        {
            AbilitySystemRunner runner = new(ownerName: "Hero");
            runner.Tags.AddLooseTag(new GameplayTag("State.Buff.Shielded"));
            runner.DispatchCue(new GameplayTag("Cue.Shield"), GameplayCuePhase.Added);

            string json = AbilityTraceExporter.BuildJson(runner);
            string csv = AbilityTraceExporter.BuildCsv(runner);

            Assert.IsTrue(json.Contains("\"owner\": \"Hero\""));
            Assert.IsTrue(json.Contains("State.Buff.Shielded"));
            Assert.IsTrue(json.Contains("CueDispatched"));
            Assert.IsTrue(csv.StartsWith("tick,event_type,prediction_key,state_hash,summary"));
            Assert.IsTrue(csv.Contains("CueDispatched"));
        }
    }
}
