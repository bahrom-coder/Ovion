using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Modular state-machine third-person CharacterController movement: idle, walk, run, sprint,
    /// jump, fall, land, crouch, dodge, roll, swim, climb, and combat movement.
    /// Input comes from InputReader (keyboard, mouse, gamepad, touch, or scripted test provider).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float slowWalkSpeed = 2.3f;
        public float walkSpeed = 4.4f;
        public float sprintSpeed = 7.6f;
        public float crouchSpeed = 2.2f;
        public float swimSpeed = 3.2f;
        public float climbSpeed = 3.0f;
        public float combatMoveSpeed = 3.8f;
        public float acceleration = 14f;
        public float airControl = 0.35f;
        public float rotationSpeed = 720f;
        public float jumpHeight = 1.25f;
        public float gravity = -22f;

        [Header("Dodge / Roll")]
        public float dodgeSpeed = 13.5f;
        public float dodgeDuration = 0.24f;
        public float rollDuration = 0.36f;
        public float dodgeCooldown = 0.85f;
        public float dodgeStaminaCost = 15f;

        [Header("Stamina")]
        public float sprintStaminaPerSecond = 12f;
        public float jumpStaminaCost = 8f;
        public float swimStaminaPerSecond = 2.5f;
        public float climbStaminaPerSecond = 5f;

        [Header("Fall damage")]
        public float safeFallHeight = 6f;
        public float fallDamagePerMeter = 7f;

        [Header("Collider")]
        public float standingHeight = 1.8f;
        public float crouchHeight = 1.15f;

        public PlayerStateMachine StateMachine { get; } = new PlayerStateMachine();
        public PlayerMoveState CurrentState => StateMachine.CurrentState;

        public Vector3 Velocity => _velocity;
        public float HorizontalSpeed => Mathf.Sqrt(_velocity.x * _velocity.x + _velocity.z * _velocity.z);
        public bool IsGrounded { get; private set; }
        public bool IsWalking => CurrentState == PlayerMoveState.Walk;
        public bool IsRunning => CurrentState == PlayerMoveState.Run;
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsSwimming { get; private set; }
        public bool IsClimbing { get; private set; }
        public bool IsDodging => CurrentState == PlayerMoveState.Dodge || CurrentState == PlayerMoveState.Roll;
        public bool IsRolling => CurrentState == PlayerMoveState.Roll;
        public bool IsFalling => CurrentState == PlayerMoveState.Fall;
        public bool IsInCombatMove => CurrentState == PlayerMoveState.CombatMove;
        public bool MovementLocked { get; set; }
        /// <summary>When true the character faces the camera direction (aiming/casting/combat).</summary>
        public bool FaceCamera { get; set; }

        public bool IsCombatActive
        {
            get
            {
                if (FaceCamera) return true;
                if (_combo != null && _combo.IsAttacking) return true;
                if (_parry != null && (_parry.IsBlocking || _parry.IsParrying)) return true;
                if (_bow != null && _bow.IsCharging) return true;
                if (_shield != null && _shield.IsBlocking) return true;
                return false;
            }
        }

        public bool IsBlocking => (_parry != null && (_parry.IsBlocking || _parry.IsParrying)) || (_shield != null && _shield.IsBlocking);

        public float AirborneTime => _airborneTime;
        public float DodgeRemaining => _dodgeTimer;
        public float AirControlSpeed => _preAirSprint ? sprintSpeed : (HasMoveInput ? walkSpeed : 0f);
        public bool HasMoveInput => _moveInput.sqrMagnitude > 0.0025f;
        public bool IsSlowWalkInput => HasMoveInput && _moveInput.magnitude < 0.6f;

        /// <summary>Animation and gameplay events.</summary>
        public event Action Jumped;
        public event Action<float> Landed;
        public event Action<bool> Dodged; // true = directional roll, false = evasive dodge
        public event Action<PlayerMoveState, PlayerMoveState> StateChanged;

        public ThirdPersonCamera CameraRig { get; set; }
        public WorldGenerator World { get; set; }

        private CharacterController _cc;
        private PlayerVitals _vitals;
        private ClimbingSystem _climbing;
        private DodgeRoll _dodgeRoll;
        private ComboAttack _combo;
        private ParrySystem _parry;
        private BowSystem _bow;
        private ShieldSystem _shield;

        private Vector3 _velocity;
        private Vector3 _impulse;
        private Vector2 _moveInput;
        private Vector3 _wishDir;
        private Quaternion _yawRot = Quaternion.identity;
        private float _highestY;
        private float _footstepTimer;
        private float _coyoteTime;
        private float _airborneTime;
        private bool _preAirSprint;

        private float _dodgeTimer;
        private float _dodgeDurationActive;
        private float _dodgeCooldownTimer;
        private float _activeDodgeSpeed;
        private Vector3 _dodgeDir;

        private float _climbAttachGrace;
        private Vector3 _climbNormal;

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
            _dodgeRoll = GetComponent<DodgeRoll>();
            _combo = GetComponent<ComboAttack>();
            _parry = GetComponent<ParrySystem>();
            _bow = GetComponent<BowSystem>();
            _shield = GetComponent<ShieldSystem>();

            _highestY = transform.position.y;
            IsGrounded = _cc.isGrounded;

            RegisterStates();
            StateMachine.StateChanged += (prev, next) => StateChanged?.Invoke(prev, next);
            StateMachine.Initialize(this, PlayerMoveState.Idle);
        }

        private void RegisterStates()
        {
            StateMachine.Register(new IdleMoveState());
            StateMachine.Register(new WalkMoveState());
            StateMachine.Register(new RunMoveState());
            StateMachine.Register(new SprintMoveState());
            StateMachine.Register(new CrouchMoveState());
            StateMachine.Register(new CombatMoveState());
            StateMachine.Register(new JumpMoveState());
            StateMachine.Register(new FallMoveState());
            StateMachine.Register(new LandMoveState());
            StateMachine.Register(new DodgeMoveState());
            StateMachine.Register(new RollMoveState());
            StateMachine.Register(new SwimMoveState());
            StateMachine.Register(new ClimbMoveState());
        }

        private float WaterLevel => World != null ? World.SeaLevel : float.NegativeInfinity;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Lazy lookup in case auxiliary systems were added after Awake (e.g. GameSession setup).
            if (_climbing == null) _climbing = GetComponent<ClimbingSystem>();
            if (_dodgeRoll == null) _dodgeRoll = GetComponent<DodgeRoll>();
            if (_combo == null) _combo = GetComponent<ComboAttack>();
            if (_parry == null) _parry = GetComponent<ParrySystem>();
            if (_bow == null) _bow = GetComponent<BowSystem>();
            if (_shield == null) _shield = GetComponent<ShieldSystem>();

            if (_dodgeCooldownTimer > 0f) _dodgeCooldownTimer -= dt;
            if (_climbAttachGrace > 0f) _climbAttachGrace -= dt;

            bool alive = _vitals == null || _vitals.IsAlive;
            _moveInput = (MovementLocked || !alive) ? Vector2.zero : InputReader.Move;

            float yaw = CameraRig != null ? CameraRig.Yaw : transform.eulerAngles.y;
            _yawRot = Quaternion.Euler(0f, yaw, 0f);
            _wishDir = _yawRot * new Vector3(_moveInput.x, 0f, _moveInput.y);
            if (_wishDir.sqrMagnitude > 1f) _wishDir.Normalize();

            if (IsGrounded)
            {
                _coyoteTime = 0.12f;
                _airborneTime = 0f;
            }
            else
            {
                _coyoteTime -= dt;
                _airborneTime += dt;
            }

            if (MovementLocked && !IsDodging && !IsClimbing)
            {
                // External lock (e.g. ledge grab in DodgeRoll) keeps velocity cleared so gravity doesn't accumulate.
                _velocity = Vector3.zero;
                return;
            }

            StateMachine.Tick(this, dt);

            if (!IsClimbing)
            {
                if (!MathUtil.IsFinite(_velocity)) _velocity = Vector3.zero;
                if (!MathUtil.IsFinite(_impulse)) _impulse = Vector3.zero;

                Vector3 motion = (_velocity + _impulse) * dt;
                _impulse = Vector3.MoveTowards(_impulse, Vector3.zero, 30f * dt);

                if (_cc.enabled) _cc.Move(motion);
                IsGrounded = _cc.isGrounded;
                UnstickFromGround();
                ClampToRegion();

                UpdateFacing(dt);
                HandleFootsteps(dt);
            }
            else
            {
                IsGrounded = false;
            }
        }

        private void UpdateFacing(float dt)
        {
            if (IsDodging)
            {
                // Turn into directional rolls, but keep forward facing during neutral backstep dodges.
                if (IsRolling && _dodgeDir.sqrMagnitude > 0.01f)
                {
                    var dodgeRot = Quaternion.LookRotation(_dodgeDir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, dodgeRot, rotationSpeed * 2f * dt);
                }
                return;
            }

            bool faceView = FaceCamera || IsCombatActive || (CameraRig != null && CameraRig.FirstPerson);
            Vector3 face = faceView ? _yawRot * Vector3.forward : new Vector3(_velocity.x, 0f, _velocity.z);
            if (face.sqrMagnitude > 0.04f)
            {
                var targetRot = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = faceView && CameraRig != null && CameraRig.FirstPerson
                    ? targetRot
                    : Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * dt);
            }
        }

        // ------------------------------------------------------------------ State Helpers

        internal bool WantsCrouch()
        {
            bool alive = _vitals == null || _vitals.IsAlive;
            return alive && !IsSwimming && InputReader.Held(GameAction.Crouch);
        }

        internal bool WantsSprint()
        {
            bool alive = _vitals == null || _vitals.IsAlive;
            return alive && !IsCrouching && !IsSwimming && InputReader.Held(GameAction.Sprint) && _moveInput.y > 0.1f && HasMoveInput;
        }

        internal bool ConsumeSprintStamina(float dt)
        {
            return _vitals == null || _vitals.Stats.DrainStamina(sprintStaminaPerSecond, dt);
        }

        internal void SetSprintingFlag(bool active)
        {
            IsSprinting = active;
            if (active) _preAirSprint = true;
        }

        internal void SetCrouchCollider(bool crouch)
        {
            if (crouch == IsCrouching) return;
            IsCrouching = crouch;
            float h = IsCrouching ? crouchHeight : standingHeight;
            _cc.height = h;
            _cc.center = new Vector3(0f, h * 0.5f, 0f);
        }

        internal bool CanStandUp()
        {
            Vector3 bottom = transform.position + Vector3.up * (_cc.radius + 0.05f);
            return !Physics.SphereCast(bottom, _cc.radius * 0.9f, Vector3.up, out _, standingHeight - _cc.radius, Layers.GroundMask, QueryTriggerInteraction.Ignore);
        }

        internal void ApplyGroundGravity()
        {
            if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f;
            else _velocity.y = Mathf.Max(_velocity.y + gravity * Time.deltaTime, -55f);
            if (IsGrounded) _preAirSprint = IsSprinting;
        }

        internal void ApplyAirGravity(float dt)
        {
            _velocity.y += gravity * dt;
            _velocity.y = Mathf.Max(_velocity.y, -55f);
        }

        internal void MoveHorizontally(float maxSpeed, float dt, bool grounded)
        {
            float speed = maxSpeed;
            if (_vitals != null) speed *= _vitals.Status.SpeedMultiplier;
            Vector3 targetVel = _wishDir * speed;
            float accel = grounded ? acceleration : acceleration * airControl;
            Vector3 horiz = new Vector3(_velocity.x, 0f, _velocity.z);
            horiz = Vector3.MoveTowards(horiz, targetVel, accel * Mathf.Max(speed, 1f) * dt * 0.25f + accel * dt);
            _velocity.x = horiz.x;
            _velocity.z = horiz.z;
        }

        internal bool TryConsumeJump()
        {
            bool alive = _vitals == null || _vitals.IsAlive;
            if (!alive || MovementLocked || _coyoteTime <= 0f || IsCrouching) return false;
            if (!InputReader.Pressed(GameAction.Jump)) return false;
            if (_vitals != null && !_vitals.Stats.TrySpendStamina(jumpStaminaCost)) return false;
            return true;
        }

        internal void BeginJump()
        {
            _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            _coyoteTime = 0f;
            IsGrounded = false;
            _highestY = transform.position.y;
            Jumped?.Invoke();
        }

        internal void BeginFall()
        {
            _highestY = Mathf.Max(_highestY, transform.position.y);
        }

        internal void UpdateHighestFallY()
        {
            _highestY = Mathf.Max(_highestY, transform.position.y);
        }

        internal void CompleteLanding()
        {
            float fall = _highestY - transform.position.y;
            _highestY = transform.position.y;
            _preAirSprint = false;
            Landed?.Invoke(fall);
            if (fall > safeFallHeight && _vitals != null)
            {
                float dmg = (fall - safeFallHeight) * fallDamagePerMeter;
                _vitals.TakeDamage(new DamageInfo(dmg, DamageType.Fall, transform.position, Vector3.down, Team.Neutral));
                GameEvents.Notify($"Fall damage: {dmg:0}", GameEvents.BadColor);
            }
            else if (fall > 1.8f)
            {
                VfxSystem.Burst(transform.position + Vector3.up * 0.08f, new Color(0.78f, 0.74f, 0.66f), 6, 1.8f, 0.07f);
                if (fall > 4f) CameraRig?.Shake(0.28f);
                AudioService.Play("footstep", transform.position, 0.4f, 0.85f);
            }
        }

        // ------------------------------------------------------------------ Dodge / Roll

        internal bool TryConsumeDodge(out bool isRoll)
        {
            isRoll = false;
            bool alive = _vitals == null || _vitals.IsAlive;
            if (!alive || MovementLocked || !IsGrounded || IsSwimming) return false;
            float cd = _dodgeRoll != null ? _dodgeRoll.dodgeCooldown : dodgeCooldown;
            float cost = _dodgeRoll != null ? _dodgeRoll.staminaCost : dodgeStaminaCost;
            if (_dodgeCooldownTimer > 0f) return false;
            if (!InputReader.Pressed(GameAction.Dodge)) return false;
            if (_vitals != null && !_vitals.Stats.TrySpendStamina(cost)) return false;

            isRoll = HasMoveInput;
            _dodgeCooldownTimer = cd;
            return true;
        }

        internal void BeginDodge(bool isRoll)
        {
            _activeDodgeSpeed = _dodgeRoll != null ? _dodgeRoll.dodgeSpeed : dodgeSpeed;
            _dodgeDurationActive = isRoll ? rollDuration : (_dodgeRoll != null ? _dodgeRoll.dodgeDuration : dodgeDuration);
            _dodgeTimer = _dodgeDurationActive;

            if (HasMoveInput)
                _dodgeDir = _wishDir.normalized;
            else
                _dodgeDir = -transform.forward;

            _dodgeDir.y = 0f;
            if (_dodgeDir.sqrMagnitude < 0.01f) _dodgeDir = transform.forward;
            _dodgeDir.Normalize();

            if (_vitals != null) _vitals.Status.SetInvincible(_dodgeDurationActive * 0.75f);
            AudioService.Play("swing", transform.position, 0.35f, isRoll ? 1.3f : 1.6f);
            VfxSystem.Burst(transform.position + Vector3.up * 0.5f, new Color(0.5f, 0.8f, 1f), 6, 2f, 0.08f);
            Dodged?.Invoke(isRoll);
        }

        internal void TickDodge(float dt)
        {
            _dodgeTimer -= dt;
            float t = 1f - Mathf.Clamp01(_dodgeTimer / Mathf.Max(0.01f, _dodgeDurationActive));
            float speed = Mathf.Lerp(_activeDodgeSpeed, walkSpeed * 0.4f, t * t);
            _velocity.x = _dodgeDir.x * speed;
            _velocity.z = _dodgeDir.z * speed;
            if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f;
        }

        internal void EndDodge()
        {
            _dodgeTimer = 0f;
        }

        // ------------------------------------------------------------------ Swimming

        internal bool CanEnterSwim()
        {
            if (World == null) return false;
            Vector3 pos = transform.position;
            float groundY = World.GetHeight(pos.x, pos.z);
            float submersion = WaterLevel - pos.y;
            float depth = WaterLevel - groundY;
            return submersion > 1.15f && depth > 1.5f;
        }

        internal bool ShouldExitSwim()
        {
            if (World == null) return true;
            Vector3 pos = transform.position;
            float groundY = World.GetHeight(pos.x, pos.z);
            float submersion = WaterLevel - pos.y;
            float depth = WaterLevel - groundY;
            return !(submersion > 1.0f && depth > 1.3f);
        }

        internal void SetSwimmingFlag(bool active) => IsSwimming = active;

        internal void ExitSwim()
        {
            IsSwimming = false;
            _velocity.y = 0f;
            _velocity.x *= 0.4f;
            _velocity.z *= 0.4f;
            _highestY = transform.position.y;
        }

        internal void TickSwim(float dt)
        {
            bool alive = _vitals == null || _vitals.IsAlive;
            float speed = swimSpeed * (_vitals != null ? _vitals.Status.SpeedMultiplier : 1f);
            if (_wishDir.sqrMagnitude > 0.01f && _vitals != null && !_vitals.Stats.DrainStamina(swimStaminaPerSecond, dt))
                _vitals.TakeDamage(new DamageInfo(2f * dt, DamageType.Water, transform.position, Vector3.up, Team.Neutral));

            MoveHorizontally(speed, dt, true);

            float targetY = WaterLevel - 1.25f;
            float vertical = (targetY - transform.position.y) * 3f;
            if (alive && InputReader.Held(GameAction.Jump)) vertical = 2.5f;
            if (alive && InputReader.Held(GameAction.Crouch)) vertical = -2.5f;
            if (alive && _wishDir.sqrMagnitude > 0.01f && (_cc.collisionFlags & CollisionFlags.Sides) != 0)
                vertical = Mathf.Max(vertical, 3.5f);

            _velocity.y = Mathf.MoveTowards(_velocity.y, vertical, 12f * dt);
            _highestY = transform.position.y;
        }

        // ------------------------------------------------------------------ Climbing

        internal bool ShouldStartClimb()
        {
            if (_climbAttachGrace > 0f || IsSwimming) return false;
            bool alive = _vitals == null || _vitals.IsAlive;
            if (!alive || MovementLocked) return false;
            if (_climbing == null) return false;
            if (!InputReader.Pressed(GameAction.Jump)) return false;
            return _climbing.TryDetectClimbSurface(out _climbNormal);
        }

        internal void BeginClimb()
        {
            IsClimbing = true;
            _velocity = Vector3.zero;
            _impulse = Vector3.zero;
            _highestY = transform.position.y;
            if (_climbNormal.sqrMagnitude > 0.01f)
            {
                Vector3 faceWall = new Vector3(-_climbNormal.x, 0f, -_climbNormal.z);
                if (faceWall.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(faceWall.normalized, Vector3.up);
            }
            _climbing?.SetClimbingState(true);
        }

        internal void EndClimb()
        {
            IsClimbing = false;
            _highestY = transform.position.y;
            _climbing?.SetClimbingState(false);
        }

        internal bool TickClimb(float dt, out PlayerMoveState next)
        {
            next = PlayerMoveState.Fall;
            bool alive = _vitals == null || _vitals.IsAlive;
            if (!alive || _climbing == null) return false;

            if (InputReader.Pressed(GameAction.Dodge) || InputReader.Pressed(GameAction.Sprint))
            {
                // Wall-jump away from the climbed surface.
                _climbAttachGrace = 0.35f;
                Vector3 push = (_climbNormal.sqrMagnitude > 0.01f ? _climbNormal : -transform.forward);
                push.y = 0f;
                push = (push.normalized * 5.5f) + Vector3.up * 6.5f;
                _velocity = push;
                _highestY = transform.position.y;
                Jumped?.Invoke();
                next = PlayerMoveState.Jump;
                return false;
            }

            if (!_climbing.TryDetectClimbSurface(out var wallNormal))
            {
                // Reached top ledge: step slightly forward if clear above.
                if (_climbing.CanMantleTop(out Vector3 mantleDelta))
                {
                    if (_cc.enabled) _cc.Move(mantleDelta);
                    IsGrounded = _cc.isGrounded;
                    next = IsGrounded ? PlayerMoveState.Idle : PlayerMoveState.Fall;
                    return false;
                }
                _climbAttachGrace = 0.25f;
                next = PlayerMoveState.Fall;
                return false;
            }

            _climbNormal = wallNormal;
            Vector2 move = InputReader.Move;
            float vertical = move.y;
            if (InputReader.Held(GameAction.Jump)) vertical = 1f;
            else if (InputReader.Held(GameAction.Crouch)) vertical = -1f;

            if (Mathf.Abs(vertical) > 0.1f || Mathf.Abs(move.x) > 0.1f)
            {
                if (_vitals != null && !_vitals.Stats.DrainStamina(climbStaminaPerSecond, dt))
                {
                    _climbAttachGrace = 0.5f;
                    next = PlayerMoveState.Fall;
                    return false;
                }
            }

            Vector3 right = Vector3.Cross(Vector3.up, -wallNormal).normalized;
            Vector3 climbMove = (Vector3.up * vertical + right * move.x) * (_climbing.climbSpeed > 0f ? _climbing.climbSpeed : climbSpeed);
            if (_cc.enabled) _cc.Move(climbMove * dt);
            ClampToRegion();
            _highestY = transform.position.y;
            return true;
        }

        // ------------------------------------------------------------------ Footsteps & Safety

        private void HandleFootsteps(float dt)
        {
            if (!IsGrounded || IsSwimming || IsClimbing || IsDodging) return;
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
