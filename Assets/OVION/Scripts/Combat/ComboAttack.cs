using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// 3-hit melee combo with timing windows. Tracks combo state independently of PlayerController.
    /// Requires a PlayerCharacter on the same GameObject.
    /// Hit detection uses a sphere in front of the player each active frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ComboAttack : MonoBehaviour
    {
        [Header("Combo")]
        public int maxCombo = 3;
        public float comboWindowSeconds = 0.65f; // time to press again after a hit
        public float attackDuration = 0.28f;      // hit-active window per swing

        [Header("Hit")]
        public float hitRadius = 1.4f;
        public float hitRange = 2.0f;

        public int ComboCount { get; private set; }
        public bool IsAttacking { get; private set; }
        public event System.Action<int> SwingStarted;  // combo step index (1-based)
        public event System.Action<IDamageable> Hit;

        private PlayerCharacter _player;
        private float _attackTimer;
        private float _windowTimer;
        private bool _hitRegisteredThisSwing;
        private static readonly Collider[] _overlap = new Collider[8];

        private static readonly float[] DamageMultipliers = { 1f, 1.15f, 1.5f }; // per combo step

        private void Awake() => _player = GetComponent<PlayerCharacter>();

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_attackTimer > 0f)
            {
                _attackTimer -= dt;
                if (!_hitRegisteredThisSwing) TryHit();
                if (_attackTimer <= 0f) IsAttacking = false;
            }

            if (_windowTimer > 0f)
            {
                _windowTimer -= dt;
                if (_windowTimer <= 0f && !IsAttacking) ComboCount = 0;
            }

            bool alive = _player == null || _player.Vitals.IsAlive;
            if (!alive) return;
            if (_player != null && _player.Controller.MovementLocked) return;

            if (InputReader.Pressed(GameAction.Attack) && _attackTimer <= 0f)
                StartSwing();
        }

        private void StartSwing()
        {
            if (_player == null) return;
            var item = _player.Inventory?.SelectedItem;
            bool hasSword = item != null && item.toolType == ToolType.Sword;

            ComboCount = IsAttacking ? ComboCount : ((_windowTimer > 0f) ? ComboCount : 0);
            if (ComboCount >= maxCombo) ComboCount = 0;
            ComboCount++;
            _windowTimer = comboWindowSeconds;
            _attackTimer = attackDuration;
            IsAttacking = true;
            _hitRegisteredThisSwing = false;

            SwingStarted?.Invoke(ComboCount);
            AudioService.Play("swing", transform.position, hasSword ? 0.65f : 0.4f,
                ComboCount == maxCombo ? 1.3f : (1f + ComboCount * 0.05f));
        }

        private void TryHit()
        {
            Vector3 origin = transform.position + Vector3.up * 1.1f + transform.forward * hitRange * 0.5f;
            int count = Physics.OverlapSphereNonAlloc(origin, hitRadius, _overlap, Layers.DamageableMask, QueryTriggerInteraction.Ignore);

            var item = _player?.Inventory?.SelectedItem;
            float baseDmg = item != null ? item.weaponDamage : 8f;
            float dmg = baseDmg * DamageMultipliers[Mathf.Clamp(ComboCount - 1, 0, DamageMultipliers.Length - 1)];
            int level = ExperienceSystem.Instance != null ? ExperienceSystem.Instance.Level : 1;
            dmg += (level - 1) * 1.5f;

            bool hitAnything = false;
            for (int i = 0; i < count; i++)
            {
                var target = DamageMath.Find(_overlap[i]);
                if (target == null || !target.IsAlive) continue;
                if (!DamageMath.IsHostileTo(Team.Player, target.Team)) continue;

                Vector3 dir = (target.Root.position - transform.position).normalized;
                float kb = ComboCount == maxCombo ? 7f : 3f;
                float finalDmg = dmg + (GemSocketSystem.Instance != null ? GemSocketSystem.Instance.TotalBonusDamage() : 0f)
                                     + (GemBuff.Instance != null ? GemBuff.Instance.BonusDamage : 0f);
                target.TakeDamage(new DamageInfo(finalDmg, DamageType.Physical, target.Root.position + Vector3.up, dir, Team.Player, gameObject, kb));
                if (GemSocketSystem.Instance != null)
                    foreach (var el in GemSocketSystem.Instance.ElementalBonuses())
                        target.TakeDamage(new DamageInfo(el.amount, el.type, target.Root.position + Vector3.up, dir, Team.Player, gameObject, 0f));
                Hit?.Invoke(target);
                hitAnything = true;
            }

            if (hitAnything)
            {
                _hitRegisteredThisSwing = true;
                VfxSystem.Burst(origin, new Color(1f, 0.85f, 0.4f), 10, 3f, 0.12f);
                AudioService.Play("hit_stone", transform.position, 0.5f, 1.1f);
                if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(5);
            }
        }
    }
}
