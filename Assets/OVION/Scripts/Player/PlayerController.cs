using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Third-person CharacterController movement: walk, sprint, jump, crouch, swim, fall damage,
    /// knockback and teleport. Input comes from InputReader (device or scripted provider), so the same
    /// component can be driven by tests or, later, by replicated network input.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 4.4f;
        public float sprintSpeed = 7.6f;
        public float crouchSpeed = 2.2f;
        public float swimSpeed = 3.2f;
        public float acceleration = 14f;
        public float airControl = 0.35f;
        public float rotationSpeed = 720f;
        public float jumpHeight = 1.25f;
        public float gravity = -22f;

        [Header("Stamina")]
        public float sprintStaminaPerSecond = 12f;
        public float jumpStaminaCost = 8f;
        public float swimStaminaPerSecond = 2.5f;

        [Header("Fall damage")]
        public float safeFallHeight = 6f;
        public float fallDamagePerMeter = 7f;

        [Header("Collider")]
        public float standingHeight = 1.8f;
        public float crouchHeight = 1.15f;

        public Vector3 Velocity => _velocity;
        public float HorizontalSpeed => Mathf.Sqrt(_velocity.x * _velocity.x + _velocity.z * _velocity.z);
        public bool IsGrounded { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsSwimming { get; private set; }
        public bool MovementLocked { get; set; }
        /// <summary>When true the character faces the camera direction (aiming/casting).</summary>
        public bool FaceCamera { get; set; }

        /// <summary>Animation integration events (footsteps, jump, land, fall damage).</summary>
        public event Action Jumped;
        public event Action<float> Landed;

        public ThirdPersonCamera CameraRig { get; set; }
        public WorldGenerator World { get; set; }

        private CharacterController _cc;
        private PlayerVitals _vitals;
        private ClimbingSystem _climbing;
        private Vector3 _velocity;
        private Vector3 _impulse;
        private float _highestY;
        private bool _wasGrounded = true;
        private float _footstepTimer;
        private float _coyoteTime;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.height = standingHeight;
            _cc.radius = 0.35f;
            _cc.center = new Vector3(0f, standingHeight * 0.5f, 0f);
            _cc.slopeLimit = 50f;
            _cc.stepOffset = 0.45f;
            _cc.skinWidth = 0.05f;
            _cc.minMoveDistance = 0f;
            _vitals = GetComponent<PlayerVitals>();
            _climbing = GetComponent<ClimbingSystem>();
            _highestY = transform.position.y;
        }

        private float WaterLevel => World != null ? World.SeaLevel : float.NegativeInfinity;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Tirmashish vaqtida PlayerController harakat qilmasin (ikkala sistem ham _cc.Move bo'lmasin)
            if (_climbing != null && _climbing.IsClimbing) return;

            bool alive = _vitals == null || _vitals.IsAlive;
            Vector2 input = (MovementLocked || !alive) ? Vector2.zero : InputReader.Move;

            // Camera-relative direction (yaw only).
            float yaw = CameraRig != null ? CameraRig.Yaw : transform.eulerAngles.y;
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 wish = yawRot * new Vector3(input.x, 0f, input.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            // Swimming when the chest is under water.
            // Only swim where the water is actually deep; in the shallows near the shore the player wades and walks out.
            Vector3 pos = transform.position;
            float groundY = World != null ? World.GetHeight(pos.x, pos.z) : float.NegativeInfinity;
            float submersion = WaterLevel - pos.y;
            float depth = WaterLevel - groundY;
            bool wasSwimming = IsSwimming;
            IsSwimming = IsSwimming ? submersion > 1.0f && depth > 1.3f : submersion > 1.15f && depth > 1.5f;
            // Suvdan chiqqanda tezlikni tozalash — aks holda o'yinchi sakrab chiqadi
            if (wasSwimming && !IsSwimming) { _velocity.y = 0f; _velocity.x *= 0.4f; _velocity.z *= 0.4f; }

            UpdateCrouch(alive && !IsSwimming && InputReader.Held(GameAction.Crouch));

            float speed = walkSpeed;
            bool wantsSprint = alive && InputReader.Held(GameAction.Sprint) && input.y > 0.1f && !IsCrouching;
            IsSprinting = false;
            if (IsSwimming)
            {
                speed = swimSpeed;
                if (wish.sqrMagnitude > 0.01f && _vitals != null && !_vitals.Stats.DrainStamina(swimStaminaPerSecond, dt))
                    _vitals.TakeDamage(new DamageInfo(2f * dt, DamageType.Water, transform.position, Vector3.up, Team.Neutral)); // exhausted: drowning
            }
            else if (IsCrouching) speed = crouchSpeed;
            else if (wantsSprint && wish.sqrMagnitude > 0.01f && IsGrounded)
            {
                bool hasStamina = _vitals == null || _vitals.Stats.DrainStamina(sprintStaminaPerSecond, dt);
                if (hasStamina)
                {
                    speed = sprintSpeed;
                    IsSprinting = true;
                }
            }
            if (_vitals != null) speed *= _vitals.Status.SpeedMultiplier;

            // Horizontal acceleration (reduced in the air).
            Vector3 targetVel = wish * speed;
            float accel = IsGrounded || IsSwimming ? acceleration : acceleration * airControl;
            Vector3 horiz = new Vector3(_velocity.x, 0f, _velocity.z);
            horiz = Vector3.MoveTowards(horiz, targetVel, accel * speed * dt * 0.25f + accel * dt);
            _velocity.x = horiz.x;
            _velocity.z = horiz.z;

            if (IsSwimming)
            {
                // Buoyancy keeps the head above water; Space rises, Crouch dives.
                float targetY = WaterLevel - 1.25f;
                float vertical = (targetY - transform.position.y) * 3f;
                if (alive && InputReader.Held(GameAction.Jump)) vertical = 2.5f;
                if (alive && InputReader.Held(GameAction.Crouch)) vertical = -2.5f;
                // Swimming into the shore: climb out instead of getting stuck against a steep bank.
                if (alive && wish.sqrMagnitude > 0.01f && (_cc.collisionFlags & CollisionFlags.Sides) != 0) vertical = Mathf.Max(vertical, 3.5f);
                _velocity.y = Mathf.MoveTowards(_velocity.y, vertical, 12f * dt);
                _highestY = transform.position.y;
            }
            else
            {
                if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f; // keep snapped to slopes
                _coyoteTime = IsGrounded ? 0.12f : _coyoteTime - dt;
                if (alive && !MovementLocked && _coyoteTime > 0f && InputReader.Pressed(GameAction.Jump) && !IsCrouching)
                {
                    if (_vitals == null || _vitals.Stats.TrySpendStamina(jumpStaminaCost))
                    {
                        _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                        _coyoteTime = 0f;
                        Jumped?.Invoke();
                    }
                }
                _velocity.y += gravity * dt;
                _velocity.y = Mathf.Max(_velocity.y, -55f);
            }

            // A non-finite value anywhere upstream must not reach the CharacterController (NaN position).
            if (!MathUtil.IsFinite(_velocity)) _velocity = Vector3.zero;
            if (!MathUtil.IsFinite(_impulse)) _impulse = Vector3.zero;

            // External impulses (knockback) decay quickly.
            Vector3 motion = (_velocity + _impulse) * dt;
            _impulse = Vector3.MoveTowards(_impulse, Vector3.zero, 30f * dt);

            if (_cc.enabled) _cc.Move(motion);
            IsGrounded = _cc.isGrounded;
            UnstickFromGround();
            ClampToRegion();

            // Rotation: face movement, or camera while aiming.
            bool faceView = FaceCamera || (CameraRig != null && CameraRig.FirstPerson);
            Vector3 face = faceView ? yawRot * Vector3.forward : new Vector3(_velocity.x, 0f, _velocity.z);
            if (face.sqrMagnitude > 0.04f)
            {
                var targetRot = Quaternion.LookRotation(face.normalized, Vector3.up);
                // In first person the body is locked to the view so it never drifts out from under the camera.
                transform.rotation = faceView && CameraRig != null && CameraRig.FirstPerson
                    ? targetRot
                    : Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * dt);
            }

            HandleFall();
            HandleFootsteps(dt);
        }

        private void UpdateCrouch(bool wantCrouch)
        {
            if (wantCrouch == IsCrouching) return;
            if (!wantCrouch)
            {
                // Only stand up if there is headroom.
                Vector3 bottom = transform.position + Vector3.up * (_cc.radius + 0.05f);
                if (Physics.SphereCast(bottom, _cc.radius * 0.9f, Vector3.up, out _, standingHeight - _cc.radius, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                    return;
            }
            IsCrouching = wantCrouch;
            float h = IsCrouching ? crouchHeight : standingHeight;
            _cc.height = h;
            _cc.center = new Vector3(0f, h * 0.5f, 0f);
        }

        private void HandleFall()
        {
            if (IsSwimming)
            {
                _wasGrounded = false;
                return;
            }
            if (!IsGrounded)
            {
                if (_wasGrounded) _highestY = transform.position.y;
                _highestY = Mathf.Max(_highestY, transform.position.y);
            }
            else if (!_wasGrounded)
            {
                float fall = _highestY - transform.position.y;
                Landed?.Invoke(fall);
                if (fall > safeFallHeight && _vitals != null)
                {
                    float dmg = (fall - safeFallHeight) * fallDamagePerMeter;
                    _vitals.TakeDamage(new DamageInfo(dmg, DamageType.Fall, transform.position, Vector3.down, Team.Neutral));
                    GameEvents.Notify($"Fall damage: {dmg:0}", GameEvents.BadColor);
                }
                _highestY = transform.position.y;
            }
            _wasGrounded = IsGrounded;
        }

        private void HandleFootsteps(float dt)
        {
            if (!IsGrounded || IsSwimming) return;
            float s = HorizontalSpeed;
            if (s < 1f) return;
            _footstepTimer -= dt * s;
            if (_footstepTimer <= 0f)
            {
                _footstepTimer = 2.2f;
                AudioService.Play("footstep", transform.position, IsSprinting ? 0.5f : 0.3f);
            }
        }

        /// <summary>Safety net: if the player ever ends up below the terrain surface, put them back on top.</summary>
        private void UnstickFromGround()
        {
            if (World == null) return;
            Vector3 p = transform.position;
            float ground = World.GetHeight(p.x, p.z);
            if (float.IsNaN(ground) || float.IsInfinity(ground) || p.y > ground - 0.4f) return;
            // Confirm against the real terrain collider (the mesh is a sampled copy of the height function).
            var from = new Vector3(p.x, ground + 4f, p.z);
            if (Physics.Raycast(from, Vector3.down, out var hit, 12f, 1 << Layers.Terrain, QueryTriggerInteraction.Ignore)
                && hit.point.y > p.y + 0.4f)
            {
                Teleport(hit.point + Vector3.up * 0.1f);
                _velocity.y = 0f;
            }
        }

        private void ClampToRegion()
        {
            if (World == null) return;
            float half = World.Settings.RegionHalfSize;
            if (float.IsInfinity(half)) return;
            Vector3 p = transform.position;
            float limit = half - 3f;
            if (Mathf.Abs(p.x) > limit || Mathf.Abs(p.z) > limit)
            {
                p.x = Mathf.Clamp(p.x, -limit, limit);
                p.z = Mathf.Clamp(p.z, -limit, limit);
                Teleport(p);
            }
        }

        public void AddImpulse(Vector3 impulse)
        {
            _impulse += impulse;
            if (impulse.y > 0f) _velocity.y = Mathf.Max(_velocity.y, impulse.y);
        }

        /// <summary>Moves the controller instantly (CharacterController must be disabled to set position).</summary>
        public void Teleport(Vector3 position, bool resetFall = true)
        {
            bool was = _cc.enabled;
            _cc.enabled = false;
            transform.position = position;
            _cc.enabled = was;
            if (resetFall)
            {
                _highestY = position.y;
                _velocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }
    }
}
