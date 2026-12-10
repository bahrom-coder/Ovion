using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Loads and unloads terrain chunks around a focus transform. Height/colour/prop data is generated
    /// on worker threads; at most a couple of chunks are turned into meshes per frame to avoid hitches.
    /// Chunks and resource node objects are pooled.
    /// </summary>
    public sealed class WorldStreamer : MonoBehaviour
    {
        public WorldGenerator Generator { get; private set; }
        public Transform Focus { get; set; }
        public int ViewDistanceChunks { get; private set; } = 3;
        public float GrassDensity { get; private set; } = 1f;
        public int LoadedChunkCount => _chunks.Count;
        public bool IsIdle => _pending.Count == 0 && _queueSortBuf.Count == 0 && _queue.Count == 0 && (_far == null || !FarEnabled || _far.IsIdle);

        /// <summary>True when the world is larger than the near ring, so the distant LOD ring is drawn.</summary>
        public bool FarEnabled { get; private set; }
        /// <summary>Radius of the distant LOD ring in metres (by graphics quality).</summary>
        public float FarDistance { get; private set; }
        /// <summary>How far terrain is drawn (far ring when enabled, otherwise the near ring).</summary>
        public float VisibleDistance { get; private set; }
        public int FarTileCount => _far != null ? _far.TileCount : 0;
        /// <summary>Raised when VisibleDistance changes (camera clip, fog and water follow it).</summary>
        public event Action<float> VisibleDistanceChanged;

        /// <summary>Depth of the skirts hung under near chunks to hide cracks against the coarser far ring.</summary>
        public const float SkirtDepth = 6f;

        private FarTerrain _far;

        private readonly Dictionary<Vector2Int, TerrainChunk> _chunks = new Dictionary<Vector2Int, TerrainChunk>();
        private readonly Dictionary<Vector2Int, Task<ChunkData>> _pending = new Dictionary<Vector2Int, Task<ChunkData>>();
        private readonly List<Vector2Int> _queueSortBuf = new List<Vector2Int>();
        private readonly Queue<Vector2Int> _queue = new Queue<Vector2Int>();
        private readonly Stack<TerrainChunk> _chunkPool = new Stack<TerrainChunk>();
        private readonly Stack<ResourceNode> _nodePool = new Stack<ResourceNode>();
        private readonly List<Vector2Int> _scratch = new List<Vector2Int>();
        private readonly List<Vector2Int> _done = new List<Vector2Int>();
        private List<ResourceNodeDefinition> _nodeDefs = new List<ResourceNodeDefinition>();
        private Transform _nodePoolRoot;
        private Vector2Int _lastCenter = new Vector2Int(int.MinValue, int.MinValue);
        private Vector2Int _sortCenter;
        private Comparison<Vector2Int> _chunkSortCompare;
        private float _refreshTimer;
        private const int MaxBuildsPerFrame = 2;
        private const int MaxConcurrentJobs = 4;

        public void Initialize(WorldGenerator generator, IEnumerable<ResourceNodeDefinition> nodeDefs)
        {
            _chunkSortCompare = (a, b) => (a - _sortCenter).sqrMagnitude.CompareTo((b - _sortCenter).sqrMagnitude);
            Generator = generator ?? throw new ArgumentNullException(nameof(generator));
            _nodeDefs = nodeDefs != null ? new List<ResourceNodeDefinition>(nodeDefs) : new List<ResourceNodeDefinition>();
            _nodeDefs.RemoveAll(d => d == null);
            _nodePoolRoot = new GameObject("NodePool").transform;
            _nodePoolRoot.SetParent(transform, false);
            _far = FarTerrain.Create(transform, Generator, c => _chunks.ContainsKey(c), _nodeDefs);
            if (Services.TryGet<WorldState>(out var ws)) ws.NodeRespawned += OnNodeRespawned;
            GameSettings.Changed += OnSettingsChanged;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
            if (Services.TryGet<WorldState>(out var ws)) ws.NodeRespawned -= OnNodeRespawned;
        }

        private void OnSettingsChanged(GameSettings s) => ApplySettings(s);

        public void ApplySettings(GameSettings s)
        {
            if (s == null) return;
            ViewDistanceChunks = Mathf.Clamp(s.viewDistanceChunks, 2, 6);
            var preset = GraphicsQuality.Get(s.quality);
            GrassDensity = preset.grassDensity;
            _lastCenter = new Vector2Int(int.MinValue, int.MinValue);

            // The far ring only pays off when the world extends well beyond the near ring (V2 worlds).
            int region = Generator != null ? Generator.Settings.regionSizeChunks : 0;
            FarEnabled = region <= 0 || region > 2 * (ViewDistanceChunks + 1) + 2;
            FarDistance = preset.farTerrain;
            if (_far != null)
            {
                if (FarEnabled)
                {
                    _far.SetRadius(FarDistance);
                    _far.SetTreeRadius(Mathf.Min(GraphicsQuality.FarTreeDistance(s.quality), FarDistance));
                }
                else
                {
                    _far.SetRadius(0f);
                    _far.SetTreeRadius(0f);
                    _far.Clear();
                }
            }
            float chunk = Generator != null ? Generator.Settings.chunkSize : 64f;
            float visible = FarEnabled ? FarDistance : (ViewDistanceChunks + 0.5f) * chunk;
            if (!Mathf.Approximately(visible, VisibleDistance))
            {
                VisibleDistance = visible;
                VisibleDistanceChanged?.Invoke(visible);
            }
        }

        private bool InRegion(Vector2Int c)
        {
            int n = Generator.Settings.regionSizeChunks;
            if (n <= 0) return true;
            int half = n / 2;
            // One ring of ocean chunks beyond the region keeps the horizon from ending abruptly.
            return c.x >= -half - 1 && c.x < half + 1 && c.y >= -half - 1 && c.y < half + 1;
        }

        private void Update()
        {
            if (Generator == null) return;
            CollectFinishedJobs(MaxBuildsPerFrame);
            if (FarEnabled && Focus != null) _far.Tick(Focus.position);
            _refreshTimer -= Time.unscaledDeltaTime;
            if (Focus == null || _refreshTimer > 0f) return;
            _refreshTimer = 0.25f;
            var center = WorldGenerator.ChunkCoord(Focus.position, Generator.Settings.chunkSize);
            if (center != _lastCenter)
            {
                _lastCenter = center;
                RefreshAround(center);
            }
            StartJobs();
        }

        private void RefreshAround(Vector2Int center)
        {
            int r = ViewDistanceChunks;
            // Unload chunks outside view distance + 1 (hysteresis avoids thrashing at borders).
            _scratch.Clear();
            foreach (var kv in _chunks)
            {
                var d = kv.Key - center;
                if (Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) > r + 1) _scratch.Add(kv.Key);
            }
            foreach (var c in _scratch) Unload(c);

            _queueSortBuf.Clear();
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                var c = new Vector2Int(center.x + dx, center.y + dz);
                if (!InRegion(c) || _chunks.ContainsKey(c) || _pending.ContainsKey(c)) continue;
                _queueSortBuf.Add(c);
            }
            // Nearest chunks first — sort into buffer then pour into queue (Dequeue is O(1) unlike RemoveAt(0)).
            _sortCenter = center;
            _queueSortBuf.Sort(_chunkSortCompare);
            _queue.Clear();
            foreach (var c in _queueSortBuf) _queue.Enqueue(c);
        }

        private void StartJobs()
        {
            while (_pending.Count < MaxConcurrentJobs && _queue.Count > 0)
            {
                var c = _queue.Dequeue();
                var gen = Generator;
                var defs = _nodeDefs;
                _pending[c] = Task.Run(() => ChunkData.Generate(gen, c, defs));
            }
        }

        private void CollectFinishedJobs(int maxBuilds)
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
                if (_lastCenter.x != int.MinValue)
                {
                    var d = c - _lastCenter;
                    if (Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) > ViewDistanceChunks + 1) continue; // player moved away
                }
                BuildChunk(task.Result);
                built++;
            }
        }

        private void BuildChunk(ChunkData data)
        {
            if (_chunks.ContainsKey(data.coord)) return;
            var chunk = _chunkPool.Count > 0 ? _chunkPool.Pop() : TerrainChunk.Create(transform);
            chunk.Build(data, Generator, _nodeDefs, this, GrassDensity, FarEnabled ? SkirtDepth : 0f);
            _chunks[data.coord] = chunk;
            _far?.NearChunkChanged(data.coord);
        }

        private void Unload(Vector2Int c)
        {
            if (!_chunks.TryGetValue(c, out var chunk)) return;
            _chunks.Remove(c);
            chunk.Release(this);
            _chunkPool.Push(chunk);
            _far?.NearChunkChanged(c);
        }

        /// <summary>Synchronously generates every chunk around a position (used while loading).</summary>
        public void LoadImmediate(Vector3 position, int radius)
        {
            var center = WorldGenerator.ChunkCoord(position, Generator.Settings.chunkSize);
            for (int dz = -radius; dz <= radius; dz++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                var c = new Vector2Int(center.x + dx, center.y + dz);
                if (!InRegion(c) || _chunks.ContainsKey(c)) continue;
                if (_pending.TryGetValue(c, out var t))
                {
                    _pending.Remove(c);
                    try { t.Wait(); }
                    catch (System.AggregateException ae) { Debug.LogException(ae.InnerException ?? ae); continue; }
                    if (!t.IsFaulted) BuildChunk(t.Result);
                    continue;
                }
                BuildChunk(ChunkData.Generate(Generator, c, _nodeDefs));
            }
            Physics.SyncTransforms();
        }

        /// <summary>Synchronously generates the distant LOD ring around a position (loading screen).</summary>
        public void LoadFarImmediate(Vector3 position)
        {
            if (FarEnabled && _far != null) _far.LoadImmediate(position);
        }

        /// <summary>Unloads everything (used when changing seed or returning to menu).</summary>
        public void Clear()
        {
            _scratch.Clear();
            _scratch.AddRange(_chunks.Keys);
            foreach (var c in _scratch) Unload(c);
            _queue.Clear();
            _pending.Clear();
            _far?.Clear();
            _lastCenter = new Vector2Int(int.MinValue, int.MinValue);
        }

        /// <summary>
        /// Regenerates every loaded chunk and prop mesh so edits to the WorldLook design asset show up
        /// (editor "Rebuild world" button). Chunks around the focus are rebuilt at once so nobody falls.
        /// </summary>
        public void RebuildAll()
        {
            PropMeshFactory.ClearCache();
            foreach (var kv in _pending) if (!kv.Value.IsCompleted) kv.Value.Wait();
            Clear();
            if (Focus != null)
            {
                LoadImmediate(Focus.position, 1);
                LoadFarImmediate(Focus.position);
            }
        }

        public bool IsChunkLoaded(Vector3 worldPos) => Generator != null && _chunks.ContainsKey(WorldGenerator.ChunkCoord(worldPos, Generator.Settings.chunkSize));

        public ResourceNode RentNode()
        {
            if (_nodePool.Count > 0)
            {
                var n = _nodePool.Pop();
                n.gameObject.SetActive(true);
                return n;
            }
            var go = new GameObject("Node");
            return go.AddComponent<ResourceNode>();
        }

        public void ReturnNode(ResourceNode node)
        {
            if (node == null) return;
            node.gameObject.SetActive(false);
            node.transform.SetParent(_nodePoolRoot, false);
            _nodePool.Push(node);
        }

        private void OnNodeRespawned(long key)
        {
            foreach (var kv in _chunks)
            {
                var n = kv.Value.FindNode(key);
                if (n != null)
                {
                    n.Respawn();
                    return;
                }
            }
            FloatingIslands.RespawnNode(key);
        }
    }
}
