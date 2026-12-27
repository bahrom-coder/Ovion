using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class EnchantedBook
    {
        public string Id;
        public EnchantType Type;
        public int    Level;
        public int    Price;
    }

    /// <summary>Kutubxonachi NPC — sehrli kitob savdosi.</summary>
    public sealed class LibrarianNPC : MonoBehaviour, IInteractable
    {
        private static readonly List<EnchantedBook> _stock = new List<EnchantedBook>
        {
            new EnchantedBook { Id = "book_flame1",  Type = EnchantType.Flame,  Level = 1, Price = 80  },
            new EnchantedBook { Id = "book_frost1",  Type = EnchantType.Frost,  Level = 1, Price = 80  },
            new EnchantedBook { Id = "book_storm1",  Type = EnchantType.Storm,  Level = 1, Price = 100 },
            new EnchantedBook { Id = "book_venom1",  Type = EnchantType.Venom,  Level = 1, Price = 90  },
            new EnchantedBook { Id = "book_holy1",   Type = EnchantType.Holy,   Level = 1, Price = 150 },
            new EnchantedBook { Id = "book_shadow1", Type = EnchantType.Shadow, Level = 1, Price = 120 },
            new EnchantedBook { Id = "book_flame2",  Type = EnchantType.Flame,  Level = 2, Price = 200 },
            new EnchantedBook { Id = "book_holy2",   Type = EnchantType.Holy,   Level = 2, Price = 350 },
        };

        public string GetPrompt(IInteractor i) => "[E] Librarian — Enchanted Books";

        public void Interact(IInteractor i)
        {
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            GameEvents.Notify("=== Enchanted Books ===", UIFactory.Gold);
            foreach (var book in _stock)
                GameEvents.Notify($"  {book.Type} Lv{book.Level}: {book.Price} gold", GameEvents.InfoColor);

            // Auto-buy cheapest affordable book
            var inv = pc.Inventory?.Inventory;
            int gold = inv?.CountOf("gold_coin") ?? 0;
            foreach (var book in _stock)
            {
                if (gold < book.Price) continue;
                inv.Remove("gold_coin", book.Price);
                inv.Add(book.Id, 1);
                RecipeDiscovery.Discover(book.Id);

                // Auto-apply to held weapon
                int slot = pc.Inventory.SelectedSlot;
                var held = pc.HeldItem;
                if (held != null)
                    EnchantingSystem.Enchant(pc, slot, book.Type);

                GameEvents.Notify($"Bought: {book.Type} Lv{book.Level} book!", EnchantingSystem.EnchantColor(book.Type));
                AchievementSystem.Track("enchant_weapon");
                break;
            }
        }

        public static LibrarianNPC CreateAt(Vector3 pos)
        {
            var go = new GameObject("Librarian");
            go.layer = Layers.Creature;
            go.transform.position = pos;
            NPC.BuildVillagerVisual(go.transform, new Color(0.28f, 0.30f, 0.65f), CharacterRig.Skin);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.8f; col.radius = 0.4f; col.center = new Vector3(0f, 0.9f, 0f);

            var book = GameObject.CreatePrimitive(PrimitiveType.Cube);
            book.transform.SetParent(go.transform, false);
            book.transform.localPosition = new Vector3(0.32f, 1.05f, 0.28f);
            book.transform.localScale    = new Vector3(0.2f, 0.25f, 0.05f);
            var bmr = book.GetComponent<MeshRenderer>();
            if (bmr != null) bmr.sharedMaterial = MaterialLibrary.Toon(new Color(0.25f, 0.14f, 0.55f), true);
            Destroy(book.GetComponent<Collider>());

            return go.AddComponent<LibrarianNPC>();
        }
    }
}
