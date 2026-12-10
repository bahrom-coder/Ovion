using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Detects when the player is in water and applies swim physics,
    /// stamina drain and drowning damage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SwimmingSystem : MonoBehaviour
    {
        public static SwimmingSystem Instance { get; private set; }

        public bool IsSwimming   { get; private set; }
        public bool IsUnderwater { get; private set; }

        private PlayerCharacter  _player;
        private PlayerController _controller;
        private float _drowntimer;
        private const float DrownDamageInterval = 3f;
        private const float StaminaDrainRate    = 8f;

        private void Awake()
        {
            Instance    = this;
            _player     = GetComponent<PlayerCharacter>();
            _controller = GetComponent<PlayerController>();
        }

        private void Update()
        {
            var gen   = GameSession.Instance?.World;
            if (gen == null) return;

            float seaY   = gen.SeaLevel;
            float headY  = _player.transform.position.y + 1.8f;
            float feetY  = _player.transform.position.y;

            // Only swimming if below sea level AND no solid ground directly underfoot
            bool belowSea = feetY < seaY;
            bool onGround = belowSea && Physics.Raycast(
                _player.transform.position + Vector3.up * 0.2f,
                Vector3.down, 1.0f,
                Layers.TerrainMask | (1 << Layers.Building),
                QueryTriggerInteraction.Ignore);
            bool inWater = belowSea && !onGround;
            IsSwimming   = inWater;
            IsUnderwater = headY < seaY && inWater;

            if (!inWater) { _drowntimer = 0f; return; }

            // Drain stamina while swimming
            if (_player.Vitals != null)
                _player.Vitals.Stats?.DrainStamina(StaminaDrainRate, Time.deltaTime);

            // Drowning
            if (IsUnderwater)
            {
                _drowntimer += Time.deltaTime;
                if (_drowntimer >= DrownDamageInterval)
                {
                    _drowntimer = 0f;
                    _player.Vitals?.TakeDamage(new DamageInfo(5f, DamageType.Cold,
                        _player.transform.position, Vector3.up, Team.Hostile, gameObject, 0f));
                    GameEvents.Notify("Drowning!", new Color(0.3f, 0.5f, 1f));
                }
            }
            else _drowntimer = 0f;
        }

        /// <summary>Returns upward buoyancy velocity for the player controller.</summary>
        public float BuoyancyVelocity()
        {
            if (!IsSwimming) return 0f;
            var gen = GameSession.Instance?.World;
            float seaY = gen?.SeaLevel ?? 0f;
            float diff = seaY - _player.transform.position.y;
            if (diff > 0.3f) return 4f;      // below surface: float up
            if (diff < -0.5f) return -1f;    // slightly above: sink slightly
            return 0f;
        }
    }
}
