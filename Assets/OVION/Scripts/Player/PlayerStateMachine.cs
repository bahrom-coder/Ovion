using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// All locomotion states for the modular third-person character controller.
    /// </summary>
    public enum PlayerMoveState
    {
        Idle,
        Walk,
        Run,
        Sprint,
        Jump,
        Fall,
        Land,
        Crouch,
        Dodge,
        Roll,
        Swim,
        Climb,
        CombatMove
    }

    /// <summary>
    /// Single modular movement state executed by <see cref="PlayerStateMachine"/>.
    /// </summary>
    public interface IPlayerMoveState
    {
        PlayerMoveState Id { get; }
        void Enter(PlayerController ctx);
        void Exit(PlayerController ctx);
        PlayerMoveState? Tick(PlayerController ctx, float dt);
    }

    /// <summary>
    /// Modular finite state machine for <see cref="PlayerController"/>.
    /// Keeps each locomotion mode isolated and notifies animation/gameplay listeners on transitions.
    /// </summary>
    public sealed class PlayerStateMachine
    {
        private readonly Dictionary<PlayerMoveState, IPlayerMoveState> _states = new Dictionary<PlayerMoveState, IPlayerMoveState>();
        private IPlayerMoveState _active;

        public PlayerMoveState CurrentState { get; private set; } = PlayerMoveState.Idle;
        public PlayerMoveState PreviousState { get; private set; } = PlayerMoveState.Idle;
        public float StateTime { get; private set; }

        public event Action<PlayerMoveState, PlayerMoveState> StateChanged;

        public void Register(IPlayerMoveState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            _states[state.Id] = state;
        }

        public void Initialize(PlayerController ctx, PlayerMoveState initial = PlayerMoveState.Idle)
        {
            CurrentState = initial;
            PreviousState = initial;
            StateTime = 0f;
            if (_states.TryGetValue(initial, out _active)) _active.Enter(ctx);
        }

        public void TransitionTo(PlayerController ctx, PlayerMoveState next)
        {
            if (_active != null && next == CurrentState) return;
            if (!_states.TryGetValue(next, out var target)) return;

            var prev = CurrentState;
            _active?.Exit(ctx);
            PreviousState = prev;
            CurrentState = next;
            StateTime = 0f;
            _active = target;
            _active.Enter(ctx);
            StateChanged?.Invoke(prev, next);
        }

        public void Tick(PlayerController ctx, float dt)
        {
            if (_active == null) return;
            StateTime += dt;
            var next = _active.Tick(ctx, dt);
            if (next.HasValue && next.Value != CurrentState)
            {
                TransitionTo(ctx, next.Value);
                // Allow instant follow-up transition (e.g. Land -> Idle/Run) without losing a frame.
                var follow = _active.Tick(ctx, 0f);
                if (follow.HasValue && follow.Value != CurrentState) TransitionTo(ctx, follow.Value);
            }
        }
    }

    internal static class PlayerStateHelpers
    {
        public static PlayerMoveState? PickGroundedState(PlayerController ctx)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (ctx.ShouldStartClimb()) return PlayerMoveState.Climb;
            if (!ctx.IsGrounded && ctx.AirborneTime > 0.08f) return PlayerMoveState.Fall;
            if (ctx.TryConsumeDodge(out bool isRoll)) return isRoll ? PlayerMoveState.Roll : PlayerMoveState.Dodge;
            if (ctx.TryConsumeJump()) return PlayerMoveState.Jump;
            if (ctx.WantsCrouch()) return PlayerMoveState.Crouch;
            if (ctx.IsCombatActive && ctx.HasMoveInput) return PlayerMoveState.CombatMove;
            if (ctx.WantsSprint()) return PlayerMoveState.Sprint;
            if (ctx.HasMoveInput) return ctx.IsSlowWalkInput ? PlayerMoveState.Walk : PlayerMoveState.Run;
            return PlayerMoveState.Idle;
        }
    }

    internal sealed class IdleMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Idle;
        public void Enter(PlayerController ctx) => ctx.SetCrouchCollider(false);
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(0f, dt, true);
            var next = PlayerStateHelpers.PickGroundedState(ctx);
            return next == Id ? null : next;
        }
    }

    internal sealed class WalkMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Walk;
        public void Enter(PlayerController ctx) => ctx.SetCrouchCollider(false);
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(ctx.slowWalkSpeed, dt, true);
            var next = PlayerStateHelpers.PickGroundedState(ctx);
            return next == Id ? null : next;
        }
    }

    internal sealed class RunMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Run;
        public void Enter(PlayerController ctx) => ctx.SetCrouchCollider(false);
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(ctx.walkSpeed, dt, true);
            var next = PlayerStateHelpers.PickGroundedState(ctx);
            return next == Id ? null : next;
        }
    }

    internal sealed class SprintMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Sprint;
        public void Enter(PlayerController ctx) { ctx.SetCrouchCollider(false); ctx.SetSprintingFlag(true); }
        public void Exit(PlayerController ctx) => ctx.SetSprintingFlag(false);
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (ctx.ShouldStartClimb()) return PlayerMoveState.Climb;
            if (!ctx.IsGrounded && ctx.AirborneTime > 0.08f) return PlayerMoveState.Fall;
            if (ctx.TryConsumeDodge(out bool isRoll)) return isRoll ? PlayerMoveState.Roll : PlayerMoveState.Dodge;
            if (ctx.TryConsumeJump()) return PlayerMoveState.Jump;
            if (ctx.WantsCrouch()) return PlayerMoveState.Crouch;
            if (ctx.IsCombatActive) return PlayerMoveState.CombatMove;
            if (!ctx.WantsSprint() || !ctx.ConsumeSprintStamina(dt))
                return ctx.HasMoveInput ? PlayerMoveState.Run : PlayerMoveState.Idle;

            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(ctx.sprintSpeed, dt, true);
            return null;
        }
    }

    internal sealed class CrouchMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Crouch;
        public void Enter(PlayerController ctx) => ctx.SetCrouchCollider(true);
        public void Exit(PlayerController ctx) => ctx.SetCrouchCollider(false);
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (!ctx.IsGrounded && ctx.AirborneTime > 0.08f) return PlayerMoveState.Fall;
            if (ctx.TryConsumeDodge(out bool isRoll)) return isRoll ? PlayerMoveState.Roll : PlayerMoveState.Dodge;
            if (!ctx.WantsCrouch() && ctx.CanStandUp())
                return ctx.HasMoveInput ? (ctx.IsSlowWalkInput ? PlayerMoveState.Walk : PlayerMoveState.Run) : PlayerMoveState.Idle;

            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(ctx.crouchSpeed, dt, true);
            return null;
        }
    }

    internal sealed class CombatMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.CombatMove;
        public void Enter(PlayerController ctx) => ctx.SetCrouchCollider(false);
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (!ctx.IsGrounded && ctx.AirborneTime > 0.08f) return PlayerMoveState.Fall;
            if (ctx.TryConsumeDodge(out bool isRoll)) return isRoll ? PlayerMoveState.Roll : PlayerMoveState.Dodge;
            if (ctx.TryConsumeJump()) return PlayerMoveState.Jump;
            if (ctx.WantsCrouch()) return PlayerMoveState.Crouch;
            if (!ctx.IsCombatActive || !ctx.HasMoveInput)
                return ctx.WantsSprint() ? PlayerMoveState.Sprint : (ctx.HasMoveInput ? PlayerMoveState.Run : PlayerMoveState.Idle);

            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(ctx.combatMoveSpeed, dt, true);
            return null;
        }
    }

    internal sealed class JumpMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Jump;
        public void Enter(PlayerController ctx) => ctx.BeginJump();
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (ctx.ShouldStartClimb()) return PlayerMoveState.Climb;
            ctx.MoveHorizontally(ctx.AirControlSpeed, dt, false);
            ctx.ApplyAirGravity(dt);
            if (ctx.IsGrounded && ctx.StateMachine.StateTime > 0.08f && ctx.Velocity.y <= 0f) return PlayerMoveState.Land;
            if (ctx.Velocity.y <= 0f) return PlayerMoveState.Fall;
            return null;
        }
    }

    internal sealed class FallMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Fall;
        public void Enter(PlayerController ctx) => ctx.BeginFall();
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (ctx.ShouldStartClimb()) return PlayerMoveState.Climb;
            ctx.MoveHorizontally(ctx.AirControlSpeed, dt, false);
            ctx.ApplyAirGravity(dt);
            ctx.UpdateHighestFallY();
            if (ctx.IsGrounded) return PlayerMoveState.Land;
            return null;
        }
    }

    internal sealed class LandMoveState : IPlayerMoveState
    {
        private const float LandRecovery = 0.10f;
        public PlayerMoveState Id => PlayerMoveState.Land;
        public void Enter(PlayerController ctx) => ctx.CompleteLanding();
        public void Exit(PlayerController ctx) { }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            ctx.ApplyGroundGravity();
            ctx.MoveHorizontally(ctx.HasMoveInput ? ctx.walkSpeed : 0f, dt, true);
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (ctx.TryConsumeDodge(out bool isRoll)) return isRoll ? PlayerMoveState.Roll : PlayerMoveState.Dodge;
            if (ctx.TryConsumeJump()) return PlayerMoveState.Jump;
            if (ctx.HasMoveInput || ctx.WantsCrouch() || ctx.StateMachine.StateTime >= LandRecovery)
                return ctx.WantsCrouch() ? PlayerMoveState.Crouch : (ctx.HasMoveInput ? (ctx.WantsSprint() ? PlayerMoveState.Sprint : PlayerMoveState.Run) : PlayerMoveState.Idle);
            return null;
        }
    }

    internal sealed class DodgeMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Dodge;
        public void Enter(PlayerController ctx) => ctx.BeginDodge(false);
        public void Exit(PlayerController ctx) => ctx.EndDodge();
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            ctx.TickDodge(dt);
            ctx.ApplyAirGravity(dt);
            if (ctx.DodgeRemaining <= 0f)
                return ctx.IsGrounded ? (ctx.HasMoveInput ? PlayerMoveState.Run : PlayerMoveState.Idle) : PlayerMoveState.Fall;
            return null;
        }
    }

    internal sealed class RollMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Roll;
        public void Enter(PlayerController ctx)
        {
            ctx.SetCrouchCollider(true);
            ctx.BeginDodge(true);
        }
        public void Exit(PlayerController ctx)
        {
            ctx.EndDodge();
            if (ctx.CanStandUp() && !ctx.WantsCrouch()) ctx.SetCrouchCollider(false);
        }
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            ctx.TickDodge(dt);
            ctx.ApplyAirGravity(dt);
            if (ctx.DodgeRemaining <= 0f)
            {
                if (!ctx.IsGrounded) return PlayerMoveState.Fall;
                if (!ctx.CanStandUp() || ctx.WantsCrouch()) return PlayerMoveState.Crouch;
                return ctx.HasMoveInput ? PlayerMoveState.Run : PlayerMoveState.Idle;
            }
            return null;
        }
    }

    internal sealed class SwimMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Swim;
        public void Enter(PlayerController ctx)
        {
            ctx.SetCrouchCollider(false);
            ctx.SetSwimmingFlag(true);
        }
        public void Exit(PlayerController ctx) => ctx.ExitSwim();
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.ShouldExitSwim())
                return ctx.IsGrounded ? (ctx.HasMoveInput ? PlayerMoveState.Run : PlayerMoveState.Idle) : PlayerMoveState.Fall;
            ctx.TickSwim(dt);
            return null;
        }
    }

    internal sealed class ClimbMoveState : IPlayerMoveState
    {
        public PlayerMoveState Id => PlayerMoveState.Climb;
        public void Enter(PlayerController ctx)
        {
            ctx.SetCrouchCollider(false);
            ctx.BeginClimb();
        }
        public void Exit(PlayerController ctx) => ctx.EndClimb();
        public PlayerMoveState? Tick(PlayerController ctx, float dt)
        {
            if (ctx.CanEnterSwim()) return PlayerMoveState.Swim;
            if (!ctx.TickClimb(dt, out var overrideNext))
                return overrideNext;
            return null;
        }
    }
}
