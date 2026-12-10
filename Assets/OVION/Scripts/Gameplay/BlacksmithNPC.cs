using UnityEngine;

namespace Ovion
{
    /// <summary>Temir ustasi NPC — qurolni yaxshilash.</summary>
    public sealed class BlacksmithNPC : MonoBehaviour, IInteractable
    {
        public string GetPrompt(IInteractor i) => "[E] Blacksmith — Upgrade weapon";

        public void Interact(IInteractor i)
        {
            var pc  = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            var inv   = pc.Inventory?.Inventory;
            var item  = pc.HeldItem;
            if (item == null || (item.toolType != ToolType.Sword && item.toolType != ToolType.Bow
                                 && item.toolType != ToolType.Shield))
            {
                GameEvents.Notify("Hold a weapon to upgrade.", GameEvents.WarnColor);
                return;
            }

            int upgCost = GetUpgradeCost(item.id);
            string matId = item.id.Contains("gold") ? "gold_ingot" : "iron_ingot";

            if (!inv.Has("gold_coin", upgCost) || !inv.Has(matId, 2))
            {
                GameEvents.Notify($"Need {upgCost} gold + 2 {matId} to upgrade.", GameEvents.WarnColor);
                return;
            }

            inv.Remove("gold_coin", upgCost);
            inv.Remove(matId, 2);

            // Increase item level (track in a static dict keyed by slot)
            int slot = pc.Inventory.SelectedSlot;
            UpgradeRegistry.Upgrade(slot, item.id);

            GameEvents.Notify($"{item.displayName} upgraded! +10 damage.", new Color(1f, 0.85f, 0.3f));
            VfxSystem.Burst(transform.position + Vector3.up, new Color(1f, 0.7f, 0.1f), 15, 2f, 0.1f);
            AudioService.Play("hit_stone", transform.position, 0.8f, 0.8f);
        }

        private static int GetUpgradeCost(string id) =>
            id.Contains("gold") ? 200 : id.Contains("iron") ? 100 : 50;

        public static BlacksmithNPC CreateAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Blacksmith";
            go.transform.position = pos;
            go.GetComponent<Renderer>().material.color = new Color(0.3f, 0.2f, 0.1f);
            return go.AddComponent<BlacksmithNPC>();
        }
    }

    public static class UpgradeRegistry
    {
        private static readonly System.Collections.Generic.Dictionary<string, int> _levels =
            new System.Collections.Generic.Dictionary<string, int>();

        public static int GetLevel(string itemId) =>
            _levels.TryGetValue(itemId, out int v) ? v : 0;

        public static void Upgrade(int slot, string itemId)
        {
            if (!_levels.ContainsKey(itemId)) _levels[itemId] = 0;
            _levels[itemId]++;
        }

        public static float BonusDamage(string itemId) => GetLevel(itemId) * 10f;
    }
}
