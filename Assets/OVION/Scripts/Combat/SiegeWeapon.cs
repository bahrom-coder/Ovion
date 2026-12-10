using UnityEngine;

namespace Ovion
{
    public enum SiegeType { Ballista, Catapult }

    /// <summary>Siege qurollar: ballista (aniq nishon), katapulta (maydon zarba).</summary>
    public sealed class SiegeWeapon : MonoBehaviour, IInteractable
    {
        public SiegeType Type = SiegeType.Ballista;

        private float _cooldown;
        private bool  _occupied;

        public string GetPrompt(IInteractor i) =>
            _occupied ? "" : $"[E] Use {(Type == SiegeType.Ballista ? "Ballista" : "Catapult")}";

        public void Interact(IInteractor i)
        {
            if (_occupied || _cooldown > 0f) return;
            _occupied = true;
            Fire(i);
        }

        private void Update() { if (_cooldown > 0f) _cooldown -= Time.deltaTime; }

        private void Fire(IInteractor i)
        {
            var interactor = i as Component;
            if (interactor == null) { _occupied = false; return; }

            Vector3 origin = transform.position + Vector3.up * 1.5f;
            Vector3 dir    = interactor.transform.forward;

            if (Type == SiegeType.Ballista)
            {
                FireBolt(origin, dir);
            }
            else
            {
                FireBoulder(origin, dir);
            }
            _cooldown = Type == SiegeType.Ballista ? 3f : 6f;
            _occupied = false;
            AudioService.Play(Type == SiegeType.Ballista ? "arrow_shoot" : "explosion", origin, 1f, 0.8f);
        }

        private void FireBolt(Vector3 origin, Vector3 dir)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "BallistaBolt";
            go.transform.position   = origin;
            go.transform.localScale = new Vector3(0.1f, 1.2f, 0.1f);
            go.transform.forward    = dir;
            var rb = go.AddComponent<Rigidbody>();
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = dir.normalized * 60f;
            var bolt = go.AddComponent<BoltProjectile>();
            bolt.damage = 80f;
            Destroy(go, 6f);
        }

        private void FireBoulder(Vector3 origin, Vector3 dir)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Boulder";
            go.transform.position   = origin;
            go.transform.localScale = Vector3.one * 0.6f;
            go.GetComponent<Renderer>().material.color = new Color(0.4f, 0.4f, 0.4f);
            var rb = go.AddComponent<Rigidbody>();
            rb.linearVelocity = (dir.normalized + Vector3.up * 0.5f) * 25f;
            var b = go.AddComponent<BoulderProjectile>();
            b.damage = 120f;
            b.radius = 4f;
            Destroy(go, 8f);
        }

        public static SiegeWeapon Create(Vector3 pos, SiegeType type)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = type.ToString();
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(1.5f, 0.8f, 3f);
            go.GetComponent<Renderer>().material.color = new Color(0.4f, 0.3f, 0.2f);
            var sw = go.AddComponent<SiegeWeapon>();
            sw.Type = type;
            return sw;
        }
    }

    public sealed class BoltProjectile : MonoBehaviour
    {
        public float damage = 80f;
        private bool _hit;
        private void OnCollisionEnter(Collision col)
        {
            if (_hit) return; _hit = true;
            col.gameObject.GetComponent<IDamageable>()?.TakeDamage(
                new DamageInfo(damage, DamageType.Physical, col.contacts[0].point,
                    col.contacts[0].normal, Team.Player, gameObject, 5f));
            Destroy(gameObject);
        }
    }

    public sealed class BoulderProjectile : MonoBehaviour
    {
        public float damage = 120f;
        public float radius = 4f;
        private bool _hit;
        private void OnCollisionEnter(Collision col)
        {
            if (_hit) return; _hit = true;
            VfxSystem.Burst(transform.position, new Color(0.6f, 0.4f, 0.1f), 20, 4f, 0.2f);
            var hits = Physics.OverlapSphere(transform.position, radius);
            foreach (var h in hits)
            {
                float dist = Vector3.Distance(h.transform.position, transform.position);
                float dmg  = Mathf.Lerp(damage, damage * 0.3f, dist / radius);
                h.GetComponent<IDamageable>()?.TakeDamage(
                    new DamageInfo(dmg, DamageType.Physical, transform.position, Vector3.up, Team.Player, gameObject, 8f));
            }
            Destroy(gameObject);
        }
    }
}
