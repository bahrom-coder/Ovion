using System;

namespace Ovion
{
    /// <summary>A quantity of one item. Plain serialisable struct used by inventory, saves and drops.</summary>
    [Serializable]
    public struct ItemStack : IEquatable<ItemStack>
    {
        public string itemId;
        public int count;
        /// <summary>Remaining durability. -1 or 0 for items without durability.</summary>
        public int durability;

        public ItemStack(string itemId, int count, int durability = -1)
        {
            this.itemId = itemId;
            this.count = count;
            this.durability = durability;
        }

        public static ItemStack Empty => new ItemStack(null, 0, -1);
        public bool IsEmpty => count <= 0 || string.IsNullOrEmpty(itemId);

        public ItemStack WithCount(int newCount) => new ItemStack(itemId, newCount, durability);

        public bool Equals(ItemStack other) => itemId == other.itemId && count == other.count && durability == other.durability;
        public override bool Equals(object obj) => obj is ItemStack s && Equals(s);
        public override int GetHashCode() => HashCode.Combine(itemId, count, durability);
        public override string ToString() => IsEmpty ? "(empty)" : $"{itemId} x{count}";
    }
}
