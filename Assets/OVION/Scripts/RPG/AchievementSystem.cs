using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class Achievement
    {
        public string Id;
        public string Name;
        public string Description;
        public bool   Unlocked;
        public int    Progress;
        public int    Goal;
        public string Reward;

        public float ProgressPct => Goal > 0 ? (float)Progress / Goal : 1f;
    }

    public static class AchievementSystem
    {
        private static readonly Dictionary<string, Achievement> _all =
            new Dictionary<string, Achievement>();

        static AchievementSystem()
        {
            Register("first_kill",    "First Blood",      "Kill your first enemy",           1,  "gold_coin", 5);
            Register("kill_100",      "Warrior",          "Kill 100 enemies",                100, "iron_sword", 1);
            Register("kill_1000",     "Champion",         "Kill 1000 enemies",               1000, "soul_gem", 3);
            Register("dungeon_10",    "Dungeon Diver",    "Reach dungeon floor 10",          10, "gem_ore", 2);
            Register("dungeon_50",    "Abyss Walker",     "Reach dungeon floor 50",          50, "legendary_gem", 1);
            Register("fish_50",       "Master Fisher",    "Catch 50 fish",                   50, "fishing_rod", 1);
            Register("mine_100",      "Master Miner",     "Mine 100 ores",                   100, "gold_ingot", 5);
            Register("craft_50",      "Craftsman",        "Craft 50 items",                  50, "workbench", 1);
            Register("cook_20",       "Chef",             "Cook 20 meals",                   20, "raw_meat", 10);
            Register("world_boss",    "Boss Slayer",      "Defeat a world boss",             1,  "soul_gem", 2);
            Register("max_level",     "Legend",           "Reach max level",                 1,  "soul_gem", 5);
            Register("tame_pet",      "Beastmaster",      "Tame your first pet",             1,  "raw_meat", 5);
            Register("ride_mount",    "Rider",            "Ride a mount",                    1,  "gold_coin", 3);
            Register("swim_1000",     "Deep Diver",       "Swim 1000 meters",                1000, "fish_gold", 1);
            Register("bounty_complete","Bounty Hunter",   "Complete a bounty contract",       1,  "gold_coin", 50);
            Register("treasure_found", "Treasure Hunter", "Open a treasure chest",            1,  "soul_gem", 1);
            Register("first_sleep",    "Sweet Dreams",    "Sleep in a bed",                   1,  "health_potion", 2);
            Register("recipe_found",   "Scholar",         "Discover a recipe scroll",         1,  "mana_potion", 2);
            Register("enchant_weapon", "Enchanter",       "Enchant a weapon",                 1,  "soul_gem", 1);
            Register("first_breed",    "Animal Lover",    "Breed two animals",                 1,  "raw_meat", 10);
            Register("portal_enter",   "Dimension Hopper","Enter a dimension portal",           1,  "soul_gem", 2);
            Register("creative_mode",  "Creative Builder","Toggle creative mode",               1,  "legendary_gem", 1);
        }

        private static void Register(string id, string name, string desc, int goal, string reward, int rewardCount)
        {
            _all[id] = new Achievement
            {
                Id = id, Name = name, Description = desc,
                Goal = goal, Reward = reward, Progress = 0
            };
        }

        public static void Track(string id, int amount = 1)
        {
            if (!_all.TryGetValue(id, out var a) || a.Unlocked) return;
            a.Progress += amount;
            if (a.Progress >= a.Goal) Unlock(a);
        }

        private static void Unlock(Achievement a)
        {
            a.Unlocked = true;
            GameEvents.Notify($"🏆 Achievement: {a.Name}!", new Color(1f, 0.85f, 0.1f));
            AudioService.PlayUI("level_up", 0.8f);

            var inv = GameSession.Instance?.Player?.Inventory?.Inventory;
            if (inv != null && a.Reward != null) inv.Add(a.Reward, 1);
        }

        public static IEnumerable<Achievement> All => _all.Values;
        public static Achievement Get(string id) => _all.TryGetValue(id, out var a) ? a : null;
    }
}
