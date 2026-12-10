using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>Biomes. Values are serialized by index in content assets: only ever append new ones.</summary>
    public enum Biome { Ocean, Beach, Grassland, Forest, Desert, Snow, Mountain, MagicGrove, River, Swamp, Volcanic }

    /// <summary>World generation parameters. The V1 test region is 512 × 512 m, but every function is
    /// defined for unbounded coordinates so the same generator scales to continents.</summary>
    [Serializable]
    public sealed class WorldSettings
    {
        [Tooltip("Metres per chunk side.")] public int chunkSize = 64;
        [Tooltip("Quads per chunk side (vertex spacing = chunkSize / resolution).")] public int chunkResolution = 40;
        [Tooltip("Playable region side length in chunks (V1: 8 × 64 m = 512 m). 0 = unbounded.")] public int regionSizeChunks = 8;
        [Tooltip("Blend the region border into ocean so the bounded V1 region looks natural.")] public bool fadeToOceanAtEdge = true;
        public float seaLevel = 0f;
        public float baseHeight = 5f;
        public float hillHeight = 9f;
        public float mountainHeight = 62f;
        public float oceanDepth = 14f;
        [Tooltip("Continental noise frequency. Lower = bigger continents.")] public float continentFrequency = 0.0016f;
        public float riverWidth = 0.035f;
        public int floatingIslandCount = 4;

        // ---- V2 only (ignored by the frozen V1 generator) ----
        [Tooltip("V2: altitude above which every biome is snow.")] public float snowLine = 120f;
        [Tooltip("V2: how far from the world centre the spawn search may go (metres).")] public float spawnSearchRadius = 6000f;
        [Tooltip("V2: metres between possible volcano sites.")] public float volcanoSpacing = 3000f;
        [Tooltip("V2: chance that a volcano site holds a volcano.")] public float volcanoChance = 0.35f;
        [Tooltip("V2: radius around the spawn point in which floating islands are scattered.")] public float floatingIslandSpread = 1800f;
        [Tooltip("V3: half size of the original V1 region kept at the centre of an expanded world (0 = none).")] public float coreHalfSize = 0f;
        [Tooltip("V4: distance from the equator to the coldest latitude; climate bands repeat beyond it (0 = use the region).")] public float latitudeHalfSize = 0f;
        public float RegionHalfSize => regionSizeChunks <= 0 ? float.PositiveInfinity : regionSizeChunks * chunkSize * 0.5f;
        public float VertexSpacing => chunkSize / (float)Mathf.Max(4, chunkResolution);

        /// <summary>Settings for a generator version (see <see cref="WorldGenVersions"/>).</summary>
        public static WorldSettings ForVersion(int version)
        {
            if (!WorldGenVersions.IsSupported(version))
                throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported world generator version");
            // V1Region: the defaults above are the frozen V1 parameters. Do not edit them; add a new version instead.
            if (version == WorldGenVersions.V1Region) return new WorldSettings();
            // V3ExpandedRegion: the V1 parameters, unbounded; the V1 region survives as the core.
            if (version == WorldGenVersions.V3ExpandedRegion)
                return new WorldSettings { regionSizeChunks = 0, coreHalfSize = 8 * 64 * 0.5f, fadeToOceanAtEdge = true };
            var v2 = V2Settings();
            // V4Infinite: the V2 continents with no border.
            if (version == WorldGenVersions.V4Infinite)
            {
                v2.latitudeHalfSize = v2.RegionHalfSize;
                v2.regionSizeChunks = 0;
                v2.fadeToOceanAtEdge = false;
            }
            return v2;
        }

        // V2Continents: a 16.4 × 16.4 km world of several continents separated by deep ocean. Frozen.
        private static WorldSettings V2Settings()
        {
            return new WorldSettings
            {
                chunkSize = 64,
                chunkResolution = 40,
                regionSizeChunks = 256,
                fadeToOceanAtEdge = true,
                seaLevel = 0f,
                baseHeight = 4f,
                hillHeight = 14f,
                mountainHeight = 170f,
                oceanDepth = 60f,
                continentFrequency = 0.00018f,
                riverWidth = 0.014f,
                floatingIslandCount = 10,
                snowLine = 120f,
                spawnSearchRadius = 6000f,
                volcanoSpacing = 3000f,
                volcanoChance = 0.35f,
                floatingIslandSpread = 1800f
            };
        }
    }

    /// <summary>
    /// Deterministic, thread-safe terrain + biome functions. Everything derives from the seed so the
    /// world is reproducible from the save file alone. No Unity objects are touched here, which keeps
    /// it unit-testable and lets chunk generation move to worker threads later.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        public readonly int Seed;
        public readonly int Version;
        public readonly WorldSettings Settings;

        private readonly PerlinNoise _continent, _hills, _mountainMask, _ridges, _river, _temperature, _moisture, _magic, _detail, _warp;

        public WorldGenerator(int seed, WorldSettings settings = null) : this(seed, WorldGenVersions.V1Region, settings) { }

        public WorldGenerator(int seed, int version, WorldSettings settings = null)
        {
            Seed = seed;
            Version = version;
            Settings = settings ?? WorldSettings.ForVersion(version);
            _continent = new PerlinNoise(seed);
            _hills = new PerlinNoise(seed + 101);
            _mountainMask = new PerlinNoise(seed + 202);
            _ridges = new PerlinNoise(seed + 303);
            _river = new PerlinNoise(seed + 404);
            _temperature = new PerlinNoise(seed + 505);
            _moisture = new PerlinNoise(seed + 606);
            _magic = new PerlinNoise(seed + 707);
            _detail = new PerlinNoise(seed + 808);
            _warp = new PerlinNoise(seed + 909);
            if (IsV2) InitV2();
            if (IsHybrid) _outer = new WorldGenerator(seed, WorldGenVersions.V4Infinite);
        }

        /// <summary>V2 and V4 share the continent functions (V4 only drops the border).</summary>
        private bool IsV2 => Version == WorldGenVersions.V2Continents || Version == WorldGenVersions.V4Infinite;

        public float SeaLevel => Settings.seaLevel;

        // ------------------------------------------------------------------ V3: expanded V1 region
        // Inside the old region's coast (edge factor < 0.9, ~230 m) every function is exactly V1. Beyond
        // it the terrain blends, across a ring of sea, into an endless V4 world shifted so that its own
        // spawn meadow sits where the V1 island is — the island ends up inside a continent.

        /// <summary>V3 worlds: the original V1 region surrounded by an endless V4 world.</summary>
        private bool IsHybrid => Version == WorldGenVersions.V3ExpandedRegion;

        private readonly WorldGenerator _outer;
        private readonly object _offsetLock = new object();
        private bool _offsetReady;
        private Vector2 _offset;

        /// <summary>Shift from this world's coordinates to the outer V4 world's coordinates.</summary>
        private Vector2 OuterOffset
        {
            get
            {
                if (_offsetReady) return _offset;
                lock (_offsetLock)
                {
                    if (!_offsetReady)
                    {
                        var spawn = _outer.FindSpawnPoint();
                        _offset = new Vector2(spawn.x, spawn.z);
                        _offsetReady = true;
                    }
                }
                return _offset;
            }
        }

        /// <summary>0 inside the original V1 region, 1 where the outer world has fully taken over.</summary>
        private float HybridT(float x, float z) => MathUtil.SmoothStep(0.9f, 2.2f, EdgeFactor(x, z));

        private static float Mix(float t, float a, float b) => a + (b - a) * t;

        /// <summary>0 at the centre of the region, 1 at its border (Chebyshev distance with rounded corners).</summary>
        public float EdgeFactor(float x, float z)
        {
            // An expanded V3 world measures the edge of its original V1 core.
            float half = Settings.coreHalfSize > 0f ? Settings.coreHalfSize : Settings.RegionHalfSize;
            if (float.IsInfinity(half)) return 0f;
            float dx = Mathf.Abs(x) / half, dz = Mathf.Abs(z) / half;
            // Superellipse distance keeps the coastline from looking square.
            return Mathf.Pow(Mathf.Pow(dx, 4f) + Mathf.Pow(dz, 4f), 0.25f);
        }

        /// <summary>Mountain influence 0..1 (used both for height and biome).</summary>
        public float MountainFactor(float x, float z)
        {
            if (IsHybrid) { float t = HybridT(x, z); if (t > 0f) return Mix(t, MountainFactorV1(x, z), _outer.MountainFactor(x + OuterOffset.x, z + OuterOffset.y)); }
            return IsV2 ? MountainFactorV2(x, z) : MountainFactorV1(x, z);
        }

        private float MountainFactorV1(float x, float z)
        {
            float m = _mountainMask.Fbm(x * 0.0035f, z * 0.0035f, 2) * 0.5f + 0.5f;
            return MathUtil.SmoothStep(0.52f, 0.72f, m);
        }

        /// <summary>River carving factor: 1 in the river bed, 0 away from it.</summary>
        public float RiverFactor(float x, float z)
        {
            if (IsHybrid) { float t = HybridT(x, z); if (t > 0f) return Mix(t, RiverFactorV1(x, z), _outer.RiverFactor(x + OuterOffset.x, z + OuterOffset.y)); }
            return IsV2 ? RiverFactorV2(x, z) : RiverFactorV1(x, z);
        }

        private float RiverFactorV1(float x, float z)
        {
            // Domain warp gives meandering river lines along the zero crossings of the noise.
            float wx = x + _warp.Sample(x * 0.004f, z * 0.004f) * 40f;
            float wz = z + _warp.Sample(z * 0.004f + 31.7f, x * 0.004f) * 40f;
            float r = Mathf.Abs(_river.Fbm(wx * 0.0028f, wz * 0.0028f, 2));
            float w = Settings.riverWidth;
            return 1f - MathUtil.SmoothStep(w * 0.35f, w, r);
        }

        /// <summary>Terrain height in metres at a world position.</summary>
        public float GetHeight(float x, float z)
        {
            if (IsHybrid) { float t = HybridT(x, z); if (t > 0f) return Mix(t, HeightV1(x, z), _outer.GetHeight(x + OuterOffset.x, z + OuterOffset.y)); }
            return IsV2 ? HeightV2(x, z) : HeightV1(x, z);
        }

        private float HeightV1(float x, float z)
        {
            var s = Settings;
            float continent = _continent.Fbm(x * s.continentFrequency, z * s.continentFrequency, 3);
            float land = MathUtil.SmoothStep(-0.35f, 0.25f, continent);

            float hills = _hills.Fbm(x * 0.009f, z * 0.009f, 4) * s.hillHeight;
            float detail = _detail.Fbm(x * 0.05f, z * 0.05f, 2) * 0.6f;
            float mountain = MountainFactor(x, z);
            float ridge = _ridges.Ridged(x * 0.0065f, z * 0.0065f, 4);
            float mountains = ridge * ridge * s.mountainHeight * mountain;

            float h = s.baseHeight + hills * (0.6f + 0.4f * land) + mountains + detail;
            h = Mathf.Lerp(-s.oceanDepth, h, Mathf.Lerp(0.55f, 1f, land));

            // Rivers carve below sea level so the global water plane fills them automatically.
            float river = RiverFactor(x, z) * (1f - mountain * 0.85f);
            if (river > 0f && h > s.seaLevel - 2f)
                h = Mathf.Lerp(h, s.seaLevel - 2.2f, river);

            // Lakes: shallow bowls where the moisture is very high.
            float lake = MathUtil.SmoothStep(0.62f, 0.78f, _moisture.Fbm(x * 0.006f + 50f, z * 0.006f - 50f, 2) * 0.5f + 0.5f);
            if (lake > 0f) h = Mathf.Lerp(h, s.seaLevel - 3f, lake * (1f - mountain));

            if (s.fadeToOceanAtEdge)
            {
                float e = EdgeFactor(x, z);
                float coast = MathUtil.SmoothStep(0.72f, 0.98f, e + _detail.Sample(x * 0.01f, z * 0.01f) * 0.05f);
                h = Mathf.Lerp(h, -s.oceanDepth, coast);
            }
            return h;
        }

        /// <summary>Normal from central differences of the height function (seam-free across chunks).</summary>
        public Vector3 GetNormal(float x, float z, float eps = 0.75f)
        {
            float hl = GetHeight(x - eps, z), hr = GetHeight(x + eps, z);
            float hd = GetHeight(x, z - eps), hu = GetHeight(x, z + eps);
            return new Vector3(hl - hr, 2f * eps, hd - hu).normalized;
        }

        /// <summary>0 = freezing, 1 = hot. Decreases with altitude.</summary>
        public float Temperature01(float x, float z, float height)
        {
            if (IsHybrid) { float t = HybridT(x, z); if (t > 0f) return Mix(t, Temperature01V1(x, z, height), _outer.Temperature01(x + OuterOffset.x, z + OuterOffset.y, height)); }
            return IsV2 ? Temperature01V2(x, z, height) : Temperature01V1(x, z, height);
        }

        private float Temperature01V1(float x, float z, float height)
        {
            float t = _temperature.Fbm(x * 0.004f, z * 0.004f, 2) * 0.75f + 0.5f;
            t -= Mathf.Max(0f, height - 20f) * 0.012f;
            return Mathf.Clamp01(t);
        }

        public float Moisture01(float x, float z)
        {
            if (IsHybrid) { float t = HybridT(x, z); if (t > 0f) return Mix(t, Moisture01V1(x, z), _outer.Moisture01(x + OuterOffset.x, z + OuterOffset.y)); }
            return IsV2 ? Moisture01V2(x, z) : Moisture01V1(x, z);
        }

        private float Moisture01V1(float x, float z) => Mathf.Clamp01(_moisture.Fbm(x * 0.0045f, z * 0.0045f, 3) * 0.8f + 0.5f);

        public float Magic01(float x, float z) => Mathf.Clamp01(_magic.Fbm(x * 0.006f, z * 0.006f, 2) * 0.8f + 0.5f);

        public Biome GetBiome(float x, float z) => GetBiome(x, z, GetHeight(x, z));

        public Biome GetBiome(float x, float z, float height)
        {
            // Categories can not blend: the outer world takes over halfway through the transition.
            if (IsHybrid && HybridT(x, z) >= 0.5f) return _outer.GetBiome(x + OuterOffset.x, z + OuterOffset.y, height);
            return IsV2 ? BiomeV2(x, z, height) : BiomeV1(x, z, height);
        }

        private Biome BiomeV1(float x, float z, float height)
        {
            float sea = Settings.seaLevel;
            if (height < sea - 0.4f) return RiverFactor(x, z) > 0.5f ? Biome.River : Biome.Ocean;
            if (height < sea + 1.4f) return Biome.Beach;
            float temp = Temperature01(x, z, height);
            if (height > 34f || temp < 0.22f) return Biome.Snow;
            if (MountainFactor(x, z) > 0.55f && height > 18f) return Biome.Mountain;
            float moist = Moisture01(x, z);
            if (temp > 0.66f && moist < 0.42f) return Biome.Desert;
            if (moist > 0.5f && Magic01(x, z) > 0.74f) return Biome.MagicGrove;
            if (moist > 0.52f) return Biome.Forest;
            return Biome.Grassland;
        }

        /// <summary>Ambient air temperature in °C (before day/night and weather modifiers).</summary>
        public float AirTemperatureC(float x, float z, float height)
        {
            float t01 = Temperature01(x, z, height);
            return Mathf.Lerp(-12f, 38f, t01);
        }

        /// <summary>Base ground colour of a biome (editable in Resources/OVION/Design/WorldLook).</summary>
        public static Color BiomeGroundColor(Biome b) => DesignAssets.World.BiomeColor(b);

        public static string BiomeName(Biome b)
        {
            switch (b)
            {
                case Biome.MagicGrove: return "Mystic Grove";
                case Biome.River: return "River";
                case Biome.Volcanic: return "Volcanic Lands";
                default: return b.ToString();
            }
        }

        /// <summary>Vertex colour for the terrain: biome base colour blended by slope, altitude and noise.</summary>
        public Color GetGroundColor(float x, float z, float height, Vector3 normal)
        {
            if (IsHybrid)
            {
                float t = HybridT(x, z);
                if (t >= 1f) return _outer.GetGroundColor(x + OuterOffset.x, z + OuterOffset.y, height, normal);
                if (t > 0f) return Color.Lerp(GroundColorV1(x, z, height, normal), _outer.GetGroundColor(x + OuterOffset.x, z + OuterOffset.y, height, normal), t);
            }
            return IsV2 ? GroundColorV2(x, z, height, normal) : GroundColorV1(x, z, height, normal);
        }

        private Color GroundColorV1(float x, float z, float height, Vector3 normal)
        {
            Biome b = GetBiome(x, z, height);
            Color c = BiomeGroundColor(b);
            // Soft blend towards neighbouring climate so biome borders are not hard lines.
            float moist = Moisture01(x, z);
            if (b == Biome.Grassland || b == Biome.Forest)
                c = Color.Lerp(c, BiomeGroundColor(Biome.Forest), MathUtil.SmoothStep(0.42f, 0.6f, moist) * 0.6f);
            var look = DesignAssets.World;
            float n = _detail.Sample(x * 0.11f, z * 0.11f) * look.groundNoise;
            c = new Color(c.r + n, c.g + n, c.b + n * 0.5f);
            // Steep slopes show rock, wet sand near the waterline.
            float slope = 1f - normal.y;
            float rock = MathUtil.SmoothStep(0.22f, 0.42f, slope);
            Color rockColor = b == Biome.Snow ? look.snowRock : look.rock;
            c = Color.Lerp(c, rockColor, rock);
            if (height < Settings.seaLevel + 0.2f) c = Color.Lerp(c, look.wetSand, 0.6f);
            c.a = 1f;
            return c;
        }

        /// <summary>Searches outwards from the centre for dry, flat land to spawn the player on.</summary>
        public Vector3 FindSpawnPoint() => IsV2 ? SpawnPointV2() : SpawnPointV1();

        private Vector3 SpawnPointV1()
        {
            for (int ring = 0; ring < 40; ring++)
            {
                int steps = Mathf.Max(1, ring * 8);
                for (int i = 0; i < steps; i++)
                {
                    float a = i / (float)steps * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * ring * 6f, z = Mathf.Sin(a) * ring * 6f;
                    float h = GetHeight(x, z);
                    if (h < Settings.seaLevel + 2f || h > 26f) continue;
                    if (GetNormal(x, z).y < 0.9f) continue;
                    Biome b = GetBiome(x, z, h);
                    if (b == Biome.Grassland || b == Biome.Forest || b == Biome.MagicGrove)
                        return new Vector3(x, h, z);
                }
            }
            return new Vector3(0f, Mathf.Max(GetHeight(0f, 0f), Settings.seaLevel) + 1f, 0f);
        }

        public bool InsideRegion(float x, float z, float margin = 0f)
        {
            float half = Settings.RegionHalfSize;
            return float.IsInfinity(half) || (Mathf.Abs(x) <= half - margin && Mathf.Abs(z) <= half - margin);
        }

        public static Vector2Int ChunkCoord(Vector3 position, int chunkSize)
        {
            return new Vector2Int(Mathf.FloorToInt(position.x / chunkSize), Mathf.FloorToInt(position.z / chunkSize));
        }
    }
}
