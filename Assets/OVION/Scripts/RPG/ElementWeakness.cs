using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public static class ElementWeakness
    {
        private static readonly Dictionary<string, (DamageType weak, float mult)> _table =
            new Dictionary<string, (DamageType, float)>
        {
            { "skeleton",     (DamageType.Light,    2.0f) },
            { "zombie",       (DamageType.Fire,     1.8f) },
            { "ice_golem",    (DamageType.Fire,     2.0f) },
            { "fire_imp",     (DamageType.Ice,      2.0f) },
            { "water_spirit", (DamageType.Lightning,2.0f) },
            { "stone_golem",  (DamageType.Earth,    0.5f) },
            { "vampire",      (DamageType.Light,    3.0f) },
            { "slime",        (DamageType.Lightning,1.5f) },
            { "troll",        (DamageType.Fire,     1.5f) },
            { "wraith",       (DamageType.Light,    2.5f) },
        };

        /// <summary>Multiply incoming damage for this creature type.</summary>
        public static float Multiplier(string creatureId, DamageType incomingType)
        {
            if (_table.TryGetValue(creatureId, out var entry) && entry.weak == incomingType)
                return entry.mult;
            return 1f;
        }

        public static bool IsWeak(string creatureId, DamageType t) => Multiplier(creatureId, t) > 1f;
    }
}
