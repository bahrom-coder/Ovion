using System;
using System.Collections.Generic;

namespace Ovion
{
    [Serializable]
    public struct EquipSaveEntry
    {
        public EquipSlot slot;
        public ItemStack stack;
    }

    /// <summary>Worn equipment (armor, accessories). Weapons/tools are used from the hotbar.</summary>
    public sealed class Equipment
    {
        public static readonly EquipSlot[] AllSlots = { EquipSlot.Head, EquipSlot.Body, EquipSlot.Legs, EquipSlot.Accessory };

        private readonly Dictionary<EquipSlot, ItemStack> _slots = new Dictionary<EquipSlot, ItemStack>();
        private readonly Func<string, ItemDefinition> _resolve;

        public event Action Changed;

        public Equipment(Func<string, ItemDefinition> resolver)
        {
            _resolve = resolver ?? throw new ArgumentNullException(nameof(resolver));
            foreach (var s in AllSlots) _slots[s] = ItemStack.Empty;
        }

        public ItemStack Get(EquipSlot slot) => _slots.TryGetValue(slot, out var s) ? s : ItemStack.Empty;

        /// <summary>Equips the stack (one item) and returns whatever was previously in that slot.</summary>
        public ItemStack Equip(ItemStack stack)
        {
            if (stack.IsEmpty) return stack;
            var def = _resolve(stack.itemId);
            if (def == null || def.equipSlot == EquipSlot.None) return stack;
            var previous = Get(def.equipSlot);
            _slots[def.equipSlot] = stack.WithCount(1);
            Changed?.Invoke();
            return previous;
        }

        public ItemStack Unequip(EquipSlot slot)
        {
            var previous = Get(slot);
            if (previous.IsEmpty) return previous;
            _slots[slot] = ItemStack.Empty;
            Changed?.Invoke();
            return previous;
        }

        public float TotalArmor
        {
            get
            {
                float total = 0f;
                foreach (var kv in _slots)
                {
                    if (kv.Value.IsEmpty) continue;
                    var def = _resolve(kv.Value.itemId);
                    if (def != null) total += def.armor;
                }
                return total;
            }
        }

        public float BonusMaxMana
        {
            get
            {
                float total = 0f;
                foreach (var kv in _slots)
                {
                    if (kv.Value.IsEmpty) continue;
                    var def = _resolve(kv.Value.itemId);
                    if (def != null) total += def.bonusMaxMana;
                }
                return total;
            }
        }

        public List<EquipSaveEntry> ToSave()
        {
            var list = new List<EquipSaveEntry>();
            foreach (var kv in _slots)
                if (!kv.Value.IsEmpty) list.Add(new EquipSaveEntry { slot = kv.Key, stack = kv.Value });
            return list;
        }

        public void LoadFrom(List<EquipSaveEntry> entries)
        {
            foreach (var s in AllSlots) _slots[s] = ItemStack.Empty;
            if (entries != null)
            {
                foreach (var e in entries)
                {
                    if (e.stack.IsEmpty || !_slots.ContainsKey(e.slot)) continue;
                    var def = _resolve(e.stack.itemId);
                    if (def != null && def.equipSlot == e.slot) _slots[e.slot] = e.stack.WithCount(1);
                }
            }
            Changed?.Invoke();
        }
    }
}
