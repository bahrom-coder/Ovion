using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>A bounded stat (health, mana...). Plain C# for testability and network replication.</summary>
    [Serializable]
    public sealed class Vital
    {
        [SerializeField] private float current;
        [SerializeField] private float max;

        public event Action Changed;

        public Vital(float max, float current = -1f)
        {
            this.max = Mathf.Max(1f, max);
            this.current = current < 0f ? this.max : Mathf.Clamp(current, 0f, this.max);
        }

        public float Current => current;
        public float Max => max;
        public float Normalized => max > 0f ? current / max : 0f;
        public bool IsEmpty => current <= 0.0001f;
        public bool IsFull => current >= max - 0.0001f;

        /// <summary>Adds (or subtracts) and returns the amount actually applied.</summary>
        public float Add(float amount)
        {
            float before = current;
            current = Mathf.Clamp(current + amount, 0f, max);
            float applied = current - before;
            if (Mathf.Abs(applied) > 0f) Changed?.Invoke();
            return applied;
        }

        public bool TrySpend(float amount)
        {
            if (amount <= 0f) return true;
            if (current + 0.0001f < amount) return false;
            Add(-amount);
            return true;
        }

        public void Set(float value)
        {
            current = Mathf.Clamp(value, 0f, max);
            Changed?.Invoke();
        }

        public void SetMax(float newMax, bool keepRatio = false)
        {
            newMax = Mathf.Max(1f, newMax);
            float ratio = Normalized;
            max = newMax;
            current = keepRatio ? ratio * max : Mathf.Min(current, max);
            Changed?.Invoke();
        }
    }

    /// <summary>Tunable survival rates. Exposed so designers (or difficulty settings) can change them.</summary>
    [Serializable]
    public sealed class SurvivalTuning
    {
        public float baseMaxHealth = 100f;
        public float baseMaxStamina = 100f;
        public float baseMaxMana = 100f;
        public float hungerPerMinute = 2.2f;
        public float thirstPerMinute = 3.2f;
        public float sprintNeedMultiplier = 1.8f;
        public float starvationDamagePerSecond = 1f;
        public float healthRegenPerSecond = 0.6f;
        public float regenNeedThreshold = 0.5f;
        public float staminaRegenPerSecond = 22f;
        public float staminaRegenDelay = 0.8f;
        public float manaRegenPerSecond = 2.5f;
        public float comfortableMinC = 8f;
        public float comfortableMaxC = 32f;
        public float coldDamagePerSecond = 0.8f;
        public float bodyTempAdaptRate = 0.08f;
    }

    /// <summary>
    /// Core survival model: health, stamina, mana, hunger, thirst and body temperature.
    /// Pure logic – the PlayerVitals component feeds it time and environment data.
    /// </summary>
    public sealed class SurvivalStats
    {
        public readonly Vital Health, Stamina, Mana, Hunger, Thirst;
        public readonly SurvivalTuning Tuning;

        /// <summary>Body temperature in °C (37 = normal). Drifts towards the felt air temperature.</summary>
        public float BodyTemperature { get; private set; } = 37f;
        /// <summary>Last felt air temperature (after clothing/fire modifiers).</summary>
        public float FeltTemperature { get; private set; } = 20f;
        public float Armor { get; set; }
        public bool IsDead { get; private set; }
        public bool GodMode { get; set; }

        private float _staminaDelay;

        public event Action Died;
        public event Action<float, DamageType> Damaged;
        public event Action Revived;

        public SurvivalStats(SurvivalTuning tuning = null)
        {
            Tuning = tuning ?? new SurvivalTuning();
            Health = new Vital(Tuning.baseMaxHealth);
            Stamina = new Vital(Tuning.baseMaxStamina);
            Mana = new Vital(Tuning.baseMaxMana);
            Hunger = new Vital(100f);
            Thirst = new Vital(100f);
        }

        public bool IsCold => BodyTemperature < 35.5f;
        public bool IsHot => BodyTemperature > 38.5f;

        /// <summary>Applies damage after armour. Returns the damage dealt.</summary>
        public float ApplyDamage(float amount, DamageType type)
        {
            if (IsDead || amount <= 0f || GodMode) return 0f;
            float dealt = DamageMath.Mitigate(amount, type, Armor);
            Health.Add(-dealt);
            Damaged?.Invoke(dealt, type);
            if (Health.IsEmpty) Kill();
            return dealt;
        }

        public float Heal(float amount)
        {
            if (IsDead || amount <= 0f) return 0f;
            return Health.Add(amount);
        }

        public void Kill()
        {
            if (IsDead) return;
            IsDead = true;
            Health.Set(0f);
            Died?.Invoke();
        }

        public void Revive(float healthFraction = 0.6f, float needsFloor = 40f)
        {
            IsDead = false;
            Health.Set(Health.Max * Mathf.Clamp01(healthFraction));
            Stamina.Set(Stamina.Max);
            Mana.Set(Mathf.Max(Mana.Current, Mana.Max * 0.5f));
            if (Hunger.Current < needsFloor) Hunger.Set(needsFloor);
            if (Thirst.Current < needsFloor) Thirst.Set(needsFloor);
            BodyTemperature = 37f;
            _staminaDelay = 0f;
            Revived?.Invoke();
        }

        /// <summary>Spends stamina for an action (sprint, jump, attack). Delays regeneration.</summary>
        public bool TrySpendStamina(float amount)
        {
            if (IsDead) return false;
            if (!Stamina.TrySpend(amount)) return false;
            _staminaDelay = Tuning.staminaRegenDelay;
            return true;
        }

        /// <summary>Continuous drain (sprinting/swimming). Returns false when stamina ran out.</summary>
        public bool DrainStamina(float perSecond, float dt)
        {
            if (IsDead) return false;
            _staminaDelay = Tuning.staminaRegenDelay;
            Stamina.Add(-perSecond * dt);
            return !Stamina.IsEmpty;
        }

        public bool TrySpendMana(float amount) => !IsDead && Mana.TrySpend(amount);

        /// <summary>Per-frame regeneration of stamina and mana (cheap; smooth bars need per-frame updates).</summary>
        public void TickRegen(float dt)
        {
            if (IsDead || dt <= 0f) return;
            // Only the part of dt that remains after the regen delay expires regenerates stamina,
            // so a long frame (or a coarse tick) that crosses the delay boundary is not lost.
            float regenTime = dt;
            if (_staminaDelay > 0f)
            {
                regenTime = dt - _staminaDelay;
                _staminaDelay = Mathf.Max(0f, _staminaDelay - dt);
            }
            if (regenTime > 0f)
            {
                float coldPenalty = IsCold ? 0.5f : 1f;
                float needPenalty = (Hunger.IsEmpty || Thirst.IsEmpty) ? 0.4f : 1f;
                Stamina.Add(Tuning.staminaRegenPerSecond * coldPenalty * needPenalty * regenTime);
            }
            Mana.Add(Tuning.manaRegenPerSecond * dt);
        }

        /// <summary>
        /// Slow tick for needs and temperature.
        /// airTempC: environment temperature already including biome, time of day and weather.
        /// warmth: clothing + campfire bonus in °C. activity: 1 = normal, &gt;1 when sprinting/swimming.
        /// </summary>
        public void TickNeeds(float dt, float airTempC, float warmth, float activity = 1f)
        {
            if (IsDead || dt <= 0f) return;
            float minutes = dt / 60f;
            FeltTemperature = airTempC + warmth;
            float heat = Mathf.Max(0f, FeltTemperature - Tuning.comfortableMaxC) * 0.06f;
            Hunger.Add(-Tuning.hungerPerMinute * activity * minutes * (IsCold ? 1.4f : 1f));
            Thirst.Add(-Tuning.thirstPerMinute * activity * minutes * (1f + heat));

            // Body temperature drifts toward a target derived from the felt temperature.
            float target = 37f;
            if (FeltTemperature < Tuning.comfortableMinC) target = 37f - (Tuning.comfortableMinC - FeltTemperature) * 0.25f;
            else if (FeltTemperature > Tuning.comfortableMaxC) target = 37f + (FeltTemperature - Tuning.comfortableMaxC) * 0.12f;
            BodyTemperature = Mathf.MoveTowards(BodyTemperature, target, Tuning.bodyTempAdaptRate * dt);

            float damage = 0f;
            if (Hunger.IsEmpty) damage += Tuning.starvationDamagePerSecond * dt;
            if (Thirst.IsEmpty) damage += Tuning.starvationDamagePerSecond * 1.3f * dt;
            if (damage > 0f) ApplyDamage(damage, DamageType.Starvation);
            if (BodyTemperature < 34f) ApplyDamage(Tuning.coldDamagePerSecond * dt, DamageType.Cold);

            // Natural healing only while well fed, hydrated and not freezing.
            if (!IsDead && Hunger.Normalized > Tuning.regenNeedThreshold && Thirst.Normalized > Tuning.regenNeedThreshold && !IsCold)
                Health.Add(Tuning.healthRegenPerSecond * dt);
        }

        public void SetBodyTemperature(float t) => BodyTemperature = Mathf.Clamp(t, 25f, 45f);

        /// <summary>Applies a consumable item. Returns false if the item had no effect.</summary>
        public bool Consume(ItemDefinition item)
        {
            if (item == null || IsDead) return false;
            bool any = false;
            if (Mathf.Abs(item.restoreHealth) > 0f)
            {
                if (item.restoreHealth > 0f) Health.Add(item.restoreHealth);
                else ApplyDamage(-item.restoreHealth, DamageType.Starvation);
                any = true;
            }
            if (item.restoreHunger != 0f) { Hunger.Add(item.restoreHunger); any = true; }
            if (item.restoreThirst != 0f) { Thirst.Add(item.restoreThirst); any = true; }
            if (item.restoreStamina != 0f) { Stamina.Add(item.restoreStamina); any = true; }
            if (item.restoreMana != 0f) { Mana.Add(item.restoreMana); any = true; }
            if (item.warmth > 0f) { BodyTemperature = Mathf.Min(37f, BodyTemperature + item.warmth * 0.3f); any = true; }
            return any;
        }
    }
}
