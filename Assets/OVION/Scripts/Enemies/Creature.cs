using UnityEngine;

namespace Ovion
{
    public enum CreatureState { Idle, Wander, Chase, Attack, Flee, Return, Dead }

    /// <summary>
    /// Enemy or animal. Decisions run at 5 Hz (Think), movement and animation per frame (Tick), both
    /// called by CreatureManager so hundreds of creatures don't each need an Update method.
    /// Movement is kinematic with ground snapping (no NavMesh needed on procedural terrain) plus simple
    /// obstacle steering and water avoidance.
    /// </summary>
    public sealed class Creature : MonoBehaviour, IDamageable
    {
        public CreatureDefinition Definition { get; private set; }
        public EnemyDefinition Enemy { get; private set; }
        public AnimalDefinition Animal { get; private set; }
        public CreatureState State { get; private set; }
        public float Health { get; private set; }
        private float _healthMult = 1f;
        public float MaxHealth => Definition != null ? Definition.maxHealth * _healthMult : 1f;
        public StatusEffects Status { get; } = new StatusEffects();
        public bool IsAlive => State != CreatureState.Dead && Health > 0f;
        public Team Team => Enemy != null ? Team.Hostile : Team.Wildlife;
        public Transform Root => transform;
        public bool ReadyToRecycle => State == CreatureState.Dead && _stateTimer <= 0f;
        public float CurrentSpeed { get; private set; }

        private CreatureModel _model;
        private CapsuleCollider _collider;
        private Vector3 _home;
        private Vector3 _moveTarget;
        private float _stateTimer;
        private float _attackCooldown;
        private float _rangedCooldown;
        private PlayerCharacter _target;
        private Vector3 _knockback;
        private float _verticalVel;
        private bool _airborne;
        private float _steerAngle;
        private static readonly RaycastHit[] Hits = new RaycastHit[4];

        public static Creature CreateNew(CreatureDefinition def, Transform parent)
        {
            var go = new GameObject(def.displayName);
            go.layer = Layers.Creature;
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Creature>();
            c.Definition = def;
            c.Enemy = def as EnemyDefinition;
            c.Animal = def as AnimalDefinition;
            c._model = CreatureModel.Build(go.transform, def);
            Layers.SetLayerRecursive(go, Layers.Creature);
            c._collider = go.AddComponent<CapsuleCollider>();
            float h = def.body == CreatureBody.Rabbit ? 0.6f : (def.body == CreatureBody.Slime ? 1f : 1.7f);
            float r = def.body == CreatureBody.Rabbit ? 0.25f : (def.body == CreatureBody.Wolf || def.body == CreatureBody.Deer ? 0.45f : 0.42f);
            c._collider.height = h * def.scale;
            c._collider.radius = r * def.scale;
            c._collider.center = new Vector3(0, h * def.scale * 0.5f, 0);
            return c;
        }

        /// <summary>Multiplies max health and damage by the given factors (call after Spawn).</summary>
        public void ScaleStats(float healthMult, float damageMult)
        {
            _healthMult = healthMult;
            Health = Mathf.Round(Definition.maxHealth * healthMult);
            _damageMult = damageMult;
        }

        private float _damageMult = 1f;

        public void Spawn(Vector3 position, float yaw)
        {
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            _home = position;
            _moveTarget = position;
            _healthMult = 1f;
            Health = Definition.maxHealth;
            _damageMult = 1f;
            Status.Clear();
            State = CreatureState.Idle;
            _stateTimer = Random.Range(0.5f, 3f);
            _attackCooldown = 1f;
            _rangedCooldown = Random.Range(1f, 3f);
            _target = null;
            _knockback = Vector3.zero;
            _verticalVel = 0f;
            _collider.enabled = true;
            _model.SetDead(false);
        }

        // ------------------------------------------------------------------ Decisions (5 Hz)
        public void Think(float dt)
        {
            if (State == CreatureState.Dead) return;
            if (Enemy != null) ThinkEnemy();
            else ThinkAnimal();
        }

