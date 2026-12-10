using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    // -------------------------------------------------------------------------
    // Per-floor data
    // -------------------------------------------------------------------------
    public sealed class DungeonFloor
    {
        public readonly int FloorNumber;      // 1-based
        public readonly List<RectInt> Rooms = new List<RectInt>();
        public Transform Root;
        public bool IsBuilt;

        public DungeonFloor(int number) { FloorNumber = number; }

        // World-space centre of a room
        public Vector3 RoomCenter(int idx, float tileSize) =>
            Root.position + new Vector3(
                (Rooms[idx].x + Rooms[idx].width  * 0.5f) * tileSize, 0.5f,
                (Rooms[idx].y + Rooms[idx].height * 0.5f) * tileSize);
    }

    // -------------------------------------------------------------------------
    // Staircase interactable
    // -------------------------------------------------------------------------
    [RequireComponent(typeof(Collider))]
    public sealed class DungeonStairs : MonoBehaviour, IInteractable
    {
        public DungeonGenerator Generator;
        public bool GoDown;   // false = go up

        private void Awake() { GetComponent<Collider>().isTrigger = true; }

        public string GetPrompt(IInteractor _) =>
            GoDown ? "[E] Descend deeper (next floor)" : "[E] Ascend (previous floor)";

        public void Interact(IInteractor interactor)
        {
            if (GoDown) Generator.DescendFloor(interactor.Root);
            else        Generator.AscendFloor(interactor.Root);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            Interact(other.GetComponent<IInteractor>() ??
                     other.GetComponentInParent<IInteractor>());
        }
    }

    // -------------------------------------------------------------------------
    // Main generator
    // -------------------------------------------------------------------------
    /// <summary>
    /// Multi-floor procedural dungeon.
    /// Each floor has BSP-split rooms, floor-specific enemies and loot.
    /// Every 10th floor is a boss floor (single large room, powerful boss).
    /// Floors connect via DungeonStairs triggers.
    /// </summary>
    public sealed class DungeonGenerator : MonoBehaviour
    {
        [Header("Floor size")]
        public int width         = 28;
        public int height        = 28;
        public int minRoomSize   = 5;
        public int maxRoomSize   = 11;
        public float floorGap    = 10f;   // vertical metres between floors
        public float firstDepth  = -18f;  // Y of floor 1 relative to entrance

        [Header("Content")]
        public int   enemiesPerRoom = 2;
        public float chestChance    = 0.4f;
        public int   bossInterval   = 10;  // boss every N floors

        public bool IsGenerated       { get; private set; }
        public int  CurrentFloor      { get; private set; } = 1;
        public int  DeepestGenerated  { get; private set; } = 0;

        private readonly List<DungeonFloor> _floors = new List<DungeonFloor>();
        private Vector3    _entrancePos;
        private WorldGenerator  _world;
        private ContentDatabase _db;
        private Transform       _dungeonRoot;

        // ---- gem loot tables per tier ------------------------------------------
        // Each entry: itemId, weight (relative), min count, max count
        private struct GemEntry { public string id; public float weight; public int min, max; }

        private static readonly GemEntry[][] TierGems =
        {
            // tier 0 (floor 1–9): common gems
            new[] {
                new GemEntry { id="ruby",       weight=40, min=1, max=2 },
                new GemEntry { id="sapphire",   weight=40, min=1, max=2 },
                new GemEntry { id="topaz",      weight=30, min=1, max=2 },
                new GemEntry { id="crystal",    weight=50, min=1, max=3 },
            },
            // tier 1 (floor 11–19): medium gems
            new[] {
                new GemEntry { id="emerald",    weight=35, min=1, max=2 },
                new GemEntry { id="amethyst",   weight=35, min=1, max=2 },
                new GemEntry { id="ruby",       weight=25, min=1, max=3 },
                new GemEntry { id="sapphire",   weight=25, min=1, max=3 },
                new GemEntry { id="mana_shard", weight=20, min=1, max=2 },
            },
            // tier 2 (floor 21–29): rare gems
            new[] {
                new GemEntry { id="black_opal", weight=30, min=1, max=2 },
                new GemEntry { id="soul_gem",   weight=20, min=1, max=1 },
                new GemEntry { id="amethyst",   weight=25, min=2, max=3 },
                new GemEntry { id="emerald",    weight=25, min=2, max=3 },
                new GemEntry { id="mana_shard", weight=30, min=1, max=3 },
            },
            // tier 3+ (floor 31+): legendary
            new[] {
                new GemEntry { id="void_shard", weight=15, min=1, max=1 },
                new GemEntry { id="soul_gem",   weight=20, min=1, max=2 },
                new GemEntry { id="black_opal", weight=25, min=1, max=2 },
                new GemEntry { id="amethyst",   weight=20, min=2, max=4 },
                new GemEntry { id="mana_shard", weight=30, min=2, max=4 },
            },
        };

        // ---- enemy pools per tier (each floor range of bossInterval) ----------
        // tier = (floorNumber - 1) / bossInterval
        private static readonly string[][] TierEnemies =
        {
            new[] { "slime",       "goblin"    },   // tier 0: floors 1–9
            new[] { "goblin",      "skeleton"  },   // tier 1: floors 11–19
            new[] { "skeleton",    "forest_wolf" }, // tier 2: floors 21–29
            new[] { "skeleton",    "skeleton"  },   // tier 3+: floors 31+
        };

        private static readonly string[] TierBossNames =
        {
            "Goblin Warchief",
            "Skeleton King",
            "Death Knight",
            "Ancient Lich",
        };

        // =====================================================================
        public void Generate(Vector3 entranceWorldPos, WorldGenerator world, ContentDatabase db)
        {
            if (IsGenerated) return;
            _entrancePos  = entranceWorldPos;
            _world        = world;
            _db           = db;
            _dungeonRoot  = new GameObject("Dungeon_Root").transform;
            _dungeonRoot.SetParent(transform, false);

            BuildFloor(1);
            IsGenerated   = true;
            CurrentFloor  = 1;
            GameEvents.Notify("You enter the dungeon...  [Floor 1]", GameEvents.WarnColor);
        }

        // =====================================================================
        public void DescendFloor(Transform player)
        {
            int next = CurrentFloor + 1;
            if (DeepestGenerated < next) BuildFloor(next);
            TeleportToFloor(player, next, toStart: true);
            CurrentFloor = next;
            string tag = IsBossFloor(next) ? " <color=#ff5555>[BOSS FLOOR]</color>" : "";
            GameEvents.Notify($"Floor {next}{tag}", GameEvents.WarnColor);
        }

        public void AscendFloor(Transform player)
        {
            if (CurrentFloor <= 1) { GameEvents.Notify("You exit the dungeon.", GameEvents.InfoColor); return; }
            int prev = CurrentFloor - 1;
            TeleportToFloor(player, prev, toStart: false);
            CurrentFloor = prev;
            GameEvents.Notify($"Floor {prev}", GameEvents.InfoColor);
        }

        // =====================================================================
        private void BuildFloor(int floorNum)
        {
            var floor = new DungeonFloor(floorNum);
            _floors.Add(floor);

            float yOffset = firstDepth - (floorNum - 1) * floorGap;
            var floorRoot = new GameObject($"Floor_{floorNum}").transform;
            floorRoot.SetParent(_dungeonRoot, false);
            floorRoot.position = _entrancePos + new Vector3(0, yOffset, 0);
            floor.Root = floorRoot;

            if (IsBossFloor(floorNum))
                BuildBossLayout(floor);
            else
                BSPSplit(floor, new RectInt(0, 0, width, height), 4);

            BuildGeometry(floor);
            SpawnContent(floor);
            PlaceStairs(floor, floorNum);
            DeepestGenerated = Mathf.Max(DeepestGenerated, floorNum);
            floor.IsBuilt = true;
        }

        // =====================================================================  BSP
        private void BSPSplit(DungeonFloor floor, RectInt area, int depth)
        {
            if (depth <= 0 || area.width <= minRoomSize * 2 || area.height <= minRoomSize * 2)
            {
                int rw = Random.Range(minRoomSize, Mathf.Min(maxRoomSize, area.width  - 1));
                int rh = Random.Range(minRoomSize, Mathf.Min(maxRoomSize, area.height - 1));
                int rx = area.x + Random.Range(1, Mathf.Max(1, area.width  - rw - 1));
                int ry = area.y + Random.Range(1, Mathf.Max(1, area.height - rh - 1));
                floor.Rooms.Add(new RectInt(rx, ry, rw, rh));
                return;
            }
            bool splitH = area.height > area.width;
            if (splitH)
            {
                int s = Random.Range(area.yMin + minRoomSize, area.yMax - minRoomSize);
                BSPSplit(floor, new RectInt(area.x, area.y, area.width, s - area.y), depth - 1);
                BSPSplit(floor, new RectInt(area.x, s,      area.width, area.yMax - s), depth - 1);
            }
            else
            {
                int s = Random.Range(area.xMin + minRoomSize, area.xMax - minRoomSize);
                BSPSplit(floor, new RectInt(area.x, area.y, s - area.x, area.height), depth - 1);
                BSPSplit(floor, new RectInt(s,      area.y, area.xMax - s, area.height), depth - 1);
            }
        }

        private void BuildBossLayout(DungeonFloor floor)
        {
            // Single large room in the centre
            int rw = width  - 4;
            int rh = height - 4;
            floor.Rooms.Add(new RectInt(2, 2, rw, rh));
        }

        // =====================================================================  Geometry
        private void BuildGeometry(DungeonFloor floor)
        {
            float tileSize = 2f;
            int   tier     = FloorTier(floor.FloorNumber);
            bool  isBoss   = IsBossFloor(floor.FloorNumber);

            Color wallColor  = isBoss ? new Color(0.5f, 0.1f, 0.1f) : WallColor(tier);
            Color floorColor = isBoss ? new Color(0.3f, 0.05f, 0.05f) : FloorColor(tier);

            foreach (var room in floor.Rooms)
            {
                for (int x = room.x; x < room.xMax; x++)
                    for (int z = room.y; z < room.yMax; z++)
                        CreateTile(floor.Root, "floor", new Vector3(x * tileSize, 0, z * tileSize), Quaternion.identity, floorColor);

                for (int x = room.x - 1; x <= room.xMax; x++)
                {
                    WallTile(floor, x, room.y - 1, tileSize, wallColor, false);
                    WallTile(floor, x, room.yMax,  tileSize, wallColor, false);
                }
                for (int z = room.y; z < room.yMax; z++)
                {
                    WallTile(floor, room.x - 1, z, tileSize, wallColor, true);
                    WallTile(floor, room.xMax,  z, tileSize, wallColor, true);
                }
            }
        }

        private void WallTile(DungeonFloor f, int x, int z, float ts, Color c, bool rot)
        {
            CreateTile(f.Root, "wall",
                new Vector3(x * ts, 0, z * ts),
                rot ? Quaternion.Euler(0, 90, 0) : Quaternion.identity, c);
        }

        private void CreateTile(Transform parent, string type, Vector3 lp, Quaternion rot, Color col)
        {
            bool isWall = type == "wall";
            var go = GameObject.CreatePrimitive(isWall ? PrimitiveType.Cube : PrimitiveType.Quad);
            go.name = type;
            go.layer = Layers.Building;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp + (isWall ? new Vector3(0, 1.25f, 0) : Vector3.zero);
            go.transform.localRotation = isWall ? rot : Quaternion.Euler(-90, 0, 0);
            go.transform.localScale    = isWall ? new Vector3(2f, 2.5f, 0.3f) : Vector3.one * 2f;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mr.sharedMaterial.color = col;
            }
        }

        // =====================================================================  Stairs
        private void PlaceStairs(DungeonFloor floor, int floorNum)
        {
            if (floor.Rooms.Count == 0) return;
            float ts = 2f;

            // Stairs UP in first room (except floor 1)
            if (floorNum > 1)
            {
                Vector3 upPos = floor.RoomCenter(0, ts) + new Vector3(-1f, 0, 0);
                MakeStairs(floor.Root, upPos, goDown: false);
            }

            // Stairs DOWN in last room
            Vector3 downPos = floor.RoomCenter(floor.Rooms.Count - 1, ts) + new Vector3(1f, 0, 0);
            MakeStairs(floor.Root, downPos, goDown: true);
        }

        private void MakeStairs(Transform parent, Vector3 localPos, bool goDown)
        {
            var go  = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = goDown ? "Stairs_Down" : "Stairs_Up";
            go.layer = Layers.Building;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * 0.5f;
            go.transform.localScale    = new Vector3(1.2f, 0.5f, 1.2f);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mr.sharedMaterial.color = goDown ? new Color(0.9f, 0.5f, 0.1f) : new Color(0.4f, 0.8f, 1f);
            }
            var col = go.GetComponent<Collider>();
            if (col != null) { Object.Destroy(col); }
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius    = 1.4f;
            var stairs = go.AddComponent<DungeonStairs>();
            stairs.Generator = this;
            stairs.GoDown    = goDown;
        }

        // =====================================================================  Content
        private void SpawnContent(DungeonFloor floor)
        {
            if (_db == null) return;
            if (IsBossFloor(floor.FloorNumber)) { SpawnBoss(floor); return; }
            SpawnTraps(floor);

            int roomCount = floor.Rooms.Count;
            int tier      = FloorTier(floor.FloorNumber);
            // Floor-local difficulty: how far through this tier (0–1)
            int floorInTier = ((floor.FloorNumber - 1) % bossInterval);
            float progress  = (bossInterval > 1) ? (float)floorInTier / (bossInterval - 1) : 0f;

            for (int ri = 0; ri < roomCount; ri++)
            {
                Vector3 center = floor.RoomCenter(ri, 2f);
                var room = floor.Rooms[ri];

                var enemy = PickEnemy(tier, ri, roomCount);
                if (enemy != null)
                {
                    int count = enemiesPerRoom + Mathf.FloorToInt(progress * 2f);
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 pos = center + new Vector3(
                            Random.Range(-room.width  * 0.9f, room.width  * 0.9f),
                            0,
                            Random.Range(-room.height * 0.9f, room.height * 0.9f));
                        var c = Creature.CreateNew(enemy, floor.Root);
                        c.Spawn(pos, Random.Range(0f, 360f));
                        // Scale up per tier and per progress
                        float hm = 1f + tier * 0.5f + progress * 0.4f;
                        float dm = 1f + tier * 0.3f + progress * 0.2f;
                        if (hm > 1.01f || dm > 1.01f) c.ScaleStats(hm, dm);
                    }
                }

                // Loot
                if (Random.value < chestChance + progress * 0.2f)
                {
                    int gold = Random.Range(
                        10 + tier * 15 + Mathf.RoundToInt(progress * 20f),
                        40 + tier * 30 + Mathf.RoundToInt(progress * 50f));
                    WorldItem.Spawn(new ItemStack("gold_coin", gold), center)?.Throw(Vector3.up * 2f);

                    // Gem drop
                    SpawnGem(floor.FloorNumber, center + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)));
                }

                // Scattered gems on floor (rare)
                if (Random.value < 0.18f + tier * 0.07f)
                    SpawnGem(floor.FloorNumber, center + Random.insideUnitSphere * 2f);
            }
        }

        private void SpawnTraps(DungeonFloor floor)
        {
            int tier = FloorTier(floor.FloorNumber);
            float ts = 2f;
            int trapCount = Mathf.Min(floor.Rooms.Count - 1, 2 + tier);
            for (int t = 0; t < trapCount; t++)
            {
                int ri = Random.Range(1, floor.Rooms.Count);
                Vector3 center = floor.RoomCenter(ri, ts);
                Vector3 offset = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f));
                TrapType trapType = tier >= 2 ? TrapType.PoisonGas
                                  : tier >= 1 ? (Random.value > 0.5f ? TrapType.ArrowTrap : TrapType.SpikeTrap)
                                  : TrapType.SpikeTrap;
                DungeonTrap.Create(center + offset, trapType, floor.Root);
            }
            // Ore nodes on deeper floors
            if (tier >= 1 && floor.Rooms.Count > 2)
            {
                string oreId = tier >= 3 ? "gem_ore" : tier >= 2 ? "gold_ore" : "iron_ore";
                Vector3 orePos = floor.RoomCenter(Random.Range(0, floor.Rooms.Count), ts) + Vector3.right * 2f;
                OreNode.CreateAt(orePos, oreId);
            }
        }

        private void SpawnBoss(DungeonFloor floor)
        {
            if (floor.Rooms.Count == 0) return;
            Vector3 center = floor.RoomCenter(0, 2f);
            int tier = FloorTier(floor.FloorNumber);

            // Pick the hardest available enemy as boss base
            string[] pool = TierEnemies[Mathf.Min(tier, TierEnemies.Length - 1)];
            EnemyDefinition bossDef = null;
            for (int i = pool.Length - 1; i >= 0; i--)
            {
                bossDef = _db.GetEnemy(pool[i]);
                if (bossDef != null) break;
            }
            bossDef = bossDef ?? (_db.enemies.Count > 0 ? _db.enemies[0] : null);
            if (bossDef == null) return;

            // Boss stats scale per tier
            float hm = 3f + tier * 1.5f;
            float dm = 2f + tier * 0.8f;

            var boss = Creature.CreateNew(bossDef, floor.Root);
            boss.Spawn(center, 0f);
            boss.ScaleStats(hm, dm);
            string bossName = tier < TierBossNames.Length ? TierBossNames[tier] : $"Ancient Boss (Floor {floor.FloorNumber})";
            boss.gameObject.name = bossName;
            boss.transform.localScale = Vector3.one * (1.4f + tier * 0.15f);

            // Add 2–3 minions
            string minionId = pool[0];
            var minionDef = _db.GetEnemy(minionId);
            if (minionDef != null)
            {
                for (int m = 0; m < 3; m++)
                {
                    Vector3 mp = center + new Vector3(Random.Range(-5f, 5f), 0, Random.Range(-5f, 5f));
                    var minion = Creature.CreateNew(minionDef, floor.Root);
                    minion.Spawn(mp, Random.Range(0f, 360f));
                    minion.ScaleStats(1f + tier * 0.4f, 1f + tier * 0.2f);
                }
            }

            // Boss loot (scales per tier)
            int gold = Random.Range(80 + tier * 40, 160 + tier * 80);
            WorldItem.Spawn(new ItemStack("gold_coin", gold), center + Vector3.right)?.Throw(Vector3.up * 3f);

            var lootTable = new[] { "magic_sword", "iron_armor", "mana_shard", "iron_helmet", "iron_boots" };
            int drops = 2 + tier;
            for (int d = 0; d < drops && d < lootTable.Length; d++)
            {
                if (_db.GetItem(lootTable[d]) == null) continue;
                WorldItem.Spawn(new ItemStack(lootTable[d], 1),
                    center + Random.insideUnitSphere * 2f)?.Throw(Vector3.up * 2f);
            }

            // Boss guaranteed gem drops (more per tier)
            int gemDrops = 3 + tier * 2;
            for (int g = 0; g < gemDrops; g++)
                SpawnGem(floor.FloorNumber, center + Random.insideUnitSphere * 3f, guaranteed: true);

            // Gem Shrine in boss room (placed after boss is defeated trigger — always present)
            var shrineGo = new GameObject("GemShrine");
            shrineGo.transform.SetParent(floor.Root, false);
            shrineGo.transform.localPosition = center + new Vector3(3f, 0, 3f);
            shrineGo.AddComponent<SphereCollider>().radius = 1.5f;
            shrineGo.AddComponent<GemShrine>();

            GameEvents.Notify($"<color=#ff4444>BOSS: {bossName}</color>  Floor {floor.FloorNumber}", GameEvents.WarnColor);
        }

        // =====================================================================  Helpers
        private void SpawnGem(int floorNum, Vector3 worldPos, bool guaranteed = false)
        {
            if (_db == null) return;
            int tier = Mathf.Min(FloorTier(floorNum), TierGems.Length - 1);
            var table = TierGems[tier];

            // Weighted random pick
            float total = 0f;
            foreach (var e in table) total += e.weight;
            float roll = Random.Range(0f, total);
            float acc  = 0f;
            GemEntry picked = table[0];
            foreach (var e in table)
            {
                acc += e.weight;
                if (roll <= acc) { picked = e; break; }
            }

            if (_db.GetItem(picked.id) == null) return;
            int count = Random.Range(picked.min, picked.max + 1);
            var wi = WorldItem.Spawn(new ItemStack(picked.id, count), worldPos);
            wi?.Throw(Vector3.up * (guaranteed ? 3f : 1.8f));
        }

        private EnemyDefinition PickEnemy(int tier, int roomIdx, int totalRooms)
        {
            var pool = TierEnemies[Mathf.Min(tier, TierEnemies.Length - 1)];
            // Alternate between pool entries per room
            string id = pool[roomIdx % pool.Length];
            var def = _db.GetEnemy(id);
            if (def != null) return def;
            foreach (var fallback in pool) { def = _db.GetEnemy(fallback); if (def != null) return def; }
            return _db.enemies.Count > 0 ? _db.enemies[0] : null;
        }

        private void TeleportToFloor(Transform player, int floorNum, bool toStart)
        {
            if (player == null) return;
            var floor = GetFloor(floorNum);
            if (floor == null || floor.Rooms.Count == 0) return;
            int roomIdx = toStart ? 0 : floor.Rooms.Count - 1;
            player.position = floor.RoomCenter(roomIdx, 2f) + new Vector3(0, 0.5f, 0);
        }

        private DungeonFloor GetFloor(int num)
        {
            foreach (var f in _floors) if (f.FloorNumber == num) return f;
            return null;
        }

        public static bool IsBossFloor(int floorNum) => floorNum % 10 == 0;
        private static int  FloorTier(int floorNum)  => (floorNum - 1) / 10;

        // =====================================================================  Colors
        private static Color WallColor(int tier)
        {
            if (tier == 0) return new Color(0.35f, 0.3f,  0.25f);
            if (tier == 1) return new Color(0.3f,  0.28f, 0.35f);
            if (tier == 2) return new Color(0.25f, 0.3f,  0.28f);
            return new Color(0.2f, 0.18f, 0.22f);
        }

        private static Color FloorColor(int tier)
        {
            if (tier == 0) return new Color(0.28f, 0.24f, 0.2f);
            if (tier == 1) return new Color(0.22f, 0.2f,  0.28f);
            if (tier == 2) return new Color(0.18f, 0.24f, 0.22f);
            return new Color(0.15f, 0.13f, 0.18f);
        }
    }
}
