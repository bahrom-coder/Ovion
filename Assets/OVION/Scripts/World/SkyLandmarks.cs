using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Distant scenery from the concept board: large floating islands high in the sky with trees and
    /// waterfalls, and the Ancient Tower, a glowing crystal spire rising from a castle on the largest island.
    /// Purely visual (no colliders, no resources): it is placed hundreds of metres from the spawn point and
    /// hundreds of metres up, so it reads as a landmark on the horizon. Deterministic per world seed.
    /// </summary>
    public sealed class SkyLandmarks : MonoBehaviour
    {
        public const int IslandCount = 6;
        private readonly List<Transform> _islands = new List<Transform>();
        private readonly List<Vector3> _base = new List<Vector3>();
        private Transform _shards;

        /// <summary>World position of the Ancient Tower's top, or null before creation.</summary>
        public static Vector3? TowerTop { get; private set; }

        public static SkyLandmarks Create(WorldGenerator gen)
        {
            var go = new GameObject("SkyLandmarks");
            var s = go.AddComponent<SkyLandmarks>();
            s.Build(gen);
            return s;
        }

        private void OnDestroy() => TowerTop = null;

        /// <summary>Camera yaw (degrees) from the spawn point towards the tower.</summary>
        public static float TowerYaw { get; private set; }

        private float H(int i, int k) => HashUtil.Hash01(i, k, _seed + 4242);
        private int _seed;

        private void Build(WorldGenerator gen)
        {
            _seed = gen.Seed;
            bool v2 = gen.Version >= WorldGenVersions.V2Continents;
            Vector3 centre = v2 ? gen.FindSpawnPoint() : Vector3.zero;
            float baseAngle = H(0, 1) * Mathf.PI * 2f;
            for (int i = 0; i < IslandCount; i++)
            {
                bool tower = i == 0;
                float angle = baseAngle + i * (Mathf.PI * 2f / IslandCount) + (H(i, 2) - 0.5f) * 0.6f;
                float dist = tower ? 430f : 330f + H(i, 3) * 330f;
                float radius = tower ? 85f : 30f + H(i, 4) * 45f;
                float x = centre.x + Mathf.Cos(angle) * dist, z = centre.z + Mathf.Sin(angle) * dist;
                float ground = Mathf.Max(gen.GetHeight(x, z), gen.SeaLevel);
                float altitude = tower ? 230f : 120f + H(i, 5) * 130f;
                var pos = new Vector3(x, Mathf.Max(ground, gen.SeaLevel + 20f) + altitude, z);

                var island = new GameObject(tower ? "TowerIsland" : "SkyIsland_" + i);
                island.transform.SetParent(transform, false);
                island.transform.position = pos;
                island.transform.rotation = Quaternion.Euler(0, H(i, 6) * 360f, 0);
                var mesh = FloatingIslands.BuildIslandMesh(radius, _seed + 777 + i * 31, radius * 0.08f);
                AddRenderer(island.transform, "Rock", mesh, MaterialLibrary.PropsStatic);
                AddRenderer(island.transform, "Trees", BuildTrees(i, radius, tower), MaterialLibrary.PropsStatic);
                AddWaterfalls(island.transform, i, radius, tower ? 3 : 1 + (int)(H(i, 7) * 2f));
                if (tower)
                {
                    TowerYaw = Mathf.Atan2(x - centre.x, z - centre.z) * Mathf.Rad2Deg;
                    BuildCastleAndTower(island.transform, radius);
                }
                VfxSystem.CreateAmbientMotes(island.transform, Mathf.Min(radius, 30f), new Color(0.6f, 0.8f, 1f, 0.8f));
                _islands.Add(island.transform);
                _base.Add(pos);
            }
        }

        private static void AddRenderer(Transform parent, string name, Mesh mesh, Material mat)
        {
            if (mesh == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Trees on the island top, merged into one mesh. The tower island keeps its centre clear.</summary>
        private Mesh BuildTrees(int island, float radius, bool tower)
        {
            var list = new List<CombineInstance>();
            int count = Mathf.RoundToInt(radius * (tower ? 0.35f : 0.6f));
            float dome = radius * 0.08f;
            for (int k = 0; k < count; k++)
            {
                float a = H(island * 100 + k, 10) * Mathf.PI * 2f;
                float t = Mathf.Sqrt(Mathf.Lerp(tower ? 0.55f : 0f, 1f, H(island * 100 + k, 11))) * 0.82f;
                float r = t * radius;
                float y = (1f - t * t) * dome - 0.3f;
                float pick = H(island * 100 + k, 12);
                var visual = pick < 0.55f ? NodeVisual.OakTree : NodeVisual.PineTree;
                int variant = (int)(H(island * 100 + k, 13) * PropMeshFactory.VariantsPerVisual);
                // Sakura-heavy, as on the concept's sky islands.
                if (visual == NodeVisual.OakTree && pick < 0.25f) variant = 3;
                float scale = 2.2f + H(island * 100 + k, 14) * 1.4f;
                list.Add(new CombineInstance
                {
                    mesh = PropMeshFactory.Get(visual, variant),
                    transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Quaternion.Euler(0, a * 57f, 0), Vector3.one * scale)
                });
            }
            if (list.Count == 0) return null;
            var m = new Mesh { name = "SkyIslandTrees", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.CombineMeshes(list.ToArray(), true, true);
            return m;
        }

        private void AddWaterfalls(Transform island, int i, float radius, int count)
        {
            var water = MaterialLibrary.Toon(new Color(0.72f, 0.88f, 1f), false, new Color(0.25f, 0.42f, 0.7f));
            var foam = MaterialLibrary.Toon(new Color(0.95f, 0.98f, 1f), false, new Color(0.45f, 0.55f, 0.7f));
            for (int k = 0; k < count; k++)
            {
                float a = H(i * 10 + k, 20) * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float fall = radius * (1.6f + H(i * 10 + k, 21) * 0.8f);
                float width = radius * 0.09f;
                var b = new MeshBuilder();
                // A ribbon falling from the rim, widening and thinning out as it drops.
                Vector3 top = dir * radius * 0.93f + Vector3.up * 0.2f;
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                int seg = 8;
                for (int s = 0; s < seg; s++)
                {
                    float t0 = s / (float)seg, t1 = (s + 1) / (float)seg;
                    Vector3 p0 = top + dir * (t0 * t0 * radius * 0.12f) - Vector3.up * fall * t0;
                    Vector3 p1 = top + dir * (t1 * t1 * radius * 0.12f) - Vector3.up * fall * t1;
                    float w0 = width * (1f + t0 * 0.8f), w1 = width * (1f + t1 * 0.8f);
                    b.AddQuad(p0 - side * w0, p1 - side * w1, p1 + side * w1, p0 + side * w0, Color.white);
                    b.AddQuad(p0 + side * w0, p1 + side * w1, p1 - side * w1, p0 - side * w0, Color.white);
                }
                var go = new GameObject("Waterfall");
                go.transform.SetParent(island, false);
                go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Waterfall");
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = water;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // Spray at the lip.
                var lip = new MeshBuilder();
                lip.AddSphere(top, new Vector3(width * 1.3f, width * 0.6f, width * 1.3f), Color.white, 1, 0.3f, i * 7 + k);
                AddRenderer(island, "WaterfallLip", lip.ToMesh("WaterfallLip"), foam);
            }
        }

        /// <summary>A white-stone castle with blue roofs around a tall glowing crystal spire.</summary>
        private void BuildCastleAndTower(Transform island, float radius)
        {
            var stone = new Color(0.86f, 0.87f, 0.94f);
            var stoneDark = new Color(0.62f, 0.64f, 0.75f);
            var roof = new Color(0.22f, 0.32f, 0.78f);
            var b = new MeshBuilder();
            float dome = radius * 0.08f;
            Vector3 c = Vector3.up * (dome - 0.5f);

            // Keep: stepped base under the spire.
            b.AddCylinder(c, 14f, 22f, 19f, 12, stoneDark, true);
            b.AddCylinder(c + Vector3.up * 14f, 10f, 15f, 13f, 12, stone, true);
            b.AddCylinder(c + Vector3.up * 24f, 6f, 10f, 9f, 12, stone, true);

            // Ring of towers with conical roofs, joined by curtain walls.
            int towers = 8;
            float ring = 34f;
            for (int i = 0; i < towers; i++)
            {
                float a = i / (float)towers * Mathf.PI * 2f;
                float h = 18f + H(i, 40) * 16f;
                float r = 3.2f + H(i, 41) * 1.6f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ring;
                b.AddCylinder(p, h, r, r * 0.92f, 10, stone, true);
                b.AddCylinder(p + Vector3.up * h, r * 0.35f, r * 1.25f, r * 1.25f, 10, stoneDark, true);
                b.AddCylinder(p + Vector3.up * (h + r * 0.35f), r * 3f, r * 1.3f, 0f, 10, roof, true);
                // Curtain wall to the next tower.
                float a2 = (i + 1) / (float)towers * Mathf.PI * 2f;
                Vector3 q = c + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * ring;
                Vector3 mid = (p + q) * 0.5f;
                float len = (q - p).magnitude;
                b.AddBox(mid + Vector3.up * 5f, new Vector3(len, 10f, 2.2f), stone, Quaternion.LookRotation(Vector3.Cross(q - p, Vector3.up)));
            }
            // Inner spires around the keep.
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) / 4f * Mathf.PI * 2f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 17f;
                float h = 34f + H(i, 50) * 12f;
                b.AddCylinder(p, h, 3f, 2.6f, 10, stone, true);
                b.AddCylinder(p + Vector3.up * h, 10f, 3.4f, 0f, 10, roof, true);
            }
            AddRenderer(island, "Castle", b.ToMesh("Castle"), MaterialLibrary.PropsStatic);

            // The spire: a tall glowing crystal with a brighter tip.
            var crystal = MaterialLibrary.Toon(new Color(0.6f, 0.82f, 1f), false, new Color(0.55f, 0.95f, 2.2f));
            var sb = new MeshBuilder();
            Vector3 baseP = c + Vector3.up * 30f;
            float spireH = 150f;
            sb.AddCrystal(baseP, spireH, 7f, Color.white, Quaternion.identity);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                var rot = Quaternion.AngleAxis(16f, new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)));
                sb.AddCrystal(baseP + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 6f, 45f + H(i, 60) * 25f, 3f, Color.white, rot);
            }
            AddRenderer(island, "Spire", sb.ToMesh("Spire"), crystal);
            TowerTop = island.position + baseP + Vector3.up * spireH;
            Debug.Log($"[OVION] Ancient Tower top at {TowerTop.Value}, camera yaw from spawn {TowerYaw:0}");

            // Floating crystal shards orbiting the upper spire.
            _shards = new GameObject("Shards").transform;
            _shards.SetParent(island, false);
            _shards.localPosition = baseP + Vector3.up * spireH * 0.7f;
            var shardMesh = new MeshBuilder();
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), (H(i, 70) - 0.5f) * 0.6f, Mathf.Sin(a)) * 24f;
                shardMesh.AddCrystal(p, 7f + H(i, 71) * 5f, 1.4f, Color.white, Quaternion.Euler(H(i, 72) * 40f - 20f, a * 57f, H(i, 73) * 40f - 20f));
            }
            AddRenderer(_shards, "ShardRing", shardMesh.ToMesh("Shards"), crystal);
            VfxSystem.CreateAmbientMotes(_shards, 14f, new Color(0.55f, 0.75f, 1f, 0.9f));
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _islands.Count; i++)
                _islands[i].position = _base[i] + Vector3.up * Mathf.Sin(t * 0.12f + i * 1.3f) * 2.5f;
            if (_shards != null) _shards.localRotation = Quaternion.Euler(0, t * 4f, 0);
        }
    }
}
