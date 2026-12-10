using UnityEngine;

namespace Ovion
{
    /// <summary>Ochiq dunyo raid bosslar. Har 20 daqiqada qayta tug'iladi.</summary>
    public sealed class WorldBoss : MonoBehaviour, IDamageable
    {
        public string BossName   = "Ancient Dragon";
        public float  MaxHealth  = 5000f;
        public float  Health     { get; private set; }
        public Team   Team       => Team.Hostile;
        public Transform Root    => transform;
        public bool   IsAlive    => Health > 0f;
        public StatusEffects Status { get; } = new StatusEffects();

        public float  AttackDamage  = 60f;
        public float  AttackRadius  = 6f;
        public float  AttackCooldown = 3f;
        public float  RespawnTime   = 1200f; // 20 daqiqa

        private float _attackCd;
        private float _respawnTimer;
        private bool  _dead;
        private Renderer _renderer;

        private void Awake()
        {
            Health    = MaxHealth;
            _renderer = GetComponentInChildren<Renderer>();
        }

        private void Start()
        {
            GameEvents.Notify($"⚠ World Boss appeared: {BossName}!", new Color(1f, 0.3f, 0.3f));
        }

        private void Update()
        {
            if (_dead)
            {
                _respawnTimer -= Time.deltaTime;
                if (_respawnTimer <= 0f) Respawn();
                return;
            }

            _attackCd -= Time.deltaTime;
            if (_attackCd <= 0f) DoAttack();

            // Rotate toward nearest player
            var player = PlayerRegistry.GetNearestAlive(transform.position, 50f);
            if (player != null)
            {
                Vector3 dir = (player.transform.position - transform.position).normalized;
                dir.y = 0;
                if (dir != Vector3.zero) transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 2f);

                // Move toward player
                float dist = Vector3.Distance(transform.position, player.transform.position);
                if (dist > 4f)
                    transform.position += dir * 3f * Time.deltaTime;
            }
        }

        private void DoAttack()
        {
            _attackCd = AttackCooldown;
            var cols = Physics.OverlapSphere(transform.position, AttackRadius);
            foreach (var c in cols)
            {
                var d = c.GetComponent<IDamageable>();
                if (d != null && d.Team == Team.Player)
                {
                    d.TakeDamage(new DamageInfo(AttackDamage, DamageType.Physical,
                        transform.position, Vector3.up, Team.Hostile, gameObject, 10f));
                }
            }
            VfxSystem.Burst(transform.position + Vector3.up, new Color(1f, 0.1f, 0.1f), 20, 5f, 0.15f);
            AudioService.Play("explosion", transform.position, 1f, 0.7f);
        }

        public float TakeDamage(in DamageInfo info)
        {
            if (_dead) return 0f;
            float dmg = info.amount;
            Health -= dmg;
            VfxSystem.Burst(info.point, new Color(1f, 0.4f, 0.1f), 8, 2f, 0.08f);
            if (Health <= 0f) Die();
            return dmg;
        }

        public float Heal(float amount)
        {
            Health = Mathf.Min(Health + amount, MaxHealth);
            return amount;
        }

        public void ApplyKnockback(Vector3 impulse) { } // Boss doesn't get knocked back

        private void Die()
        {
            _dead = true;
            Health = 0f;
            _respawnTimer = RespawnTime;
            gameObject.SetActive(false);

            GameEvents.Notify($"🏆 {BossName} defeated! Rare loot dropped!", new Color(1f, 0.85f, 0.1f));
            DropLoot();

            int bossXp = Mathf.RoundToInt(MaxHealth * 2f);
            if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(bossXp);
            XPOrb.Spawn(transform.position + Vector3.up * 1f, bossXp);
            PlayerStats.Instance?.OnKill(isBoss: true);
            AchievementSystem.Track("world_boss");
        }

        private void DropLoot()
        {
            var pos = transform.position + Vector3.up;
            DropTableRegistry.SpawnDrops("world_boss", pos);
        }

        private void Respawn()
        {
            _dead   = false;
            Health  = MaxHealth;
            gameObject.SetActive(true);
            GameEvents.Notify($"⚠ {BossName} has returned!", new Color(1f, 0.3f, 0.3f));
        }

        public static WorldBoss CreateAt(Vector3 pos, string name = "Ancient Dragon")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(3f, 4f, 3f);
            go.GetComponent<Renderer>().material.color = new Color(0.1f, 0.05f, 0.15f);
            var boss = go.AddComponent<WorldBoss>();
            boss.BossName = name;
            return boss;
        }
    }
}
