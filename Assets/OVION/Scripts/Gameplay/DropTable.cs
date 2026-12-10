using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public readonly struct DropEntry
    {
        public readonly string itemId;
        public readonly int    minCount, maxCount;
        public readonly float  chance; // 0-1

        public DropEntry(string id, float chance, int min = 1, int max = 1)
        { itemId = id; this.chance = chance; minCount = min; maxCount = max; }
    }

    public static class DropTableRegistry
    {
        private static readonly Dictionary<string, DropEntry[]> _tables = new Dictionary<string, DropEntry[]>();

        public static void Register(string creatureId, params DropEntry[] drops)
            => _tables[creatureId] = drops;

        public static void SpawnDrops(string creatureId, Vector3 pos)
        {
            if (!_tables.TryGetValue(creatureId, out var entries)) return;
            foreach (var e in entries)
            {
                if (Random.value > e.chance) continue;
                int count = Random.Range(e.minCount, e.maxCount + 1);
                WorldItem.Spawn(new ItemStack(e.itemId, count), pos)?.Throw(Random.insideUnitSphere * 2f + Vector3.up);
            }
        }
    }
}
