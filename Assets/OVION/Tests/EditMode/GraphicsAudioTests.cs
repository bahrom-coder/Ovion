using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Ovion.Tests
{
    /// <summary>Distant tree impostors, quality settings for the new effects, and the procedural music.</summary>
    public class GraphicsAudioTests
    {
        private static int[] TreeTable(IReadOnlyList<ResourceNodeDefinition> defs)
        {
            var table = new int[defs.Count];
            for (int d = 0; d < defs.Count; d++)
            {
                var v = defs[d].visual;
                table[d] = v == NodeVisual.OakTree ? 0 : v == NodeVisual.PineTree ? 4 : v == NodeVisual.MagicTree ? 8 : -1;
            }
            return table;
        }

        [Test]
        public void FarTrees_StandExactlyWhereTheNearTreesAre()
        {
            var db = TestContent.Activate();
            var defs = db.resourceNodes;
            var gen = new WorldGenerator(4242, WorldGenVersions.V2Continents);
            var table = TreeTable(defs);
            int checkedTrees = 0;
            // A few tiles around the spawn, which is always on forested or grassy land.
            Vector3 spawn = gen.FindSpawnPoint();
            int tileSize = gen.Settings.chunkSize * FarTerrain.ChunksPerTile;
            var baseTile = new Vector2Int(Mathf.FloorToInt(spawn.x / tileSize), Mathf.FloorToInt(spawn.z / tileSize));
            for (int ty = -1; ty <= 1; ty++)
            for (int tx = -1; tx <= 1; tx++)
            {
                var tile = baseTile + new Vector2Int(tx, ty);
                var far = FarTileData.GenerateTrees(gen, tile, FarTerrain.ChunksPerTile, defs, table);
                var nearTrees = new List<Vector3>();
                for (int cz = 0; cz < FarTerrain.ChunksPerTile; cz++)
                for (int cx = 0; cx < FarTerrain.ChunksPerTile; cx++)
                {
                    var data = ChunkData.Generate(gen, tile * FarTerrain.ChunksPerTile + new Vector2Int(cx, cz), defs);
                    foreach (var n in data.nodes)
                        if (table[n.defIndex] >= 0) nearTrees.Add(n.position);
                }
                Assert.AreEqual(nearTrees.Count, far.Count, $"tree count in tile {tile}");
                for (int i = 0; i < far.Count; i++)
                {
                    var p = new Vector3(far[i].matrix.m03, far[i].matrix.m13, far[i].matrix.m23);
                    Assert.Less((p - nearTrees[i]).sqrMagnitude, 1e-6f, $"tree {i} in tile {tile}");
                }
                checkedTrees += far.Count;
            }
            Assert.Greater(checkedTrees, 50, "the spawn area should have trees");
        }

        [Test]
        public void FarTreeMatrix_IsYawPlusUniformScale()
        {
            var db = TestContent.Activate();
            var gen = new WorldGenerator(7, WorldGenVersions.V2Continents);
            Vector3 spawn = gen.FindSpawnPoint();
            int tileSize = gen.Settings.chunkSize * FarTerrain.ChunksPerTile;
            var tile = new Vector2Int(Mathf.FloorToInt(spawn.x / tileSize), Mathf.FloorToInt(spawn.z / tileSize));
            var far = FarTileData.GenerateTrees(gen, tile, FarTerrain.ChunksPerTile, db.resourceNodes, TreeTable(db.resourceNodes));
            Assert.Greater(far.Count, 0);
            foreach (var t in far)
            {
                var m = t.matrix;
                float s = m.m11;
                Assert.Greater(s, 0.5f);
                Assert.AreEqual(s * s, m.m00 * m.m00 + m.m20 * m.m20, 1e-3f, "columns keep the uniform scale");
                Assert.AreEqual(0f, m.m01, 1e-6f);
                Assert.AreEqual(1f, m.m33, 1e-6f);
                Assert.That(t.chunk, Is.InRange(0, FarTerrain.ChunksPerTile * FarTerrain.ChunksPerTile - 1));
            }
        }

        [Test]
        public void NewEffects_AreOffOnLowAndGrowWithQuality()
        {
            Assert.AreEqual(0f, GraphicsQuality.FarTreeDistance(0));
            Assert.AreEqual(0f, GraphicsQuality.CloudShadowStrength(0));
            Assert.AreEqual(0f, GraphicsQuality.LightShaftStrength(0));
            for (int q = 1; q < GraphicsQuality.Count; q++)
            {
                Assert.GreaterOrEqual(GraphicsQuality.FarTreeDistance(q), GraphicsQuality.FarTreeDistance(q - 1));
                Assert.LessOrEqual(GraphicsQuality.FarTreeDistance(q), GraphicsQuality.Get(q).farTerrain, "trees never beyond the far terrain");
                Assert.Greater(GraphicsQuality.LightShaftStrength(q), 0f);
                Assert.Greater(GraphicsQuality.CloudShadowStrength(q), 0f);
            }
        }

        [TestCase(ProceduralMusic.Track.Day)]
        [TestCase(ProceduralMusic.Track.Night)]
        public void Music_IsAWholeLoopWithinRangeAndNotSilent(ProceduralMusic.Track track)
        {
            var data = ProceduralMusic.Render(track);
            float seconds = data.Length / (float)ProceduralMusic.SampleRate;
            Assert.That(seconds, Is.InRange(20f, 90f));
            float peak = 0f, energy = 0f;
            foreach (float v in data)
            {
                Assert.IsFalse(float.IsNaN(v));
                peak = Mathf.Max(peak, Mathf.Abs(v));
                energy += v * v;
            }
            Assert.AreEqual(0.8f, peak, 0.01f, "normalised");
            Assert.Greater(Mathf.Sqrt(energy / data.Length), 0.03f, "audible");
            // Seamless loop: the jump from the last sample to the first is no bigger than a normal step.
            float maxStep = 0f;
            for (int i = 1; i < data.Length; i++) maxStep = Mathf.Max(maxStep, Mathf.Abs(data[i] - data[i - 1]));
            Assert.LessOrEqual(Mathf.Abs(data[0] - data[data.Length - 1]), maxStep + 1e-4f);
        }

        [Test]
        public void Music_IsDeterministic()
        {
            var a = ProceduralMusic.Render(ProceduralMusic.Track.Day);
            var b = ProceduralMusic.Render(ProceduralMusic.Track.Day);
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i += 997) Assert.AreEqual(a[i], b[i]);
        }
    }
}
