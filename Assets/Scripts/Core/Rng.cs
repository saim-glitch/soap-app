using System;

namespace SoapStudio
{
    /// <summary>Small deterministic random generator (xorshift) used for sound synthesis and A/B groups.</summary>
    public struct Rng
    {
        uint state;

        public Rng(uint seed) { state = seed == 0 ? 0x9E3779B9u : seed; }

        public static uint Hash(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (s != null) for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
                return h == 0 ? 1u : h;
            }
        }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Uniform in [0, 1).</summary>
        public float Next01() { return (NextUInt() & 0xFFFFFF) / 16777216f; }

        /// <summary>Uniform in [-1, 1).</summary>
        public float NextSigned() { return Next01() * 2f - 1f; }

        public float Range(float min, float max) { return min + (max - min) * Next01(); }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }
    }
}
