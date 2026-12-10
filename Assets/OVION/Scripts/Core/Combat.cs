using UnityEngine;

namespace Ovion
{
    public enum DamageType { Physical, Fire, Ice, Lightning, Light, Wind, Earth, Arcane, Water, Dark, Fall, Starvation, Cold }

    public enum Team { Player, Hostile, Wildlife, Neutral }

    /// <summary>All information about a single hit. Passed by reference to avoid copies.</summary>
    public struct DamageInfo
    {
        public float amount;
        public DamageType type;
        public Vector3 point;
        public Vector3 direction;
        public float knockback;
        public Team sourceTeam;
        public GameObject source;

        public DamageInfo(float amount, DamageType type, Vector3 point, Vector3 direction, Team sourceTeam, GameObject source = null, float knockback = 0f)
        {
            this.amount = amount;
            this.type = type;
            this.point = point;
            this.direction = direction;
            this.sourceTeam = sourceTeam;
            this.source = source;
            this.knockback = knockback;
        }
    }

    /// <summary>Anything that can be hurt: player, creatures. Buildings and resource nodes use their own interfaces.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        Team Team { get; }
        Transform Root { get; }
        StatusEffects Status { get; }
        /// <summary>Returns the damage actually applied after armour and shields.</summary>
        float TakeDamage(in DamageInfo info);
        float Heal(float amount);
        void ApplyKnockback(Vector3 impulse);
    }

    public static class DamageMath
    {
        /// <summary>
        /// Armour formula with diminishing returns: 50 armour halves physical damage.
        /// Elemental damage is only reduced by a quarter of the armour value.
        /// </summary>
        public static float Mitigate(float amount, DamageType type, float armor)
        {
            if (amount <= 0f) return 0f;
            if (type == DamageType.Fall || type == DamageType.Starvation || type == DamageType.Cold) return amount;
            float effective = type == DamageType.Physical ? armor : armor * 0.25f;
            effective = Mathf.Max(0f, effective);
            return amount * (50f / (50f + effective));
        }

        public static bool IsHostileTo(Team attacker, Team target)
        {
            if (attacker == target) return false;
            if (attacker == Team.Neutral) return true;
            if (attacker == Team.Wildlife) return target == Team.Player;
            return true;
        }

        /// <summary>Finds an IDamageable on the collider or its parents (creatures use compound colliders).</summary>
        public static IDamageable Find(Collider c)
        {
            if (c == null) return null;
            return c.GetComponentInParent<IDamageable>();
        }
    }
}
