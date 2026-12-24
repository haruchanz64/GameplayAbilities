using System;

namespace GameplayAbilities.Runtime.Engine
{
    /// <summary>
    /// Identifies a locally predicted action, effect, or tag grant so it can be confirmed or rolled back.
    /// </summary>
    [Serializable]
    public readonly struct PredictionKey : IEquatable<PredictionKey>
    {
        private static int s_nextId = 1;

        public readonly int Id;

        public bool IsPredicted => Id > 0;
        public bool IsValid => Id > 0;

        public static PredictionKey None => new(0);

        public PredictionKey(int id)
        {
            Id = id > 0 ? id : 0;
        }

        public static PredictionKey CreateNext()
        {
            int next = System.Threading.Interlocked.Increment(ref s_nextId);
            if (next <= 0)
            {
                System.Threading.Interlocked.Exchange(ref s_nextId, 1);
                next = 1;
            }
            return new PredictionKey(next);
        }

        public static void ResetCounterForTests()
        {
            System.Threading.Interlocked.Exchange(ref s_nextId, 1);
        }

        public bool Equals(PredictionKey other) => Id == other.Id;
        public override bool Equals(object obj) => obj is PredictionKey other && Equals(other);
        public override int GetHashCode() => Id;
        public override string ToString() => IsPredicted ? $"Pred#{Id}" : "Auth";

        public static bool operator ==(PredictionKey a, PredictionKey b) => a.Id == b.Id;
        public static bool operator !=(PredictionKey a, PredictionKey b) => a.Id != b.Id;
    }

    internal static class DeterministicHash
    {
        public const ulong FnvOffsetBasis = 14695981039346656037UL;
        public const ulong FnvPrime = 1099511628211UL;

        public static ulong Combine(ulong hash, ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                hash ^= (value >> (i * 8)) & 0xFFUL;
                hash *= FnvPrime;
            }
            return hash;
        }

        public static ulong Combine(ulong hash, int value)
        {
            return Combine(hash, unchecked((uint)value));
        }

        public static ulong Combine(ulong hash, uint value)
        {
            for (int i = 0; i < 4; i++)
            {
                hash ^= (value >> (i * 8)) & 0xFFUL;
                hash *= FnvPrime;
            }
            return hash;
        }

        public static ulong Combine(ulong hash, bool value)
        {
            hash ^= value ? 1UL : 0UL;
            hash *= FnvPrime;
            return hash;
        }

        public static ulong CombineFloat(ulong hash, float value)
        {
            // Normalize -0f to +0f and canonicalize NaN so state hashes stay deterministic.
            if (float.IsNaN(value))
            {
                value = 0f;
            }
            else if (value == 0f)
            {
                value = 0f;
            }

            int bits = BitConverter.SingleToInt32Bits(value);
            return Combine(hash, bits);
        }

        public static ulong HashStringOrdinalIgnoreCase(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return 0UL;
            }

            ulong hash = FnvOffsetBasis;
            for (int i = 0; i < value.Length; i++)
            {
                char c = char.ToLowerInvariant(value[i]);
                hash ^= (byte)(c & 0xFF);
                hash *= FnvPrime;
                hash ^= (byte)((c >> 8) & 0xFF);
                hash *= FnvPrime;
            }
            return hash;
        }
    }
}
