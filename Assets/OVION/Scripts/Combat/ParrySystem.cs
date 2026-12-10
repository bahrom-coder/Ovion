using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Parry + block. Hold Parry to block (reduces damage by blockReduction).
    /// Tap Parry just before an incoming hit triggers a Perfect Parry: full absorb + counter stagger.
    /// Works by hooking into PlayerVitals.TakeDamage via the DamageMitigator interface.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParrySystem : MonoBehaviour, IDamageMitigator
    {
        [Header("Block")]
        public float blockReduction = 0.55f;    // 55% damage reduction while blocking
        public float blockStaminaPerHit = 10f;

        [Header("Perfect Parry")]
        public float parryWindow = 0.28f;        // seconds after tapping Parry
        public float parryCooldown = 1.2f;
        public float parryStaminaCost = 8f;
        public float parryStaggerRadius = 2.2f;

        public bool IsBlocking { get; private set; }
        public bool IsParrying { get; private set; }

        private PlayerVitals _vitals;
        private float _parryTimer;
        private float _parryCooldown;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            if (_vitals != null) _vitals.RegisterMitigator(this);
        }

        private void OnDestroy()
        {
            if (_vitals != null) _vitals.UnregisterMitigator(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_parryCooldown > 0f) _parryCooldown -= dt;
            if (_parryTimer > 0f)
            {
                _parryTimer -= dt;
                if (_parryTimer <= 0f) IsParrying = false;
            }

            bool alive = _vitals == null || _vitals.IsAlive;
            if (!alive) { IsBlocking = false; IsParrying = false; return; }

            if (InputReader.Pressed(GameAction.Parry) && _parryCooldown <= 0f)
            {
                bool hasStamina = _vitals == null || _vitals.Stats.TrySpendStamina(parryStaminaCost);
                if (hasStamina)
                {
                    IsParrying = true;
                    _parryTimer = parryWindow;
                    _parryCooldown = parryCooldown;
                    AudioService.Play("heal", transform.position, 0.4f, 1.5f);
                    VfxSystem.Burst(transform.position + Vector3.up * 1.1f, new Color(0.6f, 0.9f, 1f), 8, 2.5f, 0.1f);
                }
            }

            IsBlocking = InputReader.Held(GameAction.Parry) && !IsParrying;
        }

        public float Mitigate(in DamageInfo info, float amount)
        {
            if (info.sourceTeam == Team.Player || info.sourceTeam == Team.Neutral) return amount;

            if (IsParrying)
            {
                OnPerfectParry(info);
                return 0f;
            }

            if (IsBlocking)
            {
                float reduced = amount * (1f - blockReduction);
                if (_vitals != null) _vitals.Stats.DrainStamina(blockStaminaPerHit, 0f);
                AudioService.Play("hit_stone", transform.position, 0.7f, 0.9f);
                VfxSystem.Burst(transform.position + Vector3.up * 1f, new Color(0.9f, 0.9f, 0.5f), 6, 2f, 0.08f);
                return reduced;
            }

            return amount;
        }

        private void OnPerfectParry(in DamageInfo info)
        {
            GameEvents.Notify("Perfect Parry!", GameEvents.MagicColor);
            AudioService.Play("levelup", transform.position, 0.6f, 1.3f);
            VfxSystem.Burst(transform.position + Vector3.up * 1f, new Color(1f, 1f, 0.5f), 20, 4f, 0.18f);

            // Stagger all nearby enemies.
            var cols = Physics.OverlapSphere(transform.position, parryStaggerRadius, Layers.DamageableMask, QueryTriggerInteraction.Ignore);
            foreach (var c in cols)
            {
                var target = DamageMath.Find(c);
                if (target == null || target.Team != Team.Hostile) continue;
                Vector3 dir = (target.Root.position - transform.position).normalized + Vector3.up * 0.5f;
                target.ApplyKnockback(dir.normalized * 8f);
            }

            if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(15);
        }
    }

    /// <summary>Pluggable damage modifier for the vitals pipeline.</summary>
    public interface IDamageMitigator
    {
        float Mitigate(in DamageInfo info, float amount);
    }
}
