using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Dodge roll and wall-climb ledge grab. Attached alongside PlayerController.
    /// Dodge: tap Dodge key while grounded — brief invincibility and a quick dash.
    /// Ledge grab: walking into a wall at speed while airborne and pressing Jump grabs a ledge.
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
        public float grabReach = 0.65f;        // extra height checked above the player top
        public float grabDepth = 0.8f;         // how far forward the ledge must extend

        public bool IsDodging { get; private set; }
        public bool IsGrabbing { get; private set; }

        private PlayerController _ctrl;
        private PlayerVitals _vitals;
        private CharacterController _cc;
        private float _dodgeTimer;
        private float _cooldownTimer;
        private Vector3 _dodgeDir;
        private float _grabTimer;
        private Vector3 _grabTarget;

        private const float GrabDuration = 0.45f;

        private void Awake()
        {
            _ctrl = GetComponent<PlayerController>();
            _vitals = GetComponent<PlayerVitals>();
            _cc = GetComponent<CharacterController>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldownTimer > 0f) _cooldownTimer -= dt;

            if (IsGrabbing)
            {
                UpdateGrab(dt);
                return;
            }

            if (IsDodging)
            {
                UpdateDodge(dt);
                return;
            }

            TryDodge();
            TryGrab();
        }

        private void TryDodge()
        {
            if (_cooldownTimer > 0f) return;
            if (!_ctrl.IsGrounded || _ctrl.IsSwimming) return;
            if (!InputReader.Pressed(GameAction.Dodge)) return;
            bool alive = _vitals == null || _vitals.IsAlive;
            if (!alive) return;
            if (_vitals != null && !_vitals.Stats.TrySpendStamina(staminaCost)) return;

            float yaw = _ctrl.CameraRig != null ? _ctrl.CameraRig.Yaw : transform.eulerAngles.y;
            Vector2 input = InputReader.Move;
            if (input.sqrMagnitude < 0.1f) input = Vector2.up;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            _dodgeDir = (rot * new Vector3(input.x, 0f, input.y)).normalized;

            IsDodging = true;
            _dodgeTimer = dodgeDuration;
            _cooldownTimer = dodgeCooldown;
            _ctrl.MovementLocked = true;

            if (_vitals != null) _vitals.Status.SetInvincible(dodgeDuration * 0.75f);
            AudioService.Play("swing", transform.position, 0.3f, 1.6f);
            VfxSystem.Burst(transform.position + Vector3.up * 0.5f, new Color(0.5f, 0.8f, 1f), 6, 2f, 0.08f);
        }

        private void UpdateDodge(float dt)
        {
            _dodgeTimer -= dt;
            float t = 1f - Mathf.Clamp01(_dodgeTimer / dodgeDuration);
            float speed = Mathf.Lerp(dodgeSpeed, 0f, t * t);
            if (_cc.enabled) _cc.Move(_dodgeDir * speed * dt);

            if (_dodgeTimer <= 0f)
            {
                IsDodging = false;
                _ctrl.MovementLocked = false;
            }
        }

        private void TryGrab()
        {
            if (_ctrl.IsGrounded || _ctrl.IsSwimming) return;
            if (!InputReader.Pressed(GameAction.Jump)) return;

            Vector3 pos = transform.position;
            float height = _cc.height;
            Vector3 top = pos + Vector3.up * height;
            Vector3 forward = transform.forward;

            // Is there a wall ahead at chest height?
            if (!Physics.Raycast(pos + Vector3.up * height * 0.6f, forward, out _, grabDepth + 0.3f, Layers.GroundMask | (1 << Layers.Building), QueryTriggerInteraction.Ignore))
                return;

            // Is there clear space above (the ledge surface)?
            Vector3 checkAbove = top + forward * grabDepth + Vector3.up * grabReach;
            if (Physics.CheckSphere(checkAbove, 0.3f, Layers.GroundMask | (1 << Layers.Building), QueryTriggerInteraction.Ignore))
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
            Vector3 pos = transform.position;
            Vector3 to = _grabTarget - pos;
            if (_cc.enabled) _cc.Move(to.normalized * climbSpeed * dt + Vector3.up * climbSpeed * dt);

            if (_grabTimer <= 0f || Vector3.Distance(transform.position, _grabTarget) < 0.4f)
            {
                IsGrabbing = false;
                _ctrl.MovementLocked = false;
            }
        }

        private void OnDestroy()
        {
            if (IsDodging || IsGrabbing) _ctrl.MovementLocked = false;
        }
    }
}
