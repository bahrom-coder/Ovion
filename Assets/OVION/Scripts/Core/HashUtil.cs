namespace Ovion
{
    /// <summary>Fast deterministic integer hashing used for world generation.</summary>
    public static class HashUtil
    {
        public static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)x * 0x85EBCA6Bu;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 0xC2B2AE35u;
                h *= 0x27D4EB2Fu;
                h ^= h >> 15;
                h *= 0x165667B1u;
                h ^= h >> 16;
                return h;
            }
        }

        public static float Hash01(int x, int y, int seed)
        {
            return (Hash(x, y, seed) & 0xFFFFFF) / 16777216f;
        }

        /// <summary>Converts user seed text into an int. Numeric text is used directly.</summary>
        public static int SeedFromText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            text = text.Trim();
            if (int.TryParse(text, out int value)) return value;
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
                return (int)hash;
            }
        }

        public static long ChunkNodeKey(int chunkX, int chunkZ, int localIndex)
        {
            unchecked
            {
                return ((long)(chunkX & 0xFFFFF) << 40) | ((long)(chunkZ & 0xFFFFF) << 20) | (long)(localIndex & 0xFFFFF);
            }
        }
    }
}
