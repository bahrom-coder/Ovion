using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Builds the default OVION content set (items, recipes, spells, creatures, nodes, building pieces).
    /// The editor generator (OVION ▸ Setup Project) serialises this into ScriptableObject assets that
    /// designers can then edit; at runtime it is only used when no authored database exists.
    /// </summary>
    public static class DefaultContent
    {
        public static ContentDatabase Build()
        {
            var db = ScriptableObject.CreateInstance<ContentDatabase>();
            db.name = "ContentDatabase (Default)";
            AddItems(db.items);
            AddRecipes(db.recipes);
            AddSpells(db.spells);
            AddEnemies(db.enemies);
            AddAnimals(db.animals);
            AddPieces(db.buildingPieces);
            AddNodes(db.resourceNodes);
            AddNPCs(db.npcs);
            AddQuests(db.quests);
            AddMounts(db.mounts);
            RegisterDropTables();
            RegisterCookingRecipes();
            RegisterWorldBossDrops();
            return db;
        }

        private static void RegisterDropTables()
        {
            DropTableRegistry.Register("slime",
                new DropEntry("slime_gel",   0.9f, 1, 3),
                new DropEntry("gold_coin",   0.4f, 1, 3));
            DropTableRegistry.Register("goblin",
                new DropEntry("gold_coin",   0.8f, 2, 6),
                new DropEntry("arrow",        0.5f, 3, 8),
                new DropEntry("iron_ore",    0.3f, 1, 2));
            DropTableRegistry.Register("skeleton",
                new DropEntry("bone",        1.0f, 1, 3),
                new DropEntry("gold_coin",   0.6f, 1, 4),
                new DropEntry("iron_ingot",  0.2f, 1, 1));
            DropTableRegistry.Register("forest_wolf",
                new DropEntry("hide",        0.9f, 1, 2),
                new DropEntry("raw_meat",    0.8f, 1, 2),
                new DropEntry("bone",        0.5f, 1, 2));
            DropTableRegistry.Register("death_knight",
                new DropEntry("iron_armor",  0.4f, 1, 1),
                new DropEntry("iron_sword",  0.4f, 1, 1),
                new DropEntry("gold_coin",   1.0f, 10, 20),
                new DropEntry("soul_gem",    0.3f, 1, 1));
        }

        private static void RegisterCookingRecipes()
        {
            CookingRegistry.Register(new CookRecipe("raw_meat",    "",             "cooked_meat",   "Cooked Meat",   30f, 20f, 300f));
            CookingRegistry.Register(new CookRecipe("fish_common", "",             "cooked_fish",   "Cooked Fish",   20f, 15f, 240f));
            CookingRegistry.Register(new CookRecipe("fish_silver", "",             "fish_stew",     "Fish Stew",     40f, 30f, 400f));
            CookingRegistry.Register(new CookRecipe("fish_gold",   "",             "golden_feast",  "Golden Feast",  80f, 60f, 600f));
            CookingRegistry.Register(new CookRecipe("raw_meat",    "carrot",       "hearty_stew",   "Hearty Stew",   60f, 40f, 480f));
            CookingRegistry.Register(new CookRecipe("raw_meat",    "herb",         "herbed_meat",   "Herbed Meat",   45f, 25f, 360f));
            CookingRegistry.Register(new CookRecipe("wheat",       "carrot",       "veggie_soup",   "Veggie Soup",   25f, 50f, 300f));
            CookingRegistry.Register(new CookRecipe("herb",        "",             "herbal_tea",    "Herbal Tea",    10f, 60f, 240f));
        }

        private static void RegisterWorldBossDrops()
        {
            DropTableRegistry.Register("world_boss",
                new DropEntry("soul_gem",       1.0f, 2, 4),
                new DropEntry("gold_coin",      1.0f, 50, 150),
                new DropEntry("legendary_gem",  0.5f, 1, 1),
                new DropEntry("iron_armor",     0.6f, 1, 1),
                new DropEntry("iron_sword",     0.4f, 1, 1));
        }

        // ------------------------------------------------------------------ Items
        private static ItemDefinition Item(List<ItemDefinition> list, string id, string name, ItemCategory cat, Color color, string glyph, string desc, int maxStack = 99)
        {
            var d = ScriptableObject.CreateInstance<ItemDefinition>();
            d.name = "Item_" + id;
            d.id = id;
            d.displayName = name;
            d.category = cat;
            d.iconColor = color;
            d.iconGlyph = glyph;
            d.description = desc;
            d.maxStack = maxStack;
            list.Add(d);
            return d;
        }

        private static void AddItems(List<ItemDefinition> l)
        {
            // Resources
            Item(l, "wood", "Wood", ItemCategory.Resource, new Color(0.65f, 0.45f, 0.28f), "Wd", "Sturdy timber from trees.");
            Item(l, "stone", "Stone", ItemCategory.Resource, new Color(0.62f, 0.63f, 0.66f), "St", "A rough chunk of stone.");
            Item(l, "fiber", "Plant Fiber", ItemCategory.Resource, new Color(0.55f, 0.8f, 0.4f), "Fb", "Tough fibres for bindings and cloth.");
            Item(l, "iron_ore", "Iron Ore", ItemCategory.Resource, new Color(0.7f, 0.5f, 0.42f), "Fe", "Smelt it at a campfire.");
            Item(l, "iron_ingot", "Iron Ingot", ItemCategory.Resource, new Color(0.78f, 0.8f, 0.86f), "In", "Refined iron for strong gear.");
            Item(l, "crystal", "Aether Crystal", ItemCategory.Magic, new Color(0.55f, 0.85f, 1f), "Cr", "A crystal humming with mana.");
            Item(l, "mana_essence", "Mana Essence", ItemCategory.Magic, new Color(0.75f, 0.5f, 1f), "Me", "Condensed magic gathered from mystic sources.");
            Item(l, "hide", "Animal Hide", ItemCategory.Resource, new Color(0.7f, 0.55f, 0.4f), "Hd", "Leather for warm clothing.");
            Item(l, "bone",      "Bone",      ItemCategory.Resource, new Color(0.92f, 0.9f, 0.82f), "Bn", "Remains of the restless dead.");
            Item(l, "bone_meal", "Bone Meal", ItemCategory.Resource, new Color(1f, 1f, 0.9f), "Bm", "Ground bone powder — accelerates crop growth.");
            Item(l, "scaffolding","Scaffolding",ItemCategory.Resource, new Color(0.75f, 0.65f, 0.35f), "Sc", "Temporary bamboo climbing platform.");
            Item(l, "slime_gel", "Slime Gel", ItemCategory.Resource, new Color(0.45f, 0.95f, 0.6f), "Sg", "Sticky, faintly magical goo.");

            // Food & drink
            var berries = Item(l, "berries", "Sunberries", ItemCategory.Consumable, new Color(0.95f, 0.35f, 0.45f), "Be", "Sweet berries. Restores a little hunger and thirst.", 30);
            berries.restoreHunger = 10f; berries.restoreThirst = 4f;
            var cactus = Item(l, "cactus_fruit", "Cactus Fruit", ItemCategory.Consumable, new Color(0.95f, 0.55f, 0.7f), "Cf", "Juicy desert fruit. Quenches thirst.", 30);
            cactus.restoreThirst = 18f; cactus.restoreHunger = 4f;
            var raw = Item(l, "raw_meat", "Raw Meat", ItemCategory.Consumable, new Color(0.85f, 0.4f, 0.4f), "Rm", "Edible, but far more filling cooked at a campfire.", 20);
            raw.restoreHunger = 8f;
            var cooked = Item(l, "cooked_meat", "Grilled Meat", ItemCategory.Consumable, new Color(0.75f, 0.45f, 0.25f), "Gm", "Hearty and warm.", 20);
            cooked.restoreHunger = 38f; cooked.restoreHealth = 8f; cooked.warmth = 3f;
            var hp = Item(l, "health_potion", "Health Potion", ItemCategory.Consumable, new Color(1f, 0.3f, 0.4f), "HP", "Restores 50 health.", 10);
            hp.restoreHealth = 50f;
            var mp = Item(l, "mana_potion", "Mana Potion", ItemCategory.Consumable, new Color(0.35f, 0.55f, 1f), "MP", "Restores 60 mana.", 10);
            mp.restoreMana = 60f;

            // Tools & weapons
            Tool(l, "wooden_axe", "Wooden Axe", ToolType.Axe, 1, 3f, 90, 6f, new Color(0.7f, 0.5f, 0.3f), "Ax");
            Tool(l, "wooden_pickaxe", "Wooden Pickaxe", ToolType.Pickaxe, 1, 3f, 90, 5f, new Color(0.7f, 0.5f, 0.3f), "Pk");
            Tool(l, "stone_axe", "Stone Axe", ToolType.Axe, 2, 5f, 180, 9f, new Color(0.6f, 0.62f, 0.66f), "Ax");
            Tool(l, "stone_pickaxe", "Stone Pickaxe", ToolType.Pickaxe, 2, 5f, 180, 8f, new Color(0.6f, 0.62f, 0.66f), "Pk");
            Tool(l, "stone_sword", "Stone Sword", ToolType.Sword, 1, 1.5f, 160, 15f, new Color(0.72f, 0.74f, 0.8f), "Sw");
            Tool(l, "iron_sword", "Iron Sword", ToolType.Sword, 2, 2f, 320, 26f, new Color(0.85f, 0.88f, 0.95f), "Sw");

            // Armour
            var armor = Item(l, "basic_armor", "Traveler's Armor", ItemCategory.Armor, new Color(0.55f, 0.7f, 0.45f), "Ar", "Woven fibre armour reinforced with wood.", 1);
            armor.equipSlot = EquipSlot.Body; armor.armor = 14f; armor.warmth = 4f;
            var hood = Item(l, "leather_hood", "Leather Hood", ItemCategory.Armor, new Color(0.72f, 0.52f, 0.36f), "Hh", "Keeps your ears warm in the snow.", 1);
            hood.equipSlot = EquipSlot.Head; hood.armor = 5f; hood.warmth = 6f;
            var boots = Item(l, "leather_boots", "Leather Boots", ItemCategory.Armor, new Color(0.6f, 0.42f, 0.3f), "Bt", "Light boots.", 1);
            boots.equipSlot = EquipSlot.Legs; boots.armor = 5f; boots.warmth = 3f;
            var amulet = Item(l, "crystal_amulet", "Crystal Amulet", ItemCategory.Armor, new Color(0.6f, 0.9f, 1f), "Am", "+40 maximum mana.", 1);
            amulet.equipSlot = EquipSlot.Accessory; amulet.bonusMaxMana = 40f;

            // Currency
            Item(l, "gold_coin", "Gold Coin", ItemCategory.Resource, new Color(1f, 0.85f, 0.2f), "G", "Currency used for trade.", 999);

            // ---- Precious gems (dungeon loot) --------------------------------
            Item(l, "ruby",        "Ruby",        ItemCategory.Magic, new Color(1f,   0.15f, 0.15f), "Rb", "A deep-red gemstone burning with inner fire.", 20);
            Item(l, "sapphire",    "Sapphire",    ItemCategory.Magic, new Color(0.1f, 0.4f,  1f),    "Sp", "A brilliant blue gem cold as glacier water.", 20);
            Item(l, "emerald",     "Emerald",     ItemCategory.Magic, new Color(0.1f, 0.9f,  0.3f),  "Em", "A vivid green stone humming with life magic.", 20);
            Item(l, "topaz",       "Topaz",       ItemCategory.Magic, new Color(1f,   0.75f, 0.1f),  "Tp", "A golden gem that radiates warmth.", 20);
            Item(l, "amethyst",    "Amethyst",    ItemCategory.Magic, new Color(0.75f,0.3f,  1f),    "Am", "A violet crystal suffused with arcane power.", 20);
            Item(l, "black_opal",  "Black Opal",  ItemCategory.Magic, new Color(0.15f,0.1f,  0.25f), "Op", "An obsidian gem that absorbs light and magic.", 10);
            Item(l, "soul_gem",    "Soul Gem",    ItemCategory.Magic, new Color(0.6f, 0.95f, 0.8f),  "Sg", "A pale gem that pulses with trapped spirit energy.", 5);
            Item(l, "void_shard",    "Void Shard",    ItemCategory.Magic, new Color(0.08f,0.06f, 0.14f), "Vs", "A fragment of pure void. Extremely rare.", 5);
            Item(l, "legendary_gem", "Legendary Gem", ItemCategory.Magic, new Color(1f, 0.85f, 0.1f), "Lg", "An ancient gem radiating incredible power.", 1);

            // Furniture items
            Item(l, "furniture_bed",   "Bed",    ItemCategory.Resource, new Color(0.6f, 0.4f, 0.4f), "Bd", "A comfortable bed for sleeping.");
            Item(l, "furniture_table", "Table",  ItemCategory.Resource, new Color(0.5f, 0.3f, 0.15f), "Tb", "A wooden table.");
            Item(l, "furniture_chair", "Chair",  ItemCategory.Resource, new Color(0.4f, 0.25f, 0.1f), "Ch", "A simple chair.");
            Item(l, "furniture_shelf", "Shelf",  ItemCategory.Resource, new Color(0.5f, 0.35f, 0.15f), "Sh", "Wall shelf for storage.");
            Item(l, "furniture_chest", "Chest",  ItemCategory.Resource, new Color(0.4f, 0.3f, 0.15f), "Cs", "A storage chest.");
            Item(l, "furniture_torch", "Torch",  ItemCategory.Resource, new Color(1f, 0.6f, 0.1f), "Tc", "A wall torch for light.");
            Item(l, "furniture_rug",   "Rug",    ItemCategory.Resource, new Color(0.6f, 0.1f, 0.1f), "Rg", "A decorative rug.");

            // Additional cooking results
            Item(l, "fish_stew",   "Fish Stew",   ItemCategory.Consumable, new Color(0.5f, 0.6f, 0.8f), "Fs", "Warm and nourishing fish stew.", 15);
            Item(l, "golden_feast","Golden Feast", ItemCategory.Consumable, new Color(1f, 0.85f, 0.3f), "Gf", "A legendary golden meal.", 5);
            Item(l, "hearty_stew", "Hearty Stew",  ItemCategory.Consumable, new Color(0.65f, 0.4f, 0.2f),"Hs", "Rich stew that keeps you warm.", 15);
            Item(l, "herbed_meat", "Herbed Meat",  ItemCategory.Consumable, new Color(0.75f, 0.5f, 0.3f),"Hm", "Seasoned meat with wild herbs.", 15);
            Item(l, "veggie_soup", "Veggie Soup",  ItemCategory.Consumable, new Color(0.5f, 0.75f, 0.3f),"Vs", "Light vegetable soup.", 20);
            Item(l, "herbal_tea",  "Herbal Tea",   ItemCategory.Consumable, new Color(0.6f, 0.85f, 0.5f),"Ht", "Calming herbal tea.", 20);

            // M8: Advanced weapons & armor
            Tool(l, "iron_axe", "Iron Axe", ToolType.Axe, 3, 7f, 280, 11f, new Color(0.78f, 0.8f, 0.86f), "Ax");
            Tool(l, "iron_pickaxe", "Iron Pickaxe", ToolType.Pickaxe, 3, 7f, 280, 10f, new Color(0.78f, 0.8f, 0.86f), "Pk");
            Tool(l, "magic_sword", "Runic Blade", ToolType.Sword, 3, 3f, 500, 42f, new Color(0.5f, 0.75f, 1f), "Rs");

            var ironArmor = Item(l, "iron_armor", "Iron Armor", ItemCategory.Armor, new Color(0.78f, 0.8f, 0.86f), "Ia", "Heavy iron plate armor.", 1);
            ironArmor.equipSlot = EquipSlot.Body; ironArmor.armor = 32f; ironArmor.warmth = 2f;
            var ironHelmet = Item(l, "iron_helmet", "Iron Helmet", ItemCategory.Armor, new Color(0.78f, 0.8f, 0.86f), "Ih", "Iron helmet.", 1);
            ironHelmet.equipSlot = EquipSlot.Head; ironHelmet.armor = 12f;
            var ironBoots = Item(l, "iron_boots", "Iron Boots", ItemCategory.Armor, new Color(0.78f, 0.8f, 0.86f), "Ib", "Heavy iron boots.", 1);
            ironBoots.equipSlot = EquipSlot.Legs; ironBoots.armor = 10f;

            // Potions
            var ghp = Item(l, "greater_health_potion", "Greater Health Potion", ItemCategory.Consumable, new Color(1f, 0.2f, 0.3f), "GH", "Restores 100 health.", 10);
            ghp.restoreHealth = 100f;
            var gmp = Item(l, "greater_mana_potion", "Greater Mana Potion", ItemCategory.Consumable, new Color(0.2f, 0.4f, 1f), "GM", "Restores 120 mana.", 10);
            gmp.restoreMana = 120f;
            var elixirSpeed = Item(l, "elixir_of_speed", "Elixir of Speed", ItemCategory.Consumable, new Color(0.5f, 1f, 0.7f), "Es", "Temporarily increases movement speed.", 10);
            elixirSpeed.restoreStamina = 40f;
            Item(l, "antidote", "Antidote", ItemCategory.Consumable, new Color(0.6f, 1f, 0.5f), "An", "Cures poison and burn status effects.", 10);
            var ms = Item(l, "mana_shard", "Mana Shard", ItemCategory.Magic, new Color(0.6f, 0.8f, 1f), "Ms", "A crystallized shard of pure mana. Restores 80 mana.", 20);
            ms.restoreMana = 80f;

            // Buildings (M8)
            Placeable(l, "forge", "Forge", "forge", new Color(0.5f, 0.5f, 0.52f), "Fg", "Craft iron weapons and armor.");
            Placeable(l, "workbench", "Workbench", "workbench", new Color(0.65f, 0.48f, 0.3f), "Wb", "Craft advanced structures.");
            Placeable(l, "alchemy_table", "Alchemy Table", "alchemy_table", new Color(0.5f, 0.75f, 0.5f), "At", "Brew powerful potions and elixirs.");
            Placeable(l, "wooden_chest", "Wooden Chest", "wooden_chest", new Color(0.6f, 0.42f, 0.24f), "Ch", "Stores items.");
            Placeable(l, "wooden_stairs", "Wooden Stairs", "wooden_stairs", new Color(0.72f, 0.5f, 0.3f), "St", "Stairs to climb between floors.");
            Placeable(l, "wooden_roof", "Wooden Roof", "wooden_roof", new Color(0.68f, 0.46f, 0.28f), "Rf", "Roof panel.");

            // Placeables
            // ---- Bow & Arrows ------------------------------------------------
            Tool(l, "wooden_bow",   "Wooden Bow",   ToolType.Bow, 1, 1f, 120, 14f, new Color(0.68f, 0.48f, 0.28f), "Bw");
            Tool(l, "iron_bow",     "Iron Bow",     ToolType.Bow, 2, 2f, 280, 26f, new Color(0.78f, 0.8f, 0.86f),  "Bw");
            Item(l, "arrow",        "Arrow",        ItemCategory.Resource, new Color(0.7f, 0.6f, 0.3f), "→", "Ammunition for bows.", 99);

            // ---- Fishing Rod -------------------------------------------------
            Tool(l, "fishing_rod",  "Fishing Rod",  ToolType.FishingRod, 1, 1f, 200, 0f, new Color(0.5f, 0.7f, 0.4f), "Fr");

            // ---- Fish --------------------------------------------------------
            var fc = Item(l, "fish_common", "Common Fish", ItemCategory.Consumable, new Color(0.5f, 0.75f, 0.9f), "Fh", "A fresh fish. Restores hunger.", 20);
            fc.restoreHunger = 25f;
            var fs = Item(l, "fish_silver", "Silver Fish",  ItemCategory.Consumable, new Color(0.8f, 0.85f, 0.95f), "Fh", "A rare silvery fish.", 10);
            fs.restoreHunger = 40f; fs.restoreHealth = 10f;
            var fg = Item(l, "fish_gold",   "Golden Fish",  ItemCategory.Consumable, new Color(1f, 0.85f, 0.2f), "Fh", "Legendary golden fish. Full nutrition!", 5);
            fg.restoreHunger = 70f; fg.restoreHealth = 30f; fg.restoreMana = 20f;

            // ---- Ore nodes ---------------------------------------------------
            Item(l, "gold_ore",    "Gold Ore",     ItemCategory.Resource, new Color(1f, 0.8f, 0.1f),  "Au", "Rare ore refined into gold ingots.", 30);
            Item(l, "gold_ingot",  "Gold Ingot",   ItemCategory.Resource, new Color(1f, 0.85f, 0.2f), "Gi", "Refined gold, used in fine jewellery.", 20);
            Item(l, "gem_ore",     "Gem Ore",      ItemCategory.Magic,    new Color(0.5f, 0.2f, 0.9f),"Go", "Raw gem-bearing ore.", 20);

            // ---- Seeds & Crops -----------------------------------------------
            Item(l, "wheat_seed",    "Wheat Seed",    ItemCategory.Resource, new Color(0.9f, 0.85f, 0.3f), "Ws", "Plant in a farm plot.", 50);
            Item(l, "carrot_seed",   "Carrot Seed",   ItemCategory.Resource, new Color(0.95f, 0.5f, 0.1f), "Cs", "Plant in a farm plot.", 50);
            Item(l, "herb_seed",     "Herb Seed",     ItemCategory.Resource, new Color(0.3f, 0.8f, 0.3f),  "Hs", "Plant in a farm plot.", 50);
            var wc = Item(l, "wheat_crop",    "Wheat",    ItemCategory.Consumable, new Color(0.9f, 0.85f, 0.3f), "Wt", "Harvested wheat grain.", 50);
            wc.restoreHunger = 15f;
            var cc = Item(l, "carrot_crop",   "Carrot",   ItemCategory.Consumable, new Color(0.95f, 0.5f, 0.1f), "Ca", "Fresh crunchy carrot.", 50);
            cc.restoreHunger = 20f; cc.restoreHealth = 5f;
            var hc = Item(l, "herb_crop",     "Herb",     ItemCategory.Consumable, new Color(0.3f, 0.8f, 0.3f),  "Hb", "Medicinal herb used in potions.", 50);
            hc.restoreHealth = 15f; hc.restoreMana = 10f;

            // ---- Recipe books ------------------------------------------------
            Item(l, "book_iron",   "Blacksmith's Manual",  ItemCategory.Magic, new Color(0.5f, 0.4f, 0.3f), "Bk", "Teaches iron crafting recipes.");
            Item(l, "book_magic",  "Arcane Tome",          ItemCategory.Magic, new Color(0.4f, 0.3f, 0.7f), "Bk", "Teaches advanced potion recipes.");
            Item(l, "book_nature", "Nature's Guide",       ItemCategory.Magic, new Color(0.3f, 0.6f, 0.3f), "Bk", "Teaches farming and fishing recipes.");

            // ---- Camp equipment ----------------------------------------------
            Placeable(l, "tent",        "Tent",         "tent",        new Color(0.6f, 0.5f, 0.3f), "Tn", "Sleep to skip time and restore health.");
            Placeable(l, "sleeping_bag","Sleeping Bag", "sleeping_bag",new Color(0.5f, 0.4f, 0.6f), "Sb", "Portable rest spot.");

            Placeable(l, "campfire", "Campfire", "campfire", new Color(1f, 0.55f, 0.2f), "Cp", "Cooking station. Warms and lights the area.");
            Placeable(l, "wooden_wall", "Wooden Wall", "wooden_wall", new Color(0.72f, 0.5f, 0.3f), "Wl", "A modular wall section.");
            Placeable(l, "wooden_floor", "Wooden Floor", "wooden_floor", new Color(0.78f, 0.58f, 0.36f), "Fl", "A modular floor section.");
            Placeable(l, "wooden_door", "Wooden Door", "wooden_door", new Color(0.6f, 0.4f, 0.24f), "Dr", "A wall section with an opening door.");
        }

        private static void Tool(List<ItemDefinition> l, string id, string name, ToolType type, int tier, float power, int durability, float damage, Color c, string glyph)
        {
            var d = Item(l, id, name, type == ToolType.Sword ? ItemCategory.Weapon : ItemCategory.Tool, c, glyph,
                type == ToolType.Sword ? $"Melee weapon. {damage:0} damage." : $"Tier {tier} {type.ToString().ToLowerInvariant()}.", 1);
            d.toolType = type;
            d.toolTier = tier;
            d.toolPower = power;
            d.maxDurability = durability;
            d.weaponDamage = damage;
            d.attackCooldown = type == ToolType.Sword ? 0.5f : 0.65f;
        }

        private static void Placeable(List<ItemDefinition> l, string id, string name, string pieceId, Color c, string glyph, string desc)
        {
            var d = Item(l, id, name, ItemCategory.Placeable, c, glyph, desc, 20);
            d.placeablePieceId = pieceId;
        }

        // ------------------------------------------------------------------ Recipes
        private static void Recipe(List<RecipeDefinition> l, string output, int count, RecipeCategory cat, params object[] ingredients)
        {
            Recipe(l, output, count, cat, CraftingStation.None, ingredients);
        }

        private static void Recipe(List<RecipeDefinition> l, string output, int count, RecipeCategory cat, CraftingStation station, params object[] ingredients)
        {
            RecipeWithId(l, output, output, count, cat, station, ingredients);
        }

        private static void RecipeWithId(List<RecipeDefinition> l, string id, string output, int count, RecipeCategory cat, CraftingStation station, params object[] ingredients)
        {
            var r = ScriptableObject.CreateInstance<RecipeDefinition>();
            r.name = "Recipe_" + id;
            r.id = id;
            r.outputItemId = output;
            r.outputCount = count;
            r.category = cat;
            r.station = station;
            for (int i = 0; i + 1 < ingredients.Length; i += 2)
                r.ingredients.Add(new Ingredient((string)ingredients[i], (int)ingredients[i + 1]));
            l.Add(r);
        }

        private static void AddRecipes(List<RecipeDefinition> l)
        {
            Recipe(l, "wooden_axe", 1, RecipeCategory.Tools, "wood", 5, "fiber", 2);
            Recipe(l, "wooden_pickaxe", 1, RecipeCategory.Tools, "wood", 6, "fiber", 2);
            Recipe(l, "stone_axe", 1, RecipeCategory.Tools, "wood", 4, "stone", 5, "fiber", 3);
            Recipe(l, "stone_pickaxe", 1, RecipeCategory.Tools, "wood", 4, "stone", 6, "fiber", 3);
            Recipe(l, "stone_sword", 1, RecipeCategory.Combat, "stone", 6, "wood", 2, "fiber", 2);
            Recipe(l, "iron_sword", 1, RecipeCategory.Combat, "iron_ingot", 3, "wood", 2, "hide", 1);
            Recipe(l, "basic_armor", 1, RecipeCategory.Combat, "fiber", 12, "wood", 4);
            Recipe(l, "leather_hood", 1, RecipeCategory.Combat, "hide", 3, "fiber", 2);
            Recipe(l, "leather_boots", 1, RecipeCategory.Combat, "hide", 2, "fiber", 3);
            Recipe(l, "crystal_amulet", 1, RecipeCategory.Magic, "crystal", 3, "mana_essence", 2, "iron_ingot", 1);
            Recipe(l, "campfire", 1, RecipeCategory.Building, "wood", 6, "stone", 4);
            Recipe(l, "wooden_wall", 1, RecipeCategory.Building, "wood", 6);
            Recipe(l, "wooden_floor", 1, RecipeCategory.Building, "wood", 5);
            Recipe(l, "wooden_door", 1, RecipeCategory.Building, "wood", 7, "fiber", 2);
            Recipe(l, "health_potion", 1, RecipeCategory.Consumables, "berries", 4, "mana_essence", 1);
            Recipe(l, "mana_potion", 1, RecipeCategory.Consumables, "crystal", 1, "mana_essence", 1, "slime_gel", 1);
            Recipe(l, "cooked_meat", 1, RecipeCategory.Consumables, CraftingStation.Campfire, "raw_meat", 1);
            Recipe(l, "iron_ingot", 1, RecipeCategory.Tools, CraftingStation.Campfire, "iron_ore", 2, "wood", 1);

            // ---- M8: Advanced Crafting & Economy ----
            // Forge recipes
            Recipe(l, "iron_armor", 1, RecipeCategory.Combat, CraftingStation.Forge, "iron_ingot", 8, "hide", 4);
            Recipe(l, "iron_helmet", 1, RecipeCategory.Combat, CraftingStation.Forge, "iron_ingot", 4, "hide", 2);
            Recipe(l, "iron_boots", 1, RecipeCategory.Combat, CraftingStation.Forge, "iron_ingot", 3, "hide", 2);
            Recipe(l, "iron_axe", 1, RecipeCategory.Tools, CraftingStation.Forge, "iron_ingot", 4, "wood", 3, "hide", 1);
            Recipe(l, "iron_pickaxe", 1, RecipeCategory.Tools, CraftingStation.Forge, "iron_ingot", 4, "wood", 3, "hide", 1);
            Recipe(l, "magic_sword", 1, RecipeCategory.Combat, CraftingStation.Forge, "iron_ingot", 5, "crystal", 3, "mana_essence", 2);

            // Workbench recipes
            Recipe(l, "forge", 1, RecipeCategory.Building, CraftingStation.Workbench, "iron_ingot", 10, "stone", 15, "wood", 5);
            Recipe(l, "alchemy_table", 1, RecipeCategory.Building, CraftingStation.Workbench, "wood", 15, "crystal", 3, "iron_ingot", 3);
            Recipe(l, "workbench", 1, RecipeCategory.Building, "wood", 20, "stone", 5);
            Recipe(l, "wooden_chest", 1, RecipeCategory.Building, "wood", 15, "iron_ingot", 2);
            Recipe(l, "wooden_stairs", 1, RecipeCategory.Building, "wood", 8);
            Recipe(l, "wooden_roof", 1, RecipeCategory.Building, "wood", 7, "fiber", 2);

            // Alchemy recipes
            Recipe(l, "greater_health_potion", 1, RecipeCategory.Consumables, CraftingStation.AlchemyTable, "berries", 8, "mana_essence", 2, "slime_gel", 2);
            Recipe(l, "greater_mana_potion", 1, RecipeCategory.Consumables, CraftingStation.AlchemyTable, "crystal", 2, "mana_essence", 3, "slime_gel", 1);
            Recipe(l, "elixir_of_speed", 1, RecipeCategory.Consumables, CraftingStation.AlchemyTable, "cactus_fruit", 3, "mana_essence", 2, "fiber", 3);
            Recipe(l, "antidote", 1, RecipeCategory.Consumables, CraftingStation.AlchemyTable, "slime_gel", 2, "berries", 2, "mana_essence", 1);
            Recipe(l, "mana_shard", 1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "crystal", 2, "mana_essence", 3, "slime_gel", 1);

            // ---- Gem Fusion (AlchemyTable) ------------------------------------
            // 3 common → 1 medium
            Recipe(l, "emerald",  1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "ruby",    2, "sapphire", 1);
            Recipe(l, "amethyst", 1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "sapphire", 2, "topaz",   1);
            Recipe(l, "topaz",    1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "ruby",    1, "emerald",  1, "crystal", 2);
            // 3 medium → 1 rare
            Recipe(l, "black_opal", 1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "emerald", 2, "amethyst", 1);
            Recipe(l, "soul_gem",   1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "amethyst", 2, "black_opal", 1, "mana_shard", 2);
            // 2 rare → 1 legendary
            Recipe(l, "void_shard", 1, RecipeCategory.Magic, CraftingStation.AlchemyTable, "soul_gem", 2, "black_opal", 1, "mana_shard", 5);

            // ---- Gem-based recipes (AlchemyTable / Forge) --------------------
            // Ruby → fire infusion
            RecipeWithId(l, "magic_sword_ruby", "magic_sword", 1, RecipeCategory.Combat, CraftingStation.Forge,
                "iron_ingot", 5, "ruby", 2, "mana_essence", 1);
            // Sapphire → enhanced mana potion
            RecipeWithId(l, "greater_mana_potion_sapphire", "greater_mana_potion", 1, RecipeCategory.Consumables, CraftingStation.AlchemyTable,
                "sapphire", 1, "mana_essence", 2, "slime_gel", 1);
            // Emerald → life elixir (health + hunger)
            RecipeWithId(l, "health_potion_emerald", "health_potion", 2, RecipeCategory.Consumables, CraftingStation.AlchemyTable,
                "emerald", 1, "slime_gel", 2);
            // Amethyst → crystal amulet (better version)
            RecipeWithId(l, "crystal_amulet_amethyst", "crystal_amulet", 1, RecipeCategory.Magic, CraftingStation.AlchemyTable,
                "amethyst", 1, "mana_essence", 3, "iron_ingot", 1);
        }

        // ------------------------------------------------------------------ Spells
        private static SpellDefinition Spell(List<SpellDefinition> l, string id, string name, SpellCategory cat, SpellDelivery delivery, DamageType dmgType,
            float mana, float cooldown, float damage, Color a, Color b, string glyph, string desc)
        {
            var s = ScriptableObject.CreateInstance<SpellDefinition>();
            s.name = "Spell_" + id;
            s.id = id;
            s.displayName = name;
            s.category = cat;
            s.delivery = delivery;
            s.damageType = dmgType;
            s.manaCost = mana;
            s.cooldown = cooldown;
            s.baseDamage = damage;
            s.primaryColor = a;
            s.secondaryColor = b;
            s.iconGlyph = glyph;
            s.description = desc;
            if (damage > 0f) s.effects.Add(new SpellEffectData(SpellEffectType.Damage, 1f));
            l.Add(s);
            return s;
        }

        private static void AddSpells(List<SpellDefinition> l)
        {
            var fire = Spell(l, "fireball", "Fireball", SpellCategory.Fire, SpellDelivery.Projectile, DamageType.Fire, 14f, 1.2f, 22f,
                new Color(1f, 0.55f, 0.15f), new Color(1f, 0.9f, 0.4f), "Fi", "Hurls an exploding ball of flame that sets foes alight.");
            fire.projectileSpeed = 24f; fire.areaRadius = 2.6f; fire.effects.Add(new SpellEffectData(SpellEffectType.Burn, 4f, 3f));

            var ice = Spell(l, "ice_shard", "Ice Shard", SpellCategory.Ice, SpellDelivery.Projectile, DamageType.Ice, 8f, 0.55f, 14f,
                new Color(0.6f, 0.9f, 1f), Color.white, "Ic", "A fast shard of ice that slows its target.");
            ice.projectileSpeed = 38f; ice.projectileRadius = 0.25f; ice.effects.Add(new SpellEffectData(SpellEffectType.Slow, 0.5f, 3f));
            ice.impactSound = "hit_stone";

            var bolt = Spell(l, "lightning_bolt", "Lightning Bolt", SpellCategory.Lightning, SpellDelivery.Instant, DamageType.Lightning, 20f, 2.5f, 32f,
                new Color(0.75f, 0.8f, 1f), new Color(1f, 1f, 0.7f), "Li", "Calls an instant bolt of lightning on what you aim at.");
            bolt.range = 40f; bolt.areaRadius = 1.5f; bolt.castSound = "zap"; bolt.impactSound = "zap";
            bolt.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 3f));

            var heal = Spell(l, "healing_light", "Healing Light", SpellCategory.Light, SpellDelivery.Self, DamageType.Light, 25f, 6f, 0f,
                new Color(1f, 0.95f, 0.6f), new Color(0.7f, 1f, 0.7f), "He", "Bathes you in warm light, restoring health.");
            heal.effects.Add(new SpellEffectData(SpellEffectType.Heal, 35f)); heal.castSound = "heal"; heal.impactSound = "heal";
            heal.effects.Add(new SpellEffectData(SpellEffectType.Cleanse, 0f));

            var wind = Spell(l, "wind_slash", "Wind Slash", SpellCategory.Wind, SpellDelivery.Projectile, DamageType.Wind, 10f, 0.9f, 12f,
                new Color(0.75f, 1f, 0.85f), Color.white, "Wi", "A wide crescent of wind that pierces and pushes enemies back.");
            wind.projectileSpeed = 30f; wind.projectileRadius = 0.9f; wind.range = 22f; wind.areaRadius = 0f;
            wind.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 9f)); wind.impactSound = "swing";

            var earth = Spell(l, "earth_spike", "Earth Spike", SpellCategory.Earth, SpellDelivery.TargetArea, DamageType.Earth, 18f, 3f, 26f,
                new Color(0.65f, 0.5f, 0.32f), new Color(0.85f, 0.75f, 0.5f), "Ea", "Raises stone spikes beneath the target area, launching enemies.");
            earth.range = 24f; earth.areaRadius = 2.6f; earth.impactSound = "hit_stone";
            earth.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 7f));

            var shield = Spell(l, "magic_shield", "Magic Shield", SpellCategory.Arcane, SpellDelivery.Self, DamageType.Arcane, 22f, 12f, 0f,
                new Color(0.5f, 0.75f, 1f), new Color(0.85f, 0.6f, 1f), "Sh", "Wraps you in a barrier that absorbs 40 damage for 10 s.");
            shield.effects.Add(new SpellEffectData(SpellEffectType.Shield, 40f, 10f)); shield.castSound = "heal"; shield.impactSound = "heal";

            var tp = Spell(l, "teleport", "Teleport", SpellCategory.Space, SpellDelivery.Teleport, DamageType.Arcane, 16f, 4f, 0f,
                new Color(0.8f, 0.55f, 1f), new Color(0.5f, 0.9f, 1f), "Tp", "Blink to the aimed location (up to 20 m).");
            tp.range = 20f; tp.castSound = "zap"; tp.impactSound = "cast";

            var water = Spell(l, "water_blast", "Water Blast", SpellCategory.Water, SpellDelivery.Projectile, DamageType.Water, 12f, 1.4f, 16f,
                new Color(0.3f, 0.65f, 1f), new Color(0.75f, 0.95f, 1f), "Wa", "A crashing torrent that knocks enemies far back.");
            water.projectileSpeed = 26f; water.projectileRadius = 0.45f; water.areaRadius = 1.8f; water.impactSound = "splash";
            water.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 12f));

            var dark = Spell(l, "dark_energy", "Dark Energy", SpellCategory.Dark, SpellDelivery.Projectile, DamageType.Dark, 18f, 2f, 20f,
                new Color(0.5f, 0.2f, 0.75f), new Color(0.95f, 0.4f, 0.8f), "Dk", "A homing orb of shadow that drains life from its target.");
            dark.projectileSpeed = 16f; dark.homing = 140f; dark.range = 35f;
            dark.effects.Add(new SpellEffectData(SpellEffectType.Lifesteal, 0.35f));

            // Creature-only spell (skeleton archers) reuses the same pipeline.
            var boneBolt = Spell(l, "bone_bolt", "Bone Bolt", SpellCategory.Dark, SpellDelivery.Projectile, DamageType.Physical, 0f, 2.2f, 9f,
                new Color(0.95f, 0.92f, 0.8f), new Color(0.6f, 0.5f, 0.9f), "Bb", "Thrown by skeletons.");
            boneBolt.projectileSpeed = 18f; boneBolt.playerSpell = false; boneBolt.range = 28f;

            // ---- M5: Expanded Magic ----
            var nova = Spell(l, "frost_nova", "Frost Nova", SpellCategory.Ice, SpellDelivery.Self, DamageType.Ice, 28f, 10f, 18f,
                new Color(0.5f, 0.85f, 1f), Color.white, "Fn", "Explodes in a ring of ice, freezing all nearby enemies.");
            nova.areaRadius = 5f; nova.effects.Add(new SpellEffectData(SpellEffectType.Slow, 0.8f, 4f));
            nova.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 6f));

            var meteor = Spell(l, "meteor", "Meteor", SpellCategory.Fire, SpellDelivery.TargetArea, DamageType.Fire, 40f, 8f, 60f,
                new Color(1f, 0.4f, 0.1f), new Color(1f, 0.8f, 0.3f), "Mt", "Calls down a blazing meteor on the target area.");
            meteor.range = 30f; meteor.areaRadius = 4.5f; meteor.effects.Add(new SpellEffectData(SpellEffectType.Burn, 8f, 4f));
            meteor.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 10f));

            var chain = Spell(l, "chain_lightning", "Chain Lightning", SpellCategory.Lightning, SpellDelivery.Projectile, DamageType.Lightning, 30f, 4f, 40f,
                new Color(0.7f, 0.75f, 1f), new Color(1f, 1f, 0.5f), "Cl", "Arcs between up to 3 nearby enemies.");
            chain.projectileSpeed = 45f; chain.areaRadius = 4f; chain.range = 35f;
            chain.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 4f));

            var drain = Spell(l, "soul_drain", "Soul Drain", SpellCategory.Dark, SpellDelivery.Projectile, DamageType.Dark, 15f, 3f, 15f,
                new Color(0.4f, 0.1f, 0.65f), new Color(0.9f, 0.3f, 0.9f), "Sd", "A beam of dark energy that steals life continuously.");
            drain.projectileSpeed = 20f; drain.homing = 80f;
            drain.effects.Add(new SpellEffectData(SpellEffectType.Lifesteal, 0.6f));
            drain.effects.Add(new SpellEffectData(SpellEffectType.Slow, 0.35f, 2f));

            var sunbeam = Spell(l, "sunbeam", "Sunbeam", SpellCategory.Light, SpellDelivery.Instant, DamageType.Light, 22f, 3f, 28f,
                new Color(1f, 0.95f, 0.5f), new Color(1f, 0.8f, 0.3f), "Sb", "A radiant beam of pure light — especially deadly to undead.");
            sunbeam.range = 50f; sunbeam.areaRadius = 0.8f;
            sunbeam.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 5f));

            var vortex = Spell(l, "arcane_vortex", "Arcane Vortex", SpellCategory.Arcane, SpellDelivery.TargetArea, DamageType.Arcane, 35f, 7f, 20f,
                new Color(0.6f, 0.5f, 1f), new Color(0.9f, 0.7f, 1f), "Av", "Summons a swirling vortex that pulls and damages enemies.");
            vortex.range = 25f; vortex.areaRadius = 3.5f;
            vortex.effects.Add(new SpellEffectData(SpellEffectType.Knockback, -8f)); // negative = pull
            vortex.effects.Add(new SpellEffectData(SpellEffectType.Slow, 0.5f, 3f));

            var regen = Spell(l, "rejuvenation", "Rejuvenation", SpellCategory.Water, SpellDelivery.Self, DamageType.Water, 20f, 15f, 0f,
                new Color(0.4f, 0.9f, 0.7f), new Color(0.7f, 1f, 0.9f), "Rj", "Channels water magic to slowly regenerate health over time.");
            regen.effects.Add(new SpellEffectData(SpellEffectType.Heal, 8f, 10f));
            regen.effects.Add(new SpellEffectData(SpellEffectType.Cleanse, 0f));

            var gale = Spell(l, "gale_force", "Gale Force", SpellCategory.Wind, SpellDelivery.Self, DamageType.Wind, 18f, 5f, 0f,
                new Color(0.8f, 1f, 0.9f), new Color(1f, 1f, 0.95f), "Gf", "Propels you forward at great speed, leaving a trail of wind.");
            gale.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 20f));

            var quake = Spell(l, "earthquake", "Earthquake", SpellCategory.Earth, SpellDelivery.Self, DamageType.Earth, 45f, 12f, 35f,
                new Color(0.6f, 0.45f, 0.3f), new Color(0.85f, 0.7f, 0.45f), "Eq", "Shakes the earth beneath your feet, stunning and damaging all nearby.");
            quake.areaRadius = 7f; quake.effects.Add(new SpellEffectData(SpellEffectType.Knockback, 12f));
            quake.effects.Add(new SpellEffectData(SpellEffectType.Slow, 0.6f, 3f));

            var blink = Spell(l, "phase_blink", "Phase Blink", SpellCategory.Space, SpellDelivery.Teleport, DamageType.Arcane, 10f, 2f, 0f,
                new Color(0.9f, 0.5f, 1f), new Color(0.5f, 0.85f, 1f), "Pb", "Instantly blink behind your target.");
            blink.range = 15f; blink.homing = 999f;
        }

        // ------------------------------------------------------------------ Creatures
        private static void AddEnemies(List<EnemyDefinition> l)
        {
            var slime = Enemy(l, "slime", "Slime", CreatureBody.Slime, new Color(0.4f, 0.9f, 0.55f), new Color(0.85f, 1f, 0.9f), 30f, 6f, 1.8f, 3.4f);
            slime.detectionRadius = 11f; slime.attackRange = 1.4f; slime.attackCooldown = 1.3f;
            slime.loot.Add(new LootEntry("slime_gel", 1, 2)); slime.loot.Add(new LootEntry("mana_essence", 1, 1, 0.2f));
            slime.biomes.AddRange(new[] { Biome.Grassland, Biome.Forest, Biome.MagicGrove, Biome.Beach, Biome.Swamp });
            slime.spawnWeight = 1.3f; slime.maxGroupSize = 3; slime.scale = 0.9f;

            var wolf = Enemy(l, "forest_wolf", "Forest Wolf", CreatureBody.Wolf, new Color(0.45f, 0.48f, 0.55f), new Color(0.85f, 0.86f, 0.9f), 48f, 10f, 3f, 7.2f);
            wolf.detectionRadius = 18f; wolf.attackRange = 1.9f; wolf.attackCooldown = 1.1f;
            wolf.loot.Add(new LootEntry("raw_meat", 1, 2)); wolf.loot.Add(new LootEntry("hide", 1, 2));
            wolf.biomes.AddRange(new[] { Biome.Forest, Biome.Snow, Biome.Grassland });
            wolf.spawnWeight = 0.8f; wolf.nightMultiplier = 1.6f; wolf.maxGroupSize = 2;

            var skel = Enemy(l, "skeleton", "Skeleton", CreatureBody.Skeleton, new Color(0.93f, 0.9f, 0.82f), new Color(0.55f, 0.35f, 0.85f), 52f, 11f, 2.2f, 4.2f);
            skel.detectionRadius = 20f; skel.attackRange = 1.8f; skel.attackCooldown = 1.5f; skel.rangedSpellId = "bone_bolt"; skel.armor = 8f;
            skel.loot.Add(new LootEntry("bone", 1, 3)); skel.loot.Add(new LootEntry("iron_ore", 1, 2, 0.35f)); skel.loot.Add(new LootEntry("crystal", 1, 1, 0.1f));
            skel.biomes.AddRange(new[] { Biome.Grassland, Biome.Forest, Biome.Desert, Biome.Snow, Biome.Mountain, Biome.MagicGrove, Biome.Swamp, Biome.Volcanic });
            skel.spawnWeight = 1f; skel.dayMultiplier = 0f; skel.nightMultiplier = 1.8f;

            var gob = Enemy(l, "goblin", "Goblin", CreatureBody.Goblin, new Color(0.5f, 0.72f, 0.3f), new Color(0.6f, 0.35f, 0.2f), 40f, 9f, 3f, 5.6f);
            gob.detectionRadius = 16f; gob.attackRange = 1.7f; gob.attackCooldown = 0.95f; gob.scale = 0.85f;
            gob.loot.Add(new LootEntry("iron_ore", 1, 1, 0.5f)); gob.loot.Add(new LootEntry("berries", 1, 3, 0.6f)); gob.loot.Add(new LootEntry("fiber", 1, 3, 0.7f));
            gob.biomes.AddRange(new[] { Biome.Grassland, Biome.Desert, Biome.Forest });
            gob.spawnWeight = 0.9f; gob.maxGroupSize = 3;
        }

        private static EnemyDefinition Enemy(List<EnemyDefinition> l, string id, string name, CreatureBody body, Color a, Color b, float hp, float dmg, float walk, float run)
        {
            var e = ScriptableObject.CreateInstance<EnemyDefinition>();
            e.name = "Enemy_" + id;
            e.id = id; e.displayName = name; e.body = body; e.primaryColor = a; e.secondaryColor = b;
            e.maxHealth = hp; e.damage = dmg; e.moveSpeed = walk; e.runSpeed = run;
            l.Add(e);
            return e;
        }

        private static void AddAnimals(List<AnimalDefinition> l)
        {
            var deer = Animal(l, "deer", "Deer", CreatureBody.Deer, new Color(0.72f, 0.5f, 0.32f), new Color(0.96f, 0.92f, 0.85f), 35f, 2f, 7.5f);
            deer.loot.Add(new LootEntry("raw_meat", 2, 3)); deer.loot.Add(new LootEntry("hide", 1, 2));
            deer.biomes.AddRange(new[] { Biome.Forest, Biome.Grassland, Biome.MagicGrove });
            deer.maxGroupSize = 3; deer.skittishRadius = 9f;

            var rabbit = Animal(l, "rabbit", "Rabbit", CreatureBody.Rabbit, new Color(0.92f, 0.9f, 0.88f), new Color(1f, 0.75f, 0.8f), 10f, 1.6f, 6.5f);
            rabbit.loot.Add(new LootEntry("raw_meat", 1, 1)); rabbit.loot.Add(new LootEntry("hide", 1, 1, 0.4f));
            rabbit.biomes.AddRange(new[] { Biome.Grassland, Biome.Desert, Biome.Snow, Biome.Beach });
            rabbit.maxGroupSize = 2; rabbit.skittishRadius = 6f; rabbit.scale = 0.9f;
        }

        private static AnimalDefinition Animal(List<AnimalDefinition> l, string id, string name, CreatureBody body, Color a, Color b, float hp, float walk, float run)
        {
            var d = ScriptableObject.CreateInstance<AnimalDefinition>();
            d.name = "Animal_" + id;
            d.id = id; d.displayName = name; d.body = body; d.primaryColor = a; d.secondaryColor = b;
            d.maxHealth = hp; d.moveSpeed = walk; d.runSpeed = run;
            l.Add(d);
            return d;
        }

        // ------------------------------------------------------------------ Building
        private static void AddPieces(List<BuildingPieceDefinition> l)
        {
            Piece(l, "wooden_wall", "Wooden Wall", BuildingShape.Wall, new Vector3(2f, 2.5f, 0.22f));
            Piece(l, "wooden_floor", "Wooden Floor", BuildingShape.Floor, new Vector3(2f, 0.2f, 2f));
            Piece(l, "wooden_door", "Wooden Door", BuildingShape.Door, new Vector3(2f, 2.5f, 0.22f));
            var fire = Piece(l, "campfire", "Campfire", BuildingShape.Campfire, new Vector3(1.3f, 0.7f, 1.3f));
            fire.gridSize = 0f; fire.rotationStep = 45f;
            fire.primaryColor = new Color(0.5f, 0.5f, 0.52f); fire.secondaryColor = new Color(0.55f, 0.36f, 0.2f);

            // New station / furniture pieces
            var forge = Piece(l, "forge", "Forge", BuildingShape.Forge, new Vector3(1.4f, 1.3f, 1.0f));
            forge.gridSize = 0f; forge.rotationStep = 90f;
            forge.primaryColor = new Color(0.45f, 0.42f, 0.4f); forge.secondaryColor = new Color(0.6f, 0.6f, 0.65f);

            var wb = Piece(l, "workbench", "Workbench", BuildingShape.Workbench, new Vector3(1.5f, 0.9f, 0.75f));
            wb.gridSize = 0f; wb.rotationStep = 90f;
            wb.primaryColor = new Color(0.72f, 0.5f, 0.3f); wb.secondaryColor = new Color(0.78f, 0.58f, 0.36f);

            var alch = Piece(l, "alchemy_table", "Alchemy Table", BuildingShape.AlchemyTable, new Vector3(1.3f, 0.9f, 0.65f));
            alch.gridSize = 0f; alch.rotationStep = 90f;
            alch.primaryColor = new Color(0.25f, 0.4f, 0.25f); alch.secondaryColor = new Color(0.3f, 0.9f, 0.5f);

            var chest = Piece(l, "wooden_chest", "Wooden Chest", BuildingShape.Chest, new Vector3(0.9f, 0.7f, 0.65f));
            chest.gridSize = 0f; chest.rotationStep = 90f;
            chest.primaryColor = new Color(0.72f, 0.5f, 0.3f); chest.secondaryColor = new Color(0.8f, 0.65f, 0.2f);

            Piece(l, "wooden_stairs", "Wooden Stairs", BuildingShape.Stairs, new Vector3(2f, 2f, 2f));
            Piece(l, "wooden_roof", "Wooden Roof", BuildingShape.Roof, new Vector3(2f, 1f, 2f));
        }

        private static BuildingPieceDefinition Piece(List<BuildingPieceDefinition> l, string id, string name, BuildingShape shape, Vector3 size)
        {
            var p = ScriptableObject.CreateInstance<BuildingPieceDefinition>();
            p.name = "Piece_" + id;
            p.id = id; p.displayName = name; p.itemId = id; p.shape = shape; p.size = size;
            l.Add(p);
            return p;
        }

        // ------------------------------------------------------------------ Resource nodes
        private static ResourceNodeDefinition Node(List<ResourceNodeDefinition> l, string id, string name, NodeVisual visual, ToolType tool, int tier, float hp,
            float density, string verb, string sound, params Biome[] biomes)
        {
            var n = ScriptableObject.CreateInstance<ResourceNodeDefinition>();
            n.name = "Node_" + id;
            n.id = id; n.displayName = name; n.visual = visual; n.preferredTool = tool; n.minToolTier = tier; n.maxHealth = hp;
            n.density = density; n.actionVerb = verb; n.hitSound = sound;
            n.biomes.AddRange(biomes);
            l.Add(n);
            return n;
        }

        private static void AddNodes(List<ResourceNodeDefinition> l)
        {
            var oak = Node(l, "oak_tree", "Oak Tree", NodeVisual.OakTree, ToolType.Axe, 0, 30f, 0.09f, "Chop", "hit_wood", Biome.Grassland, Biome.Forest, Biome.Swamp);
            oak.drops.Add(new LootEntry("wood", 4, 6)); oak.perHitDrops.Add(new LootEntry("wood", 1, 1, 0.45f));
            oak.colliderRadius = 0.45f; oak.colliderHeight = 4f; oak.respawnSeconds = 420f;

            var pine = Node(l, "pine_tree", "Pine Tree", NodeVisual.PineTree, ToolType.Axe, 0, 34f, 0.11f, "Chop", "hit_wood", Biome.Forest, Biome.Snow, Biome.Mountain);
            pine.drops.Add(new LootEntry("wood", 5, 7)); pine.perHitDrops.Add(new LootEntry("wood", 1, 1, 0.45f));
            pine.colliderRadius = 0.4f; pine.colliderHeight = 5f; pine.respawnSeconds = 420f;

            var magic = Node(l, "mystic_tree", "Mystic Tree", NodeVisual.MagicTree, ToolType.Axe, 1, 45f, 0.12f, "Chop", "hit_wood", Biome.MagicGrove);
            magic.drops.Add(new LootEntry("wood", 4, 6)); magic.drops.Add(new LootEntry("mana_essence", 1, 2));
            magic.perHitDrops.Add(new LootEntry("wood", 1, 1, 0.35f));
            magic.colliderRadius = 0.5f; magic.colliderHeight = 5f; magic.respawnSeconds = 600f;

            var bush = Node(l, "berry_bush", "Berry Bush", NodeVisual.Bush, ToolType.None, 0, 6f, 0.05f, "Pick", "eat", Biome.Grassland, Biome.Forest, Biome.MagicGrove, Biome.Swamp);
            bush.drops.Add(new LootEntry("berries", 2, 4)); bush.drops.Add(new LootEntry("fiber", 1, 2, 0.6f));
            bush.colliderRadius = 0.7f; bush.colliderHeight = 1.2f; bush.solid = false; bush.respawnSeconds = 240f;

            var fiber = Node(l, "fiber_plant", "Fiber Grass", NodeVisual.FiberPlant, ToolType.None, 0, 3f, 0.07f, "Harvest", "eat", Biome.Grassland, Biome.Forest, Biome.Beach, Biome.MagicGrove, Biome.Swamp);
            fiber.drops.Add(new LootEntry("fiber", 2, 3));
            fiber.colliderRadius = 0.5f; fiber.colliderHeight = 1f; fiber.solid = false; fiber.respawnSeconds = 180f;

            var pebbles = Node(l, "stone_pile", "Loose Stones", NodeVisual.Pebbles, ToolType.None, 0, 4f, 0.035f, "Collect", "hit_stone",
                Biome.Grassland, Biome.Forest, Biome.Beach, Biome.Desert, Biome.Mountain, Biome.Snow, Biome.Volcanic);
            pebbles.drops.Add(new LootEntry("stone", 2, 3));
            pebbles.colliderRadius = 0.6f; pebbles.colliderHeight = 0.6f; pebbles.solid = false; pebbles.respawnSeconds = 240f;

            var rock = Node(l, "rock", "Boulder", NodeVisual.Rock, ToolType.Pickaxe, 1, 40f, 0.04f, "Mine", "hit_stone",
                Biome.Grassland, Biome.Forest, Biome.Desert, Biome.Mountain, Biome.Snow, Biome.Beach, Biome.Volcanic);
            rock.drops.Add(new LootEntry("stone", 4, 6)); rock.perHitDrops.Add(new LootEntry("stone", 1, 1, 0.5f));
            rock.colliderRadius = 1f; rock.colliderHeight = 1.6f; rock.minGroundNormalY = 0.6f;

            var iron = Node(l, "iron_vein", "Iron Vein", NodeVisual.IronVein, ToolType.Pickaxe, 2, 55f, 0.035f, "Mine", "hit_stone", Biome.Mountain, Biome.Snow, Biome.Desert, Biome.Forest, Biome.Volcanic);
            iron.drops.Add(new LootEntry("iron_ore", 2, 4)); iron.drops.Add(new LootEntry("stone", 1, 2));
            iron.colliderRadius = 1f; iron.colliderHeight = 1.5f; iron.minGroundNormalY = 0.55f; iron.respawnSeconds = 600f;

            var crystal = Node(l, "crystal_cluster", "Aether Crystal", NodeVisual.Crystal, ToolType.Pickaxe, 2, 45f, 0.03f, "Mine", "zap", Biome.MagicGrove, Biome.Mountain, Biome.Snow, Biome.Volcanic);
            crystal.drops.Add(new LootEntry("crystal", 2, 3)); crystal.drops.Add(new LootEntry("mana_essence", 1, 1, 0.5f));
            crystal.colliderRadius = 0.8f; crystal.colliderHeight = 2f; crystal.minGroundNormalY = 0.55f; crystal.respawnSeconds = 900f;

            var cactus = Node(l, "cactus", "Cactus", NodeVisual.Cactus, ToolType.None, 0, 8f, 0.06f, "Harvest", "hit_wood", Biome.Desert);
            cactus.drops.Add(new LootEntry("cactus_fruit", 1, 2)); cactus.drops.Add(new LootEntry("fiber", 1, 2));
            cactus.colliderRadius = 0.45f; cactus.colliderHeight = 2.4f; cactus.respawnSeconds = 300f;
        }

        // ------------------------------------------------------------------ NPCs
        private static NPCDefinition MakeNPC(List<NPCDefinition> l, string id, string name, NPCRole role, Color skin, Color cloth, Biome biome)
        {
            var d = ScriptableObject.CreateInstance<NPCDefinition>();
            d.name = "NPC_" + id; d.id = id; d.displayName = name; d.role = role;
            d.skinColor = skin; d.clothColor = cloth; d.preferredBiome = biome;
            l.Add(d);
            return d;
        }

        private static void AddNPCs(List<NPCDefinition> l)
        {
            var elder = MakeNPC(l, "village_elder", "Elder Tomir", NPCRole.QuestGiver,
                new Color(0.72f, 0.6f, 0.5f), new Color(0.3f, 0.35f, 0.6f), Biome.Grassland);
            elder.defaultLines.Add(new DialogueLine { text = "Brave adventurer, our village needs your help!" });
            elder.defaultLines.Add(new DialogueLine { text = "The Ancient Tower holds great secrets. Beware its guardians." });
            elder.offeredQuestId = "quest_slay_wolves";

            var merchant = MakeNPC(l, "trader_mira", "Trader Mira", NPCRole.Merchant,
                new Color(0.85f, 0.7f, 0.55f), new Color(0.6f, 0.35f, 0.2f), Biome.Grassland);
            merchant.defaultLines.Add(new DialogueLine { text = "I have fine goods for sale. What do you need?" });
            merchant.wares.Add(new TradeEntry { itemId = "health_potion", price = 30,  sellPrice = 10,  stock = -1 });
            merchant.wares.Add(new TradeEntry { itemId = "mana_potion",   price = 35,  sellPrice = 12,  stock = -1 });
            merchant.wares.Add(new TradeEntry { itemId = "iron_ingot",    price = 20,  sellPrice = 8,   stock = 10 });
            merchant.wares.Add(new TradeEntry { itemId = "crystal",       price = 45,  sellPrice = 15,  stock = 5  });
            // Merchant buys gems from players (high sellPrice, low buy stock)
            merchant.wares.Add(new TradeEntry { itemId = "ruby",          price = 120, sellPrice = 60,  stock = 3  });
            merchant.wares.Add(new TradeEntry { itemId = "sapphire",      price = 120, sellPrice = 60,  stock = 3  });
            merchant.wares.Add(new TradeEntry { itemId = "emerald",       price = 150, sellPrice = 75,  stock = 2  });
            merchant.wares.Add(new TradeEntry { itemId = "topaz",         price = 90,  sellPrice = 45,  stock = 3  });
            merchant.wares.Add(new TradeEntry { itemId = "amethyst",      price = 180, sellPrice = 90,  stock = 2  });
            merchant.wares.Add(new TradeEntry { itemId = "black_opal",    price = 350, sellPrice = 175, stock = 1  });
            merchant.wares.Add(new TradeEntry { itemId = "soul_gem",      price = 500, sellPrice = 250, stock = 1  });
            merchant.wares.Add(new TradeEntry { itemId = "void_shard",    price = 999, sellPrice = 500, stock = 1  });

            var guard = MakeNPC(l, "village_guard", "Guard Arvil", NPCRole.Guard,
                new Color(0.65f, 0.55f, 0.45f), new Color(0.45f, 0.5f, 0.55f), Biome.Grassland);
            guard.defaultLines.Add(new DialogueLine { text = "Move along, traveller. Keep the peace." });
            guard.defaultLines.Add(new DialogueLine { text = "Watch out for wolves near the forest at night." });

            var innkeeper = MakeNPC(l, "innkeeper_bela", "Innkeeper Bela", NPCRole.Innkeeper,
                new Color(0.8f, 0.65f, 0.5f), new Color(0.55f, 0.3f, 0.2f), Biome.Grassland);
            innkeeper.defaultLines.Add(new DialogueLine { text = "Rest your weary bones here, traveller!" });
            innkeeper.defaultLines.Add(new DialogueLine { text = "I hear the Mystic Grove is beautiful this time of year." });
        }

        // ------------------------------------------------------------------ Quests
        private static void AddQuests(List<QuestDefinition> l)
        {
            // Quest 1: Slay wolves
            var q1 = ScriptableObject.CreateInstance<QuestDefinition>();
            q1.name = "Quest_slay_wolves"; q1.id = "quest_slay_wolves";
            q1.displayName = "Wolf Threat";
            q1.description = "The village is plagued by forest wolves. Defeat 5 wolves to make the area safe.";
            q1.giverNpcId = "village_elder";
            q1.objectives.Add(new QuestObjectiveDefinition { id = "kill_wolves", description = "Defeat 5 wolves", type = QuestObjectiveType.KillEnemy, targetId = "forest_wolf", requiredCount = 5 });
            q1.reward = new QuestReward { xp = 150, gold = 50, itemId = "iron_ingot", itemCount = 3 };
            q1.nextQuestId = "quest_ancient_tower";
            l.Add(q1);

            // Quest 2: Reach the Ancient Tower
            var q2 = ScriptableObject.CreateInstance<QuestDefinition>();
            q2.name = "Quest_ancient_tower"; q2.id = "quest_ancient_tower";
            q2.displayName = "The Ancient Tower";
            q2.description = "Seek the Ancient Tower that floats above the sky islands. It is said to hold the secret of OVION.";
            q2.giverNpcId = "village_elder";
            q2.objectives.Add(new QuestObjectiveDefinition { id = "collect_crystals", description = "Collect 10 Aether Crystals", type = QuestObjectiveType.CollectItem, targetId = "crystal", requiredCount = 10 });
            q2.objectives.Add(new QuestObjectiveDefinition { id = "craft_amulet", description = "Craft a Crystal Amulet", type = QuestObjectiveType.CraftItem, targetId = "crystal_amulet", requiredCount = 1 });
            q2.reward = new QuestReward { xp = 500, gold = 200 };
            l.Add(q2);

            // Quest 3: Gather supplies
            var q3 = ScriptableObject.CreateInstance<QuestDefinition>();
            q3.name = "Quest_supplies"; q3.id = "quest_supplies";
            q3.displayName = "Village Supplies";
            q3.description = "Trader Mira needs supplies. Bring her 20 wood and 10 fiber.";
            q3.giverNpcId = "trader_mira";
            q3.objectives.Add(new QuestObjectiveDefinition { id = "get_wood", description = "Collect 20 Wood", type = QuestObjectiveType.CollectItem, targetId = "wood", requiredCount = 20 });
            q3.objectives.Add(new QuestObjectiveDefinition { id = "get_fiber", description = "Collect 10 Fiber", type = QuestObjectiveType.CollectItem, targetId = "fiber", requiredCount = 10 });
            q3.reward = new QuestReward { xp = 80, gold = 40, itemId = "health_potion", itemCount = 2 };
            q3.repeatable = true;
            l.Add(q3);
        }

        // ------------------------------------------------------------------ Mounts
        private static MountDefinition MakeMount(List<MountDefinition> l, string id, string name, MountBody body, float walk, float sprint, Color a, Color b)
        {
            var m = ScriptableObject.CreateInstance<MountDefinition>();
            m.name = "Mount_" + id; m.id = id; m.displayName = name; m.body = body;
            m.walkSpeed = walk; m.sprintSpeed = sprint; m.primaryColor = a; m.secondaryColor = b;
            l.Add(m);
            return m;
        }

        private static void AddMounts(List<MountDefinition> l)
        {
            var horse = MakeMount(l, "brown_horse", "Brown Horse", MountBody.Horse, 7f, 14f,
                new Color(0.55f, 0.35f, 0.2f), new Color(0.3f, 0.18f, 0.1f));
            horse.jumpHeight = 1.8f; horse.tameItemId = "raw_meat";

            var white = MakeMount(l, "white_horse", "White Horse", MountBody.Horse, 7.5f, 15f,
                new Color(0.95f, 0.92f, 0.88f), new Color(0.75f, 0.72f, 0.68f));
            white.jumpHeight = 2f; white.tameItemId = "raw_meat";

            var wolf = MakeMount(l, "mount_wolf", "Storm Wolf", MountBody.Wolf, 8f, 16f,
                new Color(0.4f, 0.42f, 0.5f), new Color(0.75f, 0.78f, 0.9f));
            wolf.jumpHeight = 2.2f; wolf.tameItemId = "raw_meat";

            var griffin = MakeMount(l, "griffin", "Golden Griffin", MountBody.Griffin, 6f, 13f,
                new Color(0.9f, 0.75f, 0.3f), new Color(0.6f, 0.45f, 0.15f));
            griffin.canFly = true; griffin.flySpeed = 11f; griffin.tameItemId = "crystal";
        }

    }
}
