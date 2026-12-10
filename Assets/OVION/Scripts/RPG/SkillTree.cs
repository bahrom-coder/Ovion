using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum SkillId
    {
        // Combat
        SwordMastery, BowMastery, ArmorTraining, CriticalStrike,
        // Survival
        Foraging, Herbalism, MiningExpert, FishingLuck,
        // Magic
        ManaPool, SpellPower, ElementalAffinity, QuickCast,
        // Vitality
        IronBody, Regeneration, Endurance, SwiftFoot
    }

    public readonly struct SkillDef
    {
        public readonly SkillId   id;
        public readonly string    name, description;
        public readonly int       maxLevel;
        public readonly SkillId[] requires;

        public SkillDef(SkillId id, string name, string desc, int max = 3, params SkillId[] req)
        { this.id = id; this.name = name; this.description = desc; maxLevel = max; requires = req; }
    }

    public sealed class SkillTree : MonoBehaviour
    {
        public static SkillTree Instance { get; private set; }

        private readonly Dictionary<SkillId, int> _levels  = new Dictionary<SkillId, int>();
        public int SkillPoints { get; private set; }

        public static readonly SkillDef[] AllSkills = {
            new SkillDef(SkillId.SwordMastery,    "Sword Mastery",    "+8% melee damage per level"),
            new SkillDef(SkillId.BowMastery,       "Bow Mastery",      "+10% bow damage per level"),
            new SkillDef(SkillId.ArmorTraining,    "Armor Training",   "+3 armor per level"),
            new SkillDef(SkillId.CriticalStrike,   "Critical Strike",  "+5% crit chance per level", 3, SkillId.SwordMastery),
            new SkillDef(SkillId.Foraging,         "Foraging",         "+1 extra resource per level"),
            new SkillDef(SkillId.Herbalism,        "Herbalism",        "Herbs give 50% more effect", 2),
            new SkillDef(SkillId.MiningExpert,     "Mining Expert",    "+1 ore per hit per level"),
            new SkillDef(SkillId.FishingLuck,      "Fishing Luck",     "+15% rare fish chance per level", 3, SkillId.Foraging),
            new SkillDef(SkillId.ManaPool,         "Mana Pool",        "+20 max mana per level"),
            new SkillDef(SkillId.SpellPower,       "Spell Power",      "+10% spell damage per level", 3, SkillId.ManaPool),
            new SkillDef(SkillId.ElementalAffinity,"Elemental Affinity","+15% elemental damage", 2, SkillId.SpellPower),
            new SkillDef(SkillId.QuickCast,        "Quick Cast",       "-0.3s spell cooldown per level", 3, SkillId.ManaPool),
            new SkillDef(SkillId.IronBody,         "Iron Body",        "+20 max HP per level"),
            new SkillDef(SkillId.Regeneration,     "Regeneration",     "+0.5 HP/s regen per level", 3, SkillId.IronBody),
            new SkillDef(SkillId.Endurance,        "Endurance",        "+20 max stamina per level"),
            new SkillDef(SkillId.SwiftFoot,        "Swift Foot",       "+5% move speed per level", 2, SkillId.Endurance),
        };

        private void Awake()
        {
            Instance = this;
            foreach (var d in AllSkills) _levels[d.id] = 0;
        }

        public int GetLevel(SkillId id) => _levels.TryGetValue(id, out int l) ? l : 0;

        public bool CanUnlock(SkillId id)
        {
            if (SkillPoints <= 0) return false;
            var def = GetDef(id);
            if (GetLevel(id) >= def.maxLevel) return false;
            foreach (var req in def.requires) if (GetLevel(req) == 0) return false;
            return true;
        }

        public bool TryUnlock(SkillId id)
        {
            if (!CanUnlock(id)) return false;
            _levels[id]++;
            SkillPoints--;
            ApplyPassive(id, 1);
            GameEvents.Notify($"Skill unlocked: {GetDef(id).name} Lv{_levels[id]}!", new Color(0.5f, 1f, 0.5f));
            return true;
        }

        public void AddSkillPoint(int count = 1)
        {
            SkillPoints += count;
            GameEvents.Notify($"+{count} Skill Point!", new Color(1f, 1f, 0.3f));
        }

        private void ApplyPassive(SkillId id, int levelGained)
        {
            var vitals = GetComponent<PlayerVitals>();
            var tuning = vitals?.Stats?.Tuning;
            if (tuning == null) return;
            switch (id)
            {
                case SkillId.IronBody:      tuning.baseMaxHealth  += 20f * levelGained; break;
                case SkillId.ManaPool:      tuning.baseMaxMana    += 20f * levelGained; break;
                case SkillId.Endurance:     tuning.baseMaxStamina += 20f * levelGained; break;
                case SkillId.ArmorTraining: vitals.Stats.Armor    += 3f  * levelGained; break;
            }
        }

        // Stat queries used by other systems
        public float MeleeDamageBonus()    => GetLevel(SkillId.SwordMastery)  * 0.08f;
        public float BowDamageBonus()      => GetLevel(SkillId.BowMastery)    * 0.10f;
        public float SpellPowerBonus()     => GetLevel(SkillId.SpellPower)    * 0.10f;
        public float CritChance()          => GetLevel(SkillId.CriticalStrike)* 0.05f;
        public float MoveSpeedBonus()      => GetLevel(SkillId.SwiftFoot)     * 0.05f;
        public float RegenPerSec()         => GetLevel(SkillId.Regeneration)  * 0.5f;
        public int   ExtraMineYield()      => GetLevel(SkillId.MiningExpert);
        public float FishRareBonus()       => GetLevel(SkillId.FishingLuck)   * 0.15f;
        public float ElementalBonus()      => GetLevel(SkillId.ElementalAffinity) * 0.15f;

        private static SkillDef GetDef(SkillId id)
        {
            foreach (var d in AllSkills) if (d.id == id) return d;
            return AllSkills[0];
        }
    }
}
