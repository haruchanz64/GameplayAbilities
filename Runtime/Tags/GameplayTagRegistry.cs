using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameplayAbilities.Runtime.Tags
{
    [Serializable]
    public sealed class GameplayTagEntry
    {
        public string Path = string.Empty;
        public string Description = string.Empty;

        public GameplayTagEntry()
        {
        }

        public GameplayTagEntry(string path, string description = "")
        {
            Path = GameplayTag.Canonicalize(path);
            Description = description ?? string.Empty;
        }
    }

    /// <summary>
    /// Centralized registry asset defining valid hierarchical GameplayTag paths for a project.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplayTagRegistry", menuName = "GameplayAbilities/Gameplay Tag Registry", order = 10)]
    public sealed class GameplayTagRegistry : ScriptableObject
    {
        [SerializeField]
        private List<GameplayTagEntry> _entries = new();

        [NonSerialized]
        private int _version;

        public IReadOnlyList<GameplayTagEntry> Entries => _entries;
        public int Version => _version;

        public event Action<GameplayTagRegistry> OnRegistryChanged;

        public bool Contains(string path)
        {
            string canonical = GameplayTag.Canonicalize(path);
            if (canonical.Length == 0)
            {
                return false;
            }

            return FindIndex(canonical) >= 0;
        }

        public bool Contains(GameplayTag tag)
        {
            return tag.IsValid && Contains(tag.Path);
        }

        public bool AddTag(string path, string description, out string error)
        {
            if (!GameplayTag.IsValidPathFormat(path, out error))
            {
                return false;
            }

            string canonical = GameplayTag.Canonicalize(path);
            if (FindIndex(canonical) >= 0)
            {
                error = $"Tag '{canonical}' already exists.";
                return false;
            }

            // Auto-register missing parent hierarchy segments so the tree stays complete.
            string[] segments = canonical.Split('.');
            string running = string.Empty;
            for (int i = 0; i < segments.Length; i++)
            {
                running = i == 0 ? segments[0] : $"{running}.{segments[i]}";
                if (FindIndex(running) < 0)
                {
                    string entryDescription = i == segments.Length - 1 ? (description ?? string.Empty) : string.Empty;
                    _entries.Add(new GameplayTagEntry(running, entryDescription));
                }
            }

            SortAndNotify();
            error = null;
            return true;
        }

        public bool AddTag(string path, string description = "")
        {
            return AddTag(path, description, out _);
        }

        public bool RemoveTag(string path, bool removeChildren = true)
        {
            string canonical = GameplayTag.Canonicalize(path);
            if (canonical.Length == 0)
            {
                return false;
            }

            string prefix = canonical + ".";
            int removed = _entries.RemoveAll(e =>
                e != null &&
                (string.Equals(e.Path, canonical, StringComparison.OrdinalIgnoreCase) ||
                 (removeChildren && e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))));

            if (removed > 0)
            {
                SortAndNotify();
                return true;
            }

            return false;
        }

        public bool RenameTag(string oldPath, string newPath, out string error)
        {
            if (!GameplayTag.IsValidPathFormat(newPath, out error))
            {
                return false;
            }

            string oldCanonical = GameplayTag.Canonicalize(oldPath);
            string newCanonical = GameplayTag.Canonicalize(newPath);

            int index = FindIndex(oldCanonical);
            if (index < 0)
            {
                error = $"Tag '{oldCanonical}' was not found.";
                return false;
            }

            if (string.Equals(oldCanonical, newCanonical, StringComparison.OrdinalIgnoreCase))
            {
                _entries[index].Path = newCanonical;
                SortAndNotify();
                error = null;
                return true;
            }

            if (FindIndex(newCanonical) >= 0)
            {
                error = $"Target tag '{newCanonical}' already exists.";
                return false;
            }

            string oldPrefix = oldCanonical + ".";
            for (int i = 0; i < _entries.Count; i++)
            {
                GameplayTagEntry entry = _entries[i];
                if (entry == null)
                {
                    continue;
                }

                if (string.Equals(entry.Path, oldCanonical, StringComparison.OrdinalIgnoreCase))
                {
                    entry.Path = newCanonical;
                }
                else if (entry.Path.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    entry.Path = newCanonical + entry.Path.Substring(oldCanonical.Length);
                }
            }

            // Ensure new parent segments exist.
            string[] segments = newCanonical.Split('.');
            string running = string.Empty;
            for (int i = 0; i < segments.Length - 1; i++)
            {
                running = i == 0 ? segments[0] : $"{running}.{segments[i]}";
                if (FindIndex(running) < 0)
                {
                    _entries.Add(new GameplayTagEntry(running));
                }
            }

            SortAndNotify();
            error = null;
            return true;
        }

        public bool SetDescription(string path, string description)
        {
            int index = FindIndex(GameplayTag.Canonicalize(path));
            if (index < 0)
            {
                return false;
            }

            _entries[index].Description = description ?? string.Empty;
            _version++;
            OnRegistryChanged?.Invoke(this);
            return true;
        }

        public List<string> GetSortedPaths()
        {
            List<string> result = new(_entries.Count);
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i] != null && !string.IsNullOrWhiteSpace(_entries[i].Path))
                {
                    result.Add(_entries[i].Path);
                }
            }

            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public void Clear()
        {
            _entries.Clear();
            SortAndNotify();
        }

        private int FindIndex(string canonicalPath)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i] != null && string.Equals(_entries[i].Path, canonicalPath, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private void SortAndNotify()
        {
            _entries.Sort((a, b) => string.Compare(a?.Path, b?.Path, StringComparison.OrdinalIgnoreCase));
            _version++;
            OnRegistryChanged?.Invoke(this);
        }

        private void OnValidate()
        {
            // Canonicalize and deduplicate without throwing during asset import.
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i] == null)
                {
                    _entries.RemoveAt(i);
                    continue;
                }

                string canonical = GameplayTag.Canonicalize(_entries[i].Path);
                _entries[i].Path = canonical;
                if (canonical.Length == 0 || !seen.Add(canonical))
                {
                    _entries.RemoveAt(i);
                }
            }

            _entries.Sort((a, b) => string.Compare(a?.Path, b?.Path, StringComparison.OrdinalIgnoreCase));
            _version++;
        }
    }
}
