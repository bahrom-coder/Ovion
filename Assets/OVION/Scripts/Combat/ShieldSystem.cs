using UnityEngine;

namespace Ovion
{
    /// <summary>Qalqon bloklash va parry tizimi.</summary>
    public sealed class ShieldSystem : MonoBehaviour
    {
        public bool IsBlocking  { get; private set; }
        public bool IsParrying  { get; private set; }

        public float BlockDamageReduction = 0.65f;
        public float ParryWindow          = 0.3f;
        public float StaminaCostPerHit    = 12f;
        public float ParryCooldown        = 1.2f;

        private PlayerCharacter _player;
        private float _parryCd;
        private float _parryTimer;

        private void Awake() => _player = GetComponent<PlayerCharacter>();

        private void Update()
        {
            if (_player == null) return;
            var held = _player.HeldItem;
            bool hasShield = held != null && held.toolType == ToolType.Shield;
            if (!hasShield) { IsBlocking = false; IsParrying = false; return; }

            _parryCd -= Time.deltaTime;

            bool rmb = InputReader.Held(GameAction.Cast);
            if (rmb && !IsBlocking)
            {
                // Parry window on first press
                if (_parryCd <= 0f)
                {
                    IsParrying = true;
                    _parryTimer = ParryWindow;
                    _parryCd = ParryCooldown;
                }
            }

            if (IsParrying)
            {
                _parryTimer -= Time.deltaTime;
                if (_parryTimer <= 0f) IsParrying = false;
            }

            IsBlocking = rmb;
        }

        /// <summary>Returns modified damage after block/parry. Returns 0 on perfect parry.</summary>
        public float ProcessIncoming(float damage)
        {
            if (IsParrying)
            {
                GameEvents.Notify("Parry!", new Color(1f, 0.9f, 0.2f));
                VfxSystem.Burst(transform.position + transform.forward + Vector3.up, new Color(1f, 1f, 0.3f), 12, 2f, 0.08f);
                AudioService.Play("parry", transform.position, 0.8f, 1.1f);
                return 0f;
            }
            if (IsBlocking)
            {
                float reduced = damage * (1f - BlockDamageReduction);
                _player.Vitals?.Stats?.DrainStamina(StaminaCostPerHit, 1f);
                AudioService.Play("block", transform.position, 0.6f, 1f);
                return reduced;
            }
            return damage;
        }
    }
}
