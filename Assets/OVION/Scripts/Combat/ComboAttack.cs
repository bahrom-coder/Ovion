using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// 3-hit melee combo with timing windows. Coordinates with PlayerInteraction so gathering/building
    /// never double-fires on the same Attack press.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ComboAttack : MonoBehaviour
    {
        [Header("Combo")]
        public int maxCombo = 3;
        public float comboWindowSeconds = 0.65f;
        public float attackDuration = 0.28f;

        [Header("Hit")]
        public float hitRadius = 1.4f;
        public float hitRange = 2.0f;

        public int ComboCount { get; private set; }
        public bool IsAttacking { get; private set; }
        public event System.Action<int> SwingStarted;
        public event System.Action<IDamageable> Hit;

        private PlayerCharacter _player;
        private StealthSystem _stealth;
        private float _attackTimer;
        private float _windowTimer;
        private float _faceTimer;
        private bool _hitRegisteredThisSwing;
        private static readonly Collider[] _overlap = new Collider[12];

        private static readonly float[] DamageMultipliers = { 1f, 1.15f, 1.5f };

        private void Awake()
        {
            _player = GetComponent<PlayerCharacter>();
            _stealth = GetComponent<StealthSystem>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_stealth == null) _stealth = GetComponent<StealthSystem>();

            if (_faceTimer > 0f)
            {
                _faceTimer -= dt;
                if (_faceTimer <= 0f && _player != null && _player.Magic != null && !_player.Magic.IsAiming)
                    _player.Controller.FaceCamera = false;
            }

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
            if (!alive || !InputReader.GameplayEnabled) return;
            if (_player != null && _player.Controller != null && _player.Controller.MovementLocked) return;
            if (BuildingSystem.Instance != null && BuildingSystem.Instance.IsPlacing) return;
            if (_player != null && _player.Interaction != null && _player.Interaction.IsTargetingHittable) return;

            if (InputReader.Pressed(GameAction.Attack) && _attackTimer <= 0f)
                StartSwing();
        }

        private void StartSwing()
        {
            if (_player == null) return;
            if (_player.Vitals != null && !_player.Vitals.Stats.TrySpendStamina(3f))
            {
                GameEvents.Notify("Too tired…", GameEvents.WarnColor);
                return;
            }

            var item = _player.Inventory?.SelectedItem;
            bool hasSword = item != null && item.toolType == ToolType.Sword;

            ComboCount = IsAttacking ? ComboCount : ((_windowTimer > 0f) ? ComboCount : 0);
            if (ComboCount >= maxCombo) ComboCount = 0;
            ComboCount++;
            _windowTimer = comboWindowSeconds;
            _attackTimer = attackDuration;
            _faceTimer = 0.45f;
            IsAttacking = true;
            _hitRegisteredThisSwing = false;

            if (_player.Controller != null) _player.Controller.FaceCamera = true;
            _player.Animation?.PlayAttack();
            SwingStarted?.Invoke(ComboCount);
            bool magicWeapon = item != null && !string.IsNullOrEmpty(item.id) &&
                (item.id.Contains("magic") || item.id.Contains("crystal") || item.id.Contains("arcane"));
            Color slashCol = magicWeapon ? new Color(0.42f, 0.86f, 1f) : new Color(0.96f, 0.88f, 0.62f);
            Vector3 slashPos = transform.position + Vector3.up * 1.15f + transform.forward * 0.9f;
            VfxSystem.Burst(slashPos, slashCol, ComboCount == maxCombo ? 9 : 5, 2.4f, ComboCount == maxCombo ? 0.11f : 0.08f);
            AudioService.Play("swing", transform.position, hasSword ? 0.65f : 0.4f,
                ComboCount == maxCombo ? 1.3f : (1f + ComboCount * 0.05f));
        }

        private void TryHit()
        {
            Vector3 fwd = transform.forward;
            var cam = _player?.Controller != null ? _player.Controller.CameraRig : null;
            if (cam != null)
            {
                Vector3 camFwd = cam.transform.forward;
                camFwd.y = 0f;
                if (camFwd.sqrMagnitude > 0.01f) fwd = camFwd.normalized;
            }

            Vector3 origin = transform.position + Vector3.up * 1.1f + fwd * hitRange * 0.5f;
            int count = Physics.OverlapSphereNonAlloc(origin, hitRadius, _overlap, Layers.DamageableMask, QueryTriggerInteraction.Collide);

            var item = _player?.Inventory?.SelectedItem;
            float baseDmg = item != null && item.toolType != ToolType.None ? item.weaponDamage : 8f;
            if (item != null) baseDmg += UpgradeRegistry.BonusDamage(item.id);
            float dmg = baseDmg * DamageMultipliers[Mathf.Clamp(ComboCount - 1, 0, DamageMultipliers.Length - 1)];
            if (SkillTree.Instance != null) dmg *= 1f + SkillTree.Instance.MeleeDamageBonus();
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
                float stealthMult = _stealth != null ? _stealth.GetMeleeDamageBonus(target.Root) : 1f;
                float critMult = (SkillTree.Instance != null && Random.value < SkillTree.Instance.CritChance()) ? 1.5f : 1f;
                float finalDmg = dmg * stealthMult * critMult
                                 + (GemSocketSystem.Instance != null ? GemSocketSystem.Instance.TotalBonusDamage() : 0f)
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
                if (item != null && item.HasDurability) _player.Inventory?.WearSelected(1);
                VfxSystem.Burst(origin, new Color(1f, 0.85f, 0.4f), 10, 3f, 0.12f);
                _player?.Controller?.CameraRig?.Shake(ComboCount == maxCombo ? 0.35f : 0.14f);
                AudioService.Play("hit_stone", transform.position, 0.5f, 1.1f);
                if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(5);
            }
        }
    }
}
