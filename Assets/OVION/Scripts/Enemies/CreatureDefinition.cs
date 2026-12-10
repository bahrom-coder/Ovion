using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum CreatureBody { Slime, Wolf, Skeleton, Goblin, Deer, Rabbit }

    /// <summary>Shared creature data for enemies and animals.</summary>
    public abstract class CreatureDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id = "creature";
        public string displayName = "Creature";
        public CreatureBody body = CreatureBody.Slime;
        public Color primaryColor = Color.green;
        public Color secondaryColor = Color.white;
        public float scale = 1f;

        [Header("Stats")]
        public float maxHealth = 30f;
        public float moveSpeed = 2f;
        public float runSpeed = 5f;
        public float armor;

        [Header("Loot")]
        public List<LootEntry> loot = new List<LootEntry>();

        [Header("Spawning")]
        public List<Biome> biomes = new List<Biome>();
        public float spawnWeight = 1f;
        [Tooltip("Spawn weight multiplier during the night.")]
        public float nightMultiplier = 1f;
        [Tooltip("Spawn weight multiplier during the day.")]
        public float dayMultiplier = 1f;
        public int maxGroupSize = 1;
    }
}
