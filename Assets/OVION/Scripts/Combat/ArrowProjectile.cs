using UnityEngine;

namespace Ovion
{
    public sealed class ArrowProjectile : MonoBehaviour
    {
        private float   _damage;
        private float   _speed;
        private bool    _hit;
        private float   _lifeTimer = 6f;
        private Rigidbody _rb;

        private static Mesh _arrowMesh;

        internal static GameObject CreateArrowObject(string name, Vector3 origin, Vector3 direction, Material overrideMat = null)
        {
            if (_arrowMesh == null)
            {
                var prefab = Resources.Load<GameObject>("OVION/Weapons/Weapon_Arrow");
                var mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
                if (mf != null) _arrowMesh = mf.sharedMesh;
            }

            GameObject go;
            if (_arrowMesh != null)
            {
                go = new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh = _arrowMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = overrideMat != null ? overrideMat : MaterialLibrary.PropsStatic;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = name;
                go.transform.localScale = new Vector3(0.04f, 0.4f, 0.04f);
                Destroy(go.GetComponent<CapsuleCollider>());
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = overrideMat != null ? overrideMat : MaterialLibrary.Toon(new Color(0.6f, 0.4f, 0.1f));
            }

            go.transform.position = origin;
            go.transform.rotation = direction.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.05f;
            col.height = 0.8f;
            col.direction = 2;
            return go;
        }

        public static ArrowProjectile Shoot(Vector3 origin, Vector3 direction, float damage, float speed = 30f)
        {
            var go = CreateArrowObject("Arrow", origin, direction);
            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var arrow = go.AddComponent<ArrowProjectile>();
            arrow._damage = damage;
            arrow._speed  = speed;
            arrow._rb = rb;
            rb.linearVelocity = direction.normalized * speed;
            return arrow;
        }

        private void Update()
        {
            if (_hit) return;
            _lifeTimer -= Time.deltaTime;
            if (_lifeTimer <= 0f) { Destroy(gameObject); return; }
            // Rotate to face velocity
            if (_rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(_rb.linearVelocity);
        }

        private void OnCollisionEnter(Collision col)
        {
            if (_hit) return;
            var target = DamageMath.Find(col.collider);
            if (target != null && target.IsAlive && DamageMath.IsHostileTo(Team.Player, target.Team))
            {
                target.TakeDamage(new DamageInfo(_damage, DamageType.Physical,
                    transform.position, _rb.linearVelocity.normalized, Team.Player, gameObject, 1f));
                VfxSystem.Burst(transform.position, new Color(1f, 0.5f, 0f), 6, 2f, 0.08f);
                AudioService.Play("hit_stone", transform.position, 0.4f, 1.2f);
                if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(4);
            }
            _hit = true;
            if (_rb != null) { _rb.isKinematic = true; _rb.linearVelocity = Vector3.zero; }
            Destroy(gameObject, 5f);
        }
    }
}
