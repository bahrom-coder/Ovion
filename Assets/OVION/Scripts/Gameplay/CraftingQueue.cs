using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class CraftQueueEntry
    {
        public string RecipeId;
        public int    Count;
        public int    Done;
    }

    /// <summary>Bir vaqtda bir nechta buyum yasash navbati.</summary>
    public sealed class CraftingQueue : MonoBehaviour
    {
        public static CraftingQueue Instance { get; private set; }

        private readonly Queue<CraftQueueEntry> _queue = new Queue<CraftQueueEntry>();
        private bool _running;

        private void Awake() => Instance = this;

        public static bool Enqueue(string recipeId, int count)
        {
            if (Instance == null) return false;
            var entry = new CraftQueueEntry { RecipeId = recipeId, Count = count };
            Instance._queue.Enqueue(entry);
            GameEvents.Notify($"Queued: {count}x {recipeId}", GameEvents.InfoColor);
            if (!Instance._running) Instance.StartCoroutine(Instance.ProcessQueue());
            return true;
        }

        private IEnumerator ProcessQueue()
        {
            _running = true;
            while (_queue.Count > 0)
            {
                var entry = _queue.Peek();
                // Find recipe in ContentDatabase
                var recipe = ContentDatabase.Active?.GetRecipe(entry.RecipeId);
                if (recipe == null)
                {
                    GameEvents.Notify($"Recipe not found: {entry.RecipeId}", GameEvents.WarnColor);
                    _queue.Dequeue();
                    continue;
                }

                var player = GameSession.Instance?.Player;
                var inv    = player?.Inventory?.Inventory;
                if (inv == null) { yield return new WaitForSeconds(1f); continue; }

                // Check materials
                bool hasMats = true;
                foreach (var ing in recipe.ingredients)
                    if (!inv.Has(ing.itemId, ing.count)) { hasMats = false; break; }

                if (!hasMats)
                {
                    GameEvents.Notify($"Not enough materials for {entry.RecipeId}.", GameEvents.WarnColor);
                    _queue.Dequeue();
                    continue;
                }

                // Consume and craft
                foreach (var ing in recipe.ingredients) inv.Remove(ing.itemId, ing.count);
                inv.Add(recipe.outputItemId, recipe.outputCount);
                entry.Done++;
                PlayerStats.Instance?.OnItemCrafted();
                GameEvents.Notify($"Crafted: {recipe.outputItemId}", GameEvents.GoodColor);

                yield return new WaitForSeconds(0.5f);

                if (entry.Done >= entry.Count) _queue.Dequeue();
            }
            _running = false;
        }
    }
}
