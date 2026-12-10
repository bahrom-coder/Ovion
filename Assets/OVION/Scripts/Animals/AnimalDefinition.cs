using UnityEngine;

namespace Ovion
{
    [CreateAssetMenu(menuName = "OVION/Animal Definition", fileName = "Animal_")]
    public sealed class AnimalDefinition : CreatureDefinition
    {
        [Header("Behaviour")]
        [Tooltip("Animals flee when the player is closer than this.")]
        public float skittishRadius = 7f;
        public float fleeDuration = 5f;
        public float wanderRadius = 12f;
    }
}
