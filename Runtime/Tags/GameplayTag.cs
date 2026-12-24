using System;
using System.Text;
using GameplayAbilities.Runtime.Engine;
using UnityEngine;

namespace GameplayAbilities.Runtime.Tags
{
    /// <summary>
    /// Serializable hierarchical tag identified by a canonical dot-delimited path and a cached 64-bit FNV-1a ID.
    /// </summary>
    [Serializable]
    public struct GameplayTag : IEquatable<GameplayTag>, IComparable<GameplayTag>
    {
        [SerializeField]
        private string _path;

        [NonSerialized]
        private ulong _id;

        [NonSerialized]
        private bool _idComputed;

        public string Path => _path ?? string.Empty;

        public ulong Id
        {
            get
            {
                if (!_idComputed)
                {
                    _id = ComputeHash(_path);
                    _idComputed = true;
                }
                return _id;
            }
        }

        public bool IsValid => !string.IsNullOrWhiteSpace(_path) && Id != 0UL;

        public string ParentPath
        {
            get
            {
                string canonical = Path;
                if (string.IsNullOrEmpty(canonical))
                {
                    return string.Empty;
                }

                int lastDot = canonical.LastIndexOf('.');
                return lastDot > 0 ? canonical.Substring(0, lastDot) : string.Empty;
            }
        }

        public static GameplayTag Empty => default;

        public GameplayTag(string path)
        {
            _path = Canonicalize(path);
            _id = ComputeHash(_path);
            _idComputed = true;
        }

        public static GameplayTag FromCanonical(string canonicalPath)
        {
            return new GameplayTag(canonicalPath);
        }

        public static string Canonicalize(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                return string.Empty;
            }

            string trimmed = rawPath.Trim();
            string[] segments = trimmed.Split('.');
            StringBuilder sb = new(trimmed.Length);

            for (int i = 0; i < segments.Length; i++)
            {
                string seg = segments[i].Trim();
                if (seg.Length == 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append('.');
                }

                sb.Append(seg);
            }

            return sb.ToString();
        }

        public static bool IsValidPathFormat(string rawPath, out string error)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                error = "Tag path cannot be empty.";
                return false;
            }

            string trimmed = rawPath.Trim();
            if (trimmed.StartsWith(".") || trimmed.EndsWith(".") || trimmed.Contains(".."))
            {
                error = "Tag path cannot contain empty segments or leading/trailing dots.";
                return false;
            }

            string[] segments = trimmed.Split('.');
            for (int i = 0; i < segments.Length; i++)
            {
                string seg = segments[i];
                if (string.IsNullOrWhiteSpace(seg))
                {
                    error = "Tag segment cannot be blank.";
                    return false;
                }

                for (int c = 0; c < seg.Length; c++)
                {
                    char ch = seg[c];
                    if (!char.IsLetterOrDigit(ch) && ch != '_' && ch != '-')
                    {
                        error = $"Invalid character '{ch}' in segment '{seg}'. Use letters, digits, '_' or '-'.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        public static ulong ComputeHash(string path)
        {
            string canonical = Canonicalize(path);
            if (canonical.Length == 0)
            {
                return 0UL;
            }

            return DeterministicHash.HashStringOrdinalIgnoreCase(canonical);
        }

        public bool IsChildOf(GameplayTag parent, GameplayTagRuntimeCache cache = null)
        {
            if (!IsValid || !parent.IsValid)
            {
                return false;
            }

            if (cache != null)
            {
                return cache.Matches(this, parent);
            }

            return GameplayTagRuntimeCache.Default.Matches(this, parent);
        }

        public bool Equals(GameplayTag other) => Id == other.Id;
        public override bool Equals(object obj) => obj is GameplayTag other && Equals(other);
        public override int GetHashCode() => Id.GetHashCode();

        public int CompareTo(GameplayTag other)
        {
            return string.Compare(Path, other.Path, StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString() => Path;

        public static bool operator ==(GameplayTag a, GameplayTag b) => a.Id == b.Id;
        public static bool operator !=(GameplayTag a, GameplayTag b) => a.Id != b.Id;
    }
}
