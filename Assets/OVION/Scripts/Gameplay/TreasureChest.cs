using UnityEngine;

namespace Ovion
{
    /// <summary>Tasodifiy paydo bo'ladigan xazina qutisi.</summary>
    public sealed class TreasureChest : MonoBehaviour, IInteractable
    {
        private bool _opened;

        public string GetPrompt(IInteractor i) => _opened ? "Empty" : "[E] Open Treasure Chest";

        public void Interact(IInteractor i)
        {
            if (_opened) return;
            _opened = true;

            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            var inv = pc.Inventory?.Inventory;
            if (inv == null) return;

            // Random loot
            inv.Add("gold_coin", Random.Range(50, 200));
            float roll = Random.value;
            if      (roll < 0.1f) inv.Add("legendary_gem", 1);
            else if (roll < 0.3f) inv.Add("soul_gem", 2);
            else if (roll < 0.6f) inv.Add("iron_sword", 1);
            else                  inv.Add("iron_ingot", Random.Range(3, 8));

            GetComponent<Renderer>().material.color = new Color(0.4f, 0.3f, 0.2f);
            GameEvents.Notify("Treasure chest opened!", new Color(1f, 0.9f, 0.2f));
            VfxSystem.Burst(transform.position + Vector3.up, new Color(1f, 0.8f, 0.1f), 20, 3f, 0.1f);
            AudioService.Play("pickup_gold", transform.position, 1f, 1f);
            AchievementSystem.Track("treasure_found");
        }

        public static TreasureChest CreateAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TreasureChest";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(0.8f, 0.6f, 0.5f);
            go.GetComponent<Renderer>().material.color = new Color(0.8f, 0.65f, 0.1f);
            return go.AddComponent<TreasureChest>();
        }
    }
}
