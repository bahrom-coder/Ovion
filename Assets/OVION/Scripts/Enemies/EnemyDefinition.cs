using UnityEngine;

namespace Ovion
{
    [CreateAssetMenu(menuName = "OVION/Enemy Definition", fileName = "Enemy_")]
    public sealed class EnemyDefinition : CreatureDefinition
    {
        [Header("Combat")]
        public float damage = 8f;
        public DamageType damageType = DamageType.Physical;
        public float attackRange = 1.6f;
        public float attackCooldown = 1.4f;
        public float detectionRadius = 14f;
        public float loseInterestRadius = 26f;
        [Tooltip("Optional ranged attack spell id (empty = melee only).")]
        public string rangedSpellId = "";
    }
}
