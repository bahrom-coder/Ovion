using NUnit.Framework;

namespace Ovion.Tests
{
    public class CraftingTests
    {
        private ContentDatabase _db;

        [SetUp] public void SetUp() => _db = TestContent.Activate();

        [Test]
        public void AllInitialRecipesExist()
        {
            string[] required = { "wooden_axe", "wooden_pickaxe", "stone_sword", "campfire", "wooden_wall", "wooden_floor", "wooden_door", "basic_armor", "mana_potion", "health_potion" };
            foreach (var id in required)
            {
                var r = _db.GetRecipe(id);
                Assert.IsNotNull(r, id);
                Assert.IsNotNull(_db.GetItem(r.outputItemId), id + " output");
                foreach (var ing in r.ingredients) Assert.IsNotNull(_db.GetItem(ing.itemId), $"{id} ingredient {ing.itemId}");
            }
        }

        [Test]
        public void Craft_FailsWithoutIngredients_AndChangesNothing()
        {
            var inv = TestContent.NewInventory(_db);
            inv.Add("wood", 2);
            var status = CraftingSystem.TryCraft(inv, _db.GetRecipe("wooden_axe"), _db.GetItem, true);
            Assert.AreEqual(CraftStatus.MissingIngredients, status);
            Assert.AreEqual(2, inv.CountOf("wood"));
            Assert.AreEqual(0, inv.CountOf("wooden_axe"));
        }

        [Test]
        public void Craft_ConsumesIngredients_AndProducesOutput()
        {
            var inv = TestContent.NewInventory(_db);
            inv.Add("wood", 7);
            inv.Add("fiber", 3);
            var status = CraftingSystem.TryCraft(inv, _db.GetRecipe("wooden_axe"), _db.GetItem, true);
            Assert.AreEqual(CraftStatus.Success, status);
            Assert.AreEqual(2, inv.CountOf("wood"));
            Assert.AreEqual(1, inv.CountOf("fiber"));
            Assert.AreEqual(1, inv.CountOf("wooden_axe"));
        }

        [Test]
        public void Craft_RequiresStation()
        {
            var inv = TestContent.NewInventory(_db);
            inv.Add("raw_meat", 1);
            var recipe = _db.GetRecipe("cooked_meat");
            Assert.AreEqual(CraftStatus.NeedsStation, CraftingSystem.TryCraft(inv, recipe, _db.GetItem, false));
            Assert.AreEqual(CraftStatus.Success, CraftingSystem.TryCraft(inv, recipe, _db.GetItem, true));
            Assert.AreEqual(1, inv.CountOf("cooked_meat"));
        }

        [Test]
        public void Craft_RollsBack_WhenOutputDoesNotFit()
        {
            // One slot full of wood + one slot of fiber: crafting a non-stackable axe needs a free slot.
            var inv = TestContent.NewInventory(_db, 2);
            inv.Add("wood", 99);
            inv.Add("fiber", 2);
            var status = CraftingSystem.TryCraft(inv, _db.GetRecipe("wooden_axe"), _db.GetItem, true);
            // Removing 2 fiber frees slot 1, so the axe fits: success is the correct outcome here.
            Assert.AreEqual(CraftStatus.Success, status);

            var full = TestContent.NewInventory(_db, 2);
            full.Add("wood", 99 + 50);
            full.Set(1, new ItemStack("wood", 99));
            full.Add("fiber", 0);
            // Add fiber by replacing: inventory is now 2 full wood stacks, no fiber -> missing ingredients.
            Assert.AreEqual(CraftStatus.MissingIngredients, CraftingSystem.TryCraft(full, _db.GetRecipe("wooden_axe"), _db.GetItem, true));

            var tight = TestContent.NewInventory(_db, 2);
            tight.Set(0, new ItemStack("wood", 99));
            tight.Set(1, new ItemStack("fiber", 30));
            int woodBefore = tight.CountOf("wood"), fiberBefore = tight.CountOf("fiber");
            Assert.AreEqual(CraftStatus.InventoryFull, CraftingSystem.TryCraft(tight, _db.GetRecipe("wooden_axe"), _db.GetItem, true));
            Assert.AreEqual(woodBefore, tight.CountOf("wood"), "wood restored after rollback");
            Assert.AreEqual(fiberBefore, tight.CountOf("fiber"), "fiber restored after rollback");
        }

        [Test]
        public void MaxCraftable_CountsLimitingIngredient()
        {
            var inv = TestContent.NewInventory(_db);
            inv.Add("wood", 30);
            Assert.AreEqual(6, CraftingSystem.MaxCraftable(inv, _db.GetRecipe("wooden_floor")));
        }
    }
}
