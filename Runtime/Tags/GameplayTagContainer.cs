using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Engine;

namespace GameplayAbilities.Runtime.Tags
{
    public interface IReadOnlyGameplayTagContainer
    {
        bool HasTag(GameplayTag tag);
        bool HasTagExact(GameplayTag tag);
        bool HasAll(IReadOnlyList<GameplayTag> tags);
        bool HasAny(IReadOnlyList<GameplayTag> tags);
        bool HasNone(IReadOnlyList<GameplayTag> tags);
        int GetTagCount(GameplayTag tag);
        int GetTagCountExact(GameplayTag tag);
    }

    [Serializable]
    public struct LooseTagGrantRecord
    {
        public GameplayTag Tag;
        public int Count;
        public PredictionKey PredictionKey;
    }

    [Serializable]
    public readonly struct ActiveTagDebugEntry
    {
        public readonly GameplayTag Tag;
        public readonly int ExactCount;
        public readonly int HierarchyCount;

        public ActiveTagDebugEntry(GameplayTag tag, int exactCount, int hierarchyCount)
        {
            Tag = tag;
            ExactCount = exactCount;
            HierarchyCount = hierarchyCount;
        }
    }

    /// <summary>
    /// Ref-counted runtime GameplayTag container tracking loose tags (with PredictionKey)
    /// and effect-granted tags separately so removal and rollback stay exact.
    /// </summary>
    public sealed class GameplayTagContainer : IReadOnlyGameplayTagContainer
    {
        private readonly GameplayTagRuntimeCache _cache;
        private readonly Dictionary<ulong, int> _exactCounts = new();
        private readonly Dictionary<ulong, int> _hierarchyCounts = new();
        private readonly Dictionary<ulong, GameplayTag> _tagsById = new();

        private readonly List<LooseTagGrantRecord> _looseGrants = new();
        private readonly Dictionary<int, List<GameplayTag>> _effectTagGrants = new();

        public event Action<GameplayTag, int> OnTagCountChanged;

        public GameplayTagRuntimeCache Cache => _cache;

        public GameplayTagContainer(GameplayTagRuntimeCache cache = null)
        {
            _cache = cache ?? GameplayTagRuntimeCache.Default;
        }

        public bool HasTag(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                return false;
            }

            return _hierarchyCounts.TryGetValue(tag.Id, out int count) && count > 0;
        }

        public bool HasTagExact(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                return false;
            }

