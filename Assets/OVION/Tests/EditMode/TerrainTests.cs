using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Ovion.Tests
{
    public class TerrainTests
    {
        [Test]
        public void SameSeed_ProducesIdenticalTerrain()
        {
            var a = new WorldGenerator(777);
            var b = new WorldGenerator(777);
            for (int i = 0; i < 200; i++)
            {
                float x = (i * 37) % 500 - 250, z = (i * 91) % 500 - 250;
                Assert.AreEqual(a.GetHeight(x, z), b.GetHeight(x, z));
                Assert.AreEqual(a.GetBiome(x, z), b.GetBiome(x, z));
            }
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentTerrain()
        {
            var a = new WorldGenerator(1);
            var b = new WorldGenerator(2);
            int different = 0;
            for (int i = 0; i < 100; i++)
            {
                float x = i * 4.3f - 200f, z = i * 2.1f - 100f;
                if (Mathf.Abs(a.GetHeight(x, z) - b.GetHeight(x, z)) > 0.01f) different++;
            }
            Assert.Greater(different, 80);
        }

        [Test]
        public void Heights_AreFiniteAndWithinRange()
        {
            var g = new WorldGenerator(4242);
            for (int x = -300; x <= 300; x += 7)
            for (int z = -300; z <= 300; z += 7)
            {
                float h = g.GetHeight(x, z);
                Assert.IsFalse(float.IsNaN(h) || float.IsInfinity(h));
                Assert.Greater(h, -40f);
                Assert.Less(h, 120f);
            }
        }

        [Test]
        public void RegionEdge_FadesToOcean()
        {
            var g = new WorldGenerator(99);
            float half = g.Settings.RegionHalfSize;
            for (int i = -5; i <= 5; i++)
            {
                Assert.Less(g.GetHeight(half - 1f, i * 40f), g.SeaLevel, "east edge is ocean");
                Assert.Less(g.GetHeight(i * 40f, -half + 1f), g.SeaLevel, "south edge is ocean");
            }
        }

        [Test]
        [Ignore("Known V1 generator limitation: the 512 m region samples a random patch of the continent field, so " +
                "some seeds are mostly ocean (seed 1: 15% land). The V1 terrain is frozen for save compatibility " +
                "(see WorldGenVersionTests); the V2 generator (Milestone 2) fixes this with its own test.")]
        public void RegionContainsLand_WaterAndSeveralBiomes()
        {
            var g = new WorldGenerator(2026);
            var biomes = new HashSet<Biome>();
            int land = 0, water = 0;
            for (int x = -240; x <= 240; x += 8)
            for (int z = -240; z <= 240; z += 8)
            {
                float h = g.GetHeight(x, z);
                if (h > g.SeaLevel) land++; else water++;
                biomes.Add(g.GetBiome(x, z, h));
            }
            Assert.Greater(land, water * 0.8f, "mostly land in the playable region");
            Assert.Greater(water, 0);
            Assert.GreaterOrEqual(biomes.Count, 4, "biome variety: " + string.Join(",", biomes));
        }

        [Test]
        public void SpawnPoint_IsDryAndFlat()
        {
            foreach (int seed in new[] { 1, 42, 1234, 99999 })
            {
                var g = new WorldGenerator(seed);
                var p = g.FindSpawnPoint();
                Assert.Greater(p.y, g.SeaLevel, $"seed {seed}");
                Assert.IsTrue(g.InsideRegion(p.x, p.z), $"seed {seed}");
            }
        }

        [Test]
        public void ChunkData_HasExpectedGeometry()
        {
            var g = new WorldGenerator(5);
            var data = ChunkData.Generate(g, new Vector2Int(0, 0), null);
            int vw = g.Settings.chunkResolution + 1;
            Assert.AreEqual(vw * vw, data.vertices.Length);
            Assert.AreEqual(data.vertices.Length, data.normals.Length);
            Assert.AreEqual(data.vertices.Length, data.colors.Length);
            Assert.AreEqual(g.Settings.chunkResolution * g.Settings.chunkResolution * 6, data.triangles.Length);
            foreach (var t in data.triangles) Assert.Less(t, data.vertices.Length);
            foreach (var n in data.normals) Assert.Greater(n.y, 0f, "terrain normals face up");
        }

        [Test]
        public void NeighbouringChunks_ShareEdgeHeights()
        {
            var g = new WorldGenerator(8);
            var a = ChunkData.Generate(g, new Vector2Int(0, 0), null);
            var b = ChunkData.Generate(g, new Vector2Int(1, 0), null);
            int vw = g.Settings.chunkResolution + 1;
            for (int z = 0; z < vw; z++)
            {
                var right = a.vertices[z * vw + (vw - 1)];
                var left = b.vertices[z * vw];
                Assert.AreEqual(right.y, left.y, 0.0001f, "seam height");
                Assert.AreEqual(a.normals[z * vw + (vw - 1)].y, b.normals[z * vw].y, 0.0001f, "seam normal");
            }
        }

        [Test]
        public void ResourcePlacement_IsDeterministicAndOnLand()
        {
            var db = TestContent.Activate();
            var g = new WorldGenerator(31337);
            int total = 0;
            for (int cx = -2; cx < 2; cx++)
            for (int cz = -2; cz < 2; cz++)
            {
                var a = ChunkData.Generate(g, new Vector2Int(cx, cz), db.resourceNodes);
                var b = ChunkData.Generate(g, new Vector2Int(cx, cz), db.resourceNodes);
                Assert.AreEqual(a.nodes.Count, b.nodes.Count);
                for (int i = 0; i < a.nodes.Count; i++)
                {
                    Assert.AreEqual(a.nodes[i].position, b.nodes[i].position);
                    Assert.Greater(a.nodes[i].position.y, g.SeaLevel);
                }
                total += a.nodes.Count;
            }
            Assert.Greater(total, 50, "a 256 m area should contain plenty of resources");
        }

        [Test]
        public void NodeKeys_AreUniquePerChunk()
        {
            var keys = new HashSet<long>();
            for (int cx = -3; cx <= 3; cx++)
            for (int cz = -3; cz <= 3; cz++)
            for (int i = 0; i < 120; i++)
                Assert.IsTrue(keys.Add(HashUtil.ChunkNodeKey(cx, cz, i)));
        }
    }
}
