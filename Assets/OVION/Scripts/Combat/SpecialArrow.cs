using UnityEngine;

namespace Ovion
{
    public enum ArrowType { Normal, Fire, Ice, Poison, Lightning }

    /// <summary>Maxsus o'q turlari: olov, muz, zahr, chaqmoq.</summary>
    public sealed class SpecialArrow : MonoBehaviour
    {
        private ArrowType  _type;
        private float      _damage;
        private float      _speed = 30f;
        private Rigidbody  _rb;
        private bool       _hit;

        public static SpecialArrow Shoot(Vector3 origin, Vector3 dir, float damage,
                                         ArrowType type = ArrowType.Normal, float speed = 30f)
        {
            var go  = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"Arrow_{type}";
            go.transform.position    = origin;
            go.transform.localScale  = new Vector3(0.06f, 0.4f, 0.06f);
            go.transform.forward     = dir;

            var r = go.GetComponent<Renderer>();
            r.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            r.material.color = ArrowColor(type);

            var rb = go.AddComponent<Rigidbody>();
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = dir.normalized * speed;

            var sa = go.AddComponent<SpecialArrow>();
            sa._type   = type;
            sa._damage = damage;
            sa._speed  = speed;
            sa._rb     = rb;
            Destroy(go, 8f);
            return sa;
        }

        private void Update()
        {
            if (_rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.forward = _rb.linearVelocity.normalized;
        }

        private void OnCollisionEnter(Collision col)
        {
            if (_hit) return;
            _hit = true;
            var dmg = col.gameObject.GetComponent<IDamageable>();
            if (dmg != null)
            {
                var dinfo = new DamageInfo(_damage, TypeForArrow(_type),
                    col.contacts[0].point, col.contacts[0].normal, Team.Player, gameObject, 1f);
                dmg.TakeDamage(dinfo);

                // Status effects
                ApplyEffect(col.gameObject);
            }
            VfxSystem.Burst(col.contacts[0].point, ArrowColor(_type), 10, 1.5f, 0.07f);
            Destroy(gameObject);
        }

        private void ApplyEffect(GameObject target)
        {
            switch (_type)
            {
                case ArrowType.Fire:
                    // Burn: extra damage over 3s
                    var burn = target.GetComponent<BurnEffect>() ?? target.AddComponent<BurnEffect>();
                    burn.Apply(5f, 3f);
                    break;
                case ArrowType.Ice:
                    var slow = target.GetComponent<SlowEffect>() ?? target.AddComponent<SlowEffect>();
                    slow.Apply(0.4f, 3f);
                    break;
                case ArrowType.Poison:
                    var poison = target.GetComponent<PoisonEffect>() ?? target.AddComponent<PoisonEffect>();
                    poison.Apply(3f, 5f);
                    break;
            }
        }

        private static DamageType TypeForArrow(ArrowType t)
        {
            switch (t)
            {
                case ArrowType.Fire:      return DamageType.Fire;
                case ArrowType.Ice:       return DamageType.Ice;
                case ArrowType.Poison:    return DamageType.Dark;
                case ArrowType.Lightning: return DamageType.Lightning;
                default:                  return DamageType.Physical;
            }
        }

        private static Color ArrowColor(ArrowType t)
        {
            switch (t)
            {
                case ArrowType.Fire:      return new Color(1f, 0.4f, 0.1f);
                case ArrowType.Ice:       return new Color(0.4f, 0.8f, 1f);
                case ArrowType.Poison:    return new Color(0.3f, 1f, 0.3f);
                case ArrowType.Lightning: return new Color(1f, 1f, 0.2f);
                default:                  return new Color(0.8f, 0.65f, 0.3f);
            }
        }
    }

    // ---- Simple status effect components ----
    public sealed class BurnEffect : MonoBehaviour
    {
        private float _dps, _remaining;
        public void Apply(float dps, float duration) { _dps = dps; _remaining = duration; }
        private void Update()
        {
            if (_remaining <= 0f) return;
            _remaining -= Time.deltaTime;
            var d = GetComponent<IDamageable>();
            if (d != null) d.TakeDamage(new DamageInfo(_dps * Time.deltaTime, DamageType.Fire,
                transform.position, Vector3.up, Team.Hostile, gameObject, 0f));
            if (_remaining <= 0f) Destroy(this);
        }
    }

    public sealed class SlowEffect : MonoBehaviour
    {
        private float _remaining;
        public float SpeedMult { get; private set; } = 1f;
        public void Apply(float speedMult, float duration) { SpeedMult = speedMult; _remaining = duration; }
        private void Update()
        {
            _remaining -= Time.deltaTime;
            if (_remaining <= 0f) { SpeedMult = 1f; Destroy(this); }
        }
    }

    public sealed class PoisonEffect : MonoBehaviour
    {
        private float _dps, _remaining;
        public void Apply(float dps, float duration) { _dps = dps; _remaining = duration; }
        private void Update()
        {
            if (_remaining <= 0f) return;
            _remaining -= Time.deltaTime;
            var d = GetComponent<IDamageable>();
            if (d != null) d.TakeDamage(new DamageInfo(_dps * Time.deltaTime, DamageType.Dark,
                transform.position, Vector3.up, Team.Hostile, gameObject, 0f));
            if (_remaining <= 0f) Destroy(this);
        }
    }
}
