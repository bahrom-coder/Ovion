using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum SpellCategory { Fire, Ice, Lightning, Light, Wind, Earth, Arcane, Space, Water, Dark }
    public enum SpellDelivery { Projectile, Instant, Self, TargetArea, Teleport }
    public enum SpellEffectType { Damage, Heal, Shield, Knockback, Slow, Burn, Lifesteal, Cleanse }

    /// <summary>One modular effect. A spell is just a list of these plus a delivery method.</summary>
    [Serializable]
    public struct SpellEffectData
    {
        public SpellEffectType type;
        [Tooltip("Amount: damage multiplier for Damage, HP for Heal/Shield, force for Knockback, fraction for Slow/Lifesteal, DPS for Burn.")]
        public float magnitude;
        public float duration;

        public SpellEffectData(SpellEffectType type, float magnitude, float duration = 0f)
        {
            this.type = type;
            this.magnitude = magnitude;
            this.duration = duration;
        }
    }

    /// <summary>
    /// Data-driven spell. New spells are created as assets – no new code needed – by combining a
    /// delivery method, element and effect list. Designed to scale to 1000+ entries.
    /// </summary>
    [CreateAssetMenu(menuName = "OVION/Spell Definition", fileName = "Spell_")]
    public sealed class SpellDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id = "spell";
        public string displayName = "Spell";
        [TextArea] public string description = "";
        public SpellCategory category = SpellCategory.Arcane;
        public string iconGlyph = "*";

        [Header("Casting")]
        public SpellDelivery delivery = SpellDelivery.Projectile;
        public float manaCost = 10f;
        public float cooldown = 1f;
        public float baseDamage = 10f;
        public DamageType damageType = DamageType.Arcane;
        public float range = 30f;
        public float projectileSpeed = 25f;
        public float projectileRadius = 0.35f;
        public float areaRadius = 0f;
        [Tooltip("Degrees per second a projectile turns toward its target (0 = straight).")]
        public float homing = 0f;
        public int maxLevel = 10;
        [Tooltip("False for creature-only spells (they never appear in the player spellbook).")]
        public bool playerSpell = true;

        [Header("Effects")]
        public List<SpellEffectData> effects = new List<SpellEffectData>();

        [Header("Presentation")]
        public Color primaryColor = Color.white;
        public Color secondaryColor = Color.cyan;
        public string castSound = "cast";
        public string impactSound = "explode";

        // ---- Progression formulas (kept here so every spell scales consistently) ----
        public const float DamagePerLevel = 0.12f;
        public const float ManaReductionPerLevel = 0.03f;

        public float GetDamage(int level) => baseDamage * (1f + DamagePerLevel * (Mathf.Clamp(level, 1, maxLevel) - 1));
        public float GetManaCost(int level) => manaCost * Mathf.Max(0.5f, 1f - ManaReductionPerLevel * (Mathf.Clamp(level, 1, maxLevel) - 1));
        public float GetCooldown(int level) => cooldown * Mathf.Max(0.6f, 1f - 0.02f * (Mathf.Clamp(level, 1, maxLevel) - 1));
        public float GetEffectScale(int level) => 1f + 0.08f * (Mathf.Clamp(level, 1, maxLevel) - 1);
    }
}