        private void ThinkEnemy()
        {
            var e = Enemy;
            if (_target != null && (!_target.Vitals.IsAlive || (_target.transform.position - transform.position).sqrMagnitude > e.loseInterestRadius * e.loseInterestRadius))
            {
                _target = null;
                SetState(CreatureState.Return, 8f);
            }
            if (_target == null)
            {
                var p = PlayerRegistry.GetNearestAlive(transform.position, e.detectionRadius * (IsNight ? 1.25f : 1f));
                // Crouching players are harder to notice.
                if (p != null && p.Controller != null && p.Controller.IsCrouching && (p.transform.position - transform.position).magnitude > e.detectionRadius * 0.5f) p = null;
                if (p != null)
                {
                    _target = p;
                    SetState(CreatureState.Chase, 0f);
                    AudioService.Play("enemy_hurt", transform.position, 0.3f, 1.4f);
                }
            }
            if (_target != null)
            {
                float dist = Vector3.Distance(_target.transform.position, transform.position);
                bool ranged = !string.IsNullOrEmpty(e.rangedSpellId);
                if (dist <= e.attackRange + 0.3f) SetState(CreatureState.Attack, 0f);
                else if (ranged && dist > 5f && dist < 18f && _rangedCooldown <= 0f) CastRanged();
                else SetState(CreatureState.Chase, 0f);
                _moveTarget = _target.transform.position;
                return;
            }
            WanderLogic(e.moveSpeed);
        }

        private void ThinkAnimal()
        {
            var a = Animal;
            var p = PlayerRegistry.GetNearestAlive(transform.position, a != null ? a.skittishRadius : 6f);
            if (p != null && !(p.Controller != null && p.Controller.IsCrouching && Vector3.Distance(p.transform.position, transform.position) > 3f))
            {
                Vector3 away = transform.position - p.transform.position;
                away.y = 0f;
                _moveTarget = transform.position + away.normalized * 12f;
                SetState(CreatureState.Flee, a != null ? a.fleeDuration : 4f);
                return;
            }
            if (State == CreatureState.Flee && _stateTimer > 0f) return;
            WanderLogic(Definition.moveSpeed);
        }

        private void WanderLogic(float speed)
        {
            if (State == CreatureState.Return)
            {
                _moveTarget = _home;
                if ((transform.position - _home).sqrMagnitude < 4f || _stateTimer <= 0f) SetState(CreatureState.Idle, Random.Range(1f, 4f));
                return;
            }
            if (_stateTimer > 0f) return;
            if (State == CreatureState.Wander || State == CreatureState.Flee || State == CreatureState.Chase || State == CreatureState.Attack)
            {
                SetState(CreatureState.Idle, Random.Range(2f, 5f));
                return;
            }
            float radius = Animal != null ? Animal.wanderRadius : 10f;
            Vector2 r = Random.insideUnitCircle * radius;
            _moveTarget = _home + new Vector3(r.x, 0f, r.y);
            SetState(CreatureState.Wander, Random.Range(3f, 7f));
        }

        private void CastRanged()
        {
            var spell = ContentDatabase.Active != null ? ContentDatabase.Active.GetSpell(Enemy.rangedSpellId) : null;
            _rangedCooldown = spell != null ? spell.cooldown + Random.Range(0.5f, 1.5f) : 3f;
            if (spell == null || _target == null) return;
            _model.TriggerAttack();
            Vector3 origin = transform.position + Vector3.up * 1.4f + transform.forward * 0.6f;
            Vector3 aim = _target.transform.position + Vector3.up * 1.1f;
            var ctx = new SpellContext { spell = spell, level = 1, team = Team.Hostile, caster = this, casterObject = gameObject };
            SpellExecutor.Execute(ctx, origin, aim);
        }

        private void SetState(CreatureState s, float timer)
        {
            State = s;
            if (timer > 0f || s == CreatureState.Chase || s == CreatureState.Attack) _stateTimer = timer;
        }

        private static bool IsNight => DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;

