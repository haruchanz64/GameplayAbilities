using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using NUnit.Framework;
using UnityEngine;

namespace GameplayAbilities.Tests
{
    public sealed class GameplayTagAndQueryTests
    {
        [Test]
        public void CanonicalizationAndHash_AreCaseInsensitiveAndDeterministic()
        {
            GameplayTag a = new("  State.Debuff.Stun  ");
            GameplayTag b = new("state.debuff.stun");

            Assert.IsTrue(a.IsValid);
            Assert.AreEqual(a.Id, b.Id);
            Assert.AreEqual("State.Debuff.Stun", a.Path);
            Assert.AreEqual("State.Debuff", a.ParentPath);
            Assert.AreEqual(a, b);
        }

        [Test]
        public void Registry_AutoRegistersParents_AndRenamesDescendants()
        {
            GameplayTagRegistry registry = ScriptableObject.CreateInstance<GameplayTagRegistry>();
            try
            {
                Assert.IsTrue(registry.AddTag("State.Debuff.Stun", "Stunned"));
                Assert.IsTrue(registry.Contains("State"));
                Assert.IsTrue(registry.Contains("State.Debuff"));
                Assert.IsTrue(registry.Contains("State.Debuff.Stun"));

                Assert.IsTrue(registry.RenameTag("State.Debuff", "Status.Negative", out string err), err);
                Assert.IsTrue(registry.Contains("Status"));
                Assert.IsTrue(registry.Contains("Status.Negative"));
                Assert.IsTrue(registry.Contains("Status.Negative.Stun"));
                Assert.IsFalse(registry.Contains("State.Debuff.Stun"));
            }
            finally
            {
                Object.DestroyImmediate(registry);
            }
        }

        [Test]
        public void TagContainer_RefCountsHierarchyAndEffectGrants()
        {
            GameplayTagContainer container = new(new GameplayTagRuntimeCache());
            GameplayTag stun = new("State.Debuff.Stun");
            GameplayTag burn = new("State.Debuff.Burn");
            GameplayTag debuff = new("State.Debuff");

            container.AddLooseTag(stun, 1);
            container.AddEffectTag(burn, effectInstanceId: 42);

            Assert.IsTrue(container.HasTag(debuff));
            Assert.AreEqual(2, container.GetTagCount(debuff));
            Assert.IsTrue(container.HasTagExact(stun));
            Assert.IsFalse(container.HasTagExact(debuff));

            container.RemoveEffectTags(42);
            Assert.IsTrue(container.HasTag(debuff));
            Assert.AreEqual(1, container.GetTagCount(debuff));

            container.RemoveLooseTag(stun, 1);
            Assert.IsFalse(container.HasTag(debuff));
        }

        [Test]
        public void TagQuery_SupportsFlatAndNestedExpressions()
        {
            GameplayTagContainer container = new(new GameplayTagRuntimeCache());
            container.AddLooseTag(new GameplayTag("State.Debuff.Burn"));
            container.AddLooseTag(new GameplayTag("State.Buff.Shielded"));

            GameplayTagQuery allQuery = GameplayTagQuery.MakeAll(new GameplayTag("State.Debuff"), new GameplayTag("State.Buff.Shielded"));
            GameplayTagQuery noneQuery = GameplayTagQuery.MakeNone(new GameplayTag("State.Debuff.Stun"));
            Assert.IsTrue(allQuery.Matches(container));
            Assert.IsTrue(noneQuery.Matches(container));

            GameplayTagQuery nested = new()
            {
                UseExpressionTree = true,
                RootExpression = new GameplayTagQueryExpression
                {
                    ExpressionType = GameplayTagQueryExpressionType.AllExprMatch,
                    SubExpressions =
                    {
                        new GameplayTagQueryExpression
                        {
                            ExpressionType = GameplayTagQueryExpressionType.AnyTagsMatch,
                            Tags = { new GameplayTag("State.Debuff.Burn"), new GameplayTag("State.Debuff.Freeze") }
                        },
                        new GameplayTagQueryExpression
                        {
                            ExpressionType = GameplayTagQueryExpressionType.NoTagsMatch,
                            Tags = { new GameplayTag("State.Debuff.Stun") }
                        }
                    }
                }
            };

            Assert.IsTrue(nested.Matches(container));
            container.AddLooseTag(new GameplayTag("State.Debuff.Stun"));
            Assert.IsFalse(nested.Matches(container));
        }
    }
}
