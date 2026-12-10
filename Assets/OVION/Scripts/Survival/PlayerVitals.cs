using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>Queries for environmental temperature shared by the player and UI.</summary>
    public static class EnvironmentQuery
    {
        /// <summary>Warmth sources (campfires) registered by building pieces.</summary>
        public static readonly List<Transform> HeatSources = new List<Transform>();
        public const float HeatRadius = 7f;

        public static float HeatAt(Vector3 position)
        {
            float best = 0f;
            for (int i = HeatSources.Count - 1; i >= 0; i--)
            {
                var t = HeatSources[i];
                if (t == null) { HeatSources.RemoveAt(i); continue; }
                float d = Vector3.Distance(t.position, position);
                if (d < HeatRadius) best = Mathf.Max(best, Mathf.Lerp(20f, 4f, d / HeatRadius));
            }
            return best;
        }

        public static bool NearHeatSource(Vector3 position, float radius = 4f)
        {
            for (int i = 0; i < HeatSources.Count; i++)
                if (HeatSources[i] != null && (HeatSources[i].position - position).sqrMagnitude < radius * radius) return true;
            return false;
        }

        /// <summary>Air temperature in °C at a position: biome + altitude + time of day + weather.</summary>
        public static float AirTemperature(Vector3 position)
        {
            float t = 20f;
            if (Services.TryGet<WorldGenerator>(out var gen))
                t = gen.AirTemperatureC(position.x, position.z, Mathf.Max(position.y, gen.GetHeight(position.x, position.z)));
            if (DayNightCycle.Instance != null) t += DayNightCycle.Instance.TemperatureOffset;
            if (WeatherSystem.Instance != null) t += WeatherSystem.Instance.TemperatureOffset;
            t += SeasonSystem.TemperatureOffset;
            return t;
        }
    }

    /// <summary>
    /// The player's survival component: wraps SurvivalStats, applies environment each slow tick and
    /// implements IDamageable so enemies and spells can hurt the player like any other target.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerVitals : MonoBehaviour, IDamageable
    {
        public SurvivalStats Stats { get; private set; }
        public StatusEffects Status { get; } = new StatusEffects();
        public bool IsAlive => Stats != null && !Stats.IsDead;
        public Team Team => Team.Player;
        public Transform Root => transform;
        public float AirTemperature { get; private set; } = 20f;
        public float Warmth { get; private set; }
        public float ActivityLevel { get; set; } = 1f;

        private PlayerController _controller;
        private PlayerInventory _inventory;
        private float _hurtSoundCooldown;
        private readonly System.Collections.Generic.List<IDamageMitigator> _mitigators = new System.Collections.Generic.List<IDamageMitigator>();

        public void RegisterMitigator(IDamageMitigator m) { if (!_mitigators.Contains(m)) _mitigators.Add(m); }
        public void UnregisterMitigator(IDamageMitigator m) => _mitigators.Remove(m);

        private void Awake()
        {
            if (Stats == null) Stats = new SurvivalStats();
            _controller = GetComponent<PlayerController>();
            _inventory = GetComponent<PlayerInventory>();
            Stats.Died += OnDied;
            Stats.Damaged += OnDamaged;
        }

        private void OnEnable() => TickManager.SlowTick += OnSlowTick;
        private void OnDisable() => TickManager.SlowTick -= OnSlowTick;

        private void OnDestroy()
        {
            if (Stats == null) return;
            Stats.Died -= OnDied;
            Stats.Damaged -= OnDamaged;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Stats.TickRegen(dt);
            float burn = Status.Tick(dt);
            if (burn > 0f) TakeDamage(new DamageInfo(burn, DamageType.Fire, transform.position + Vector3.up, Vector3.up, Team.Neutral));
            if (_hurtSoundCooldown > 0f) _hurtSoundCooldown -= dt;
        }

        private void OnSlowTick(float dt)
        {
            if (Stats.IsDead) return;
            if (_controller == null) _controller = GetComponent<PlayerController>();
            if (_inventory == null) _inventory = GetComponent<PlayerInventory>();
            Vector3 p = transform.position;
            AirTemperature = EnvironmentQuery.AirTemperature(p);
            if (_controller != null && _controller.IsSwimming) AirTemperature -= 3f;
            float clothing = 0f;
            if (_inventory != null)
            {
                foreach (var slot in Equipment.AllSlots)
                {
                    var s = _inventory.Equipment.Get(slot);
                    if (s.IsEmpty) continue;
                    var d = ContentDatabase.Active != null ? ContentDatabase.Active.GetItem(s.itemId) : null;
                    if (d != null) clothing += d.warmth;
                }
                Stats.Armor = _inventory.Equipment.TotalArmor;
                float maxMana = Stats.Tuning.baseMaxMana + _inventory.Equipment.BonusMaxMana;
                if (Mathf.Abs(maxMana - Stats.Mana.Max) > 0.01f) Stats.Mana.SetMax(maxMana);
            }
            Warmth = clothing + EnvironmentQuery.HeatAt(p);
            float activity = ActivityLevel;
            if (_controller != null)
            {
                if (_controller.IsSprinting) activity = Stats.Tuning.sprintNeedMultiplier;
                else if (_controller.IsSwimming) activity = 1.5f;
            }
            Stats.TickNeeds(dt, AirTemperature, Warmth, activity);
        }

        public float TakeDamage(in DamageInfo info)
        {
            if (!IsAlive) return 0f;
            if (Status.IsInvincible) return 0f;
            float amount = Status.AbsorbWithShield(info.amount);
            if (amount < info.amount) VfxSystem.Burst(transform.position + Vector3.up * 1.1f, new Color(0.5f, 0.75f, 1f), 10, 3f, 0.15f, 0f);
            foreach (var m in _mitigators) amount = m.Mitigate(in info, amount);
            if (amount <= 0f) return 0f;
            float dealt = Stats.ApplyDamage(amount, info.type);
            if (info.knockback > 0f) ApplyKnockback(info.direction.normalized * info.knockback);
            return dealt;
        }

        public float Heal(float amount) => Stats.Heal(amount);

        public void ApplyKnockback(Vector3 impulse)
        {
            if (_controller != null) _controller.AddImpulse(impulse * 0.6f);
        }

        private void OnDamaged(float amount, DamageType type)
        {
            GameEvents.RaisePlayerDamaged(amount);
            if (_hurtSoundCooldown <= 0f && amount >= 1f)
            {
                AudioService.Play("hurt", transform.position, 0.8f);
                _hurtSoundCooldown = 0.35f;
            }
        }

        private void OnDied()
        {
            Status.Clear();
            AudioService.PlayUI("death", 0.8f);
            GameEvents.RaisePlayerDied();
        }

        /// <summary>Replaces the stats instance (used when loading a save).</summary>
        public void LoadStats(float health, float stamina, float mana, float hunger, float thirst, float bodyTemp)
        {
            Stats.Revive(1f, 0f);
            Stats.Health.Set(Mathf.Max(1f, health));
            Stats.Stamina.Set(stamina);
            Stats.Mana.Set(mana);
            Stats.Hunger.Set(hunger);
            Stats.Thirst.Set(thirst);
            Stats.SetBodyTemperature(bodyTemp <= 0f ? 37f : bodyTemp);
        }
    }
}
