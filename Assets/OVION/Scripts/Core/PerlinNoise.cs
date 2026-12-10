using System;

namespace Ovion
{
    /// <summary>
    /// Seeded, thread-safe (read-only after construction) improved Perlin noise.
    /// Unity's Mathf.PerlinNoise is not seedable and is avoided so chunk data can be built on worker threads.
    /// </summary>
    public sealed class PerlinNoise
    {
        private readonly int[] _perm = new int[512];
        private readonly float _offsetX;
        private readonly float _offsetY;

        public PerlinNoise(int seed)
        {
            var rng = new Random(seed);
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }
            for (int i = 0; i < 512; i++) _perm[i] = p[i & 255];
            _offsetX = (float)(rng.NextDouble() * 1000.0);
            _offsetY = (float)(rng.NextDouble() * 1000.0);
        }

        private static int FastFloor(float v) => v >= 0 ? (int)v : (int)v - 1;
        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Grad(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        /// <summary>Returns noise in approximately [-1, 1].</summary>
        public float Sample(float x, float y)
        {
            x += _offsetX;
            y += _offsetY;
            int xi = FastFloor(x);
            int yi = FastFloor(y);
            float xf = x - xi;
            float yf = y - yi;
            xi &= 255;
            yi &= 255;
            float u = Fade(xf);
            float v = Fade(yf);
            int aa = _perm[_perm[xi] + yi];
            int ab = _perm[_perm[xi] + yi + 1];
            int ba = _perm[_perm[xi + 1] + yi];
            int bb = _perm[_perm[xi + 1] + yi + 1];
            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            float r = Lerp(x1, x2, v);
            return r < -1f ? -1f : (r > 1f ? 1f : r);
        }

        /// <summary>Fractal Brownian motion, normalised to roughly [-1, 1].</summary>
        public float Fbm(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Sample(x * freq, y * freq) * amp;
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        /// <summary>Ridged multifractal in [0, 1] – sharp crests used for mountain ranges.</summary>
        public float Ridged(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, freq = 1f, norm = 0f, weight = 1f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - Math.Abs(Sample(x * freq, y * freq));
                n *= n;
                n *= weight;
                weight = Math.Min(1f, Math.Max(0f, n * 2f));
                sum += n * amp;
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return norm > 0f ? sum / norm : 0f;
        }
    }
}
