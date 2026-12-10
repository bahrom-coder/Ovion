using System;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>
    /// Slot-based inventory with stacking. Pure C# (no MonoBehaviour) so it is unit-testable and
    /// can later be replicated for multiplayer. Item rules come from a resolver callback.
    /// </summary>
    public sealed class Inventory
    {
        private readonly ItemStack[] _slots;
        private readonly Func<string, ItemDefinition> _resolve;

        public event Action Changed;

        public Inventory(int size, Func<string, ItemDefinition> resolver)
        {
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
            _slots = new ItemStack[size];
            _resolve = resolver ?? throw new ArgumentNullException(nameof(resolver));
            for (int i = 0; i < size; i++) _slots[i] = ItemStack.Empty;
        }

        public int Size => _slots.Length;

        public ItemStack this[int index] => IsValid(index) ? _slots[index] : ItemStack.Empty;

        public bool IsValid(int index) => index >= 0 && index < _slots.Length;

        private int MaxStackOf(string itemId)
        {
            var def = _resolve(itemId);
            if (def == null) return 1;
            return def.HasDurability ? 1 : Math.Max(1, def.maxStack);
        }

        public void Set(int index, ItemStack stack)
        {
            if (!IsValid(index)) return;
            _slots[index] = stack.IsEmpty ? ItemStack.Empty : stack;
            Changed?.Invoke();
        }

        /// <summary>
        /// Adds items, first topping up existing stacks then filling empty slots.
        /// Returns how many could NOT be added (0 = everything fitted).
        /// </summary>
        public int Add(string itemId, int count, int durability = -1)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return 0;
            var def = _resolve(itemId);
            if (def == null) return count; // Unknown items are rejected instead of corrupting the inventory.
            int max = MaxStackOf(itemId);
            if (durability < 0 && def.HasDurability) durability = def.maxDurability;
            int remaining = count;

            if (max > 1)
            {
                for (int i = 0; i < _slots.Length && remaining > 0; i++)
                {
                    if (_slots[i].IsEmpty || _slots[i].itemId != itemId) continue;
                    int space = max - _slots[i].count;
                    if (space <= 0) continue;
                    int moved = Math.Min(space, remaining);
                    _slots[i].count += moved;
                    remaining -= moved;
                }
            }
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                int moved = Math.Min(max, remaining);
                _slots[i] = new ItemStack(itemId, moved, def.HasDurability ? durability : -1);
                remaining -= moved;
            }
            if (remaining != count) Changed?.Invoke();
            return remaining;
        }

        public int Add(ItemStack stack) => Add(stack.itemId, stack.count, stack.durability);

        /// <summary>True when the full amount would fit.</summary>
        public bool CanAdd(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return true;
            if (_resolve(itemId) == null) return false;
            int max = MaxStackOf(itemId);
            int capacity = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].IsEmpty) capacity += max;
                else if (_slots[i].itemId == itemId && max > 1) capacity += max - _slots[i].count;
                if (capacity >= count) return true;
            }
            return capacity >= count;
        }

        public int CountOf(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            int total = 0;
            for (int i = 0; i < _slots.Length; i++)
                if (!_slots[i].IsEmpty && _slots[i].itemId == itemId) total += _slots[i].count;
            return total;
        }

        public bool Has(string itemId, int count) => CountOf(itemId) >= count;

        /// <summary>Removes exactly count items or nothing at all. Takes from the last slots first so the hotbar is preserved.</summary>
        public bool Remove(string itemId, int count)
        {
            if (count <= 0) return true;
            if (!Has(itemId, count)) return false;
            int remaining = count;
            for (int i = _slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                if (_slots[i].IsEmpty || _slots[i].itemId != itemId) continue;
                int take = Math.Min(remaining, _slots[i].count);
                _slots[i].count -= take;
                remaining -= take;
                if (_slots[i].count <= 0) _slots[i] = ItemStack.Empty;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Removes up to count from a single slot and returns what was removed.</summary>
        public ItemStack RemoveAt(int index, int count)
        {
            if (!IsValid(index) || _slots[index].IsEmpty || count <= 0) return ItemStack.Empty;
            int take = Math.Min(count, _slots[index].count);
            var removed = _slots[index].WithCount(take);
            _slots[index].count -= take;
            if (_slots[index].count <= 0) _slots[index] = ItemStack.Empty;
            Changed?.Invoke();
            return removed;
        }

        /// <summary>Moves a stack onto another slot: merges identical stackable items, otherwise swaps.</summary>
        public void MoveOrMerge(int from, int to)
        {
            if (!IsValid(from) || !IsValid(to) || from == to) return;
            var a = _slots[from];
            var b = _slots[to];
            if (a.IsEmpty) return;
            if (!b.IsEmpty && a.itemId == b.itemId)
            {
                int max = MaxStackOf(a.itemId);
                if (max > 1)
                {
                    int moved = Math.Min(max - b.count, a.count);
                    if (moved > 0)
                    {
                        _slots[to].count += moved;
                        _slots[from].count -= moved;
                        if (_slots[from].count <= 0) _slots[from] = ItemStack.Empty;
                        Changed?.Invoke();
                        return;
                    }
                }
            }
            _slots[from] = b;
            _slots[to] = a;
            Changed?.Invoke();
        }

        /// <summary>Reduces durability of the item in a slot. Returns true if the item broke.</summary>
        public bool DamageDurability(int index, int amount)
        {
            if (!IsValid(index) || _slots[index].IsEmpty || amount <= 0) return false;
            var def = _resolve(_slots[index].itemId);
            if (def == null || !def.HasDurability) return false;
            _slots[index].durability -= amount;
            bool broke = _slots[index].durability <= 0;
            if (broke) _slots[index] = ItemStack.Empty;
            Changed?.Invoke();
            return broke;
        }

        public int FirstEmptySlot()
        {
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].IsEmpty) return i;
            return -1;
        }

        public void Clear()
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = ItemStack.Empty;
            Changed?.Invoke();
        }

        public List<ItemStack> ToList()
        {
            var list = new List<ItemStack>(_slots.Length);
            for (int i = 0; i < _slots.Length; i++) list.Add(_slots[i]);
            return list;
        }

        /// <summary>Restores slots from save data, discarding unknown items and clamping invalid counts.</summary>
        public void LoadFrom(IList<ItemStack> stacks)
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = ItemStack.Empty;
            if (stacks != null)
            {
                int n = Math.Min(stacks.Count, _slots.Length);
                for (int i = 0; i < n; i++)
                {
                    var s = stacks[i];
                    if (s.IsEmpty) continue;
                    var def = _resolve(s.itemId);
                    if (def == null) continue;
                    s.count = Math.Min(s.count, MaxStackOf(s.itemId));
                    if (def.HasDurability && s.durability <= 0) s.durability = def.maxDurability;
                    _slots[i] = s;
                }
            }
            Changed?.Invoke();
        }
    }
}
