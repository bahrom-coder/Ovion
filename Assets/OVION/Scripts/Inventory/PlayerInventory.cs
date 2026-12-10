using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// The player's inventory, equipment and hotbar selection. Slots 0..7 of the inventory are the hotbar.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int InventorySize = 32;
        public const int HotbarSize = 8;

        public Inventory Inventory { get; private set; }
        public Equipment Equipment { get; private set; }
        public int SelectedSlot { get; private set; }

        public event Action SelectionChanged;

        private Func<string, ItemDefinition> _resolver;

        private void Awake() => EnsureInitialized();

        public void EnsureInitialized()
        {
            if (Inventory != null) return;
            _resolver = id => ContentDatabase.Active != null ? ContentDatabase.Active.GetItem(id) : null;
            Inventory = new Inventory(InventorySize, _resolver);
            Equipment = new Equipment(_resolver);
            Inventory.Changed += () => SelectionChanged?.Invoke();
        }

        public ItemStack SelectedStack => Inventory[SelectedSlot];
        public ItemDefinition SelectedItem => Resolve(SelectedStack.itemId);

        public ItemDefinition Resolve(string id) => string.IsNullOrEmpty(id) ? null : _resolver?.Invoke(id);

        public void Select(int slot)
        {
            slot = Mathf.Clamp(slot, 0, HotbarSize - 1);
            if (slot == SelectedSlot) return;
            SelectedSlot = slot;
            AudioService.PlayUI("ui_click", 0.3f);
            SelectionChanged?.Invoke();
        }

        /// <summary>Adds items; whatever doesn't fit is dropped at the given position.</summary>
        public int Give(string itemId, int count, Vector3 dropPosition, bool notify = true)
        {
            if (count <= 0) return 0;
            int leftover = Inventory.Add(itemId, count);
            int added = count - leftover;
            if (added > 0)
            {
                GameEvents.RaiseItemCollected(itemId, added);
                if (notify && ContentDatabase.Active != null)
                    GameEvents.Notify($"+{added} {ContentDatabase.Active.ItemName(itemId)}", GameEvents.GoodColor);
                AudioService.Play("pickup", transform.position, 0.45f);
            }
            if (leftover > 0)
            {
                WorldItem.Spawn(new ItemStack(itemId, leftover), dropPosition + Vector3.up * 0.5f);
                GameEvents.Notify("Inventory full!", GameEvents.WarnColor);
            }
            return added;
        }

        /// <summary>Rolls a loot entry and gives the result.</summary>
        public void GiveLoot(LootEntry entry, Vector3 position)
        {
            if (string.IsNullOrEmpty(entry.itemId)) return;
            float chance = entry.chance <= 0f ? 1f : entry.chance;
            if (UnityEngine.Random.value > chance) return;
            int n = UnityEngine.Random.Range(Mathf.Max(0, entry.min), Mathf.Max(entry.min, entry.max) + 1);
            if (n > 0) Give(entry.itemId, n, position);
        }

        /// <summary>Drops one (or all with dropAll) of the selected/hovered slot into the world.</summary>
        public void Drop(int slot, bool dropAll)
        {
            var stack = Inventory[slot];
            if (stack.IsEmpty) return;
            var removed = Inventory.RemoveAt(slot, dropAll ? stack.count : 1);
            if (removed.IsEmpty) return;
            Vector3 p = transform.position + transform.forward * 1.2f + Vector3.up * 1f;
            var wi = WorldItem.Spawn(removed, p);
            if (wi != null) wi.Throw(transform.forward * 3f + Vector3.up * 2f);
        }

        /// <summary>Eats/drinks a consumable from a slot. Returns true when consumed.</summary>
        public bool Consume(int slot, PlayerVitals vitals)
        {
            var stack = Inventory[slot];
            var def = Resolve(stack.itemId);
            if (def == null || !def.IsConsumable || vitals == null) return false;
            if (!vitals.IsAlive) return false;
            if (!vitals.Stats.Consume(def)) return false;
            Inventory.RemoveAt(slot, 1);
            AudioService.Play(def.restoreMana > 0f || def.restoreHealth >= 30f ? "heal" : "eat", transform.position, 0.6f);
            GameEvents.Notify($"Used {def.displayName}", GameEvents.InfoColor);
            return true;
        }

        /// <summary>Equips armour from a slot, swapping the old piece back into the inventory.</summary>
        public bool EquipFromSlot(int slot)
        {
            var stack = Inventory[slot];
            var def = Resolve(stack.itemId);
            if (def == null || !def.IsEquippable) return false;
            Inventory.RemoveAt(slot, 1);
            var previous = Equipment.Equip(stack.WithCount(1));
            if (!previous.IsEmpty && Inventory.Add(previous) > 0)
                WorldItem.Spawn(previous, transform.position + Vector3.up);
            AudioService.PlayUI("craft", 0.4f);
            GameEvents.Notify($"Equipped {def.displayName}", GameEvents.GoodColor);
            return true;
        }

        public bool Unequip(EquipSlot slot)
        {
            var current = Equipment.Get(slot);
            if (current.IsEmpty) return false;
            if (!Inventory.CanAdd(current.itemId, 1))
            {
                GameEvents.Notify("No room in inventory.", GameEvents.WarnColor);
                return false;
            }
            Equipment.Unequip(slot);
            Inventory.Add(current);
            return true;
        }

        /// <summary>Uses durability of the selected tool/weapon; notifies when it breaks.</summary>
        public void WearSelected(int amount = 1)
        {
            var def = SelectedItem;
            if (def == null || !def.HasDurability) return;
            if (Inventory.DamageDurability(SelectedSlot, amount))
            {
                GameEvents.Notify($"{def.displayName} broke!", GameEvents.BadColor);
                AudioService.Play("hit_stone", transform.position, 0.8f, 0.6f);
            }
        }

        public void SetSelectedSlotSilently(int slot) => SelectedSlot = Mathf.Clamp(slot, 0, HotbarSize - 1);
    }
}
