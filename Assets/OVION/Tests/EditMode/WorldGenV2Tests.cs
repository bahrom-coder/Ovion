using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Ovion.Tests
{
    /// <summary>Milestone 2: the large V2 world (WorldGenVersions.V2Continents).</summary>
    public class WorldGenV2Tests
    {
        private static readonly int[] Seeds = { 1, 7, 42, 555, 2026, 99999, 123456, 31337 };

        private static WorldGenerator V2(int seed) => new WorldGenerator(seed, WorldGenVersions.V2Continents);

        /// <summary>Land/ocean grid over the whole world, one sample per 256 m cell.</summary>
        private static bool[,] LandGrid(WorldGenerator g, int n, out int landCells)
        {
            float half = g.Settings.RegionHalfSize, cell = 2f * half / n;
            var land = new bool[n, n];
            landCells = 0;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                land[i, j] = g.GetHeight(-half + (i + 0.5f) * cell, -half + (j + 0.5f) * cell) > g.SeaLevel;
                if (land[i, j]) landCells++;
            }
            return land;
        }

        private static List<int> LandmassSizes(bool[,] land)
        {
            int n = land.GetLength(0);
            var seen = new bool[n, n];
            var sizes = new List<int>();
            var stack = new Stack<Vector2Int>();
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (!land[i, j] || seen[i, j]) continue;
                int size = 0;
                seen[i, j] = true;
                stack.Push(new Vector2Int(i, j));
                while (stack.Count > 0)
                {
                    var p = stack.Pop();
                    size++;
                    foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                    {
                        var q = p + d;
                        if (q.x < 0 || q.y < 0 || q.x >= n || q.y >= n || !land[q.x, q.y] || seen[q.x, q.y]) continue;
                        seen[q.x, q.y] = true;
                        stack.Push(q);
                    }
                }
                sizes.Add(size);
            }
            sizes.Sort((a, b) => b.CompareTo(a));
            return sizes;
        }

        [Test]
        public void NewWorlds_UseTheInfiniteGenerator()
        {
            Assert.AreEqual(WorldGenVersions.V4Infinite, WorldGenVersions.Current);
            Assert.AreEqual(WorldGenVersions.V4Infinite, new SaveData().worldGenVersion);
            Assert.AreEqual(0, WorldSettings.ForVersion(WorldGenVersions.V4Infinite).regionSizeChunks, "no border");
        }

        [Test]
        public void V2Settings_AreUnchanged()
        {
            var s = WorldSettings.ForVersion(WorldGenVersions.V2Continents);
            Assert.AreEqual(256, s.regionSizeChunks, "16 km world");
            Assert.Greater(s.RegionHalfSize * 2f, 16000f);
        }

        [Test]
        public void IsDeterministic()
        {
            var a = V2(4242);
            var b = V2(4242);
            for (int i = 0; i < 50; i++)
            {
                float x = i * 311.7f - 7000f, z = i * -173.3f + 4000f;
                Assert.AreEqual(a.GetHeight(x, z), b.GetHeight(x, z));
                Assert.AreEqual(a.GetBiome(x, z), b.GetBiome(x, z));
            }
            Assert.AreEqual(a.FindSpawnPoint(), b.FindSpawnPoint());
        }

        [Test]
        public void World_HasSeveralContinents_SeparatedByOcean([ValueSource(nameof(Seeds))] int seed)
        {
            var land = LandGrid(V2(seed), 64, out int landCells);
            float landShare = landCells / (64f * 64f);
            Assert.That(landShare, Is.InRange(0.25f, 0.6f), "land share");
            // A landmass of 40 cells of 256 m is about 2.6 km².
            int continents = LandmassSizes(land).Count(sz => sz >= 40);
            Assert.GreaterOrEqual(continents, 2, $"seed {seed}: separate continents");
        }

        [Test]
        public void WorldRim_IsDeepOcean([ValueSource(nameof(Seeds))] int seed)
        {
            var g = V2(seed);
            float half = g.Settings.RegionHalfSize;
            for (float t = -half; t <= half; t += 512f)
            {
                Assert.Less(g.GetHeight(t, half - 1f), -30f);
                Assert.Less(g.GetHeight(t, -half + 1f), -30f);
                Assert.Less(g.GetHeight(half - 1f, t), -30f);
                Assert.Less(g.GetHeight(-half + 1f, t), -30f);
            }
        }

        [Test]
        public void Spawn_IsOnFlatDryLand_InsideAContinent([ValueSource(nameof(Seeds))] int seed)
        {
            var g = V2(seed);
            var p = g.FindSpawnPoint();
            Assert.Greater(p.y, g.SeaLevel + 2.5f);
            Assert.Greater(g.GetNormal(p.x, p.z).y, 0.9f);
            var b = g.GetBiome(p.x, p.z);
            Assert.That(b == Biome.Grassland || b == Biome.Forest, "spawn biome " + b);
            Assert.GreaterOrEqual(g.Continentalness(p.x, p.z), 0.3f);
            int land = 0, total = 0;
            for (float dx = -1000f; dx <= 1000f; dx += 100f)
            for (float dz = -1000f; dz <= 1000f; dz += 100f)
            {
                if (dx * dx + dz * dz > 1e6f) continue;
                total++;
                if (g.GetHeight(p.x + dx, p.z + dz) > g.SeaLevel) land++;
            }
            Assert.GreaterOrEqual(land / (float)total, 0.5f, "mostly land within 1 km of spawn");
        }

        [Test]
        public void World_ContainsEveryLandBiome()
        {
            // Union over a few seeds; each seed alone has most of them.
            var found = new HashSet<Biome>();
            foreach (int seed in new[] { 1, 42, 99999 })
            {
                var g = V2(seed);
                float half = g.Settings.RegionHalfSize;
                var perSeed = new HashSet<Biome>();
                for (float x = -half; x < half; x += 160f)
                for (float z = -half; z < half; z += 160f)
                    perSeed.Add(g.GetBiome(x, z));
                Assert.GreaterOrEqual(perSeed.Count, 9, $"seed {seed}: " + string.Join(",", perSeed));
                found.UnionWith(perSeed);
            }
            foreach (Biome b in System.Enum.GetValues(typeof(Biome)))
                Assert.IsTrue(found.Contains(b), "missing biome " + b);
        }

        [Test]
        public void World_HasMountainsDeepOceanAndVolcanoes()
        {
            var g = V2(42);
            float half = g.Settings.RegionHalfSize, maxH = float.MinValue, minH = float.MaxValue, volcano = 0f;
            for (float x = -half; x < half; x += 128f)
            for (float z = -half; z < half; z += 128f)
            {
                float h = g.GetHeight(x, z);
                maxH = Mathf.Max(maxH, h);
                minH = Mathf.Min(minH, h);
                volcano = Mathf.Max(volcano, g.VolcanoFactor(x, z));
            }
            Assert.Greater(maxH, 140f, "mountain peaks");
            Assert.Less(minH, -50f, "deep ocean");
            Assert.AreEqual(1f, volcano, 1e-3f, "at least one volcano");
        }

        [Test]
        public void Terrain_HasNoCliffsOutsideMountains([ValueSource(nameof(Seeds))] int seed)
        {
            var g = V2(seed);
            float half = g.Settings.RegionHalfSize;
            var rnd = new System.Random(seed);
            for (int k = 0; k < 4000; k++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * half * 0.8f, z = (float)(rnd.NextDouble() * 2 - 1) * half * 0.8f;
                if (g.MountainFactor(x, z) > 0.05f) continue; // mountains may have crags
                float slope = Mathf.Abs(g.GetHeight(x, z) - g.GetHeight(x + 2f, z)) / 2f;
                Assert.Less(slope, 2.75f, $"cliff at ({x:F0}, {z:F0})");
            }
        }

        [Test]
        public void Rivers_AreCarvedBelowSeaLevel_OnLand()
        {
            var g = V2(2026);
            float half = g.Settings.RegionHalfSize;
            int river = 0;
            for (float x = -half; x < half; x += 64f)
            for (float z = -half; z < half; z += 64f)
            {
                float h = g.GetHeight(x, z);
                if (g.GetBiome(x, z, h) != Biome.River) continue;
                river++;
                Assert.Less(h, g.SeaLevel, "river beds hold water");
                Assert.Greater(g.Continentalness(x, z), 0f, "rivers are on land, not in the open sea");
            }
            Assert.Greater(river, 100);
        }

        [Test]
        public void Climate_NorthIsColderThanSouth()
        {
            var g = V2(42);
            float half = g.Settings.RegionHalfSize;
            float north = 0f, south = 0f;
            for (float x = -half; x < half; x += 500f)
            {
                north += g.Temperature01(x, half * 0.7f, 10f);
                south += g.Temperature01(x, -half * 0.7f, 10f);
            }
            Assert.Greater(south, north);
            Assert.Greater(g.Temperature01(0f, 0f, 5f), g.Temperature01(0f, 0f, 150f), "colder at altitude");
        }

        [Test]
        public void FarTile_MatchesTheHeightFunction()
        {
            var g = V2(7);
            var coord = new Vector2Int(3, -2);
            int size = g.Settings.chunkSize * FarTerrain.ChunksPerTile;
            var d = FarTileData.Generate(g, coord, size, FarTerrain.TileResolution);
            int vw = FarTerrain.TileResolution + 1;
            Assert.AreEqual(vw * vw, d.vertices.Length);
            float step = size / (float)FarTerrain.TileResolution;
            for (int i = 0; i < d.vertices.Length; i += 37)
            {
                var v = d.vertices[i];
                Assert.AreEqual(g.GetHeight(coord.x * size + v.x, coord.y * size + v.z), v.y, 1e-4f);
            }
            Assert.AreEqual(step, d.vertices[1].x - d.vertices[0].x, 1e-4f);
        }

        [Test]
        public void FarTile_CutsAnExactHoleForEachBuiltNearChunk()
        {
            var g = V2(7);
            var coord = new Vector2Int(0, 0);
            int size = g.Settings.chunkSize * FarTerrain.ChunksPerTile;
            var d = FarTileData.Generate(g, coord, size, FarTerrain.TileResolution);
            var scratch = new List<int>();
            int full = d.BuildTriangles(FarTerrain.ChunksPerTile, null, scratch).Length;
            Assert.AreEqual(FarTerrain.TileResolution * FarTerrain.TileResolution * 6, full);

            var built = new HashSet<Vector2Int> { new Vector2Int(1, 2), new Vector2Int(3, 3), new Vector2Int(9, 9) /* other tile */ };
            int holed = d.BuildTriangles(FarTerrain.ChunksPerTile, built.Contains, scratch).Length;
            int quadsPerChunk = FarTerrain.TileResolution / FarTerrain.ChunksPerTile;
            Assert.AreEqual(full - 2 * quadsPerChunk * quadsPerChunk * 6, holed);

            Assert.AreEqual(new Vector2Int(-1, -1), FarTerrain.TileCoord(new Vector2Int(-1, -4)));
            Assert.AreEqual(new Vector2Int(0, 1), FarTerrain.TileCoord(new Vector2Int(3, 4)));
        }

        [Test]
        public void ChunkGeneration_IsFastEnoughForStreaming()
        {
            var g = V2(1);
            var p = g.FindSpawnPoint();
            var c = WorldGenerator.ChunkCoord(p, g.Settings.chunkSize);
            ChunkData.Generate(g, c, null); // warm-up
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 8; i++) ChunkData.Generate(g, c + new Vector2Int(i, 0), null);
            float msPerChunk = sw.ElapsedMilliseconds / 8f;
            // Chunks are generated on worker threads; this keeps a full ring loading in well under a second.
            Assert.Less(msPerChunk, 60f, $"{msPerChunk:F1} ms per chunk");
        }
    }
}
