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
        private Animator _animator;
        private static readonly int BossSpeedId = Animator.StringToHash("Speed");
        private static readonly int BossDeadId = Animator.StringToHash("Dead");
        private static readonly int BossAttackId = Animator.StringToHash("Attack");
        private static readonly int BossHurtId = Animator.StringToHash("Hurt");

        private void Awake()
        {
            Health    = MaxHealth;
            _renderer = GetComponentInChildren<Renderer>();
            _animator = GetComponentInChildren<Animator>();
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
            float moveSpeed = 0f;
            if (player != null)
            {
                Vector3 dir = (player.transform.position - transform.position).normalized;
                dir.y = 0;
                if (dir != Vector3.zero) transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 2f);

                // Move toward player
                float dist = Vector3.Distance(transform.position, player.transform.position);
                if (dist > 4f)
                {
                    moveSpeed = 3f;
                    transform.position += dir * moveSpeed * Time.deltaTime;
                }
            }
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetFloat(BossSpeedId, moveSpeed);
        }

        private void DoAttack()
        {
            _attackCd = AttackCooldown;
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger(BossAttackId);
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
            if (_animator != null && _animator.runtimeAnimatorController != null && Health > 0f)
                _animator.SetTrigger(BossHurtId);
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
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetBool(BossDeadId, true);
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
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetBool(BossDeadId, false);
            gameObject.SetActive(true);
            GameEvents.Notify($"⚠ {BossName} has returned!", new Color(1f, 0.3f, 0.3f));
        }

        public static WorldBoss CreateAt(Vector3 pos, string name = "Ancient Dragon")
        {
            var go = new GameObject(name);
            go.layer = Layers.Creature;
            go.transform.position = pos;

            var dragonPrefab = Resources.Load<GameObject>("OVION/Creatures/AncientDragon");
            if (dragonPrefab != null)
            {
                var visual = Instantiate(dragonPrefab, go.transform, false);
                visual.name = "DragonModel";
                var mat = MaterialLibrary.ToonVertexOutline;
                foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = mat;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
                }
                var anim = visual.GetComponent<Animator>();
                var ctrl = Resources.Load<RuntimeAnimatorController>("OVION/Creatures/Controllers/AncientDragonController");
                if (anim != null && ctrl != null)
                {
                    anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.enabled = true;
                }
                Layers.SetLayerRecursive(go, Layers.Creature);
                var col = go.AddComponent<CapsuleCollider>();
                col.height = 3.6f; col.radius = 1.6f; col.center = new Vector3(0f, 1.8f, 0f);
            }
            else
            {
                var prim = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                prim.transform.SetParent(go.transform, false);
                prim.transform.localPosition = new Vector3(0f, 2f, 0f);
                prim.transform.localScale = new Vector3(3f, 2f, 3f);
                var mr = prim.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = MaterialLibrary.Toon(new Color(0.18f, 0.14f, 0.24f), true);
            }

            var boss = go.AddComponent<WorldBoss>();
            boss.BossName = name;
            return boss;
        }
    }
}
