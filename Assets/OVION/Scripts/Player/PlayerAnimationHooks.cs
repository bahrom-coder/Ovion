using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Animation integration point. Drives the procedural CharacterRig today and, if an Animator is
    /// added (e.g. a rigged anime model), sets standard parameters on it: Speed, Grounded, Swimming,
    /// Crouching (floats/bools) and Attack, Cast, Gather, Jump, Hurt, Die (triggers). Parameters are
    /// only set if they exist, so any controller works.
    /// </summary>
    public sealed class PlayerAnimationHooks : MonoBehaviour
    {
        public Animator Animator { get; set; }

        public event Action AttackStarted;
        public event Action CastStarted;
        public event Action GatherStarted;

        private PlayerCharacter _player;
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int SwimmingId = Animator.StringToHash("Swimming");
        private static readonly int CrouchId = Animator.StringToHash("Crouching");
        private static readonly int AttackId = Animator.StringToHash("Attack");
        private static readonly int CastId = Animator.StringToHash("Cast");
        private static readonly int GatherId = Animator.StringToHash("Gather");
        private static readonly int JumpId = Animator.StringToHash("Jump");
        private static readonly int HurtId = Animator.StringToHash("Hurt");
        private static readonly int DieId = Animator.StringToHash("Die");

        public void Initialize(PlayerCharacter player)
        {
            _player = player;
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (_player.Controller != null) _player.Controller.Jumped += () => Trigger(JumpId);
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
                _player.Rig.Animate(dead ? 0f : c.HorizontalSpeed, c.IsGrounded, c.IsSwimming, c.IsCrouching || dead, dt);
            }
            if (Animator != null && Animator.runtimeAnimatorController != null)
            {
                if (HasParam(SpeedId)) Animator.SetFloat(SpeedId, c.HorizontalSpeed);
                if (HasParam(GroundedId)) Animator.SetBool(GroundedId, c.IsGrounded);
                if (HasParam(SwimmingId)) Animator.SetBool(SwimmingId, c.IsSwimming);
                if (HasParam(CrouchId)) Animator.SetBool(CrouchId, c.IsCrouching);
            }
        }
    }
}
