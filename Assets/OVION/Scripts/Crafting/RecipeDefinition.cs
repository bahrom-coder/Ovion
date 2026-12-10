using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum CraftingStation { None, Campfire, Forge, Workbench, AlchemyTable }
    public enum RecipeCategory { Tools, Combat, Building, Consumables, Magic }

    [Serializable]
    public struct Ingredient
    {
        public string itemId;
        public int count;

        public Ingredient(string itemId, int count)
        {
            this.itemId = itemId;
            this.count = count;
        }
    }

    /// <summary>Data-driven crafting recipe. Add new recipes by creating more of these assets.</summary>
    [CreateAssetMenu(menuName = "OVION/Recipe Definition", fileName = "Recipe_")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        public string id = "recipe";
        public string outputItemId = "";
        [Min(1)] public int outputCount = 1;
        public RecipeCategory category = RecipeCategory.Tools;
        public CraftingStation station = CraftingStation.None;
        public float craftTime = 0.5f;
        public List<Ingredient> ingredients = new List<Ingredient>();
    }
}
