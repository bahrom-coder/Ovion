using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Kezib yuruvchi savdogar — har 3 real daqiqada paydo bo'ladi, 2 daqiqa qoladi.</summary>
    public sealed class WanderingTrader : MonoBehaviour, IInteractable
    {
        public static WanderingTrader Current { get; private set; }

        private List<(string itemId, int price)> _wares;
        private float _despawnTime;

        private void Awake()
        {
            Current = this;
            GenerateWares();
            _despawnTime = Time.time + 120f; // 2 minutes
            GameEvents.Notify("A wandering trader has appeared nearby!", new Color(1f, 0.85f, 0.3f));
        }

        private void Update()
        {
            if (Time.time > _despawnTime)
            {
                GameEvents.Notify("The wandering trader has left.", GameEvents.InfoColor);
                Destroy(gameObject);
            }
            // Wander slowly
            transform.position += transform.forward * 0.3f * Time.deltaTime;
            if (Time.frameCount % 180 == 0)
                transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        }

        private void GenerateWares()
        {
            _wares = new List<(string, int)>
            {
                (GetRareItem(), Random.Range(80, 300)),
                (GetRareItem(), Random.Range(80, 300)),
                (GetRareItem(), Random.Range(100, 500)),
                ("health_potion", 30),
                ("mana_potion",   30),
            };
        }

        private static string GetRareItem()
        {
            string[] rare = { "soul_gem", "legendary_gem", "crystal", "mana_essence",
                              "fish_gold", "void_shard", "amethyst", "black_opal" };
            return rare[Random.Range(0, rare.Length)];
        }

        public string GetPrompt(IInteractor i) => "[E] Wandering Trader (limited stock!)";

        public void Interact(IInteractor i)
        {
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            var inv = pc.Inventory?.Inventory;
            if (inv == null) return;

            int gold = inv.CountOf("gold_coin");
            GameEvents.Notify("=== Wandering Trader ===", new Color(1f, 0.85f, 0.3f));

            bool bought = false;
            foreach (var (itemId, price) in _wares)
            {
                GameEvents.Notify($"  {itemId}: {price}g", GameEvents.InfoColor);
                if (!bought && gold >= price)
                {
                    inv.Remove("gold_coin", price);
                    inv.Add(itemId, 1);
                    MarketPrices.OnPlayerBuy(itemId, 1);
                    GameEvents.Notify($"Bought {itemId} for {price}g!", GameEvents.GoodColor);
                    VfxSystem.Burst(transform.position + Vector3.up, new Color(1f, 0.8f, 0.1f), 10, 2f, 0.1f);
                    bought = true;
                }
            }
            if (!bought) GameEvents.Notify("Not enough gold.", GameEvents.WarnColor);
        }

        public static void SpawnNear(Vector3 center)
        {
            if (Current != null) return;
            var angle  = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            var pos    = center + new Vector3(Mathf.Cos(angle) * 20f, 0, Mathf.Sin(angle) * 20f);
            CreateAt(pos);
        }

        public static WanderingTrader CreateAt(Vector3 pos)
        {
            var go = new GameObject("WanderingTrader");
            go.layer = Layers.Creature;
            go.transform.position = pos;
            NPC.BuildVillagerVisual(go.transform, new Color(0.65f, 0.52f, 0.22f), CharacterRig.Skin);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.8f; col.radius = 0.4f; col.center = new Vector3(0f, 0.9f, 0f);

            var pack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pack.transform.SetParent(go.transform, false);
            pack.transform.localPosition = new Vector3(0f, 1.15f, -0.28f);
            pack.transform.localScale    = new Vector3(0.45f, 0.48f, 0.26f);
            var pmr = pack.GetComponent<MeshRenderer>();
            if (pmr != null) pmr.sharedMaterial = MaterialLibrary.Toon(new Color(0.42f, 0.32f, 0.18f), true);
            Destroy(pack.GetComponent<Collider>());

            return go.AddComponent<WanderingTrader>();
        }
    }
}
