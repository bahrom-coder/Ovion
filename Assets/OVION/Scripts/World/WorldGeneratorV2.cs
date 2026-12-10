using System.Collections.Concurrent;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// World generator version 2 (WorldGenVersions.V2Continents): a 16.4 × 16.4 km world.
    ///
    ///  • Continents: domain-warped low-frequency noise ("continentalness"). Below 0 is ocean, with a
    ///    shallow continental shelf near the coast and a 60 m abyss far out; the world rim is always ocean.
    ///  • Mountain ranges: ridged noise inside a range mask, only well inland, cut by deep valleys.
    ///  • Rivers and lakes: carved below sea level so the global water plane fills them; only in lowlands.
    ///  • Volcanoes: rare cones with craters on a jittered grid, deep inside continents.
    ///  • Climate: latitude (north = +z is colder) + regional noise + altitude lapse rate + volcanic heat.
    ///
    /// Like V1, everything is a pure, deterministic function of the seed and is safe on worker threads.
    /// Once worlds exist on this version, these functions are frozen too: change them by adding V3.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        private PerlinNoise _v2Continent, _v2Warp, _v2Hills, _v2MountainMask, _v2Ridges, _v2Valley,
            _v2River, _v2RiverWarp, _v2Temp, _v2Moist, _v2Lake, _v2Detail, _v2Seas;

        private readonly ConcurrentDictionary<long, VolcanoSite> _volcanoes = new ConcurrentDictionary<long, VolcanoSite>();
        private readonly object _spawnLock = new object();
        private bool _spawnCached;
        private Vector3 _spawn;

        private struct VolcanoSite
        {
            public bool exists;
            public float x, z, radius, height;
        }

        private void InitV2()
        {
            _v2Continent = new PerlinNoise(Seed + 2001);
            _v2Warp = new PerlinNoise(Seed + 2002);
            _v2Hills = new PerlinNoise(Seed + 2003);
            _v2MountainMask = new PerlinNoise(Seed + 2004);
            _v2Ridges = new PerlinNoise(Seed + 2005);
            _v2Valley = new PerlinNoise(Seed + 2006);
            _v2River = new PerlinNoise(Seed + 2007);
            _v2RiverWarp = new PerlinNoise(Seed + 2008);
            _v2Temp = new PerlinNoise(Seed + 2009);
            _v2Moist = new PerlinNoise(Seed + 2010);
            _v2Lake = new PerlinNoise(Seed + 2011);
            _v2Detail = new PerlinNoise(Seed + 2012);
            _v2Seas = new PerlinNoise(Seed + 2013);
        }

        // ------------------------------------------------------------------ Large-scale shape

        /// <summary>V2: below 0 is ocean, about 0.1 and above is solid land, 0.45 and above is deep inland.</summary>
        public float Continentalness(float x, float z)
        {
            if (IsHybrid) return HybridT(x, z) >= 0.5f ? _outer.Continentalness(x + OuterOffset.x, z + OuterOffset.y) : 0.5f;
            if (!IsV2) return 0.5f;
            var st = Settings;
            float f = st.continentFrequency;
            float wx = x + _v2Warp.Fbm(x * 0.0005f, z * 0.0005f, 3) * 700f;
            float wz = z + _v2Warp.Fbm(z * 0.0005f + 71.3f, x * 0.0005f - 19.1f, 3) * 700f;
            float c = _v2Continent.Fbm(wx * f, wz * f, 5) * 1.25f + 0.18f;
            // Seas along the zero lines of a very low-frequency noise split land into separate continents.
            float seaLine = Mathf.Abs(_v2Seas.Fbm(wx * 0.00011f, wz * 0.00011f, 2));
            c -= (1f - MathUtil.SmoothStep(0.02f, 0.1f, seaLine)) * 0.55f;
            c += _v2Detail.Fbm(x * 0.004f, z * 0.004f, 3) * 0.035f; // ragged coastlines, bays and capes
            if (st.fadeToOceanAtEdge) c -= MathUtil.SmoothStep(0.84f, 1f, EdgeFactor(x, z)) * 1.4f;
            return c;
        }

        private float MountainFactorV2(float x, float z)
        {
            float m = _v2MountainMask.Fbm(x * 0.0006f, z * 0.0006f, 3) * 0.5f + 0.5f;
            return MathUtil.SmoothStep(0.5f, 0.64f, m);
        }

        /// <summary>Distance-like river noise: 0 on the river's centre line, growing away from it.</summary>
        private float RiverNoiseV2(float x, float z)
        {
            float wx = x + _v2RiverWarp.Sample(x * 0.0012f, z * 0.0012f) * 120f;
            float wz = z + _v2RiverWarp.Sample(z * 0.0012f + 31.7f, x * 0.0012f) * 120f;
            return Mathf.Abs(_v2River.Fbm(wx * 0.0009f, wz * 0.0009f, 2));
        }

        private float RiverFactorV2(float x, float z)
        {
            float w = Settings.riverWidth;
            return 1f - MathUtil.SmoothStep(w * 0.35f, w, RiverNoiseV2(x, z));
        }

        private float HeightV2(float x, float z)
        {
            var st = Settings;
            float c = Continentalness(x, z);
            float land = MathUtil.SmoothStep(-0.02f, 0.1f, c);
            float inland = MathUtil.SmoothStep(0.06f, 0.45f, c);

            // Ocean floor: shallow shelf near the coast, abyss far out.
            float shelf = MathUtil.SmoothStep(-0.3f, -0.02f, c);
            float ocean = Mathf.Lerp(-st.oceanDepth, -5f, shelf) + _v2Detail.Sample(x * 0.002f, z * 0.002f) * 4f;

            // Plains and hills rise gently towards the interior.
            float hills = _v2Hills.Fbm(x * 0.0035f, z * 0.0035f, 4) * st.hillHeight;
            float detail = _v2Detail.Fbm(x * 0.03f, z * 0.03f, 2) * 0.8f;
            float plains = st.baseHeight + 2f + hills * (0.35f + 0.65f * inland) + inland * 10f + detail;

            // Mountain ranges with deep valleys cut along the zero lines of a separate noise.
            float mountain = MountainFactorV2(x, z) * inland;
            float ridge = _v2Ridges.Ridged(x * 0.0019f, z * 0.0019f, 4);
            float mountains = (ridge * ridge * st.mountainHeight + 20f) * mountain;
            float valley = 1f - MathUtil.SmoothStep(0.02f, 0.14f, Mathf.Abs(_v2Valley.Fbm(x * 0.0011f, z * 0.0011f, 3)));
            mountains *= 1f - valley * 0.8f;

            float h = Mathf.Lerp(ocean, plains + mountains, land);
            h += VolcanoHeight(x, z) * land;

            // Rivers and lakes only in the lowlands, carved below sea level so the water plane fills them.
            // A wide, gentle river valley first, then the channel itself, so banks never become cliffs.
            float lowland = 1f - MathUtil.SmoothStep(30f, 55f, h);
            float rn = RiverNoiseV2(x, z), w = st.riverWidth;
            float bank = (1f - MathUtil.SmoothStep(w, w * 6f, rn)) * land * lowland;
            if (bank > 0f) h = Mathf.Lerp(h, Mathf.Min(h, st.seaLevel + 1.2f), bank * 0.9f);
            float river = (1f - MathUtil.SmoothStep(w * 0.35f, w, rn)) * land * lowland;
            if (river > 0f) h = Mathf.Lerp(h, st.seaLevel - 1.5f - 2.5f * inland, river);
            float lake = MathUtil.SmoothStep(0.64f, 0.8f, _v2Lake.Fbm(x * 0.0022f, z * 0.0022f, 2) * 0.5f + 0.5f)
                         * land * lowland * (1f - mountain);
            if (lake > 0f) h = Mathf.Lerp(h, st.seaLevel - 4f, lake);
            return h;
        }

        // ------------------------------------------------------------------ Volcanoes

        private VolcanoSite VolcanoAt(int cx, int cz)
        {
            long key = ((long)cx << 32) ^ (uint)cz;
            if (_volcanoes.TryGetValue(key, out var site)) return site;
            var st = Settings;
            site = default;
            if (HashUtil.Hash01(cx, cz, Seed + 4401) < st.volcanoChance)
            {
                float sp = st.volcanoSpacing;
                float x = (cx + 0.2f + 0.6f * HashUtil.Hash01(cx, cz, Seed + 4402)) * sp;
                float z = (cz + 0.2f + 0.6f * HashUtil.Hash01(cx, cz, Seed + 4403)) * sp;
                if (Continentalness(x, z) > 0.22f && InsideRegion(x, z, 1200f))
                {
                    site.exists = true;
                    site.x = x;
                    site.z = z;
                    site.radius = 520f + 300f * HashUtil.Hash01(cx, cz, Seed + 4404);
                    site.height = 110f + 90f * HashUtil.Hash01(cx, cz, Seed + 4405);
                }
            }
            _volcanoes[key] = site;
            return site;
        }

        /// <summary>Calls back for every volcano whose influence can reach (x, z).</summary>
        private float ForNearbyVolcanoes(float x, float z, bool heightMode)
        {
            float sp = Settings.volcanoSpacing;
            int gx = Mathf.FloorToInt(x / sp), gz = Mathf.FloorToInt(z / sp);
            float result = 0f;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var v = VolcanoAt(gx + dx, gz + dz);
                if (!v.exists) continue;
                float ex = x - v.x, ez = z - v.z;
                float reach = v.radius * 1.3f;
                float d2 = ex * ex + ez * ez;
                if (d2 > reach * reach) continue;
                float d = Mathf.Sqrt(d2);
                if (heightMode)
                {
                    float t = d / v.radius;
                    if (t >= 1f) continue;
                    float cone = v.height * Mathf.Pow(1f - t, 1.6f);
                    float craterR = v.radius * 0.14f;
                    if (d < craterR)
                    {
                        float k = 1f - d / craterR;
                        cone -= k * k * v.height * 0.3f;
                    }
                    result += cone;
                }
                else
                {
                    result = Mathf.Max(result, 1f - MathUtil.SmoothStep(v.radius * 0.6f, reach, d));
                }
            }
            return result;
        }

        private float VolcanoHeight(float x, float z) => ForNearbyVolcanoes(x, z, true);

        /// <summary>V2: 1 on a volcano's slopes, fading to 0 at the edge of its volcanic lands. Always 0 in V1.</summary>
        public float VolcanoFactor(float x, float z)
        {
            if (IsHybrid)
            {
                float t = HybridT(x, z);
                return t > 0f ? t * _outer.VolcanoFactor(x + OuterOffset.x, z + OuterOffset.y) : 0f;
            }
            return IsV2 ? ForNearbyVolcanoes(x, z, false) : 0f;
        }

        // ------------------------------------------------------------------ Climate and biomes

        private float Temperature01V2(float x, float z, float height)
        {
            float lat;
            if (Settings.latitudeHalfSize > 0f)
            {
                // V4: equator → pole → equator → … so the endless world keeps its climate bands.
                // Identical to V2's clamped latitude between the old poles (|z| ≤ half).
                float u = z / Settings.latitudeHalfSize + 1f;
                lat = 1f - Mathf.Abs(u - 4f * Mathf.Floor(u / 4f) - 2f);
            }
            else
            {
                float half = Settings.RegionHalfSize;
                lat = float.IsInfinity(half) ? 0f : Mathf.Clamp(z / half, -1f, 1f);
            }
            float t = 0.56f - 0.3f * lat + _v2Temp.Fbm(x * 0.0005f, z * 0.0005f, 3) * 0.32f;
            t -= Mathf.Max(0f, height - 15f) * 0.0045f;
            t += VolcanoFactor(x, z) * 0.35f;
            return Mathf.Clamp01(t);
        }

        private float Moisture01V2(float x, float z) => Mathf.Clamp01(_v2Moist.Fbm(x * 0.0006f, z * 0.0006f, 3) * 0.85f + 0.5f);

        private Biome BiomeV2(float x, float z, float height)
        {
            float sea = Settings.seaLevel;
            if (height < sea - 0.4f)
                return Continentalness(x, z) > 0f && RiverFactorV2(x, z) > 0.5f ? Biome.River : Biome.Ocean;
            // A little high-frequency jitter interleaves neighbouring biomes instead of drawing hard lines.
            float jitter = _v2Detail.Sample(x * 0.06f, z * 0.06f) * 0.035f;
            float temp = Temperature01V2(x, z, height) + jitter;
            float moist = Moisture01V2(x, z) - jitter;
            if (VolcanoFactor(x, z) > 0.5f) return Biome.Volcanic;
            bool swampy = moist > 0.64f && temp > 0.38f && height < 9f;
            if (height < sea + 1.6f) return swampy ? Biome.Swamp : Biome.Beach;
            if (height > Settings.snowLine + jitter * 200f || temp < 0.2f) return Biome.Snow;
            if (MountainFactorV2(x, z) > 0.5f && height > 55f) return Biome.Mountain;
            if (temp > 0.64f && moist < 0.4f) return Biome.Desert;
            if (swampy) return Biome.Swamp;
            if (moist > 0.5f && Magic01(x, z) > 0.76f) return Biome.MagicGrove;
            if (moist > 0.52f) return Biome.Forest;
            return Biome.Grassland;
        }

        private Color GroundColorV2(float x, float z, float height, Vector3 normal)
        {
            Biome b = BiomeV2(x, z, height);
            var look = DesignAssets.World;
            Color c = BiomeGroundColor(b);
            float temp = Temperature01V2(x, z, height), moist = Moisture01V2(x, z);
            if (b == Biome.Grassland || b == Biome.Forest || b == Biome.MagicGrove)
            {
                c = Color.Lerp(c, BiomeGroundColor(Biome.Forest), MathUtil.SmoothStep(0.42f, 0.6f, moist) * 0.6f);
                // Warm dry grass yellows towards the desert; cold grass greys towards the tundra.
                c = Color.Lerp(c, look.dryGrass, MathUtil.SmoothStep(0.52f, 0.66f, temp) * MathUtil.SmoothStep(0.5f, 0.38f, moist) * 0.7f);
                c = Color.Lerp(c, look.coldGrass, MathUtil.SmoothStep(0.32f, 0.2f, temp) * 0.6f);
            }
            else if (b == Biome.Desert)
            {
                c = Color.Lerp(c, look.dryGrass, MathUtil.SmoothStep(0.36f, 0.42f, moist) * 0.6f);
            }
            float n = _detail.Sample(x * 0.11f, z * 0.11f) * look.groundNoise;
            c = new Color(c.r + n, c.g + n, c.b + n * 0.5f);
            float slope = 1f - normal.y;
            float rock = MathUtil.SmoothStep(0.22f, 0.42f, slope);
            Color rockColor = b == Biome.Snow ? look.snowRock
                : b == Biome.Volcanic ? look.volcanicRock
                : look.rock;
            c = Color.Lerp(c, rockColor, rock);
            // Snow-capped peaks: flat-ish ground above the snow line stays white even on rock.
            if (height > Settings.snowLine) c = Color.Lerp(c, BiomeGroundColor(Biome.Snow), MathUtil.SmoothStep(0.45f, 0.2f, slope));
            if (height < Settings.seaLevel + 0.2f) c = Color.Lerp(c, look.wetSand, 0.6f);
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------ Spawn

        private Vector3 SpawnPointV2()
        {
            lock (_spawnLock)
            {
                if (!_spawnCached)
                {
                    _spawn = SearchSpawnV2();
                    _spawnCached = true;
                }
                return _spawn;
            }
        }

        /// <summary>
        /// Spirals out from the world centre for flat, dry grassland or forest deep inside a continent,
        /// so every seed starts on a real landmass rather than a sandbar.
        /// </summary>
        private Vector3 SearchSpawnV2()
        {
            const float step = 64f;
            int rings = Mathf.CeilToInt(Settings.spawnSearchRadius / step);
            bool haveFallback = false;
            Vector3 fallback = default;
            for (int ring = 0; ring <= rings; ring++)
            {
                int steps = Mathf.Max(1, ring * 8);
                for (int i = 0; i < steps; i++)
                {
                    float a = i / (float)steps * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * ring * step, z = Mathf.Sin(a) * ring * step;
                    if (!InsideRegion(x, z, 600f)) continue;
                    if (Continentalness(x, z) < 0.3f) continue;
                    float h = HeightV2(x, z);
                    if (h < Settings.seaLevel + 3f || h > 40f) continue;
                    if (VolcanoFactor(x, z) > 0.01f) continue;
                    if (GetNormal(x, z).y < 0.93f) continue;
                    Biome b = BiomeV2(x, z, h);
                    if (b == Biome.Grassland || b == Biome.Forest) return new Vector3(x, h, z);
                    if (!haveFallback && b != Biome.Snow && b != Biome.Desert)
                    {
                        haveFallback = true;
                        fallback = new Vector3(x, h, z);
                    }
                }
            }
            if (haveFallback) return fallback;
            return new Vector3(0f, Mathf.Max(HeightV2(0f, 0f), Settings.seaLevel) + 1f, 0f);
        }
    }
}
