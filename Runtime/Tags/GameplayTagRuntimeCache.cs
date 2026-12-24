using System;
using System.Collections.Generic;

namespace GameplayAbilities.Runtime.Tags
{
    /// <summary>
    /// Precomputes and caches ancestor ID arrays for hierarchical GameplayTag matching with zero per-query allocations.
    /// </summary>
    public sealed class GameplayTagRuntimeCache
    {
        private static readonly GameplayTagRuntimeCache s_default = new();
        public static GameplayTagRuntimeCache Default => s_default;

        private readonly Dictionary<ulong, ulong[]> _ancestorsById = new();
        private readonly Dictionary<ulong, string> _pathById = new();
        private readonly object _lock = new();

        public int CachedCount
        {
            get
            {
                lock (_lock)
                {
                    return _ancestorsById.Count;
                }
            }
        }

        public GameplayTagRuntimeCache()
        {
        }

        public GameplayTagRuntimeCache(GameplayTagRegistry registry)
        {
            RebuildFromRegistry(registry);
        }

        public void RebuildFromRegistry(GameplayTagRegistry registry)
        {
            lock (_lock)
            {
                _ancestorsById.Clear();
                _pathById.Clear();

                if (registry == null)
                {
                    return;
                }

                IReadOnlyList<GameplayTagEntry> entries = registry.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i] != null && !string.IsNullOrWhiteSpace(entries[i].Path))
                    {
                        RegisterPathUnlocked(entries[i].Path);
                    }
                }
            }
        }

        public void Register(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                return;
            }

            lock (_lock)
            {
                RegisterPathUnlocked(tag.Path);
            }
        }

        public ulong[] GetAncestors(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                return Array.Empty<ulong>();
            }

            ulong id = tag.Id;
            lock (_lock)
            {
                if (_ancestorsById.TryGetValue(id, out ulong[] cached))
                {
                    return cached;
                }

                return RegisterPathUnlocked(tag.Path);
            }
        }

        public bool TryGetPath(ulong id, out string path)
        {
            lock (_lock)
            {
                return _pathById.TryGetValue(id, out path);
            }
        }

        /// <summary>
        /// Returns true if <paramref name="child"/> equals <paramref name="parent"/> or descends from it.
        /// </summary>
        public bool Matches(GameplayTag child, GameplayTag parent)
        {
            if (!child.IsValid || !parent.IsValid)
            {
                return false;
            }

            ulong parentId = parent.Id;
            if (child.Id == parentId)
            {
                return true;
            }

            ulong[] ancestors = GetAncestors(child);
            for (int i = 0; i < ancestors.Length; i++)
            {
                if (ancestors[i] == parentId)
                {
                    return true;
                }
            }

            return false;
        }

        private ulong[] RegisterPathUnlocked(string rawPath)
        {
            string canonical = GameplayTag.Canonicalize(rawPath);
            if (canonical.Length == 0)
            {
                return Array.Empty<ulong>();
            }

            ulong fullId = GameplayTag.ComputeHash(canonical);
            if (_ancestorsById.TryGetValue(fullId, out ulong[] existing))
            {
                return existing;
            }

            string[] segments = canonical.Split('.');
            ulong[] chain = new ulong[segments.Length];
            string running = string.Empty;

            for (int i = 0; i < segments.Length; i++)
            {
                running = i == 0 ? segments[0] : $"{running}.{segments[i]}";
                ulong segId = GameplayTag.ComputeHash(running);
                chain[i] = segId;

                if (!_pathById.ContainsKey(segId))
                {
                    _pathById[segId] = running;
                }

                if (!_ancestorsById.ContainsKey(segId))
                {
                    ulong[] subChain = new ulong[i + 1];
                    Array.Copy(chain, 0, subChain, 0, i + 1);
                    _ancestorsById[segId] = subChain;
                }
            }

            return chain;
        }
    }
}
