using UnityEngine;

namespace Ovion
{
    /// <summary>Creative rejim — uchish, cheksiz resurs, zararlanmaslik.</summary>
    public sealed class CreativeMode : MonoBehaviour
    {
        public static CreativeMode Instance { get; private set; }
        public static bool IsActive { get; private set; }

        private PlayerController _ctrl;
        private float _flySpeed = 12f;
        private bool _isFlying;

        private void Awake()
        {
            Instance = this;
            _ctrl = GetComponent<PlayerController>();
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
                var cc = GetComponent<CharacterController>();
                if (cc != null) cc.enabled = !_isFlying;
                var rb = GetComponent<Rigidbody>();
                if (rb != null) rb.useGravity = !_isFlying;
            }

            if (!_isFlying) return;

            float vert = InputReader.Held(GameAction.Jump)   ?  1f :
                         InputReader.Held(GameAction.Crouch) ? -1f : 0f;

            Vector3 dir = Camera.main.transform.forward * Input.GetAxis("Vertical")
                        + Camera.main.transform.right   * Input.GetAxis("Horizontal")
                        + Vector3.up                    * vert;

            transform.position += dir * _flySpeed * Time.deltaTime;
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
                // Give all items (unlimited stack)
                var inv = player.Inventory?.Inventory;
                string[] essentials = { "iron_ore", "iron_ingot", "wood", "stone",
                    "fiber", "gold_coin", "soul_gem", "legendary_gem",
                    "raw_meat", "iron_sword", "iron_armor" };
                foreach (var id in essentials) inv?.Add(id, 999);

                // God mode — avval Max ni oshir, keyin to'ldir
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
                var rb = player.GetComponent<Rigidbody>();
                if (rb != null) rb.useGravity = true;
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = true;
                GameEvents.Notify("Creative Mode OFF", GameEvents.InfoColor);
            }
        }
    }
}
