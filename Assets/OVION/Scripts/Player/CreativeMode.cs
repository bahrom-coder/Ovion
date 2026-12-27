using UnityEngine;

namespace Ovion
{
    /// <summary>Creative mode: flight, starter resources, and high health/mana.</summary>
    public sealed class CreativeMode : MonoBehaviour
    {
        public static CreativeMode Instance { get; private set; }
        public static bool IsActive { get; private set; }

        private CharacterController _cc;
        private float _flySpeed = 12f;
        private bool _isFlying;

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsActive = false;
        }

        private void Update()
        {
            if (!IsActive) return;
            HandleFly();
        }

        private void HandleFly()
        {
            if (InputReader.Pressed(GameAction.Jump))
            {
                _isFlying = !_isFlying;
                if (_cc == null) _cc = GetComponent<CharacterController>();
                if (_cc != null) _cc.enabled = !_isFlying;
            }

            if (!_isFlying) return;

            Vector2 move = InputReader.Move;
            float vert = InputReader.Held(GameAction.Jump) ? 1f :
                         (InputReader.Held(GameAction.Crouch) ? -1f : 0f);

            var cam = Camera.main;
            Transform basis = cam != null ? cam.transform : transform;
            Vector3 dir = basis.forward * move.y + basis.right * move.x + Vector3.up * vert;
            transform.position += dir * (_flySpeed * Time.deltaTime);
        }

        public static void Toggle()
        {
            IsActive = !IsActive;
            var player = GameSession.Instance?.Player;
            if (player == null) return;

            var cm = player.GetComponent<CreativeMode>();
            if (cm == null) return;

            if (IsActive)
            {
                var inv = player.Inventory?.Inventory;
                string[] essentials =
                {
                    "iron_ore", "iron_ingot", "wood", "stone",
                    "fiber", "gold_coin", "soul_gem", "legendary_gem",
                    "raw_meat", "iron_sword", "iron_armor"
                };
                foreach (var id in essentials) inv?.Add(id, 999);

                var vitals = player.Vitals;
                if (vitals != null)
                {
                    vitals.Stats.Health.SetMax(999999f);
                    vitals.Stats.Health.Set(999999f);
                    vitals.Stats.Mana.SetMax(999999f);
                    vitals.Stats.Mana.Set(999999f);
                }

                GameEvents.Notify("Creative Mode ON — Fly: Space  |  Unlimited resources", new Color(0.5f, 1f, 0.9f));
            }
            else
            {
                cm._isFlying = false;
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = true;
                GameEvents.Notify("Creative Mode OFF", GameEvents.InfoColor);
            }
        }
    }
}
