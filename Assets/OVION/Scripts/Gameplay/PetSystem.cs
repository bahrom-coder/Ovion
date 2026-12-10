using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Uy hayvoni tizimi: mahluq qo'lga o'rgatish va boshqarish.</summary>
    public sealed class PetSystem : MonoBehaviour
    {
        public static PetSystem Instance { get; private set; }

        public Pet   ActivePet { get; private set; }
        public int   MaxPets   = 1;

        private PlayerCharacter _player;

        private void Awake() { Instance = this; _player = GetComponent<PlayerCharacter>(); }

        public bool TryTame(Creature creature)
        {
            if (ActivePet != null)
            {
                GameEvents.Notify("Already have a pet! Dismiss it first.", GameEvents.WarnColor);
                return false;
            }
            if (creature == null || !creature.IsAlive) return false;

            // Check taming item
            var inv = _player.Inventory?.Inventory;
            bool hasFood = false;
            for (int i = 0; i < inv?.Size; i++)
            {
                var s = inv[i];
                if (s.IsEmpty) continue;
                if (s.itemId == "raw_meat" || s.itemId == "fish_common")
                {
                    inv.RemoveAt(i, 1);
                    hasFood = true;
                    break;
                }
            }
            if (!hasFood)
            {
                GameEvents.Notify("Need raw_meat or fish to tame!", GameEvents.WarnColor);
                return false;
            }

            var pet = creature.gameObject.AddComponent<Pet>();
            pet.Owner  = _player;
            pet.Source = creature;
            ActivePet  = pet;

            GameEvents.Notify($"{creature.Definition?.displayName ?? "Creature"} tamed!", new Color(0.5f, 1f, 0.5f));
            return true;
        }

        public void DismissPet()
        {
            if (ActivePet == null) return;
            Destroy(ActivePet);
            ActivePet = null;
            GameEvents.Notify("Pet dismissed.", GameEvents.InfoColor);
        }
    }

    public sealed class Pet : MonoBehaviour
    {
        public PlayerCharacter Owner;
        public Creature        Source;

        private float _attackCd;

        private void Start()
        {
            // Disable creature AI so it follows us
            if (Source != null)
            {
                var ai = Source.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (ai != null) ai.enabled = false;
            }
        }

        private void Update()
        {
            if (Owner == null || Source == null || !Source.IsAlive) return;

            Vector3 targetPos = Owner.transform.position - Owner.transform.forward * 2f;
            float dist = Vector3.Distance(transform.position, targetPos);

            // Follow
            if (dist > 3f)
                transform.position = Vector3.MoveTowards(transform.position, targetPos, Time.deltaTime * 4f);

            // Attack nearby enemies
            _attackCd -= Time.deltaTime;
            if (_attackCd <= 0f)
            {
                var enemy = FindNearestEnemy();
                if (enemy != null)
                {
                    enemy.TakeDamage(new DamageInfo(15f, DamageType.Physical,
                        transform.position, Vector3.up, Team.Player, gameObject, 2f));
                    _attackCd = 2f;
                    AudioService.Play("hit_stone", transform.position, 0.3f, 1.2f);
                }
            }
        }

        private IDamageable FindNearestEnemy()
        {
            float best = 8f;
            IDamageable result = null;
            var cols = Physics.OverlapSphere(transform.position, best);
            foreach (var c in cols)
            {
                var d = c.GetComponent<IDamageable>();
                if (d == null) continue;
                if (d.Team == Team.Hostile)
                {
                    float dist = Vector3.Distance(transform.position, c.transform.position);
                    if (dist < best) { best = dist; result = d; }
                }
            }
            return result;
        }
    }
}
