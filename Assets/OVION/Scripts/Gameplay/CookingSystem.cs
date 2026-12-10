using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public readonly struct CookRecipe
    {
        public readonly string Ingredient1;
        public readonly string Ingredient2;
        public readonly string Result;
        public readonly string ResultName;
        public readonly float  HpBonus;
        public readonly float  StaminaBonus;
        public readonly float  Duration;

        public CookRecipe(string i1, string i2, string result, string name,
                          float hp, float stamina, float dur)
        {
            Ingredient1  = i1; Ingredient2 = i2;
            Result       = result; ResultName = name;
            HpBonus      = hp; StaminaBonus = stamina; Duration = dur;
        }
    }

    public static class CookingRegistry
    {
        private static readonly List<CookRecipe> _recipes = new List<CookRecipe>();

        public static void Register(CookRecipe r) => _recipes.Add(r);

        public static bool TryCook(string i1, string i2, out CookRecipe result)
        {
            foreach (var r in _recipes)
            {
                if ((r.Ingredient1 == i1 && r.Ingredient2 == i2) ||
                    (r.Ingredient1 == i2 && r.Ingredient2 == i1))
                {
                    result = r;
                    return true;
                }
            }
            result = default;
            return false;
        }
    }

    /// <summary>Pishirish stansiyasi (Campfire yonida).</summary>
    public sealed class CookingStation : MonoBehaviour, IInteractable
    {
        private string _slot1, _slot2;

        public string GetPrompt(IInteractor i) => "[E] Cook food";

        public void Interact(IInteractor i)
        {
            var pc  = (i as Component)?.GetComponent<PlayerCharacter>();
            var inv = pc?.Inventory?.Inventory;
            if (inv == null) return;

            // Find cookable ingredients
            string found1 = null, found2 = null;
            int    idx1 = -1, idx2 = -1;

            for (int s = 0; s < inv.Size; s++)
            {
                var st = inv[s];
                if (st.IsEmpty) continue;
                if (IsCookable(st.itemId))
                {
                    if (found1 == null) { found1 = st.itemId; idx1 = s; }
                    else if (found2 == null && st.itemId != found1) { found2 = st.itemId; idx2 = s; break; }
                }
            }

            if (found1 == null)
            {
                GameEvents.Notify("No cookable ingredients!", GameEvents.WarnColor);
                return;
            }

            if (found2 == null) found2 = "";

            if (CookingRegistry.TryCook(found1, found2, out var recipe))
            {
                inv.RemoveAt(idx1, 1);
                if (idx2 >= 0) inv.RemoveAt(idx2, 1);
                inv.Add(recipe.Result, 1);

                // Apply immediate buff
                var stats = pc.Vitals?.Stats;
                stats?.Health.Add(recipe.HpBonus);
                stats?.Stamina.Add(recipe.StaminaBonus);

                GameEvents.Notify($"Cooked: {recipe.ResultName} (+{recipe.HpBonus} HP)", new Color(1f, 0.8f, 0.3f));
                VfxSystem.Burst(transform.position + Vector3.up, new Color(1f, 0.6f, 0.1f), 10, 2f, 0.1f);
            }
            else
            {
                GameEvents.Notify("No recipe found for these ingredients.", GameEvents.WarnColor);
            }
        }

        private static bool IsCookable(string id) =>
            id == "raw_meat" || id == "fish_common" || id == "fish_silver" ||
            id == "fish_gold" || id == "carrot" || id == "wheat" || id == "herb";
    }
}
