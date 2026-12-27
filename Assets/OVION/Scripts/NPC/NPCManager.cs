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
            var doorDef = db.GetBuildingPiece("wooden_door");
            var roofDef = db.GetBuildingPiece("wooden_roof");
            if (wallDef == null || floorDef == null) return;

            var buildRoot = new GameObject("Settlement").transform;
            buildRoot.SetParent(_root, false);

            // Place 4 cozy cottages arranged on a village ring facing the square
            for (int h = 0; h < 4; h++)
            {
                float bestAngle = h * 90f + 22.5f;
                float bestScore = float.MaxValue;
                Vector3 bestOrigin = Vector3.zero;
                for (int c = -1; c <= 1; c++)
                {
                    float a = h * 90f + 22.5f + c * 11f;
                    float dist = 19f + h * 3.5f;
                    float rad = a * Mathf.Deg2Rad;
                    float hx = center.x + Mathf.Cos(rad) * dist;
                    float hz = center.z + Mathf.Sin(rad) * dist;
                    float hy = _world.GetHeight(hx, hz);
                    if (hy < _world.SeaLevel + 0.8f) continue;

                    float minY = hy, maxY = hy;
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            float cy = _world.GetHeight(hx + sx * 2.1f, hz + sz * 2.1f);
                            if (cy < minY) minY = cy;
                            if (cy > maxY) maxY = cy;
                        }
                    float slope = maxY - minY;
                    if (slope < bestScore)
                    {
                        bestScore = slope;
                        bestAngle = Mathf.Atan2(center.x - hx, center.z - hz) * Mathf.Rad2Deg;
                        // Anchor the floor just below high corner so terrain stays clear inside while foundation fills any downhill edge.
                        bestOrigin = new Vector3(hx, Mathf.Max(hy, maxY - 0.18f), hz);
                    }
                }
                if (bestScore < float.MaxValue)
                    BuildSimpleHouse(bestOrigin, bestAngle, wallDef, floorDef, doorDef, roofDef, buildRoot);
            }
        }

        private static void BuildSimpleHouse(Vector3 origin, float yaw, BuildingPieceDefinition wallDef,
            BuildingPieceDefinition floorDef, BuildingPieceDefinition doorDef, BuildingPieceDefinition roofDef, Transform parent)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            float w = 2f;

            // Stone foundation plinth prevents corners from floating on hilly terrain.
            AddFoundationPlinth(origin, yaw, parent);

            // 2x2 ground floor (local y = 0 .. 0.2)
            for (int x = -1; x <= 0; x++)
                for (int z = -1; z <= 0; z++)
                {
                    var offset = rot * new Vector3((x + 0.5f) * w, 0, (z + 0.5f) * w);
                    var bp = BuildingPiece.Create(floorDef, origin + offset, yaw);
                    if (bp != null) bp.transform.SetParent(parent, true);
                }

            // Full 4m x 4m perimeter: 2 wall segments (or 1 door + 1 wall on the front) per side, grounded at y = 0.
            var frontLeft = rot * new Vector3(-1f, 0f, w);
            var frontRight = rot * new Vector3(1f, 0f, w);
            var frontDoor = BuildingPiece.Create(doorDef != null ? doorDef : wallDef, origin + frontLeft, yaw);
            if (frontDoor != null) frontDoor.transform.SetParent(parent, true);
            var frontWall = BuildingPiece.Create(wallDef, origin + frontRight, yaw);
            if (frontWall != null) frontWall.transform.SetParent(parent, true);

            for (int s = -1; s <= 1; s += 2)
            {
                float u = s * 1f;
                var back = BuildingPiece.Create(wallDef, origin + rot * new Vector3(u, 0f, -w), yaw + 180f);
                if (back != null) back.transform.SetParent(parent, true);
                var right = BuildingPiece.Create(wallDef, origin + rot * new Vector3(w, 0f, u), yaw + 90f);
                if (right != null) right.transform.SetParent(parent, true);
                var left = BuildingPiece.Create(wallDef, origin + rot * new Vector3(-w, 0f, u), yaw - 90f);
                if (left != null) left.transform.SetParent(parent, true);
            }

            // Pitched 2x2 gable roof sitting neatly atop the 2.5m walls (y = 2.5)
            if (roofDef != null)
            {
                for (int x = -1; x <= 1; x += 2)
                {
                    var frontRoof = BuildingPiece.Create(roofDef, origin + rot * new Vector3(x * 1f, 2.5f, 1f), yaw);
                    if (frontRoof != null) frontRoof.transform.SetParent(parent, true);
                    var backRoof = BuildingPiece.Create(roofDef, origin + rot * new Vector3(x * 1f, 2.5f, -1f), yaw + 180f);
                    if (backRoof != null) backRoof.transform.SetParent(parent, true);
                }
            }
        }

        private static Mesh _foundationMesh;

        private static void AddFoundationPlinth(Vector3 origin, float yaw, Transform parent)
        {
            if (_foundationMesh == null)
            {
                var b = new MeshBuilder();
                var stone = new Color(0.46f, 0.45f, 0.44f);
                var mossStone = new Color(0.38f, 0.41f, 0.36f);
                b.AddBox(new Vector3(0f, -0.75f, 0f), new Vector3(4.24f, 1.5f, 4.24f), stone);
                b.AddBox(new Vector3(0f, -0.06f, 0f), new Vector3(4.36f, 0.16f, 4.36f), mossStone);
                // Cozy front stone step beneath the doorway (-1, 0, +2.35)
                b.AddBox(new Vector3(-1f, -0.14f, 2.45f), new Vector3(1.5f, 0.32f, 0.75f), stone);
                _foundationMesh = b.ToMesh("HouseFoundation");
            }
            var go = new GameObject("HouseFoundation");
            go.transform.SetPositionAndRotation(origin, Quaternion.Euler(0, yaw, 0));
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = _foundationMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.PropsStatic;
            Layers.SetLayerRecursive(go, Layers.Building);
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
