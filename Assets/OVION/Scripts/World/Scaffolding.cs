using UnityEngine;

namespace Ovion
{
    /// <summary>Vaqtinchalik qurilish yordamchisi — oson tirmashish, [X] bilan olib tashlash.</summary>
    public sealed class Scaffolding : MonoBehaviour, IInteractable
    {
        public static bool PlacementMode { get; private set; }
        private static GameObject _preview;

        public string GetPrompt(IInteractor i) => "[E] Climb  [X] Remove scaffolding";

        public void Interact(IInteractor i)
        {
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            // Climb up
            var climbing = pc.GetComponent<ClimbingSystem>();
            if (climbing != null)
            {
                pc.transform.position += Vector3.up * 1.1f;
                AudioService.Play("jump", pc.transform.position, 0.4f, 1.1f);
            }
        }

        private void Update()
        {
            if (InputReader.Pressed(GameAction.Deconstruct))
            {
                GameEvents.Notify("Scaffolding removed.", GameEvents.InfoColor);
                var player = GameSession.Instance?.Player;
                if (player != null)
                    player.Inventory?.Inventory?.Add("scaffolding", 1);
                Destroy(gameObject);
            }
        }

        public static void EnablePlacementMode(bool on)
        {
            PlacementMode = on;
            if (!on && _preview != null) { Destroy(_preview); _preview = null; }
        }

        public static Scaffolding PlaceAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Scaffolding";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(1f, 1f, 1f);

            var r = go.GetComponent<Renderer>();
            r.material.color = new Color(0.75f, 0.65f, 0.35f, 0.8f);

            return go.AddComponent<Scaffolding>();
        }
    }

    /// <summary>Oyinchi yaqiniga scaffolding qurilishi uchun placer component.</summary>
    public sealed class ScaffoldingPlacer : MonoBehaviour
    {
        private void Update()
        {
            var player = GameSession.Instance?.Player;
            if (player == null || !Scaffolding.PlacementMode) return;
            var inv = player.Inventory?.Inventory;

            if (InputReader.Pressed(GameAction.UseItem))
            {
                if (inv == null || !inv.Has("scaffolding", 1))
                {
                    GameEvents.Notify("No scaffolding in inventory.", GameEvents.WarnColor);
                    Scaffolding.EnablePlacementMode(false);
                    return;
                }

                // Place in front of player
                var pos = player.transform.position + player.transform.forward * 1.2f + Vector3.up * 0.5f;
                Scaffolding.PlaceAt(pos);
                inv.Remove("scaffolding", 1);
                GameEvents.Notify("Scaffolding placed.", GameEvents.InfoColor);
            }

            if (InputReader.Pressed(GameAction.Pause))
                Scaffolding.EnablePlacementMode(false);
        }
    }
}
