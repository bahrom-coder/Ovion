using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Hayvon ko'paytirish — 2 hayvonni to'g'ri ovqat bilan ovqatlantir → bola.</summary>
    public sealed class AnimalBreeding : MonoBehaviour
    {
        private static readonly Dictionary<string, string> _breedFood = new Dictionary<string, string>
        {
            { "cow",    "wheat"      },
            { "sheep",  "wheat"      },
            { "pig",    "carrot"     },
            { "chicken","wheat"      },
            { "wolf",   "raw_meat"   },
            { "horse",  "carrot"     },
        };

        // Which creatures are in love-mode (waiting for partner)
        private static readonly Dictionary<Creature, float> _loveModeExpiry =
            new Dictionary<Creature, float>();

        public static bool TryFeed(Creature creature, PlayerCharacter player)
        {
            var id   = creature.name.ToLowerInvariant().Split('_')[0];
            if (!_breedFood.TryGetValue(id, out string food)) return false;

            var inv = player.Inventory?.Inventory;
            if (inv == null || !inv.Has(food, 1)) return false;

            inv.Remove(food, 1);

            if (_loveModeExpiry.ContainsKey(creature))
            {
                // Already in love — find partner nearby
                var partner = FindPartner(creature, id);
                if (partner != null)
                {
                    GameSession.Instance?.StartCoroutine(BreedCoroutine(creature, partner, id));
                    _loveModeExpiry.Remove(creature);
                    return true;
                }
            }

            // Enter love mode (hearts)
            _loveModeExpiry[creature] = Time.time + 30f;
            VfxSystem.Burst(creature.transform.position + Vector3.up * 1.5f,
                new Color(1f, 0.4f, 0.6f), 10, 2f, 0.1f);
            GameEvents.Notify($"{id} is ready to breed!", new Color(1f, 0.6f, 0.8f));

            // Auto-cleanup
            GameSession.Instance?.StartCoroutine(LoveModeTimeout(creature));
            return true;
        }

        private static Creature FindPartner(Creature self, string id)
        {
            var cols = Physics.OverlapSphere(self.transform.position, 8f);
            foreach (var c in cols)
            {
                var cr = c.GetComponentInParent<Creature>();
                if (cr == null || cr == self) continue;
                if (!cr.name.ToLowerInvariant().StartsWith(id)) continue;
                if (_loveModeExpiry.ContainsKey(cr)) return cr;
            }
            return null;
        }

        private static IEnumerator BreedCoroutine(Creature a, Creature b, string id)
        {
            _loveModeExpiry.Remove(b);
            GameEvents.Notify($"{id}s are breeding!", new Color(1f, 0.5f, 0.7f));

            // Hearts
            Vector3 mid = (a.transform.position + b.transform.position) * 0.5f + Vector3.up;
            VfxSystem.Burst(mid, new Color(1f, 0.3f, 0.5f), 20, 3f, 0.12f);
            AudioService.Play("pickup_gold", mid, 0.6f, 1.2f);

            yield return new WaitForSeconds(3f);

            // Spawn baby
            var baby = SpawnBaby(mid, id);
            XPOrb.Spawn(mid, 7);

            GameEvents.Notify($"A baby {id} was born!", new Color(1f, 0.7f, 0.9f));
            PlayerStats.Instance?.OnKill(); // counts as event
            AchievementSystem.Track("first_breed");
        }

        private static GameObject SpawnBaby(Vector3 pos, string id)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = $"{id}_baby";
            go.transform.position   = pos;
            go.transform.localScale = Vector3.one * 0.5f;
            go.GetComponent<Renderer>().material.color = new Color(0.9f, 0.75f, 0.6f);

            // Grow up after 5 minutes
            var c = go.AddComponent<BabyCreature>();
            c.Id = id;
            return go;
        }

        private static IEnumerator LoveModeTimeout(Creature c)
        {
            yield return new WaitForSeconds(30f);
            _loveModeExpiry.Remove(c);
        }

        public static bool CanBreed(string creatureId) =>
            _breedFood.ContainsKey(creatureId.ToLowerInvariant().Split('_')[0]);
    }

    public sealed class BabyCreature : MonoBehaviour
    {
        public string Id;
        private float _growTimer = 300f; // 5 minutes

        private void Update()
        {
            _growTimer -= Time.deltaTime;
            if (_growTimer <= 0)
            {
                // Grown up
                transform.localScale = Vector3.one;
                GameEvents.Notify($"{Id} has grown up!", new Color(0.8f, 1f, 0.6f));
                Destroy(this);
            }
        }
    }
}
