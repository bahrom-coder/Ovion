using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    [Serializable]
    public struct LootEntry
    {
        public string itemId;
        public int min;
        public int max;
        [Range(0f, 1f)] public float chance;

        public LootEntry(string itemId, int min, int max, float chance = 1f)
        {
            this.itemId = itemId;
            this.min = min;
            this.max = max;
            this.chance = chance;
        }
    }

    public enum NodeVisual { OakTree, PineTree, MagicTree, Bush, FiberPlant, Rock, IronVein, Crystal, Pebbles, Cactus }

    /// <summary>Data for a gatherable world object (tree, rock, ore, crystal, plant).</summary>
    [CreateAssetMenu(menuName = "OVION/Resource Node Definition", fileName = "Node_")]
    public sealed class ResourceNodeDefinition : ScriptableObject
    {
        public string id = "node";
        public string displayName = "Node";
        public NodeVisual visual = NodeVisual.Rock;
        public ToolType preferredTool = ToolType.None;
        [Tooltip("Minimum tool tier required. 0 allows bare hands (at reduced efficiency).")]
        public int minToolTier;
        public float maxHealth = 20f;
        public float respawnSeconds = 300f;
        public string hitSound = "hit_wood";
        public string actionVerb = "Gather";
        public List<LootEntry> drops = new List<LootEntry>();
        [Tooltip("Loot given each successful hit (small trickle) in addition to the final drop.")]
        public List<LootEntry> perHitDrops = new List<LootEntry>();

        [Header("Spawning")]
        public List<Biome> biomes = new List<Biome>();
        [Tooltip("Probability per 8 m placement cell in the listed biomes.")]
        [Range(0f, 1f)] public float density = 0.1f;
        public Vector2 scaleRange = new Vector2(0.85f, 1.25f);
        [Tooltip("Max terrain slope (normal.y minimum) this node can spawn on.")]
        [Range(0f, 1f)] public float minGroundNormalY = 0.75f;

        [Header("Custom model (optional)")]
        [Tooltip("Your own meshes for this node. Empty = the built-in generated model for 'visual'. " +
                 "Pivot at the base, 1 unit = 1 metre. One is picked per placement.")]
        public Mesh[] customMeshes = new Mesh[0];
        [Tooltip("Material for the custom meshes. Empty = the built-in toon material (uses vertex colours).")]
        public Material customMaterial;
        [Tooltip("Trees only: keep the generated low-poly stand-in in the distant ring for these custom meshes. " +
                 "Turn on when the custom models have the built-in tree's size and colours.")]
        public bool generatedFarStandIn;

        [Header("Collision")]
        public float colliderRadius = 0.5f;
        public float colliderHeight = 2f;
        public bool solid = true;
    }
}
