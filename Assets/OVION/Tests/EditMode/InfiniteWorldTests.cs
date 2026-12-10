using NUnit.Framework;
using UnityEngine;

namespace Ovion.Tests
{
    /// <summary>Endless worlds: V4 (new games) and V3 (expanded V1 saves).</summary>
    public sealed class InfiniteWorldTests
    {
        [Test]
        public void V4_MatchesV2_AwayFromTheOldBorder()
        {
            var v2 = new WorldGenerator(4242, WorldGenVersions.V2Continents);
            var v4 = new WorldGenerator(4242, WorldGenVersions.V4Infinite);
            for (float x = -5000f; x <= 5000f; x += 1250f)
            for (float z = -5000f; z <= 5000f; z += 1250f)
            {
                Assert.AreEqual(v2.GetHeight(x, z), v4.GetHeight(x, z), 1e-4f, $"({x}, {z})");
                float h = v2.GetHeight(x, z);
                Assert.AreEqual(v2.GetBiome(x, z, h), v4.GetBiome(x, z, h), $"({x}, {z})");
            }
        }

        [Test]
        public void V4_HasLandFarBeyondTheOldBorder()
        {
            var g = new WorldGenerator(4242, WorldGenVersions.V4Infinite);
            Assert.IsTrue(g.InsideRegion(1e6f, -1e6f));
            int land = 0, samples = 0;
            for (float x = 30000f; x < 70000f; x += 997f)
            for (float z = -70000f; z < -30000f; z += 997f)
            {
                samples++;
                if (g.GetHeight(x, z) > g.SeaLevel + 1f) land++;
            }
            Assert.Greater(land, samples / 10, "far away there is still land, not endless ocean");
        }

        [Test]
        public void V4_ClimateBandsRepeat()
        {
            var g = new WorldGenerator(7, WorldGenVersions.V4Infinite);
            float half = g.Settings.latitudeHalfSize;
            Assert.Greater(half, 0f);
            // One full period (4 × half) later the latitude term is the same, so the mean temperature is too.
            float a = 0f, b = 0f;
            for (float x = -3000f; x <= 3000f; x += 500f)
            {
                a += g.Temperature01(x, half * 0.5f, 10f);
                b += g.Temperature01(x, half * 0.5f + 4f * half, 10f);
            }
            Assert.AreEqual(a, b, 1.5f);
        }

        [Test]
        public void V3_KeepsTheV1RegionCentre()
        {
            foreach (int seed in new[] { 12116752, 42, 2026 })
            {
                var v1 = new WorldGenerator(seed, WorldGenVersions.V1Region);
                var v3 = new WorldGenerator(seed, WorldGenVersions.V3ExpandedRegion);
                for (float x = -200f; x <= 200f; x += 25f)
                for (float z = -200f; z <= 200f; z += 25f)
                {
                    if (v1.EdgeFactor(x, z) >= 0.9f) continue;
                    float h = v1.GetHeight(x, z);
                    Assert.AreEqual(h, v3.GetHeight(x, z), 1e-5f, $"seed {seed} ({x}, {z})");
                    Assert.AreEqual(v1.GetBiome(x, z, h), v3.GetBiome(x, z, h));
                    Assert.AreEqual(v1.GetGroundColor(x, z, h, Vector3.up), v3.GetGroundColor(x, z, h, Vector3.up));
                }
                Assert.AreEqual(v1.FindSpawnPoint(), v3.FindSpawnPoint(), $"seed {seed}");
            }
        }

        [Test]
        public void V3_ContinuesIntoLandBeyondTheOldCoast()
        {
            var g = new WorldGenerator(12116752, WorldGenVersions.V3ExpandedRegion);
            Assert.IsTrue(g.InsideRegion(5000f, 5000f));
            int land = 0, samples = 0;
            for (float a = 0f; a < Mathf.PI * 2f; a += 0.2f)
            {
                samples++;
                float x = Mathf.Cos(a) * 900f, z = Mathf.Sin(a) * 900f;
                if (g.GetHeight(x, z) > g.SeaLevel + 0.5f) land++;
            }
            Assert.Greater(land, samples / 3, "the island sits inside a continent, not in open ocean");
        }

        [Test]
        public void V3_IsContinuous()
        {
            var g = new WorldGenerator(42, WorldGenVersions.V3ExpandedRegion);
            for (float x = 150f; x < 700f; x += 1f)
                Assert.Less(Mathf.Abs(g.GetHeight(x + 1f, 13f) - g.GetHeight(x, 13f)), 6f, $"cliff at x = {x}");
        }
    }
}
