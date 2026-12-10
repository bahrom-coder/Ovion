using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Ovion
{
    /// <summary>One tree impostor in the distant ring.</summary>
    public struct FarTree
    {
        public int chunk;          // near chunk index inside the tile (0 .. chunksPerSide² - 1), for hole cutting
        public int mesh;           // FarTerrain tree mesh index (visual × variants + variant)
        public Matrix4x4 matrix;   // object-to-world
    }

    /// <summary>Vertex data of the far tree meshes, copied out on the main thread so workers can read it.</summary>
    public sealed class FarTreeTemplates
    {
        public Vector3[][] vertices;
        public Vector3[][] normals;
        public Color32[][] colors;
        public int[][] triangles;
    }

    /// <summary>A tile's combined tree impostor mesh data.</summary>
    public sealed class FarTreeGeometry
    {
        public Vector3[] vertices;
        public Vector3[] normals;
        public Color32[] colors;
        public List<int>[] trianglesPerChunk;
    }

    /// <summary>Low-detail terrain for one far tile, computed off the main thread.</summary>
    public sealed class FarTileData
    {
        /// <summary>
        /// Tree impostors for a tile, placed by exactly the same code as the near chunks' trees
        /// (<see cref="ChunkData.ComputeNodes"/>). Pure code: safe on worker threads.
        /// </summary>
        /// <param name="meshByDef">Far tree mesh index for each node definition, or -1 for non-trees.</param>
        public static List<FarTree> GenerateTrees(WorldGenerator gen, Vector2Int tile, int chunksPerSide,
            IReadOnlyList<ResourceNodeDefinition> defs, int[] meshByDef)
        {
            var trees = new List<FarTree>(256);
            var nodes = new List<NodePlacement>(128);
            for (int cz = 0; cz < chunksPerSide; cz++)
            for (int cx = 0; cx < chunksPerSide; cx++)
            {
                var chunk = new Vector2Int(tile.x * chunksPerSide + cx, tile.y * chunksPerSide + cz);
                nodes.Clear();
                ChunkData.ComputeNodes(gen, chunk, defs, nodes, out _, out _, out _);
                foreach (var n in nodes)
                {
                    int mesh = meshByDef[n.defIndex];
                    if (mesh < 0) continue;
                    mesh += Mathf.Abs(n.variant) % PropMeshFactory.VariantsPerVisual;
                    // Yaw + uniform scale + translation, written out (Matrix4x4.TRS is native code).
                    float a = n.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a) * n.scale, si = Mathf.Sin(a) * n.scale;
                    var m = new Matrix4x4();
                    m.m00 = c;   m.m01 = 0f;      m.m02 = si;  m.m03 = n.position.x;
                    m.m10 = 0f;  m.m11 = n.scale; m.m12 = 0f;  m.m13 = n.position.y;
                    m.m20 = -si; m.m21 = 0f;      m.m22 = c;   m.m23 = n.position.z;
                    m.m33 = 1f;
                    trees.Add(new FarTree { chunk = cz * chunksPerSide + cx, mesh = mesh, matrix = m });
                }
            }
            return trees;
        }

        /// <summary>
        /// Combines a tile's trees into one mesh worth of arrays (tile-local positions), with triangles grouped
        /// per near chunk so built near chunks can drop their impostors. Pure code: safe on worker threads.
        /// </summary>
        public static FarTreeGeometry BuildTreeGeometry(List<FarTree> trees, FarTreeTemplates tpl, Vector3 tileOrigin, int chunksPerSide)
        {
            int vcount = 0;
            foreach (var t in trees) vcount += tpl.vertices[t.mesh].Length;
            var g = new FarTreeGeometry
            {
                vertices = new Vector3[vcount],
                normals = new Vector3[vcount],
                colors = new Color32[vcount],
                trianglesPerChunk = new List<int>[chunksPerSide * chunksPerSide],
            };
            for (int i = 0; i < g.trianglesPerChunk.Length; i++) g.trianglesPerChunk[i] = new List<int>();
            int vi = 0;
            foreach (var t in trees)
            {
                var m = t.matrix;
                var tv = tpl.vertices[t.mesh]; var tn = tpl.normals[t.mesh]; var tc = tpl.colors[t.mesh]; var tt = tpl.triangles[t.mesh];
                float cr = m.m00, sr = m.m02;
                float rlen = Mathf.Sqrt(cr * cr + sr * sr);
                float nc = rlen > 1e-6f ? cr / rlen : 1f;
                float ns = rlen > 1e-6f ? sr / rlen : 0f;
                int start = vi;
                for (int k = 0; k < tv.Length; k++, vi++)
                {
                    Vector3 v = tv[k], n = tn[k];
                    g.vertices[vi] = new Vector3(m.m00 * v.x + m.m02 * v.z + m.m03 - tileOrigin.x, m.m11 * v.y + m.m13 - tileOrigin.y, m.m20 * v.x + m.m22 * v.z + m.m23 - tileOrigin.z);
                    g.normals[vi] = new Vector3(nc * n.x + ns * n.z, n.y, -ns * n.x + nc * n.z);
                    g.colors[vi] = tc[k];
                }
                var list = g.trianglesPerChunk[t.chunk];
                for (int k = 0; k < tt.Length; k++) list.Add(start + tt[k]);
            }
            return g;
        }

        public Vector2Int coord;
        public int resolution;
        public Vector3[] vertices;
        public Vector3[] normals;
        public Color32[] colors;

        /// <summary>Samples a tile of <paramref name="tileSize"/> metres with <paramref name="resolution"/> quads per side.</summary>
        public static FarTileData Generate(WorldGenerator gen, Vector2Int coord, int tileSize, int resolution)
        {
            float step = tileSize / (float)resolution;
            float ox = coord.x * tileSize, oz = coord.y * tileSize;
            int bw = resolution + 3; // one-sample border so normals match neighbouring tiles
            var h = new float[bw * bw];
            for (int z = 0; z < bw; z++)
            for (int x = 0; x < bw; x++)
                h[z * bw + x] = gen.GetHeight(ox + (x - 1) * step, oz + (z - 1) * step);

            int vw = resolution + 1;
            var d = new FarTileData
            {
                coord = coord,
                resolution = resolution,
                vertices = new Vector3[vw * vw],
                normals = new Vector3[vw * vw],
                colors = new Color32[vw * vw]
            };
            for (int z = 0; z < vw; z++)
            for (int x = 0; x < vw; x++)
            {
                int bi = (z + 1) * bw + (x + 1);
                float y = h[bi];
                var n = new Vector3(h[bi - 1] - h[bi + 1], 2f * step, h[bi - bw] - h[bi + bw]).normalized;
                int vi = z * vw + x;
                d.vertices[vi] = new Vector3(x * step, y, z * step);
                d.normals[vi] = n;
                d.colors[vi] = gen.GetGroundColor(ox + x * step, oz + z * step, y, n);
            }
            return d;
        }

        /// <summary>
        /// Triangles for every quad whose near chunk is not covered. Quads are grouped per near chunk
        /// (chunksPerSide × chunksPerSide per tile) so a loaded near chunk punches an exact hole.
        /// </summary>
        public int[] BuildTriangles(int chunksPerSide, Func<Vector2Int, bool> isCovered, List<int> scratch)
        {
            scratch.Clear();
            int res = resolution, vw = res + 1;
            int quadsPerChunk = res / chunksPerSide;
            var baseChunk = coord * chunksPerSide;
            for (int z = 0; z < res; z++)
            {
                int czChunk = z / quadsPerChunk;
                for (int x = 0; x < res; x++)
                {
                    if (isCovered != null && isCovered(baseChunk + new Vector2Int(x / quadsPerChunk, czChunk))) continue;
                    int i = z * vw + x;
                    if (((x + z) & 1) == 0)
                    {
                        scratch.Add(i); scratch.Add(i + vw); scratch.Add(i + vw + 1);
                        scratch.Add(i); scratch.Add(i + vw + 1); scratch.Add(i + 1);
                    }
                    else
                    {
                        scratch.Add(i); scratch.Add(i + vw); scratch.Add(i + 1);
                        scratch.Add(i + 1); scratch.Add(i + vw); scratch.Add(i + vw + 1);
                    }
                }
            }
            return scratch.ToArray();
        }
    }

    /// <summary>
    /// Distant-terrain LOD ring. Draws low-resolution, collider-free tiles out to the far view distance
    /// so mountain ranges, coastlines and continents are visible on the horizon. Where the full-detail
    /// near chunks are built, the matching quads are removed, so the two layers never overlap; until a
    /// near chunk is built the far tile keeps covering its ground, so streaming never leaves holes.
    /// </summary>
    public sealed class FarTerrain : MonoBehaviour
    {
        public const int ChunksPerTile = 4;
        public const int TileResolution = 32;

        public int TileCount => _tiles.Count;
        public bool IsIdle => _pending.Count == 0 && _queue.Count == 0;
        public float Radius { get; private set; }

        private sealed class Tile
        {
            public GameObject go;
            public Mesh mesh;
            public FarTileData data;
            public bool dirty;
            public FarTreeGeometry trees; // null until generated
            public GameObject treeGo;
            public Mesh treeMesh;
        }

        // ---- Tree impostors: low-poly trees out to TreeRadius, exactly where the near trees stand. One combined
        // static mesh per tile (no GPU instancing: the build strips unused instancing shader variants).
        public float TreeRadius { get; private set; }
        private IReadOnlyList<ResourceNodeDefinition> _defs;
        private int[] _meshByDef;
        private FarTreeTemplates _templates;
        private readonly Dictionary<Vector2Int, Task<FarTreeGeometry>> _treeJobs = new Dictionary<Vector2Int, Task<FarTreeGeometry>>();
        private bool _treesDirty;
        private Vector3 _focus, _treeFocus = new Vector3(float.MaxValue, 0f, 0f);
        private const int MaxTreeJobs = 2;
        private static readonly NodeVisual[] TreeVisuals = { NodeVisual.OakTree, NodeVisual.PineTree, NodeVisual.MagicTree };
        private readonly List<int> _treeTriScratch = new List<int>(16384);

        /// <summary>Tiles currently showing tree impostors (for tests and diagnostics).</summary>
        public int TreeTileCount { get; private set; }

        private WorldGenerator _gen;
        private int _tileSize;
        private Func<Vector2Int, bool> _isNearChunkBuilt;
        private readonly Dictionary<Vector2Int, Tile> _tiles = new Dictionary<Vector2Int, Tile>();
        private readonly Dictionary<Vector2Int, Task<FarTileData>> _pending = new Dictionary<Vector2Int, Task<FarTileData>>();
        private readonly List<Vector2Int> _queueSortBuf = new List<Vector2Int>();
        private readonly Queue<Vector2Int> _queue = new Queue<Vector2Int>();
        private readonly Stack<Tile> _pool = new Stack<Tile>();
        private readonly HashSet<Vector2Int> _dirty = new HashSet<Vector2Int>();
        private readonly List<Vector2Int> _scratch = new List<Vector2Int>();
        private readonly List<int> _triScratch = new List<int>(TileResolution * TileResolution * 6);
        private Vector2Int _lastCenter = new Vector2Int(int.MinValue, int.MinValue);
        private Vector2Int _tileSortCenter;
        private Comparison<Vector2Int> _tileSortCompare;
        private const int MaxBuildsPerFrame = 3;
        private const int MaxRetrisPerFrame = 12;
        private const int MaxConcurrentJobs = 3;

        public static FarTerrain Create(Transform parent, WorldGenerator gen, Func<Vector2Int, bool> isNearChunkBuilt,
            IReadOnlyList<ResourceNodeDefinition> nodeDefs = null)
        {
            var go = new GameObject("FarTerrain");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<FarTerrain>();
            f._gen = gen;
            f._tileSize = gen.Settings.chunkSize * ChunksPerTile;
            f._isNearChunkBuilt = isNearChunkBuilt;
            f._tileSortCompare = (a, b) => (a - f._tileSortCenter).sqrMagnitude.CompareTo((b - f._tileSortCenter).sqrMagnitude);
            f.SetupTrees(nodeDefs);
            return f;
        }

        private void SetupTrees(IReadOnlyList<ResourceNodeDefinition> defs)
        {
            _defs = defs;
            if (defs == null || defs.Count == 0) return;
            int per = PropMeshFactory.VariantsPerVisual, count = TreeVisuals.Length * per;
            _templates = new FarTreeTemplates
            {
                vertices = new Vector3[count][], normals = new Vector3[count][], colors = new Color32[count][], triangles = new int[count][],
            };
            for (int v = 0; v < TreeVisuals.Length; v++)
            for (int k = 0; k < per; k++)
            {
                var mesh = PropMeshFactory.FarTree(TreeVisuals[v], k);
                int i = v * per + k;
                _templates.vertices[i] = mesh.vertices;
                _templates.normals[i] = mesh.normals;
                _templates.colors[i] = mesh.colors32;
                _templates.triangles[i] = mesh.triangles;
            }
            // Resolved here on the main thread; workers only read the int table.
            _meshByDef = new int[defs.Count];
            for (int d = 0; d < defs.Count; d++)
            {
                _meshByDef[d] = -1;
                var def = defs[d];
                if (def == null || (def.customMeshes != null && def.customMeshes.Length > 0 && !def.generatedFarStandIn)) continue; // custom meshes have no far stand-in unless asked
                int vi = Array.IndexOf(TreeVisuals, def.visual);
                if (vi >= 0) _meshByDef[d] = vi * per;
            }
        }

        /// <summary>Distance out to which tree impostors are drawn (0 = none).</summary>
        public void SetTreeRadius(float metres)
        {
            TreeRadius = _templates != null ? Mathf.Max(0f, metres) : 0f;
            _treesDirty = true;
        }

        public static Vector2Int TileCoord(Vector2Int chunk) =>
            new Vector2Int(Mathf.FloorToInt(chunk.x / (float)ChunksPerTile), Mathf.FloorToInt(chunk.y / (float)ChunksPerTile));

        public void SetRadius(float metres)
        {
            Radius = Mathf.Max(0f, metres);
            _lastCenter = new Vector2Int(int.MinValue, int.MinValue);
        }

        /// <summary>A near chunk was built or unloaded: its far tile must re-cut its hole.</summary>
        public void NearChunkChanged(Vector2Int chunk)
        {
            var t = TileCoord(chunk);
            if (_tiles.ContainsKey(t)) _dirty.Add(t);
            _treesDirty = true;
        }

        private bool TileInWorld(Vector2Int t)
        {
            float half = _gen.Settings.RegionHalfSize;
            if (float.IsInfinity(half)) return true;
            // One extra tile of ocean beyond the rim keeps the horizon from ending abruptly.
            float minX = t.x * _tileSize, minZ = t.y * _tileSize;
            float margin = _tileSize;
            return minX + _tileSize > -half - margin && minX < half + margin && minZ + _tileSize > -half - margin && minZ < half + margin;
        }

        public void Tick(Vector3 focus)
        {
            Collect(MaxBuildsPerFrame);
            if (_dirty.Count > 0)
            {
                int n = 0;
                _scratch.Clear();
                foreach (var c in _dirty)
                {
                    if (n++ >= MaxRetrisPerFrame) break;
                    _scratch.Add(c);
                }
                foreach (var c in _scratch)
                {
                    _dirty.Remove(c);
                    if (_tiles.TryGetValue(c, out var tile)) ApplyTriangles(tile);
                }
            }
            var center = new Vector2Int(Mathf.FloorToInt(focus.x / _tileSize), Mathf.FloorToInt(focus.z / _tileSize));
            if (center != _lastCenter)
            {
                _lastCenter = center;
                Refresh(focus);
            }
            StartJobs();
            _focus = focus;
            TickTrees();
        }

        // ------------------------------------------------------------------ Tree impostors
        private bool TileWithinTrees(Vector2Int t, float radius) => radius > 0f && Wanted(t, _focus, radius);

        private Task<FarTreeGeometry> StartTreeJob(Vector2Int c)
        {
            var gen = _gen; var defs = _defs; var table = _meshByDef; var tpl = _templates;
            var origin = new Vector3(c.x * _tileSize, 0f, c.y * _tileSize);
            return Task.Run(() => FarTileData.BuildTreeGeometry(FarTileData.GenerateTrees(gen, c, ChunksPerTile, defs, table), tpl, origin, ChunksPerTile));
        }

        private void TickTrees()
        {
            if (_templates == null) return;
            // Collect finished tree jobs (at most two mesh uploads per frame).
            if (_treeJobs.Count > 0)
            {
                _done.Clear();
                foreach (var kv in _treeJobs) if (kv.Value.IsCompleted) _done.Add(kv.Key);
                int applied = 0;
                foreach (var c in _done)
                {
                    if (applied >= 2) break;
                    var task = _treeJobs[c];
                    _treeJobs.Remove(c);
                    if (task.IsFaulted) { Debug.LogException(task.Exception); continue; }
                    if (_tiles.TryGetValue(c, out var tile)) { ApplyTrees(tile, task.Result); applied++; }
                }
            }
            // Start jobs for loaded tiles inside the tree radius that have no trees yet, nearest first.
            if (TreeRadius > 0f && _treeJobs.Count < MaxTreeJobs)
            {
                Vector2Int best = default;
                float bestD = float.MaxValue;
                foreach (var kv in _tiles)
                {
                    if (kv.Value.trees != null || _treeJobs.ContainsKey(kv.Key) || !TileWithinTrees(kv.Key, TreeRadius)) continue;
                    float d = (kv.Key - _lastCenter).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = kv.Key; }
                }
                if (bestD < float.MaxValue) _treeJobs[best] = StartTreeJob(best);
            }
            // Show trees only on tiles inside the radius; re-check when the player has moved a little.
            Vector3 moved = _focus - _treeFocus;
            if (_treesDirty || moved.x * moved.x + moved.z * moved.z > 32f * 32f)
            {
                _treesDirty = false;
                _treeFocus = _focus;
                int shown = 0;
                foreach (var kv in _tiles)
                {
                    var tile = kv.Value;
                    if (tile.treeGo == null) continue;
                    bool on = tile.trees != null && TileWithinTrees(kv.Key, TreeRadius);
                    if (tile.treeGo.activeSelf != on) tile.treeGo.SetActive(on);
                    if (on) shown++;
                }
                TreeTileCount = shown;
            }
        }

        private void ApplyTrees(Tile tile, FarTreeGeometry geo)
        {
            tile.trees = geo;
            if (tile.treeGo == null)
            {
                tile.treeGo = new GameObject("Trees");
                tile.treeGo.transform.SetParent(tile.go.transform, false);
                tile.treeMesh = new Mesh { name = "FarTrees", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                tile.treeGo.AddComponent<MeshFilter>().sharedMesh = tile.treeMesh;
                var mr = tile.treeGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MaterialLibrary.PropsStatic;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            tile.treeMesh.Clear();
            tile.treeMesh.SetVertices(geo.vertices);
            tile.treeMesh.SetNormals(geo.normals);
            tile.treeMesh.SetColors(geo.colors);
            ApplyTreeTriangles(tile);
            _treesDirty = true;
        }

        /// <summary>Tree triangles of every near chunk that is not built (built chunks show the real trees).</summary>
        private void ApplyTreeTriangles(Tile tile)
        {
            if (tile.trees == null || tile.treeMesh == null) return;
            _treeTriScratch.Clear();
            var baseChunk = tile.data.coord * ChunksPerTile;
            var groups = tile.trees.trianglesPerChunk;
            for (int i = 0; i < groups.Length; i++)
            {
                if (_isNearChunkBuilt != null && _isNearChunkBuilt(baseChunk + new Vector2Int(i % ChunksPerTile, i / ChunksPerTile))) continue;
                _treeTriScratch.AddRange(groups[i]);
            }
            tile.treeMesh.SetTriangles(_treeTriScratch, 0, false);
            tile.treeMesh.RecalculateBounds();
        }

        private bool Wanted(Vector2Int t, Vector3 focus, float radius)
        {
            if (!TileInWorld(t)) return false;
            // Distance from the focus to the nearest point of the tile.
            float minX = t.x * _tileSize, minZ = t.y * _tileSize;
            float dx = Mathf.Max(minX - focus.x, 0f, focus.x - (minX + _tileSize));
            float dz = Mathf.Max(minZ - focus.z, 0f, focus.z - (minZ + _tileSize));
            return dx * dx + dz * dz <= radius * radius;
        }

        private void Refresh(Vector3 focus)
        {
            int r = Mathf.CeilToInt(Radius / _tileSize) + 1;
            var center = _lastCenter;
            // Unload with a one-tile hysteresis so tiles at the edge do not thrash.
            _scratch.Clear();
            foreach (var kv in _tiles)
                if (!Wanted(kv.Key, focus, Radius + _tileSize)) _scratch.Add(kv.Key);
            foreach (var c in _scratch) Unload(c);

            _queueSortBuf.Clear();
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                var c = new Vector2Int(center.x + dx, center.y + dz);
                if (_tiles.ContainsKey(c) || _pending.ContainsKey(c) || !Wanted(c, focus, Radius)) continue;
                _queueSortBuf.Add(c);
            }
            _tileSortCenter = center;
            _queueSortBuf.Sort(_tileSortCompare);
            _queue.Clear();
            foreach (var c in _queueSortBuf) _queue.Enqueue(c);
        }

        private void StartJobs()
        {
            while (_pending.Count < MaxConcurrentJobs && _queue.Count > 0)
            {
                var c = _queue.Dequeue();
                var gen = _gen;
                int size = _tileSize;
                _pending[c] = Task.Run(() => FarTileData.Generate(gen, c, size, TileResolution));
            }
        }

        private readonly List<Vector2Int> _done = new List<Vector2Int>();

        private void Collect(int maxBuilds)
        {
            if (_pending.Count == 0) return;
            _done.Clear();
            foreach (var kv in _pending) if (kv.Value.IsCompleted) _done.Add(kv.Key);
            int built = 0;
            foreach (var c in _done)
            {
                if (built >= maxBuilds) break;
                var task = _pending[c];
                _pending.Remove(c);
                if (task.IsFaulted)
                {
                    Debug.LogException(task.Exception);
                    continue;
                }
                Build(task.Result);
                built++;
            }
        }

        /// <summary>Synchronously generates every far tile around a position (used on the loading screen).</summary>
        public void LoadImmediate(Vector3 focus)
        {
            int r = Mathf.CeilToInt(Radius / _tileSize) + 1;
            var center = new Vector2Int(Mathf.FloorToInt(focus.x / _tileSize), Mathf.FloorToInt(focus.z / _tileSize));
            var coords = new List<Vector2Int>();
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                var c = new Vector2Int(center.x + dx, center.y + dz);
                if (!_tiles.ContainsKey(c) && !_pending.ContainsKey(c) && Wanted(c, focus, Radius)) coords.Add(c);
            }
            var results = new FarTileData[coords.Count];
            var gen = _gen;
            int size = _tileSize;
            Parallel.For(0, coords.Count, i => results[i] = FarTileData.Generate(gen, coords[i], size, TileResolution));
            foreach (var d in results) Build(d);
            _lastCenter = center;
            // Trees inside the tree radius too, so the first frame after loading already shows the forests.
            if (_templates != null && TreeRadius > 0f)
            {
                _focus = focus;
                var treeTiles = new List<Tile>();
                foreach (var kv in _tiles)
                    if (kv.Value.trees == null && !_treeJobs.ContainsKey(kv.Key) && TileWithinTrees(kv.Key, TreeRadius)) treeTiles.Add(kv.Value);
                var geos = new FarTreeGeometry[treeTiles.Count];
                var defs = _defs; var table = _meshByDef; var tpl = _templates; int ts = _tileSize;
                var tcoords = new Vector2Int[treeTiles.Count];
                for (int i = 0; i < treeTiles.Count; i++) tcoords[i] = treeTiles[i].data.coord;
                Parallel.For(0, treeTiles.Count, i =>
                {
                    var c = tcoords[i];
                    geos[i] = FarTileData.BuildTreeGeometry(FarTileData.GenerateTrees(gen, c, ChunksPerTile, defs, table), tpl, new Vector3(c.x * ts, 0f, c.y * ts), ChunksPerTile);
                });
                for (int i = 0; i < treeTiles.Count; i++) ApplyTrees(treeTiles[i], geos[i]);
            }
        }

        private void Build(FarTileData data)
        {
            if (_tiles.ContainsKey(data.coord)) return;
            var tile = _pool.Count > 0 ? _pool.Pop() : NewTile();
            tile.data = data;
            tile.go.name = $"Far_{data.coord.x}_{data.coord.y}";
            tile.go.transform.position = new Vector3(data.coord.x * _tileSize, 0f, data.coord.y * _tileSize);
            tile.mesh.Clear();
            tile.mesh.SetVertices(data.vertices);
            tile.mesh.SetNormals(data.normals);
            tile.mesh.SetColors(data.colors);
            tile.trees = null;
            if (tile.treeGo != null) tile.treeGo.SetActive(false);
            ApplyTriangles(tile);
            tile.go.SetActive(true);
            _tiles[data.coord] = tile;
        }

        private void ApplyTriangles(Tile tile)
        {
            var tris = tile.data.BuildTriangles(ChunksPerTile, _isNearChunkBuilt, _triScratch);
            tile.mesh.SetTriangles(tris, 0, false);
            tile.mesh.RecalculateBounds();
            ApplyTreeTriangles(tile);
        }

        private Tile NewTile()
        {
            var go = new GameObject("Far");
            go.layer = Layers.Terrain;
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "FarTerrainTile" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialLibrary.Terrain;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return new Tile { go = go, mesh = mesh };
        }

        private void Unload(Vector2Int c)
        {
            if (!_tiles.TryGetValue(c, out var tile)) return;
            _tiles.Remove(c);
            _dirty.Remove(c);
            tile.go.SetActive(false);
            tile.data = null;
            tile.trees = null;
            if (tile.treeGo != null) tile.treeGo.SetActive(false);
            _treesDirty = true;
            _pool.Push(tile);
        }

        public void Clear()
        {
            _scratch.Clear();
            _scratch.AddRange(_tiles.Keys);
            foreach (var c in _scratch) Unload(c);
            _queue.Clear();
            _pending.Clear();
            _treeJobs.Clear();
            _dirty.Clear();
            _treesDirty = true;
            _lastCenter = new Vector2Int(int.MinValue, int.MinValue);
        }

        private void OnDestroy()
        {
            foreach (var t in _tiles.Values) if (t.mesh != null) Destroy(t.mesh);
            foreach (var t in _pool) if (t.mesh != null) Destroy(t.mesh);
            foreach (var t in _tiles.Values) if (t.treeMesh != null) Destroy(t.treeMesh);
            foreach (var t in _pool) if (t.treeMesh != null) Destroy(t.treeMesh);
        }
    }
}
