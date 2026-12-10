using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class BestiaryEntry
    {
        public string Id;
        public string DisplayName;
        public string Description;
        public DamageType Weakness;
        public string DropHint;
        public int    KillCount;
        public bool   Discovered => KillCount > 0;
    }

    public static class Bestiary
    {
        private static readonly Dictionary<string, BestiaryEntry> _entries =
            new Dictionary<string, BestiaryEntry>();

        static Bestiary()
        {
            Register("wolf",        "Wolf",        "Aggressive pack hunter.",            DamageType.Fire,      "wolf_pelt, raw_meat");
            Register("boar",        "Boar",        "Territorial woodland creature.",      DamageType.Lightning, "boar_tusk, raw_meat");
            Register("skeleton",    "Skeleton",    "Undead warrior raised by dark magic.",DamageType.Light,     "bone, iron_scrap");
            Register("zombie",      "Zombie",      "Mindless undead, slow but tough.",    DamageType.Fire,      "rotten_flesh, grave_dust");
            Register("ice_golem",   "Ice Golem",   "Animated ice, immune to cold.",       DamageType.Fire,      "ice_shard, soul_gem");
            Register("fire_imp",    "Fire Imp",    "Mischievous fire creature.",          DamageType.Ice,       "fire_essence, sulfur");
            Register("water_spirit","Water Spirit","Elemental of pure water.",            DamageType.Lightning, "water_gem, spirit_ash");
            Register("troll",       "Troll",       "Regenerating cave dweller.",          DamageType.Fire,      "troll_hide, gold_ore");
            Register("vampire",     "Vampire",     "Blood-drinking creature of night.",   DamageType.Light,     "blood_vial, shadow_gem");
            Register("wraith",      "Wraith",      "Ghostly undead spirit.",              DamageType.Light,     "ectoplasm, soul_gem");
            Register("bandit",      "Bandit",      "Outlaw preying on travelers.",        DamageType.Physical,  "gold_coin, iron_sword");
            Register("dragon",      "Dragon",      "Ancient fire-breathing beast.",       DamageType.Ice,       "dragon_scale, dragon_claw, legendary_gem");
        }

        private static void Register(string id, string name, string desc, DamageType weak, string drops)
        {
            _entries[id] = new BestiaryEntry
            {
                Id = id, DisplayName = name, Description = desc,
                Weakness = weak, DropHint = drops
            };
        }

        public static BestiaryEntry Get(string id) =>
            _entries.TryGetValue(id, out var e) ? e : null;

        public static IEnumerable<BestiaryEntry> All => _entries.Values;

        public static void OnKill(string id)
        {
            if (_entries.TryGetValue(id, out var e))
            {
                bool wasUnknown = !e.Discovered;
                e.KillCount++;
                if (wasUnknown)
                    GameEvents.Notify($"Bestiary: {e.DisplayName} discovered!", new Color(0.7f, 1f, 0.7f));
                AchievementSystem.Track("first_kill");
            }
        }
    }
}
