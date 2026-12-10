using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum StatusType { Burn, Slow, Shield }

    /// <summary>
    /// Timed status effects (burn, slow, shield) for the player and creatures. Ticked by the owner
    /// rather than its own Update so creature managers can batch it.
    /// </summary>
    public sealed class StatusEffects
    {
        private struct Effect
        {
            public StatusType type;
            public float magnitude;
            public float remaining;
            public Team sourceTeam;
        }

        private readonly List<Effect> _effects = new List<Effect>(4);
        private float _burnAccum;
        private float _invincibleTimer;

        public bool IsInvincible => _invincibleTimer > 0f;

        public void SetInvincible(float duration)
        {
            _invincibleTimer = Mathf.Max(_invincibleTimer, duration);
        }

        /// <summary>Remaining shield hit points.</summary>
        public float ShieldAmount { get; private set; }
        public bool HasShield => ShieldAmount > 0.01f;
        public bool IsBurning { get; private set; }
        /// <summary>Movement speed multiplier (1 = normal).</summary>
        public float SpeedMultiplier { get; private set; } = 1f;

        public void Apply(StatusType type, float magnitude, float duration, Team sourceTeam)
        {
            if (duration <= 0f || magnitude <= 0f) return;
            if (type == StatusType.Shield)
            {
                // Shields don't stack: the stronger one wins and the timer refreshes.
                ShieldAmount = Mathf.Max(ShieldAmount, magnitude);
            }
            for (int i = 0; i < _effects.Count; i++)
            {
                if (_effects[i].type != type) continue;
                var e = _effects[i];
                e.magnitude = Mathf.Max(e.magnitude, magnitude);
                e.remaining = Mathf.Max(e.remaining, duration);
                _effects[i] = e;
                Recalculate();
                return;
            }
            _effects.Add(new Effect { type = type, magnitude = magnitude, remaining = duration, sourceTeam = sourceTeam });
            Recalculate();
        }

        /// <summary>Absorbs damage with the shield; returns the damage that passes through.</summary>
        public float AbsorbWithShield(float damage)
        {
            if (ShieldAmount <= 0f || damage <= 0f) return damage;
            float absorbed = Mathf.Min(ShieldAmount, damage);
            ShieldAmount -= absorbed;
            if (ShieldAmount <= 0.01f)
            {
                ShieldAmount = 0f;
                Remove(StatusType.Shield);
            }
            return damage - absorbed;
        }

        public void Remove(StatusType type)
        {
            for (int i = _effects.Count - 1; i >= 0; i--)
                if (_effects[i].type == type) _effects.RemoveAt(i);
            if (type == StatusType.Shield) ShieldAmount = 0f;
            Recalculate();
        }

        /// <summary>Removes harmful effects (used by Healing Light's cleanse).</summary>
        public void Cleanse()
        {
            for (int i = _effects.Count - 1; i >= 0; i--)
                if (_effects[i].type != StatusType.Shield) _effects.RemoveAt(i);
            Recalculate();
        }

        public void Clear()
        {
            _effects.Clear();
            ShieldAmount = 0f;
            Recalculate();
        }

        /// <summary>Advances timers; returns burn damage to apply this tick.</summary>
        public float Tick(float dt)
        {
            if (_invincibleTimer > 0f) _invincibleTimer -= dt;
            if (_effects.Count == 0) return 0f;
            float burnDamage = 0f;
            bool changed = false;
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                var e = _effects[i];
                if (e.type == StatusType.Burn) burnDamage += e.magnitude * dt;
                e.remaining -= dt;
                if (e.remaining <= 0f)
                {
                    if (e.type == StatusType.Shield) ShieldAmount = 0f;
                    _effects.RemoveAt(i);
                    changed = true;
                }
                else _effects[i] = e;
            }
            if (changed) Recalculate();
            // Burn damage is applied in whole-ish chunks to avoid spamming hit effects every frame.
            _burnAccum += burnDamage;
            if (_burnAccum >= 1f || (!IsBurning && _burnAccum > 0f))
            {
                float d = _burnAccum;
                _burnAccum = 0f;
                return d;
            }
            return 0f;
        }

        private void Recalculate()
        {
            SpeedMultiplier = 1f;
            IsBurning = false;
            for (int i = 0; i < _effects.Count; i++)
            {
                if (_effects[i].type == StatusType.Slow) SpeedMultiplier = Mathf.Min(SpeedMultiplier, 1f - Mathf.Clamp(_effects[i].magnitude, 0f, 0.9f));
                if (_effects[i].type == StatusType.Burn) IsBurning = true;
            }
        }
    }
}
