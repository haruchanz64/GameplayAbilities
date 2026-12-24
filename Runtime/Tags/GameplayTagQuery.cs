using System;
using System.Collections.Generic;

namespace GameplayAbilities.Runtime.Tags
{
    public enum GameplayTagQueryMatchType
    {
        AllTagsMatch = 0,
        AnyTagsMatch = 1,
        NoTagsMatch = 2
    }

    public enum GameplayTagQueryExpressionType
    {
        AllTagsMatch = 0,
        AnyTagsMatch = 1,
        NoTagsMatch = 2,
        AllExprMatch = 3,
        AnyExprMatch = 4,
        NoExprMatch = 5
    }

    /// <summary>
    /// Nested boolean expression node for composable GameplayTag queries.
    /// </summary>
    [Serializable]
    public sealed class GameplayTagQueryExpression
    {
        public GameplayTagQueryExpressionType ExpressionType = GameplayTagQueryExpressionType.AllTagsMatch;
        public List<GameplayTag> Tags = new();
        public List<GameplayTagQueryExpression> SubExpressions = new();

        public bool Matches(IReadOnlyGameplayTagContainer container)
        {
            if (container == null)
            {
                return false;
            }

            switch (ExpressionType)
            {
                case GameplayTagQueryExpressionType.AllTagsMatch:
                    return container.HasAll(Tags);

                case GameplayTagQueryExpressionType.AnyTagsMatch:
                    return Tags.Count == 0 || container.HasAny(Tags);

                case GameplayTagQueryExpressionType.NoTagsMatch:
                    return container.HasNone(Tags);

                case GameplayTagQueryExpressionType.AllExprMatch:
                    for (int i = 0; i < SubExpressions.Count; i++)
                    {
                        if (SubExpressions[i] != null && !SubExpressions[i].Matches(container))
                        {
                            return false;
                        }
                    }
                    return true;

                case GameplayTagQueryExpressionType.AnyExprMatch:
                    if (SubExpressions.Count == 0)
                    {
                        return true;
                    }
                    for (int i = 0; i < SubExpressions.Count; i++)
                    {
                        if (SubExpressions[i] != null && SubExpressions[i].Matches(container))
                        {
                            return true;
                        }
                    }
                    return false;

                case GameplayTagQueryExpressionType.NoExprMatch:
                    for (int i = 0; i < SubExpressions.Count; i++)
                    {
                        if (SubExpressions[i] != null && SubExpressions[i].Matches(container))
                        {
                            return false;
                        }
                    }
                    return true;

                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Serializable query evaluated allocation-free against any read-only GameplayTagContainer.
    /// </summary>
    [Serializable]
    public sealed class GameplayTagQuery
    {
        public GameplayTagQueryMatchType MatchType = GameplayTagQueryMatchType.AllTagsMatch;
        public List<GameplayTag> Tags = new();
        public bool UseExpressionTree;
        public GameplayTagQueryExpression RootExpression = new();

        public bool IsEmpty
        {
            get
            {
                if (UseExpressionTree)
                {
                    return RootExpression == null ||
                           ((RootExpression.Tags == null || RootExpression.Tags.Count == 0) &&
                            (RootExpression.SubExpressions == null || RootExpression.SubExpressions.Count == 0));
                }

                return Tags == null || Tags.Count == 0;
            }
        }

        public bool Matches(IReadOnlyGameplayTagContainer container)
        {
            if (container == null)
            {
                return false;
            }

            if (UseExpressionTree)
            {
                return RootExpression == null || RootExpression.Matches(container);
            }

            if (Tags == null || Tags.Count == 0)
            {
                return true;
            }

            return MatchType switch
            {
                GameplayTagQueryMatchType.AllTagsMatch => container.HasAll(Tags),
                GameplayTagQueryMatchType.AnyTagsMatch => container.HasAny(Tags),
                GameplayTagQueryMatchType.NoTagsMatch => container.HasNone(Tags),
                _ => false
            };
        }

        public static GameplayTagQuery MakeAll(params GameplayTag[] tags)
        {
            return new GameplayTagQuery
            {
                MatchType = GameplayTagQueryMatchType.AllTagsMatch,
                Tags = new List<GameplayTag>(tags ?? Array.Empty<GameplayTag>())
            };
        }

        public static GameplayTagQuery MakeAny(params GameplayTag[] tags)
        {
            return new GameplayTagQuery
            {
                MatchType = GameplayTagQueryMatchType.AnyTagsMatch,
                Tags = new List<GameplayTag>(tags ?? Array.Empty<GameplayTag>())
            };
        }

        public static GameplayTagQuery MakeNone(params GameplayTag[] tags)
        {
            return new GameplayTagQuery
            {
                MatchType = GameplayTagQueryMatchType.NoTagsMatch,
                Tags = new List<GameplayTag>(tags ?? Array.Empty<GameplayTag>())
            };
        }
    }
}
