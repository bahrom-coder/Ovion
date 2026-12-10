using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Spawns, updates, despawns and pools all creatures. Spawning is biome- and time-aware
    /// (skeletons only at night, wolves more common at night) and never happens near campfires.
    /// </summary>
    public sealed class CreatureManager : MonoBehaviour
    {
        public static CreatureManager Instance { get; private set; }

        public int MaxHostiles = 9;
        public int MaxHostilesNight = 13;
        public int MaxAnimals = 8;
        public float SpawnMinDistance = 26f;
        public float SpawnMaxDistance = 55f;
        public float DespawnDistance = 90f;
        public bool SpawningEnabled = true;

        private readonly List<Creature> _active = new List<Creature>();
        private readonly Dictionary<string, Stack<Creature>> _pool = new Dictionary<string, Stack<Creature>>();
        private readonly List<CreatureDefinition> _candidates = new List<CreatureDefinition>();
        private readonly List<float> _weights = new List<float>();
        private WorldGenerator _gen;
        private ContentDatabase _db;
        private WorldStreamer _streamer;
        private float _thinkTimer;
        private float _spawnTimer = 3f;

        public IReadOnlyList<Creature> Active => _active;

        public void Initialize(WorldGenerator gen, ContentDatabase db, WorldStreamer streamer)
        {
            Instance = this;
            _gen = gen;
            _db = db;
            _streamer = streamer;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _thinkTimer -= dt;
            bool think = _thinkTimer <= 0f;
            if (think) _thinkTimer = 0.2f;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var c = _active[i];
                if (c == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }
                if (think) c.Think(0.2f);
                c.Tick(dt, _gen);
                if (c.ReadyToRecycle) Recycle(i);
            }
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = 2.5f;
                DespawnFar();
                if (SpawningEnabled) TrySpawn();
            }
        }

        private void DespawnFar()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var c = _active[i];
                if (PlayerRegistry.GetNearestAlive(c.transform.position, DespawnDistance) == null && PlayerRegistry.All.Count > 0)
                    Recycle(i);
            }
        }

        private void TrySpawn()
        {
            var player = PlayerRegistry.LocalPlayer;
            if (player == null || !player.Vitals.IsAlive || _db == null || _gen == null) return;
            // Don't spawn world creatures while player is underground (dungeon)
            float playerSurface = _gen.GetHeight(player.transform.position.x, player.transform.position.z);
            if (player.transform.position.y < playerSurface - 5f) return;
            bool night = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
            int hostiles = 0, animals = 0;
            foreach (var c in _active)
            {
                if (c.State == CreatureState.Dead) continue;
                if (c.Enemy != null) hostiles++; else animals++;
            }
            bool wantHostile = hostiles < (night ? MaxHostilesNight : MaxHostiles);
            bool wantAnimal = animals < MaxAnimals;
            if (!wantHostile && !wantAnimal) return;
            bool spawnHostile = wantHostile && (!wantAnimal || Random.value < (night ? 0.75f : 0.5f));

            // Find a valid spot on land in a loaded chunk.
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(SpawnMinDistance, SpawnMaxDistance);
                Vector3 p = player.transform.position + new Vector3(r.x, 0f, r.y);
                if (!_gen.InsideRegion(p.x, p.z, 8f)) continue;
                if (_streamer != null && !_streamer.IsChunkLoaded(p)) continue;
                float h = _gen.GetHeight(p.x, p.z);
                if (h < _gen.SeaLevel + 0.5f) continue;
                if (spawnHostile && EnvironmentQuery.NearHeatSource(p, 14f)) continue; // campfires keep monsters away
                Biome biome = _gen.GetBiome(p.x, p.z, h);
                var def = PickDefinition(biome, spawnHostile, night);
                if (def == null) continue;
                int group = Random.Range(1, Mathf.Max(1, def.maxGroupSize) + 1);
                for (int g = 0; g < group; g++)
                {
                    Vector2 o = Random.insideUnitCircle * 3f;
                    Vector3 gp = p + new Vector3(o.x, 0f, o.y);
                    gp.y = _gen.GetHeight(gp.x, gp.z);
                    if (gp.y < _gen.SeaLevel) continue;
                    Spawn(def, gp);
                }
                return;
            }
        }

        private CreatureDefinition PickDefinition(Biome biome, bool hostile, bool night)
        {
            _candidates.Clear();
            _weights.Clear();
            float total = 0f;
            if (hostile)
            {
                foreach (var e in _db.enemies) Consider(e, biome, night, ref total);
            }
            else
            {
                foreach (var a in _db.animals) Consider(a, biome, night, ref total);
            }
            if (total <= 0f) return null;
            float roll = Random.value * total;
            for (int i = 0; i < _candidates.Count; i++)
            {
                roll -= _weights[i];
                if (roll <= 0f) return _candidates[i];
            }
            return _candidates[_candidates.Count - 1];
        }

        private void Consider(CreatureDefinition d, Biome biome, bool night, ref float total)
        {
            if (d == null || !d.biomes.Contains(biome)) return;
            float w = d.spawnWeight * (night ? d.nightMultiplier : d.dayMultiplier);
            if (w <= 0f) return;
            _candidates.Add(d);
            _weights.Add(w);
            total += w;
        }

        public Creature Spawn(CreatureDefinition def, Vector3 position)
        {
            if (def == null) return null;
            Creature c = null;
            if (_pool.TryGetValue(def.id, out var stack))
            {
                while (stack.Count > 0 && c == null) c = stack.Pop();
            }
            if (c == null) c = Creature.CreateNew(def, transform);
            c.Spawn(position, Random.Range(0f, 360f));
            _active.Add(c);
            return c;
        }

        private void Recycle(int index)
        {
            var c = _active[index];
            _active.RemoveAt(index);
            if (c == null) return;
            c.gameObject.SetActive(false);
            if (!_pool.TryGetValue(c.Definition.id, out var stack))
            {
                stack = new Stack<Creature>();
                _pool[c.Definition.id] = stack;
            }
            stack.Push(c);
        }

        public void DespawnAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Recycle(i);
        }
    }
}
