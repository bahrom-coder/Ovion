using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>Placement record for a resource node, computed off the main thread.</summary>
    public struct NodePlacement
    {
        public int defIndex;
        public int localIndex;
        public Vector3 position;
        public float scale;
        public float yaw;
        public int variant;
    }

    /// <summary>
    /// Everything needed to build a chunk, computed by pure code (safe on a worker thread):
    /// heights, normals, colours and prop placements. Mesh/GameObject creation happens later on
    /// the main thread.
    /// </summary>
    public sealed class ChunkData
    {
        public Vector2Int coord;
        public Vector3[] vertices;
        public Vector3[] normals;
        public Color32[] colors;
        public int[] triangles;
        public readonly List<NodePlacement> nodes = new List<NodePlacement>();
        public bool hasRuins;
        public Vector3 ruinsPosition;
        public int ruinsVariant;
        public float minHeight, maxHeight;

        public static ChunkData Generate(WorldGenerator gen, Vector2Int coord, IReadOnlyList<ResourceNodeDefinition> nodeDefs)
        {
            var s = gen.Settings;
            int res = Mathf.Max(4, s.chunkResolution);
            int size = s.chunkSize;
            float step = size / (float)res;
            float ox = coord.x * size, oz = coord.y * size;

            // Heights with a one-sample border so normals at the edges match the neighbouring chunk.
            int bw = res + 3;
            var h = new float[bw * bw];
            for (int z = 0; z < bw; z++)
            for (int x = 0; x < bw; x++)
                h[z * bw + x] = gen.GetHeight(ox + (x - 1) * step, oz + (z - 1) * step);

            int vw = res + 1;
            var data = new ChunkData
            {
                coord = coord,
                vertices = new Vector3[vw * vw],
                normals = new Vector3[vw * vw],
                colors = new Color32[vw * vw],
                triangles = new int[res * res * 6],
                minHeight = float.MaxValue,
                maxHeight = float.MinValue
            };
            for (int z = 0; z < vw; z++)
            for (int x = 0; x < vw; x++)
            {
                int bi = (z + 1) * bw + (x + 1);
                float y = h[bi];
                float hl = h[bi - 1], hr = h[bi + 1], hd = h[bi - bw], hu = h[bi + bw];
                var n = new Vector3(hl - hr, 2f * step, hd - hu).normalized;
                int vi = z * vw + x;
                data.vertices[vi] = new Vector3(x * step, y, z * step);
                data.normals[vi] = n;
                data.colors[vi] = gen.GetGroundColor(ox + x * step, oz + z * step, y, n);
                if (y < data.minHeight) data.minHeight = y;
                if (y > data.maxHeight) data.maxHeight = y;
            }
            int t = 0;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                int i = z * vw + x;
                // Alternate the diagonal to avoid visible directional artefacts.
                if (((x + z) & 1) == 0)
                {
                    data.triangles[t++] = i; data.triangles[t++] = i + vw; data.triangles[t++] = i + vw + 1;
                    data.triangles[t++] = i; data.triangles[t++] = i + vw + 1; data.triangles[t++] = i + 1;
                }
                else
                {
                    data.triangles[t++] = i; data.triangles[t++] = i + vw; data.triangles[t++] = i + 1;
                    data.triangles[t++] = i + 1; data.triangles[t++] = i + vw; data.triangles[t++] = i + vw + 1;
                }
            }

            if (nodeDefs != null && data.maxHeight > gen.SeaLevel) PlaceNodes(gen, data, nodeDefs);
            return data;
        }

        /// <summary>Biome-specific density multiplier so forests are dense and deserts sparse.</summary>
        public static float BiomeDensity(Biome b, NodeVisual v)
        {
            bool tree = v == NodeVisual.OakTree || v == NodeVisual.PineTree || v == NodeVisual.MagicTree;
            switch (b)
            {
                case Biome.Forest: return tree ? 2.4f : 1f;
                case Biome.MagicGrove: return tree ? 1.8f : 1.2f;
                case Biome.Grassland: return tree ? 0.55f : 1.2f;
                case Biome.Desert: return 0.8f;
                case Biome.Snow: return tree ? 0.9f : 1f;
                case Biome.Mountain: return tree ? 0.5f : 1.6f;
                case Biome.Swamp: return tree ? 1.3f : 1.4f;
                case Biome.Volcanic: return tree ? 0.1f : 1.8f;
                default: return 1f;
            }
        }

        private static void PlaceNodes(WorldGenerator gen, ChunkData data, IReadOnlyList<ResourceNodeDefinition> defs)
        {
            ComputeNodes(gen, data.coord, defs, data.nodes, out data.hasRuins, out data.ruinsPosition, out data.ruinsVariant);
        }

        /// <summary>
        /// Deterministic resource node placement for one chunk (pure code, safe on worker threads). Shared by
        /// the near chunks and the distant-ring tree impostors, so far trees stand exactly where the real ones
        /// appear when the player comes closer.
        /// </summary>
        public static void ComputeNodes(WorldGenerator gen, Vector2Int coord, IReadOnlyList<ResourceNodeDefinition> defs,
            List<NodePlacement> nodes, out bool hasRuins, out Vector3 ruinsPosition, out int ruinsVariant)
        {
            hasRuins = false;
            ruinsPosition = default;
            ruinsVariant = 0;
            var s = gen.Settings;
            const float cell = 6f;
            int cells = Mathf.Max(1, Mathf.FloorToInt(s.chunkSize / cell));
            float ox = coord.x * s.chunkSize, oz = coord.y * s.chunkSize;
            int index = 0;
            for (int cz = 0; cz < cells; cz++)
            for (int cx = 0; cx < cells; cx++, index++)
            {
                int gx = coord.x * cells + cx, gz = coord.y * cells + cz;
                float jx = HashUtil.Hash01(gx, gz, gen.Seed + 1), jz = HashUtil.Hash01(gx, gz, gen.Seed + 2);
                float x = ox + (cx + 0.15f + jx * 0.7f) * cell;
                float z = oz + (cz + 0.15f + jz * 0.7f) * cell;
                if (!gen.InsideRegion(x, z, 4f)) continue;
                float y = gen.GetHeight(x, z);
                if (y < gen.SeaLevel + 0.4f) continue;
                Biome biome = gen.GetBiome(x, z, y);
                float roll = HashUtil.Hash01(gx, gz, gen.Seed + 3);
                float normalY = -1f;
                // Walk the definitions accumulating probability so each cell holds at most one node.
                float acc = 0f;
                for (int d = 0; d < defs.Count; d++)
                {
                    var def = defs[d];
                    // ReferenceEquals: Unity's overloaded == must not run on worker threads.
                    if (ReferenceEquals(def, null) || def.biomes == null || !def.biomes.Contains(biome)) continue;
                    acc += def.density * BiomeDensity(biome, def.visual);
                    if (roll >= acc) continue;
                    if (normalY < 0f) normalY = gen.GetNormal(x, z).y;
                    if (normalY < def.minGroundNormalY) break;
                    float sr = HashUtil.Hash01(gx, gz, gen.Seed + 4);
                    nodes.Add(new NodePlacement
                    {
                        defIndex = d,
                        localIndex = index,
                        position = new Vector3(x, y - 0.1f, z),
                        scale = Mathf.Lerp(def.scaleRange.x, def.scaleRange.y, sr),
                        yaw = HashUtil.Hash01(gx, gz, gen.Seed + 5) * 360f,
                        variant = (int)(HashUtil.Hash01(gx, gz, gen.Seed + 6) * PropMeshFactory.VariantsPerVisual)
                    });
                    break;
                }
            }

            // Ancient ruins: rare, on flat dry land.
            float rr = HashUtil.Hash01(coord.x, coord.y, gen.Seed + 77);
            if (rr < 0.14f)
            {
                float x = ox + s.chunkSize * (0.3f + 0.4f * HashUtil.Hash01(coord.x, coord.y, gen.Seed + 78));
                float z = oz + s.chunkSize * (0.3f + 0.4f * HashUtil.Hash01(coord.x, coord.y, gen.Seed + 79));
                float y = gen.GetHeight(x, z);
                if (y > gen.SeaLevel + 1.5f && gen.GetNormal(x, z).y > 0.9f && gen.InsideRegion(x, z, 10f))
                {
                    hasRuins = true;
                    ruinsPosition = new Vector3(x, y, z);
                    ruinsVariant = (int)(rr * 100f);
                    // Clear nodes that would intersect the ruins.
                    nodes.RemoveAll(n => (new Vector2(n.position.x - x, n.position.z - z)).sqrMagnitude < 49f);
                }
            }
        }
    }

    /// <summary>Runtime chunk: terrain mesh + collider + its resource nodes and decorations.</summary>
    public sealed class TerrainChunk : MonoBehaviour
    {
        public Vector2Int Coord { get; private set; }
        public readonly List<ResourceNode> Nodes = new List<ResourceNode>();

        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MeshCollider _collider;
        private GameObject _grass;
        private MeshFilter _grassFilter;
        private GameObject _ruins;
        private MeshFilter _ruinsFilter;
        private MeshCollider _ruinsCollider;

        public static TerrainChunk Create(Transform parent)
        {
            var go = new GameObject("Chunk");
            go.transform.SetParent(parent, false);
            go.layer = Layers.Terrain;
            var c = go.AddComponent<TerrainChunk>();
            c._filter = go.AddComponent<MeshFilter>();
            c._renderer = go.AddComponent<MeshRenderer>();
            c._renderer.sharedMaterial = MaterialLibrary.Terrain;
            c._collider = go.AddComponent<MeshCollider>();
            c._mesh = new Mesh { name = "TerrainChunk" };
            c._mesh.MarkDynamic();
            c._filter.sharedMesh = c._mesh;
            return c;
        }

        /// <summary>Applies generated data. Nodes are taken from the streamer's pool.</summary>
        public void Build(ChunkData data, WorldGenerator gen, IReadOnlyList<ResourceNodeDefinition> nodeDefs, WorldStreamer streamer, float grassDensity, float skirtDepth = 0f)
        {
            Coord = data.coord;
            int size = gen.Settings.chunkSize;
            name = $"Chunk_{data.coord.x}_{data.coord.y}";
            transform.position = new Vector3(data.coord.x * size, 0f, data.coord.y * size);

            _mesh.Clear();
            if (skirtDepth > 0f) ApplyWithSkirt(data, skirtDepth);
            else
            {
                _mesh.SetVertices(data.vertices);
                _mesh.SetNormals(data.normals);
                _mesh.SetColors(data.colors);
                _mesh.SetTriangles(data.triangles, 0);
            }
            _mesh.RecalculateBounds();
            _collider.sharedMesh = null;
            _collider.sharedMesh = _mesh;
            gameObject.SetActive(true);

            // Resource nodes.
            var ws = Services.Get<WorldState>();
            foreach (var p in data.nodes)
            {
                var def = nodeDefs[p.defIndex];
                long key = HashUtil.ChunkNodeKey(data.coord.x, data.coord.y, p.localIndex);
                var node = streamer.RentNode();
                node.transform.SetParent(transform, true);
                node.transform.position = p.position;
                node.Setup(def, key, PropMeshFactory.MeshFor(def, p.variant), PropMeshFactory.MaterialFor(def), p.scale, p.yaw);
                if (ws != null && ws.IsDepleted(key)) node.Deplete(false);
                Nodes.Add(node);
            }

            // Decorative grass (skipped on the lowest quality setting).
            if (grassDensity > 0.01f)
            {
                var grassMesh = PropMeshFactory.BuildGrassMesh(gen, data.coord.x, data.coord.y, size, grassDensity);
                if (grassMesh != null)
                {
                    if (_grass == null)
                    {
                        _grass = new GameObject("Grass");
                        _grass.transform.SetParent(transform, false);
                        _grassFilter = _grass.AddComponent<MeshFilter>();
                        var mr = _grass.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = MaterialLibrary.PropsWind;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    if (_grassFilter.sharedMesh != null) Destroy(_grassFilter.sharedMesh);
                    _grassFilter.sharedMesh = grassMesh;
                    _grass.SetActive(true);
                }
            }

            if (data.hasRuins)
            {
                if (_ruins == null)
                {
                    _ruins = new GameObject("Ruins");
                    _ruins.layer = Layers.Default;
                    _ruins.transform.SetParent(transform, false);
                    _ruinsFilter = _ruins.AddComponent<MeshFilter>();
                    _ruins.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.PropsStatic;
                    _ruinsCollider = _ruins.AddComponent<MeshCollider>();
                }
                var mesh = PropMeshFactory.Ruins(data.ruinsVariant);
                _ruinsFilter.sharedMesh = mesh;
                _ruinsCollider.sharedMesh = mesh;
                _ruins.transform.position = data.ruinsPosition;
                _ruins.transform.rotation = Quaternion.Euler(0, data.ruinsVariant * 37f, 0);
                _ruins.SetActive(true);
            }
        }

        private static readonly List<Vector3> SkirtVerts = new List<Vector3>();
        private static readonly List<Vector3> SkirtNormals = new List<Vector3>();
        private static readonly List<Color32> SkirtColors = new List<Color32>();
        private static readonly List<int> SkirtTris = new List<int>();

        /// <summary>
        /// Adds a vertical skirt hanging <paramref name="depth"/> metres below each chunk edge. Next to the
        /// coarser distant LOD ring the two edges do not match exactly; the skirt hides the crack. It is
        /// double-sided so its winding never matters, and it sits below the neighbouring surface elsewhere.
        /// </summary>
        private void ApplyWithSkirt(ChunkData data, float depth)
        {
            SkirtVerts.Clear(); SkirtNormals.Clear(); SkirtColors.Clear(); SkirtTris.Clear();
            SkirtVerts.AddRange(data.vertices);
            SkirtNormals.AddRange(data.normals);
            SkirtColors.AddRange(data.colors);
            SkirtTris.AddRange(data.triangles);
            int vw = Mathf.RoundToInt(Mathf.Sqrt(data.vertices.Length));
            for (int edge = 0; edge < 4; edge++)
            {
                int start = SkirtVerts.Count;
                for (int i = 0; i < vw; i++)
                {
                    int vi = edge == 0 ? i : edge == 1 ? (vw - 1) * vw + i : edge == 2 ? i * vw : i * vw + vw - 1;
                    var v = data.vertices[vi];
                    SkirtVerts.Add(v);
                    SkirtVerts.Add(new Vector3(v.x, v.y - depth, v.z));
                    SkirtNormals.Add(data.normals[vi]);
                    SkirtNormals.Add(data.normals[vi]);
                    SkirtColors.Add(data.colors[vi]);
                    SkirtColors.Add(data.colors[vi]);
                }
                for (int i = 0; i < vw - 1; i++)
                {
                    int t0 = start + i * 2, b0 = t0 + 1, t1 = t0 + 2, b1 = t0 + 3;
                    SkirtTris.Add(t0); SkirtTris.Add(t1); SkirtTris.Add(b1);
                    SkirtTris.Add(t0); SkirtTris.Add(b1); SkirtTris.Add(b0);
                    SkirtTris.Add(t0); SkirtTris.Add(b1); SkirtTris.Add(t1);
                    SkirtTris.Add(t0); SkirtTris.Add(b0); SkirtTris.Add(b1);
                }
            }
            _mesh.SetVertices(SkirtVerts);
            _mesh.SetNormals(SkirtNormals);
            _mesh.SetColors(SkirtColors);
            _mesh.SetTriangles(SkirtTris, 0);
        }

        /// <summary>Returns nodes to the pool and hides the chunk so it can be reused.</summary>
        public void Release(WorldStreamer streamer)
        {
            foreach (var n in Nodes) streamer.ReturnNode(n);
            Nodes.Clear();
            if (_grass != null)
            {
                if (_grassFilter != null && _grassFilter.sharedMesh != null) Destroy(_grassFilter.sharedMesh);
                if (_grassFilter != null) _grassFilter.sharedMesh = null;
                _grass.SetActive(false);
            }
            if (_ruins != null) _ruins.SetActive(false);
            gameObject.SetActive(false);
        }

        public ResourceNode FindNode(long key)
        {
            for (int i = 0; i < Nodes.Count; i++) if (Nodes[i].Key == key) return Nodes[i];
            return null;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