            return _exactCounts.TryGetValue(tag.Id, out int count) && count > 0;
        }

        public int GetTagCount(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                return 0;
            }

            return _hierarchyCounts.TryGetValue(tag.Id, out int count) ? count : 0;
        }

        public int GetTagCountExact(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                return 0;
            }

            return _exactCounts.TryGetValue(tag.Id, out int count) ? count : 0;
        }

        public bool HasAll(IReadOnlyList<GameplayTag> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < tags.Count; i++)
            {
                if (tags[i].IsValid && !HasTag(tags[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public bool HasAny(IReadOnlyList<GameplayTag> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < tags.Count; i++)
            {
                if (tags[i].IsValid && HasTag(tags[i]))
                {
                    return true;
                }
            }

            return false;
        }

        public bool HasNone(IReadOnlyList<GameplayTag> tags)
        {
            return !HasAny(tags);
        }

        public void AddLooseTag(GameplayTag tag, int count = 1, PredictionKey predictionKey = default)
        {
            if (!tag.IsValid || count <= 0)
            {
                return;
            }

            int idx = FindLooseGrantIndex(tag.Id, predictionKey);
            if (idx >= 0)
            {
                LooseTagGrantRecord record = _looseGrants[idx];
                record.Count += count;
                _looseGrants[idx] = record;
            }
            else
            {
                _looseGrants.Add(new LooseTagGrantRecord
                {
                    Tag = tag,
                    Count = count,
                    PredictionKey = predictionKey
                });
            }

            IncrementCounts(tag, count);
        }

        public void RemoveLooseTag(GameplayTag tag, int count = 1, PredictionKey predictionKey = default)
        {
            if (!tag.IsValid || count <= 0)
            {
                return;
            }

            int remainingToRemove = count;

            // Prefer removing from the matching PredictionKey grant first.
            int exactIdx = FindLooseGrantIndex(tag.Id, predictionKey);
            if (exactIdx >= 0)
            {
                int removed = RemoveFromLooseGrantAt(exactIdx, remainingToRemove);
                remainingToRemove -= removed;
            }

            // If none/not enough on that exact key, fall back to any matching tag grant.
            if (remainingToRemove > 0)
            {
                for (int i = _looseGrants.Count - 1; i >= 0 && remainingToRemove > 0; i--)
                {
                    if (_looseGrants[i].Tag.Id == tag.Id)
                    {
                        int removed = RemoveFromLooseGrantAt(i, remainingToRemove);
                        remainingToRemove -= removed;
                    }
                }
            }

            int actuallyRemoved = count - remainingToRemove;
            if (actuallyRemoved > 0)
            {
                DecrementCounts(tag, actuallyRemoved);
            }
        }

        public void AddEffectTag(GameplayTag tag, int effectInstanceId)
        {
            if (!tag.IsValid)
            {
                return;
            }

            if (!_effectTagGrants.TryGetValue(effectInstanceId, out List<GameplayTag> tags))
            {
                tags = new List<GameplayTag>(4);
                _effectTagGrants[effectInstanceId] = tags;
            }

            tags.Add(tag);
            IncrementCounts(tag, 1);
        }

        public void RemoveEffectTags(int effectInstanceId)
        {
            if (!_effectTagGrants.TryGetValue(effectInstanceId, out List<GameplayTag> tags))
            {
                return;
            }

            _effectTagGrants.Remove(effectInstanceId);
            for (int i = 0; i < tags.Count; i++)
            {
                DecrementCounts(tags[i], 1);
            }
        }

        public void ConfirmPrediction(PredictionKey key)
        {
            if (!key.IsPredicted)
            {
                return;
            }

            for (int i = _looseGrants.Count - 1; i >= 0; i--)
            {
                if (_looseGrants[i].PredictionKey == key)
                {
                    LooseTagGrantRecord predicted = _looseGrants[i];
                    _looseGrants.RemoveAt(i);

                    int authIdx = FindLooseGrantIndex(predicted.Tag.Id, PredictionKey.None);
                    if (authIdx >= 0)
                    {
                        LooseTagGrantRecord auth = _looseGrants[authIdx];
                        auth.Count += predicted.Count;
                        _looseGrants[authIdx] = auth;
                    }
                    else
                    {
                        predicted.PredictionKey = PredictionKey.None;
                        _looseGrants.Add(predicted);
                    }
                }
            }
        }

        public void RejectPrediction(PredictionKey key)
        {
            if (!key.IsPredicted)
            {
                return;
            }

            for (int i = _looseGrants.Count - 1; i >= 0; i--)
            {
                if (_looseGrants[i].PredictionKey == key)
                {
                    LooseTagGrantRecord record = _looseGrants[i];
                    _looseGrants.RemoveAt(i);
                    DecrementCounts(record.Tag, record.Count);
                }
            }
        }

        public void Clear()
        {
            _looseGrants.Clear();
            _effectTagGrants.Clear();
            _exactCounts.Clear();
            _hierarchyCounts.Clear();
            _tagsById.Clear();
        }

        public List<GameplayTag> GetActiveTagsExact()
        {
            List<GameplayTag> list = new(_exactCounts.Count);
            foreach (KeyValuePair<ulong, int> kv in _exactCounts)
            {
                if (kv.Value > 0 && _tagsById.TryGetValue(kv.Key, out GameplayTag tag))
                {
                    list.Add(tag);
                }
            }

            list.Sort();
            return list;
        }

        public List<ActiveTagDebugEntry> CaptureDebugEntries()
        {
            List<ActiveTagDebugEntry> list = new(_exactCounts.Count);
            foreach (KeyValuePair<ulong, int> kv in _exactCounts)
            {
                if (kv.Value > 0 && _tagsById.TryGetValue(kv.Key, out GameplayTag tag))
                {
                    _hierarchyCounts.TryGetValue(kv.Key, out int hierCount);
                    list.Add(new ActiveTagDebugEntry(tag, kv.Value, hierCount));
                }
            }

            list.Sort((a, b) => a.Tag.CompareTo(b.Tag));
            return list;
        }

        public List<LooseTagGrantRecord> CaptureLooseGrantsSnapshot()
        {
            return new List<LooseTagGrantRecord>(_looseGrants);
        }

        public void RebuildFromGrants(
            IReadOnlyList<LooseTagGrantRecord> looseGrants,
            IReadOnlyList<KeyValuePair<int, List<GameplayTag>>> effectGrants)
        {
            Clear();

            if (looseGrants != null)
            {
                for (int i = 0; i < looseGrants.Count; i++)
                {
                    LooseTagGrantRecord grant = looseGrants[i];
                    if (grant.Tag.IsValid && grant.Count > 0)
                    {
                        _looseGrants.Add(grant);
                        IncrementCounts(grant.Tag, grant.Count, raiseEvents: false);
                    }
                }
            }

            if (effectGrants != null)
            {
                for (int i = 0; i < effectGrants.Count; i++)
                {
                    int effectId = effectGrants[i].Key;
                    List<GameplayTag> tags = effectGrants[i].Value;
                    if (tags == null || tags.Count == 0)
                    {
                        continue;
                    }

                    List<GameplayTag> copy = new(tags);
                    _effectTagGrants[effectId] = copy;
                    for (int t = 0; t < copy.Count; t++)
                    {
                        IncrementCounts(copy[t], 1, raiseEvents: false);
                    }
                }
            }
        }

        public ulong ComputeHash(ulong hash)
        {
            // Sort exact tag entries by ID for deterministic hashing independent of dictionary iteration order.
            List<KeyValuePair<ulong, int>> sorted = new(_exactCounts.Count);
            foreach (KeyValuePair<ulong, int> kv in _exactCounts)
            {
                if (kv.Value > 0)
                {
                    sorted.Add(kv);
                }
            }

            sorted.Sort((a, b) => a.Key.CompareTo(b.Key));
            hash = DeterministicHash.Combine(hash, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                hash = DeterministicHash.Combine(hash, sorted[i].Key);
                hash = DeterministicHash.Combine(hash, sorted[i].Value);
            }

            return hash;
        }

        private int FindLooseGrantIndex(ulong tagId, PredictionKey predictionKey)
        {
            for (int i = 0; i < _looseGrants.Count; i++)
            {
                if (_looseGrants[i].Tag.Id == tagId && _looseGrants[i].PredictionKey == predictionKey)
                {
                    return i;
                }
            }

            return -1;
        }

        private int RemoveFromLooseGrantAt(int index, int amount)
        {
            LooseTagGrantRecord record = _looseGrants[index];
            int removed = Math.Min(record.Count, amount);
            record.Count -= removed;
            if (record.Count <= 0)
            {
                _looseGrants.RemoveAt(index);
            }
            else
            {
                _looseGrants[index] = record;
            }

            return removed;
        }

        private void IncrementCounts(GameplayTag tag, int amount, bool raiseEvents = true)
        {
            _tagsById[tag.Id] = tag;

            _exactCounts.TryGetValue(tag.Id, out int exact);
            int newExact = exact + amount;
            _exactCounts[tag.Id] = newExact;

            ulong[] ancestors = _cache.GetAncestors(tag);
            for (int i = 0; i < ancestors.Length; i++)
            {
                ulong ancestorId = ancestors[i];
                _hierarchyCounts.TryGetValue(ancestorId, out int hier);
                _hierarchyCounts[ancestorId] = hier + amount;
            }

            if (raiseEvents)
            {
                OnTagCountChanged?.Invoke(tag, newExact);
            }
        }

        private void DecrementCounts(GameplayTag tag, int amount, bool raiseEvents = true)
        {
            _exactCounts.TryGetValue(tag.Id, out int exact);
            int actualDecrement = Math.Min(exact, amount);
            if (actualDecrement <= 0)
            {
                return;
            }

            int newExact = exact - actualDecrement;
            if (newExact <= 0)
            {
                _exactCounts.Remove(tag.Id);
            }
            else
            {
                _exactCounts[tag.Id] = newExact;
            }

            ulong[] ancestors = _cache.GetAncestors(tag);
            for (int i = 0; i < ancestors.Length; i++)
            {
                ulong ancestorId = ancestors[i];
                if (_hierarchyCounts.TryGetValue(ancestorId, out int hier))
                {
                    int newHier = hier - actualDecrement;
                    if (newHier <= 0)
                    {
                        _hierarchyCounts.Remove(ancestorId);
                    }
                    else
                    {
                        _hierarchyCounts[ancestorId] = newHier;
                    }
                }
            }

            if (raiseEvents)
            {
                OnTagCountChanged?.Invoke(tag, newExact);
            }
        }
    }
}
