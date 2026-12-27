using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Dodge/roll configuration & mid-air ledge-grab vaulting alongside PlayerController.
    /// Dodging and rolling execute inside PlayerController's modular state machine so gravity,
    /// stamina, collisions and animations stay unified.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DodgeRoll : MonoBehaviour
    {
        [Header("Dodge")]
        public float dodgeSpeed = 14f;
        public float dodgeDuration = 0.22f;
        public float dodgeCooldown = 0.9f;
        public float staminaCost = 15f;

        [Header("Ledge Grab")]
        public float climbSpeed = 3.5f;
        public float grabReach = 0.65f;
        public float grabDepth = 0.8f;

        public bool IsDodging => _ctrl != null && _ctrl.IsDodging;
        public bool IsGrabbing { get; private set; }

        private PlayerController _ctrl;
        private CharacterController _cc;
        private float _grabTimer;
        private Vector3 _grabTarget;

        private const float GrabDuration = 0.45f;

        private void Awake()
        {
            _ctrl = GetComponent<PlayerController>();
            _cc = GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (_ctrl == null || _cc == null) return;
            if (IsGrabbing)
            {
                UpdateGrab(Time.deltaTime);
                return;
            }

            TryGrab();
        }

        private void TryGrab()
        {
            if (_ctrl.IsGrounded || _ctrl.IsSwimming || _ctrl.IsClimbing || _ctrl.IsDodging) return;
            if (!InputReader.Pressed(GameAction.Jump)) return;

            Vector3 pos = transform.position;
            float height = _cc.height;
            Vector3 top = pos + Vector3.up * height;
            Vector3 forward = transform.forward;

            // Chest-level wall ahead, with clear ledge space above it.
            if (!Physics.Raycast(pos + Vector3.up * height * 0.6f, forward, out _, grabDepth + 0.3f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                return;

            Vector3 checkAbove = top + forward * grabDepth + Vector3.up * grabReach;
            if (Physics.CheckSphere(checkAbove, 0.3f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                return;

            _grabTarget = top + forward * grabDepth + Vector3.up * grabReach;
            IsGrabbing = true;
            _grabTimer = GrabDuration;
            _ctrl.MovementLocked = true;
            AudioService.Play("footstep", transform.position, 0.4f, 1.2f);
        }

        private void UpdateGrab(float dt)
        {
            _grabTimer -= dt;
            Vector3 to = _grabTarget - transform.position;
            if (_cc.enabled) _cc.Move((to.normalized + Vector3.up) * (climbSpeed * dt));

            if (_grabTimer <= 0f || Vector3.Distance(transform.position, _grabTarget) < 0.4f)
            {
                IsGrabbing = false;
                _ctrl.MovementLocked = false;
            }
        }

        private void OnDestroy()
        {
            if (IsGrabbing && _ctrl != null) _ctrl.MovementLocked = false;
        }
    }
}