        // ------------------------------------------------------------------ Per-frame movement
        public void Tick(float dt, WorldGenerator gen)
        {
            _stateTimer -= dt;
            if (State == CreatureState.Dead)
            {
                _model.Animate(0f, dt);
                return;
            }
            if (_attackCooldown > 0f) _attackCooldown -= dt;
            if (_rangedCooldown > 0f) _rangedCooldown -= dt;

            float burn = Status.Tick(dt);
            if (burn > 0f) TakeDamage(new DamageInfo(burn, DamageType.Fire, transform.position + Vector3.up, Vector3.up, Team.Neutral));
            if (!IsAlive) return;

            // Undead smoulder in daylight.
            if (Definition.body == CreatureBody.Skeleton && DayNightCycle.Instance != null && !DayNightCycle.Instance.IsNight && Random.value < dt * 0.5f)
                TakeDamage(new DamageInfo(4f, DamageType.Light, transform.position + Vector3.up, Vector3.up, Team.Neutral));

            float speed = 0f;
            switch (State)
            {
                case CreatureState.Wander:
                case CreatureState.Return: speed = Definition.moveSpeed; break;
                case CreatureState.Chase:
                case CreatureState.Flee: speed = Definition.runSpeed; break;
            }
            speed *= Status.SpeedMultiplier;

            Vector3 pos = transform.position;
            Vector3 to = _moveTarget - pos;
            to.y = 0f;
            Vector3 vel = Vector3.zero;
            if (State == CreatureState.Attack && _target != null)
            {
                Face(_target.transform.position - pos, dt);
                if (_attackCooldown <= 0f) MeleeAttack();
            }
            else if (speed > 0f && to.sqrMagnitude > 0.25f)
            {
                Vector3 dir = to.normalized;
                dir = Steer(pos, dir, gen);
                vel = dir * speed;
                Face(dir, dt);
            }
            CurrentSpeed = vel.magnitude;

            // Knockback + gravity with ground snapping.
            Vector3 move = (vel + _knockback) * dt;
            _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, 18f * dt);
            Vector3 next = pos + move;
            float ground = GroundHeight(next, gen);
            if (_airborne || next.y > ground + 0.05f)
            {
                _verticalVel -= 20f * dt;
                next.y += _verticalVel * dt;
                if (next.y <= ground)
                {
                    next.y = ground;
                    _verticalVel = 0f;
                    _airborne = false;
                }
            }
            else next.y = ground;
            transform.position = next;
            _model.Animate(CurrentSpeed, dt);
        }

