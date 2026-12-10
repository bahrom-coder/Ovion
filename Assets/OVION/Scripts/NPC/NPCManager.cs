using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Spawns and manages NPCs in the world. Places NPCs at biome-appropriate locations near the player
    /// spawn point. Each NPC definition is instantiated once per village cluster.
    /// </summary>
    public sealed class NPCManager : MonoBehaviour
    {
        private readonly List<NPC> _npcs = new List<NPC>();
        private WorldGenerator _world;
        private List<NPCDefinition> _defs;
        private Transform _root;

        public void Initialize(WorldGenerator world, List<NPCDefinition> defs, Vector3 spawnPoint)
        {
            _world = world;
            _defs = defs ?? new List<NPCDefinition>();
            _root = new GameObject("NPCs").transform;
            _root.SetParent(transform, false);
            SpawnVillage(spawnPoint);
        }

        private void SpawnVillage(Vector3 spawnPoint)
        {
            if (_defs == null || _world == null) return;
            int placed = 0;
            foreach (var def in _defs)
            {
                if (def == null) continue;
                Vector3 pos = FindSpawnPosition(spawnPoint, def, placed);
                if (pos == Vector3.zero) continue;
                var npc = NPC.CreateAt(def, pos, _root);
                _npcs.Add(npc);
                // Attach a random quest to some NPCs
                if (placed < QuestGiver.QuestPool.Length && Random.value > 0.4f)
                {
                    var qg = npc.gameObject.AddComponent<QuestGiver>();
                    var quest = new QuestData();
                    var template = QuestGiver.QuestPool[placed % QuestGiver.QuestPool.Length];
                    quest.id = template.id; quest.title = template.title; quest.description = template.description;
                    quest.collectItemId = template.collectItemId; quest.collectCount = template.collectCount;
                    quest.rewardItemId = template.rewardItemId; quest.rewardCount = template.rewardCount;
                    quest.rewardXp = template.rewardXp;
                    qg.Initialize(npc, quest);
                }
                placed++;
            }
            SpawnSettlementBuildings(spawnPoint);
        }

        /// <summary>Procedurally places simple houses around the village center.</summary>
        private void SpawnSettlementBuildings(Vector3 center)
        {
            var db = ContentDatabase.Active;
            if (db == null || _world == null) return;

            var wallDef = db.GetBuildingPiece("wooden_wall");
            var floorDef = db.GetBuildingPiece("wooden_floor");
            var roofDef = db.GetBuildingPiece("wooden_roof");
            if (wallDef == null || floorDef == null) return;

            var buildRoot = new GameObject("Settlement").transform;
            buildRoot.SetParent(_root, false);

            // Place 4 simple houses in a ring around village center
            for (int h = 0; h < 4; h++)
            {
                float angle = h * 90f + 22.5f;
                float dist = 18f + h * 4f;
                float rad = angle * Mathf.Deg2Rad;
                float hx = center.x + Mathf.Cos(rad) * dist;
                float hz = center.z + Mathf.Sin(rad) * dist;
                float hy = _world.GetHeight(hx, hz);
                if (hy < _world.SeaLevel + 0.5f) continue;
                Vector3 houseOrigin = new Vector3(hx, hy, hz);
                BuildSimpleHouse(houseOrigin, angle, wallDef, floorDef, roofDef, buildRoot);
            }
        }

        private static void BuildSimpleHouse(Vector3 origin, float yaw, BuildingPieceDefinition wallDef,
            BuildingPieceDefinition floorDef, BuildingPieceDefinition roofDef, Transform parent)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            float w = 2f;

            // 2×2 floor
            for (int x = -1; x <= 0; x++)
                for (int z = -1; z <= 0; z++)
                {
                    var offset = rot * new Vector3((x + 0.5f) * w, 0, (z + 0.5f) * w);
                    var bp = BuildingPiece.Create(floorDef, origin + offset, yaw);
                    if (bp != null) bp.transform.SetParent(parent, true);
                }

            // 4 walls
            var wallLocalOffsets = new Vector3[] {
                new Vector3(0,  0,  w), new Vector3(0,  0, -w),
                new Vector3( w, 0, 0), new Vector3(-w, 0,  0)
            };
            float[] wallYaws = { yaw, yaw, yaw + 90f, yaw + 90f };
            for (int i = 0; i < 4; i++)
            {
                var offset = rot * wallLocalOffsets[i];
                var bp = BuildingPiece.Create(wallDef, origin + offset + Vector3.up * 1.25f, wallYaws[i]);
                if (bp != null) bp.transform.SetParent(parent, true);
            }

            // Roof
            if (roofDef != null)
            {
                var bp = BuildingPiece.Create(roofDef, origin + Vector3.up * 2.8f, yaw);
                if (bp != null) bp.transform.SetParent(parent, true);
            }
        }

        private Vector3 FindSpawnPosition(Vector3 center, NPCDefinition def, int offset)
        {
            float angle = offset * 45f + Random.Range(-15f, 15f);
            float dist = 25f + offset * 5f + Random.Range(-5f, 5f);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float rad = (angle + attempt * 30f) * Mathf.Deg2Rad;
                float x = center.x + Mathf.Cos(rad) * dist;
                float z = center.z + Mathf.Sin(rad) * dist;
                float y = _world.GetHeight(x, z);
                if (y < _world.SeaLevel + 0.5f) continue;
                Biome b = _world.GetBiome(x, z);
                if (def.preferredBiome == b || def.preferredBiome == Biome.Grassland) return new Vector3(x, y + 0.05f, z);
            }
            return Vector3.zero;
        }

        public void Shutdown()
        {
            foreach (var n in _npcs) if (n != null) Destroy(n.gameObject);
            _npcs.Clear();
        }
    }
}
