using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Seeded floating islands hovering above the region. Each island is a smooth noisy mesh with a
    /// grassy top, rocky stalactite underside, a mystic tree and aether crystals (real resource nodes).
    /// One island is always placed low enough to reach with Teleport from a hilltop.
    /// </summary>
    public sealed class FloatingIslands : MonoBehaviour
    {
        private static FloatingIslands _instance;
        private readonly List<ResourceNode> _nodes = new List<ResourceNode>();
        private readonly List<Transform> _islands = new List<Transform>();
        private readonly List<float> _phases = new List<float>();
        private readonly List<Vector3> _basePositions = new List<Vector3>();

        public IReadOnlyList<Transform> Islands => _islands;

        public static FloatingIslands Create(WorldGenerator gen, ContentDatabase db)
        {
            var go = new GameObject("FloatingIslands");
            var fi = go.AddComponent<FloatingIslands>();
            _instance = fi;
            fi.Build(gen, db);
            return fi;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Build(WorldGenerator gen, ContentDatabase db)
        {
            int count = Mathf.Max(0, gen.Settings.floatingIslandCount);
            // V1: scattered around the origin of the small region (unchanged). V2: scattered around the
            // spawn point, which the V2 generator places deep inside a continent.
            bool v2 = gen.Version >= WorldGenVersions.V2Continents;
            Vector3 center = v2 ? gen.FindSpawnPoint() : Vector3.zero;
            float half = v2 ? gen.Settings.floatingIslandSpread : Mathf.Min(gen.Settings.RegionHalfSize, 400f) * 0.7f;
            var crystalDef = db != null ? db.GetResourceNode("crystal_cluster") : null;
            var treeDef = db != null ? db.GetResourceNode("mystic_tree") : null;
            var ws = Services.Get<WorldState>();
            for (int i = 0; i < count; i++)
            {
                float x = center.x + (HashUtil.Hash01(i, 1, gen.Seed + 900) * 2f - 1f) * half;
                float z = center.z + (HashUtil.Hash01(i, 2, gen.Seed + 900) * 2f - 1f) * half;
                float ground = Mathf.Max(gen.GetHeight(x, z), gen.SeaLevel);
                float altitude = i == 0 ? 16f : 28f + HashUtil.Hash01(i, 3, gen.Seed + 900) * 30f;
                float radius = 7f + HashUtil.Hash01(i, 4, gen.Seed + 900) * 7f;
                var island = new GameObject("FloatingIsland_" + i);
                island.layer = Layers.Terrain;
                island.transform.SetParent(transform, false);
                island.transform.position = new Vector3(x, ground + altitude, z);
                var mesh = BuildIslandMesh(radius, gen.Seed + i * 13);
                island.AddComponent<MeshFilter>().sharedMesh = mesh;
                island.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.PropsStatic;
                island.AddComponent<MeshCollider>().sharedMesh = mesh;
                _islands.Add(island.transform);
                _phases.Add(i * 1.7f);
                _basePositions.Add(island.transform.position);

                // Nodes live in a reserved key space (chunk coords 30000+i) so depletion persists.
                AddNode(island.transform, treeDef, i, 0, new Vector3(0f, 0.9f, 0f), 1.1f, ws);
                AddNode(island.transform, crystalDef, i, 1, new Vector3(radius * 0.45f, 0.8f, 0f), 1f, ws);
                AddNode(island.transform, crystalDef, i, 2, new Vector3(-radius * 0.35f, 0.8f, radius * 0.3f), 0.8f, ws);

                // Magical motes around the island.
                VfxSystem.CreateAmbientMotes(island.transform, radius, new Color(0.6f, 0.85f, 1f, 0.8f));
            }
        }

        private void AddNode(Transform parent, ResourceNodeDefinition def, int island, int index, Vector3 local, float scale, WorldState ws)
        {
            if (def == null) return;
            var go = new GameObject(def.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var node = go.AddComponent<ResourceNode>();
            long key = HashUtil.ChunkNodeKey(30000 + island, 30000, index);
            node.Setup(def, key, PropMeshFactory.MeshFor(def, index), def.customMaterial != null || PropMeshFactory.IsGlowing(def.visual) ? PropMeshFactory.MaterialFor(def) : MaterialLibrary.PropsWind, scale, index * 70f);
            if (ws != null && ws.IsDepleted(key)) node.Deplete(false);
            _nodes.Add(node);
        }

        public static void RespawnNode(long key)
        {
            if (_instance == null) return;
            foreach (var n in _instance._nodes)
                if (n != null && n.Key == key) n.Respawn();
        }

        internal static Mesh BuildIslandMesh(float radius, int seed, float domeHeight = 1f)
        {
            var b = new MeshBuilder();
            int rings = 6, segments = 28;
            Color grass = new Color(0.5f, 0.8f, 0.45f), edge = new Color(0.42f, 0.68f, 0.4f);
            Color rock = new Color(0.55f, 0.5f, 0.55f), deep = new Color(0.35f, 0.32f, 0.42f);
            var noise = new PerlinNoise(seed);
            // Top surface: gently domed disc.
            int center = b.AddVertex(new Vector3(0, domeHeight, 0), grass);
            var topRing = new int[rings + 1, segments];
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2f;
                float edgeN = 1f + noise.Sample(Mathf.Cos(a) * 1.7f, Mathf.Sin(a) * 1.7f) * 0.18f;
                float rr = r / (float)rings * radius * edgeN;
                float y = (1f - (r / (float)rings) * (r / (float)rings)) * domeHeight;
                topRing[r, s] = b.AddVertex(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Color.Lerp(grass, edge, r / (float)rings));
            }
            for (int s = 0; s < segments; s++)
            {
                int s1 = (s + 1) % segments;
                b.AddTriangle(center, topRing[1, s1], topRing[1, s]);
                for (int r = 1; r < rings; r++)
                {
                    b.AddTriangle(topRing[r, s], topRing[r, s1], topRing[r + 1, s1]);
                    b.AddTriangle(topRing[r, s], topRing[r + 1, s1], topRing[r + 1, s]);
                }
            }
            // Underside: inverted noisy cone down to a point (separate vertices for a crisp rim).
            int layers = 5;
            var under = new int[layers + 1, segments];
            for (int l = 0; l <= layers; l++)
            for (int s = 0; s < segments; s++)
            {
                float t = l / (float)layers;
                float a = s / (float)segments * Mathf.PI * 2f;
                float edgeN = 1f + noise.Sample(Mathf.Cos(a) * 1.7f, Mathf.Sin(a) * 1.7f) * 0.18f;
                float rr = radius * edgeN * (1f - t * t * 0.92f) * (1f + noise.Sample(a * 2f, t * 3f) * 0.12f);
                float y = -t * radius * 1.3f;
                under[l, s] = b.AddVertex(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Color.Lerp(rock, deep, t));
            }
            int tip = b.AddVertex(new Vector3(0, -radius * 1.5f, 0), deep);
            for (int s = 0; s < segments; s++)
            {
                int s1 = (s + 1) % segments;
                for (int l = 0; l < layers; l++)
                {
                    b.AddTriangle(under[l, s], under[l, s1], under[l + 1, s1]);
                    b.AddTriangle(under[l, s], under[l + 1, s1], under[l + 1, s]);
                }
                b.AddTriangle(under[layers, s], under[layers, s1], tip);
            }
            return b.ToMesh("FloatingIsland");
        }

        private void Update()
        {
            // Gentle bobbing; colliders follow (islands are kinematic static geometry, small offset).
            float t = Time.time;
            for (int i = 0; i < _islands.Count; i++)
            {
                if (_islands[i] == null) continue;
                _islands[i].position = _basePositions[i] + Vector3.up * Mathf.Sin(t * 0.25f + _phases[i]) * 0.35f;
            }
        }
    }
}