        private void Face(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 360f * dt);
        }

        /// <summary>Avoids obstacles and water by trying rotated directions.</summary>
        private Vector3 Steer(Vector3 pos, Vector3 dir, WorldGenerator gen)
        {
            if (_steerAngle != 0f) dir = Quaternion.Euler(0, _steerAngle, 0) * dir;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3 probe = pos + dir * 1.6f;
                bool water = gen != null && gen.GetHeight(probe.x, probe.z) < gen.SeaLevel - 0.25f && Definition.body != CreatureBody.Slime;
                bool blocked = Physics.RaycastNonAlloc(pos + Vector3.up * 0.6f, dir, Hits, 1.4f, (1 << Layers.Building) | (1 << Layers.Default) | (1 << Layers.Resource), QueryTriggerInteraction.Ignore) > 0;
                if (!water && !blocked)
                {
                    _steerAngle = Mathf.MoveTowards(_steerAngle, 0f, 10f);
                    return dir;
                }
                float turn = (attempt % 2 == 0 ? 1f : -1f) * 55f * (attempt / 2 + 1);
                _steerAngle = turn;
                dir = Quaternion.Euler(0, turn, 0) * dir;
                if (water && State == CreatureState.Wander) _moveTarget = _home;
            }
            return Vector3.zero;
        }

        private float GroundHeight(Vector3 p, WorldGenerator gen)
        {
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, Layers.TerrainMask | (1 << Layers.Building), QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return gen != null ? gen.GetHeight(p.x, p.z) : p.y;
        }

        private void MeleeAttack()
        {
            var e = Enemy;
            if (e == null || _target == null) return;
            _attackCooldown = e.attackCooldown * Random.Range(0.9f, 1.15f);
            _model.TriggerAttack();
            float dist = Vector3.Distance(_target.transform.position, transform.position);
            if (dist > e.attackRange + 0.6f) return;
            Vector3 dir = (_target.transform.position - transform.position).normalized;
            _target.Vitals.TakeDamage(new DamageInfo(e.damage * _damageMult, e.damageType, _target.transform.position + Vector3.up, dir, Team.Hostile, gameObject, 3f));
            AudioService.Play("swing", transform.position, 0.6f, 0.8f);
        }

        private static readonly Color _fleshColor = new Color(1f, 0.85f, 0.6f);

        // ------------------------------------------------------------------ IDamageable
        public float TakeDamage(in DamageInfo info)
        {
            if (!IsAlive) return 0f;
            float amount = Status.AbsorbWithShield(info.amount);
            amount = DamageMath.Mitigate(amount, info.type, Definition.armor);
            if (amount <= 0f) return 0f;
            Health -= amount;
            _model.TriggerHurt();
            AudioService.Play("enemy_hurt", transform.position, 0.6f, Definition.body == CreatureBody.Slime ? 1.4f : 1f);
            VfxSystem.Burst(info.point, Definition.body == CreatureBody.Slime ? Definition.primaryColor : _fleshColor, 8, 3f, 0.12f);
            DamageNumbers.Show(info.point + Vector3.up * 0.4f, amount, info.type);
            if (info.knockback > 0f) ApplyKnockback(info.direction.normalized * info.knockback);

            if (info.sourceTeam == Team.Player)
            {
                // Being hit makes enemies aggressive and animals flee.
                var attacker = PlayerRegistry.GetNearestAlive(transform.position, 60f);
                if (Enemy != null && attacker != null) { _target = attacker; SetState(CreatureState.Chase, 0f); }
                if (Animal != null && attacker != null)
                {
                    Vector3 away = transform.position - attacker.transform.position;
                    away.y = 0f;
                    _moveTarget = transform.position + away.normalized * 15f;
                    SetState(CreatureState.Flee, Animal.fleeDuration);
                }
            }
            if (Health <= 0f) Die(info.sourceTeam == Team.Player);
            return amount;
        }

        public float Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return 0f;
            float before = Health;
            Health = Mathf.Min(MaxHealth, Health + amount);
            return Health - before;
        }

        public void ApplyKnockback(Vector3 impulse)
        {
            float mass = Definition.body == CreatureBody.Rabbit ? 0.6f : (Definition.body == CreatureBody.Deer ? 1.3f : 1f);
            _knockback += new Vector3(impulse.x, 0f, impulse.z) / mass;
            if (impulse.y > 0.5f)
            {
                _verticalVel = Mathf.Max(_verticalVel, impulse.y * 0.8f / mass);
                _airborne = true;
            }
        }

        private void Die(bool killedByPlayer)
        {
            State = CreatureState.Dead;
            _stateTimer = 1.6f;
            Health = 0f;
            _collider.enabled = false;
            _model.SetDead(true);
            Status.Clear();
            AudioService.Play("death", transform.position, 0.5f, 1.3f);
            VfxSystem.Burst(transform.position + Vector3.up * 0.6f, Definition.secondaryColor, 24, 3.5f, 0.2f, -0.1f);
            if (!killedByPlayer) return;
            foreach (var l in Definition.loot)
            {
                if (string.IsNullOrEmpty(l.itemId)) continue;
                if (Random.value > (l.chance <= 0f ? 1f : l.chance)) continue;
                int n = Random.Range(Mathf.Max(0, l.min), Mathf.Max(l.min, l.max) + 1);
                if (n <= 0) continue;
                var wi = WorldItem.Spawn(new ItemStack(l.itemId, n), transform.position + Vector3.up * 0.8f);
                if (wi != null) wi.Throw(new Vector3(Random.Range(-2f, 2f), 4f, Random.Range(-2f, 2f)));
            }
            // Drop table drops (extra loot from registry)
            DropTableRegistry.SpawnDrops(Definition.id, transform.position + Vector3.up * 0.5f);
            if (GameSession.Instance != null)
            {
                if (Enemy != null) GameSession.Instance.Progress.enemiesDefeated++;
                else GameSession.Instance.Progress.animalsHunted++;
            }
            // XP reward
            int xp = Enemy != null ? Mathf.RoundToInt(Definition.maxHealth * 0.5f) : Mathf.RoundToInt(Definition.maxHealth * 0.3f);
            if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(xp);
            XPOrb.Spawn(transform.position + Vector3.up * 0.5f, xp);
            // Quest tracking
            if (Enemy != null && QuestManager.Instance != null) QuestManager.Instance.OnEnemyDefeated(Definition.id);
            // Faction: defeating bandits gives villager rep
            if (Enemy != null && Definition.id == "goblin" && FactionSystem.Instance != null)
                FactionSystem.Instance.ChangeRep(FactionSystem.Villagers, 1f);
            GameEvents.Notify($"Defeated {Definition.displayName}", GameEvents.InfoColor);
        }
    }
}
