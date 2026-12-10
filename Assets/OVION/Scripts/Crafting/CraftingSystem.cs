using System;
using System.Collections.Generic;

namespace Ovion
{
    public enum CraftStatus { Success, MissingIngredients, NeedsStation, InventoryFull, InvalidRecipe }

    /// <summary>
    /// Recipe-based crafting. Pure logic over an Inventory, so it is unit tested and can run on a
    /// future authoritative host. Crafting is atomic: either everything is consumed and produced,
    /// or nothing changes.
    /// </summary>
    public static class CraftingSystem
    {
        public static event Action<RecipeDefinition> Crafted;

        public static bool HasIngredients(Inventory inv, RecipeDefinition recipe)
        {
            if (inv == null || recipe == null) return false;
            foreach (var ing in recipe.ingredients)
                if (ing.count > 0 && !inv.Has(ing.itemId, ing.count)) return false;
            return true;
        }

        /// <summary>How many times the recipe could be crafted with current materials.</summary>
        public static int MaxCraftable(Inventory inv, RecipeDefinition recipe)
        {
            if (inv == null || recipe == null || recipe.ingredients.Count == 0) return 0;
            int max = int.MaxValue;
            foreach (var ing in recipe.ingredients)
            {
                if (ing.count <= 0) continue;
                max = Math.Min(max, inv.CountOf(ing.itemId) / ing.count);
            }
            return max == int.MaxValue ? 0 : max;
        }

        public static CraftStatus Check(Inventory inv, RecipeDefinition recipe, Func<string, ItemDefinition> resolve, bool stationAvailable)
        {
            if (inv == null || recipe == null || resolve == null || resolve(recipe.outputItemId) == null) return CraftStatus.InvalidRecipe;
            if (recipe.station != CraftingStation.None && !stationAvailable) return CraftStatus.NeedsStation;
            if (!HasIngredients(inv, recipe)) return CraftStatus.MissingIngredients;
            return CraftStatus.Success;
        }

        /// <summary>Crafts once. stationAvailable: whether the required station (if any) is nearby.</summary>
        public static CraftStatus TryCraft(Inventory inv, RecipeDefinition recipe, Func<string, ItemDefinition> resolve, bool stationAvailable)
        {
            var status = Check(inv, recipe, resolve, stationAvailable);
            if (status != CraftStatus.Success) return status;

            // Remove ingredients first (frees space), then add the output; roll back if it doesn't fit.
            var removed = new List<Ingredient>(recipe.ingredients.Count);
            foreach (var ing in recipe.ingredients)
            {
                if (ing.count <= 0) continue;
                inv.Remove(ing.itemId, ing.count);
                removed.Add(ing);
            }
            if (!inv.CanAdd(recipe.outputItemId, recipe.outputCount))
            {
                foreach (var ing in removed) inv.Add(ing.itemId, ing.count);
                return CraftStatus.InventoryFull;
            }
            inv.Add(recipe.outputItemId, recipe.outputCount);
            Crafted?.Invoke(recipe);
            return status;
        }

        public static string Describe(CraftStatus s, RecipeDefinition r)
        {
            switch (s)
            {
                case CraftStatus.MissingIngredients: return "Missing ingredients";
                case CraftStatus.NeedsStation: return r != null ? $"Requires a {r.station} nearby" : "Requires a station";
                case CraftStatus.InventoryFull: return "Inventory full";
                case CraftStatus.InvalidRecipe: return "Invalid recipe";
                default: return "Crafted!";
            }
        }

        public static bool StationAvailable(CraftingStation station, UnityEngine.Vector3 position)
        {
            switch (station)
            {
                case CraftingStation.None: return true;
                case CraftingStation.Campfire: return EnvironmentQuery.NearHeatSource(position, 4.5f);
                default: return false;
            }
        }
    }
}
