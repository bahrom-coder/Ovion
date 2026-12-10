using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Registry of all data-driven content. Loaded from Resources/OVION/ContentDatabase if the asset
    /// exists (generate it with OVION ▸ Content ▸ Generate Content Assets), otherwise the default
    /// content is built in memory so the game always runs.
    /// </summary>
    [CreateAssetMenu(menuName = "OVION/Content Database", fileName = "ContentDatabase")]
    public sealed class ContentDatabase : ScriptableObject
    {
        public const string ResourcePath = "OVION/ContentDatabase";

        public List<ItemDefinition> items = new List<ItemDefinition>();
        public List<RecipeDefinition> recipes = new List<RecipeDefinition>();
        public List<SpellDefinition> spells = new List<SpellDefinition>();
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public List<AnimalDefinition> animals = new List<AnimalDefinition>();
        public List<BuildingPieceDefinition> buildingPieces = new List<BuildingPieceDefinition>();
        public List<ResourceNodeDefinition> resourceNodes = new List<ResourceNodeDefinition>();
        public List<NPCDefinition> npcs = new List<NPCDefinition>();
        public List<QuestDefinition> quests = new List<QuestDefinition>();
        public List<MountDefinition> mounts = new List<MountDefinition>();

        private Dictionary<string, ItemDefinition> _items;
        private Dictionary<string, RecipeDefinition> _recipes;
        private Dictionary<string, SpellDefinition> _spells;
        private Dictionary<string, EnemyDefinition> _enemies;
        private Dictionary<string, AnimalDefinition> _animals;
        private Dictionary<string, BuildingPieceDefinition> _pieces;
        private Dictionary<string, BuildingPieceDefinition> _piecesByItem;
        private Dictionary<string, ResourceNodeDefinition> _nodes;

        public static ContentDatabase Active { get; private set; }

        /// <summary>Loads the authored database or builds the default one, then makes it Active.</summary>
        public static ContentDatabase LoadOrCreateDefault()
        {
            var db = Resources.Load<ContentDatabase>(ResourcePath);
            if (db == null || db.items.Count == 0)
            {
                db = DefaultContent.Build();
            }
            db.Initialize();
            Active = db;
            return db;
        }

        /// <summary>Sets an explicit database (used by tests).</summary>
        public static void SetActive(ContentDatabase db)
        {
            if (db != null) db.Initialize();
            Active = db;
        }

        private static Dictionary<string, T> Index<T>(List<T> list, System.Func<T, string> key, string label) where T : Object
        {
            var map = new Dictionary<string, T>();
            if (list == null) return map;
            foreach (var entry in list)
            {
                if (entry == null) continue;
                string k = key(entry);
                if (string.IsNullOrEmpty(k))
                {
                    Debug.LogWarning($"[OVION] {label} '{entry.name}' has no id and was skipped.");
                    continue;
                }
                if (map.ContainsKey(k)) Debug.LogWarning($"[OVION] Duplicate {label} id '{k}', later entry wins.");
                map[k] = entry;
            }
            return map;
        }

        public void Initialize()
        {
            _items = Index(items, i => i.id, "item");
            _recipes = Index(recipes, r => r.id, "recipe");
            _spells = Index(spells, s => s.id, "spell");
            _enemies = Index(enemies, e => e.id, "enemy");
            _animals = Index(animals, a => a.id, "animal");
            _pieces = Index(buildingPieces, p => p.id, "building piece");
            _nodes = Index(resourceNodes, n => n.id, "resource node");
            _piecesByItem = new Dictionary<string, BuildingPieceDefinition>();
            foreach (var p in buildingPieces)
                if (p != null && !string.IsNullOrEmpty(p.itemId)) _piecesByItem[p.itemId] = p;

            // Validate cross references early so data mistakes surface in the console.
            foreach (var r in recipes)
            {
                if (r == null) continue;
                if (!_items.ContainsKey(r.outputItemId)) Debug.LogWarning($"[OVION] Recipe '{r.id}' outputs unknown item '{r.outputItemId}'.");
                foreach (var ing in r.ingredients)
                    if (!_items.ContainsKey(ing.itemId)) Debug.LogWarning($"[OVION] Recipe '{r.id}' uses unknown item '{ing.itemId}'.");
            }
        }

        private static T Lookup<T>(Dictionary<string, T> map, string id) where T : class
        {
            if (map == null || string.IsNullOrEmpty(id)) return null;
            return map.TryGetValue(id, out var v) ? v : null;
        }

        public ItemDefinition GetItem(string id) => Lookup(_items, id);
        public RecipeDefinition GetRecipe(string id) => Lookup(_recipes, id);
        public SpellDefinition GetSpell(string id) => Lookup(_spells, id);
        public EnemyDefinition GetEnemy(string id) => Lookup(_enemies, id);
        public AnimalDefinition GetAnimal(string id) => Lookup(_animals, id);
        public BuildingPieceDefinition GetBuildingPiece(string id) => Lookup(_pieces, id);
        public BuildingPieceDefinition GetBuildingPieceForItem(string itemId) => Lookup(_piecesByItem, itemId);
        public ResourceNodeDefinition GetResourceNode(string id) => Lookup(_nodes, id);

        public string ItemName(string id)
        {
            var d = GetItem(id);
            return d != null ? d.displayName : id;
        }
    }
}
