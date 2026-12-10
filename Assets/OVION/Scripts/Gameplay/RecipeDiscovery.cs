using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class RecipeScroll : MonoBehaviour, IInteractable
    {
        public string RecipeId;
        public string Description;

        public string GetPrompt(IInteractor i) => $"[E] Read Recipe: {RecipeId}";

        public void Interact(IInteractor i)
        {
            if (RecipeDiscovery.IsKnown(RecipeId))
            {
                GameEvents.Notify($"Already know: {RecipeId}", GameEvents.WarnColor);
                return;
            }
            RecipeDiscovery.Discover(RecipeId);
            GameEvents.Notify($"Recipe discovered: {RecipeId}! {Description}", new Color(0.6f, 1f, 0.7f));
            VfxSystem.Burst(transform.position + Vector3.up, new Color(0.5f, 1f, 0.6f), 15, 2f, 0.1f);
            AchievementSystem.Track("recipe_found");
            Destroy(gameObject);
        }

        public static RecipeScroll CreateAt(Vector3 pos, string recipeId, string desc)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"RecipeScroll_{recipeId}";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(0.2f, 0.4f, 0.2f);
            go.GetComponent<Renderer>().material.color = new Color(0.9f, 0.85f, 0.6f);
            var s = go.AddComponent<RecipeScroll>();
            s.RecipeId   = recipeId;
            s.Description = desc;
            return s;
        }
    }

    public static class RecipeDiscovery
    {
        private static readonly HashSet<string> _known = new HashSet<string>();

        public static bool IsKnown(string recipeId) => _known.Contains(recipeId);

        public static void Discover(string recipeId) => _known.Add(recipeId);

        // Start with these known by default
        static RecipeDiscovery()
        {
            _known.Add("cooked_meat");
            _known.Add("iron_sword");
        }
    }
}
