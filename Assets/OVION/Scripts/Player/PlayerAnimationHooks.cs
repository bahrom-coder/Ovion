using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Animation integration point. Drives the procedural/rigged CharacterRig and sets standard
    /// Animator parameters (Speed, Grounded, Swimming, Crouching, Falling, Climbing, Dodging, Combat,
    /// State, plus Attack, Cast, Gather, Jump, Land, Dodge, Hurt, Die triggers).
    /// </summary>
    public sealed class PlayerAnimationHooks : MonoBehaviour
    {
        public Animator Animator { get; set; }

        public event Action AttackStarted;
        public event Action CastStarted;
        public event Action GatherStarted;

        private PlayerCharacter _player;
        private ComboAttack _combo;
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int SwimmingId = Animator.StringToHash("Swimming");
        private static readonly int CrouchId = Animator.StringToHash("Crouching");
        private static readonly int FallingId = Animator.StringToHash("Falling");
        private static readonly int ClimbingId = Animator.StringToHash("Climbing");
        private static readonly int DodgingId = Animator.StringToHash("Dodging");
        private static readonly int CombatId = Animator.StringToHash("Combat");
        private static readonly int BlockingId = Animator.StringToHash("Blocking");
        private static readonly int DeadId = Animator.StringToHash("Dead");
        private static readonly int StateId = Animator.StringToHash("State");
        private static readonly int AttackId = Animator.StringToHash("Attack");
        private static readonly int AttackStepId = Animator.StringToHash("AttackStep");
        private static readonly int CastId = Animator.StringToHash("Cast");
        private static readonly int GatherId = Animator.StringToHash("Gather");
        private static readonly int JumpId = Animator.StringToHash("Jump");
        private static readonly int LandId = Animator.StringToHash("Land");
        private static readonly int DodgeTrigId = Animator.StringToHash("Dodge");
        private static readonly int HurtId = Animator.StringToHash("Hurt");
        private static readonly int DieId = Animator.StringToHash("Die");

        public void Initialize(PlayerCharacter player)
        {
            _player = player;
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (_player.Controller != null)
            {
                _player.Controller.Jumped += () => Trigger(JumpId);
                _player.Controller.Landed += fall =>
                {
                    if (fall > 1.5f) _player?.Rig?.TriggerLand();
                    Trigger(LandId);
                };
                _player.Controller.Dodged += isRoll =>
                {
                    if (isRoll) _player?.Rig?.TriggerRoll();
                    else _player?.Rig?.TriggerDodge();
                    Trigger(DodgeTrigId);
                };
            }
            if (_player.Vitals != null && _player.Vitals.Stats != null)
            {
                _player.Vitals.Stats.Damaged += (a, t) => Trigger(HurtId);
                _player.Vitals.Stats.Died += () => Trigger(DieId);
            }
            if (_player.Inventory != null) _player.Inventory.SelectionChanged += RefreshHeld;
            RefreshHeld();
        }

        private void RefreshHeld()
        {
            if (_player != null && _player.Rig != null) _player.Rig.SetHeldItem(_player.Inventory.SelectedItem);
        }

        public void PlayAttack()
        {
            _player?.Rig?.TriggerSwing();
            if (Animator != null && HasParam(AttackStepId))
            {
                if (_combo == null) _combo = GetComponent<ComboAttack>();
                int step = _combo != null && _combo.ComboCount > 0 ? Mathf.Clamp(_combo.ComboCount, 1, 3) : 1;
                Animator.SetInteger(AttackStepId, step);
            }
            Trigger(AttackId);
            AttackStarted?.Invoke();
        }

        public void PlayGather()
        {
            _player?.Rig?.TriggerSwing();
            Trigger(GatherId);
            GatherStarted?.Invoke();
        }

        public void PlayCast()
        {
            _player?.Rig?.TriggerCast();
            Trigger(CastId);
            CastStarted?.Invoke();
        }

        private void Trigger(int id)
        {
            if (Animator != null && HasParam(id)) Animator.SetTrigger(id);
        }

        private bool HasParam(int id)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return false;
            foreach (var p in Animator.parameters) if (p.nameHash == id) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (_player == null || _player.Controller == null) return;
            var c = _player.Controller;
            float dt = Time.deltaTime;
            if (_player.Rig != null)
            {
                bool dead = _player.Vitals != null && !_player.Vitals.IsAlive;
                _player.Rig.Animate(dead ? 0f : c.HorizontalSpeed, c.IsGrounded, c.IsSwimming, c.IsCrouching || dead, dt, c.CurrentState);
            }
            if (Animator != null && Animator.runtimeAnimatorController != null)
            {
                bool dead = _player.Vitals != null && !_player.Vitals.IsAlive;
                if (HasParam(SpeedId)) Animator.SetFloat(SpeedId, c.HorizontalSpeed);
                if (HasParam(GroundedId)) Animator.SetBool(GroundedId, c.IsGrounded);
                if (HasParam(SwimmingId)) Animator.SetBool(SwimmingId, c.IsSwimming);
                if (HasParam(CrouchId)) Animator.SetBool(CrouchId, c.IsCrouching);
                if (HasParam(FallingId)) Animator.SetBool(FallingId, c.IsFalling);
                if (HasParam(ClimbingId)) Animator.SetBool(ClimbingId, c.IsClimbing);
                if (HasParam(DodgingId)) Animator.SetBool(DodgingId, c.IsDodging);
                if (HasParam(CombatId)) Animator.SetBool(CombatId, c.IsInCombatMove);
                if (HasParam(BlockingId)) Animator.SetBool(BlockingId, c.IsBlocking);
                if (HasParam(DeadId)) Animator.SetBool(DeadId, dead);
                if (HasParam(StateId)) Animator.SetInteger(StateId, (int)c.CurrentState);
            }
        }
    }
}
