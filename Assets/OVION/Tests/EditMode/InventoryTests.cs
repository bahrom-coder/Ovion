using System.Collections.Generic;
using NUnit.Framework;

namespace Ovion.Tests
{
    public class InventoryTests
    {
        private ContentDatabase _db;

        [SetUp] public void SetUp() => _db = TestContent.Activate();

        [Test]
        public void Add_StacksUpToMaxStack_ThenUsesNewSlots()
        {
            var inv = TestContent.NewInventory(_db, 4);
            int leftover = inv.Add("wood", 150);
            Assert.AreEqual(0, leftover);
            Assert.AreEqual(99, inv[0].count);
            Assert.AreEqual(51, inv[1].count);
            Assert.AreEqual(150, inv.CountOf("wood"));
        }

        [Test]
        public void Add_TopsUpExistingStackBeforeEmptySlots()
        {
            var inv = TestContent.NewInventory(_db, 4);
            inv.Add("stone", 10);
            inv.Add("fiber", 5);
            inv.Add("stone", 20);
            Assert.AreEqual(30, inv[0].count);
            Assert.AreEqual("fiber", inv[1].itemId);
            Assert.IsTrue(inv[2].IsEmpty);
        }

        [Test]
        public void Add_ReturnsLeftover_WhenFull()
        {
            var inv = TestContent.NewInventory(_db, 2);
            int leftover = inv.Add("wood", 250);
            Assert.AreEqual(250 - 198, leftover);
            Assert.IsFalse(inv.CanAdd("wood", 1));
            Assert.IsFalse(inv.CanAdd("stone", 1));
        }

        [Test]
        public void ToolsWithDurability_DoNotStack()
        {
            var inv = TestContent.NewInventory(_db, 4);
            inv.Add("wooden_axe", 2);
            Assert.AreEqual(1, inv[0].count);
            Assert.AreEqual(1, inv[1].count);
            Assert.AreEqual(_db.GetItem("wooden_axe").maxDurability, inv[0].durability);
        }

        [Test]
        public void UnknownItems_AreRejected()
        {
            var inv = TestContent.NewInventory(_db, 4);
            Assert.AreEqual(5, inv.Add("does_not_exist", 5));
            Assert.AreEqual(0, inv.CountOf("does_not_exist"));
        }

        [Test]
        public void Remove_IsAllOrNothing()
        {
            var inv = TestContent.NewInventory(_db, 4);
            inv.Add("wood", 10);
            Assert.IsFalse(inv.Remove("wood", 11));
            Assert.AreEqual(10, inv.CountOf("wood"));
            Assert.IsTrue(inv.Remove("wood", 4));
            Assert.AreEqual(6, inv.CountOf("wood"));
        }

        [Test]
        public void MoveOrMerge_MergesSameItems_AndSwapsDifferent()
        {
            var inv = TestContent.NewInventory(_db, 4);
            inv.Set(0, new ItemStack("wood", 90));
            inv.Set(1, new ItemStack("wood", 20));
            inv.MoveOrMerge(1, 0);
            Assert.AreEqual(99, inv[0].count);
            Assert.AreEqual(11, inv[1].count);

            inv.Set(2, new ItemStack("stone", 3));
            inv.MoveOrMerge(2, 1);
            Assert.AreEqual("stone", inv[1].itemId);
            Assert.AreEqual("wood", inv[2].itemId);
        }

        [Test]
        public void DamageDurability_BreaksTool()
        {
            var inv = TestContent.NewInventory(_db, 2);
            inv.Add("wooden_axe", 1);
            int durability = inv[0].durability;
            Assert.IsFalse(inv.DamageDurability(0, durability - 1));
            Assert.IsTrue(inv.DamageDurability(0, 1));
            Assert.IsTrue(inv[0].IsEmpty);
        }

        [Test]
        public void LoadFrom_DiscardsInvalidData()
        {
            var inv = TestContent.NewInventory(_db, 3);
            inv.LoadFrom(new List<ItemStack> { new ItemStack("wood", 500), new ItemStack("ghost_item", 1), new ItemStack("wooden_axe", 1, 0) });
            Assert.AreEqual(99, inv[0].count, "count clamped to max stack");
            Assert.IsTrue(inv[1].IsEmpty, "unknown item discarded");
            Assert.AreEqual(_db.GetItem("wooden_axe").maxDurability, inv[2].durability, "invalid durability repaired");
        }

        [Test]
        public void Equipment_EquipSwapsAndSumsArmor()
        {
            var eq = new Equipment(_db.GetItem);
            var prev = eq.Equip(new ItemStack("basic_armor", 1));
            Assert.IsTrue(prev.IsEmpty);
            eq.Equip(new ItemStack("leather_hood", 1));
            Assert.AreEqual(_db.GetItem("basic_armor").armor + _db.GetItem("leather_hood").armor, eq.TotalArmor, 0.001f);
            var back = eq.Equip(new ItemStack("basic_armor", 1));
            Assert.AreEqual("basic_armor", back.itemId);
            Assert.IsTrue(eq.Equip(new ItemStack("wood", 1)).itemId == "wood", "non-equippable items are returned untouched");
        }
    }
}
