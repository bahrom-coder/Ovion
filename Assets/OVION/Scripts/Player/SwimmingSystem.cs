using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Tracks underwater submersion and drowning alongside <see cref="PlayerController"/>'s Swim state.
    /// Does not duplicate swimming stamina drain (handled by PlayerController.TickSwim).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SwimmingSystem : MonoBehaviour
    {
        public static SwimmingSystem Instance { get; private set; }

        public bool IsSwimming { get; private set; }
        public bool IsUnderwater { get; private set; }

        private PlayerCharacter _player;
        private PlayerController _controller;
        private float _drownTimer;
        private const float DrownDamageInterval = 3f;

        private void Awake()
        {
            Instance = this;
            _player = GetComponent<PlayerCharacter>();
            _controller = GetComponent<PlayerController>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var gen = _controller != null && _controller.World != null ? _controller.World : GameSession.Instance?.World;
            if (gen == null || _player == null) return;

            float seaY = gen.SeaLevel;
            float headY = _player.transform.position.y + 1.65f;

            IsSwimming = _controller != null ? _controller.IsSwimming : (_player.transform.position.y < seaY - 1.0f);
            IsUnderwater = IsSwimming && headY < seaY;

            if (!IsUnderwater)
            {
                _drownTimer = 0f;
                return;
            }

            _drownTimer += Time.deltaTime;
            if (_drownTimer >= DrownDamageInterval)
            {
                _drownTimer = 0f;
                _player.Vitals?.TakeDamage(new DamageInfo(5f, DamageType.Water,
                    _player.transform.position, Vector3.up, Team.Neutral, gameObject, 0f));
                GameEvents.Notify("Drowning!", new Color(0.3f, 0.5f, 1f));
            }
        }

        /// <summary>Returns upward buoyancy velocity when swimming.</summary>
        public float BuoyancyVelocity()
        {
            if (!IsSwimming || _player == null) return 0f;
            var gen = _controller != null && _controller.World != null ? _controller.World : GameSession.Instance?.World;
            float seaY = gen != null ? gen.SeaLevel : 0f;
            float diff = seaY - _player.transform.position.y;
            if (diff > 0.3f) return 4f;
            if (diff < -0.5f) return -1f;
            return 0f;
        }
    }
}
