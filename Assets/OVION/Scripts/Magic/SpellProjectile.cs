using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Pooled spell projectile. Moves with sphere casts (no Rigidbody), optionally homes on the
    /// nearest hostile, pierces when the spell has no area (Wind Slash) and applies the spell's
    /// effects on impact.
    /// </summary>
    public sealed class SpellProjectile : MonoBehaviour
    {
        private static readonly Stack<SpellProjectile> Pool = new Stack<SpellProjectile>();
        private static readonly List<SpellProjectile> Live = new List<SpellProjectile>();
        private static readonly Collider[] Nearby = new Collider[16];
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];
        private static Transform _root;
        private static Mesh _orb;

        private SpellContext _ctx;
        private Vector3 _dir;
        private float _travelled;
        private float _speed;
        private float _radius;
        private MeshRenderer _renderer;
        private ParticleSystem _trail;
        private Light _light;
        private readonly HashSet<IDamageable> _pierced = new HashSet<IDamageable>();
        private bool _pierce;

        public static int LiveCount => Live.Count;

        public static void Launch(in SpellContext ctx, Vector3 origin, Vector3 dir)
        {
            var p = Pool.Count > 0 ? Pool.Pop() : Create();
            p.gameObject.SetActive(true);
            p._ctx = ctx;
            p._dir = dir.normalized;
            p._travelled = 0f;
            p._speed = Mathf.Max(1f, ctx.spell.projectileSpeed);
            p._radius = Mathf.Max(0.05f, ctx.spell.projectileRadius);
            p._pierce = ctx.spell.areaRadius <= 0f && ctx.spell.projectileRadius >= 0.8f;
            p._pierced.Clear();
            p.transform.position = origin;
            p.transform.rotation = Quaternion.LookRotation(p._dir);
            float visual = p._pierce ? 1f : Mathf.Clamp(p._radius * 1.4f, 0.25f, 0.9f);
            p.transform.localScale = p._pierce ? new Vector3(2.2f, 0.25f, 0.6f) : Vector3.one * visual;
            Color c = ctx.spell.primaryColor;
            p._renderer.sharedMaterial = MaterialLibrary.Particle(new Color(c.r, c.g, c.b, 1f));
            var main = p._trail.main;
            main.startColor = new ParticleSystem.MinMaxGradient(c, ctx.spell.secondaryColor);
            p._trail.Clear();
            p._trail.Play();
            p._light.color = c;
            p._light.enabled = Live.Count < 4; // cap dynamic lights for integrated GPUs
            Live.Add(p);
        }

        private static SpellProjectile Create()
        {
            if (_root == null) _root = new GameObject("Projectiles").transform;
            var go = new GameObject("SpellProjectile");
            go.layer = Layers.Projectile;
            go.transform.SetParent(_root, false);
            if (_orb == null)
            {
                var b = new MeshBuilder();
                b.AddSphere(Vector3.zero, Vector3.one * 0.5f, Color.white, 1);
                _orb = b.ToMesh("Orb");
            }
            go.AddComponent<MeshFilter>().sharedMesh = _orb;
            var p = go.AddComponent<SpellProjectile>();
            p._renderer = go.AddComponent<MeshRenderer>();
            p._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p._trail = VfxSystem.CreateLoop(go.transform, Vector3.zero, Color.white, 40f, 0.35f, 0.4f, 0.4f, 0.1f, 0f);
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            p._light = lightGo.AddComponent<Light>();
            p._light.type = LightType.Point;
            p._light.range = 6f;
            p._light.intensity = 2.5f;
            p._light.shadows = LightShadows.None;
            return p;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            var s = _ctx.spell;
            if (s == null)
            {
                Recycle();
                return;
            }
            if (s.homing > 0f) Home(dt, s.homing);

            float step = _speed * dt;
            Vector3 pos = transform.position;
            int mask = Layers.HitMask | (1 << Layers.Player);
            int hitCount = Physics.SphereCastNonAlloc(pos, _radius, _dir, HitBuffer, step, mask, QueryTriggerInteraction.Collide);
            float nearest = float.MaxValue;
            RaycastHit best = default;
            bool found = false;
            for (int hi = 0; hi < hitCount; hi++)
            {
                var h = HitBuffer[hi];
                if (h.collider.isTrigger && h.collider.gameObject.layer != Layers.Creature && h.collider.gameObject.layer != Layers.Player) continue;
                var target = DamageMath.Find(h.collider);
                if (target != null)
                {
                    if (!target.IsAlive || !DamageMath.IsHostileTo(_ctx.team, target.Team)) continue; // pass through allies/self
                    if (_pierce)
                    {
                        if (_pierced.Add(target)) SpellExecutor.ApplyEffects(_ctx, target, h.point == Vector3.zero ? pos : h.point, _dir, 1f);
                        continue;
                    }
                }
                float d = h.distance;
                if (d < nearest)
                {
                    nearest = d;
                    best = h;
                    found = true;
                }
            }
            if (found)
            {
                Impact(best.point == Vector3.zero ? pos : best.point, DamageMath.Find(best.collider));
                return;
            }
            transform.position = pos + _dir * step;
            transform.rotation = Quaternion.LookRotation(_dir);
            _travelled += step;
            if (_travelled >= s.range)
            {
                if (s.areaRadius > 0f) Impact(transform.position, null);
                else
                {
                    VfxSystem.Burst(transform.position, s.primaryColor, 10, 2f, 0.15f, 0f);
                    Recycle();
                }
            }
        }

        private void Home(float dt, float degreesPerSecond)
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position + _dir * 6f, 9f, Nearby, Layers.DamageableMask, QueryTriggerInteraction.Collide);
            IDamageable best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var t = DamageMath.Find(Nearby[i]);
                if (t == null || !t.IsAlive || !DamageMath.IsHostileTo(_ctx.team, t.Team)) continue;
                float d = (t.Root.position - transform.position).sqrMagnitude;
                if (d < bestScore)
                {
                    bestScore = d;
                    best = t;
                }
            }
            if (best == null) return;
            Vector3 to = (best.Root.position + Vector3.up * 0.8f - transform.position).normalized;
            _dir = Vector3.RotateTowards(_dir, to, degreesPerSecond * Mathf.Deg2Rad * dt, 0f).normalized;
        }

        private void Impact(Vector3 point, IDamageable direct)
        {
            var s = _ctx.spell;
            if (direct != null && direct.IsAlive && DamageMath.IsHostileTo(_ctx.team, direct.Team))
                SpellExecutor.ApplyEffects(_ctx, direct, point, _dir, 1f);
            if (s.areaRadius > 0f) SpellExecutor.Explode(_ctx, point, s.areaRadius, direct);
            else VfxSystem.Burst(point, s.primaryColor, 18, 4f, 0.22f, 0.3f);
            AudioService.Play(s.impactSound, point, 0.8f);
            Recycle();
        }

        private void Recycle()
        {
            Live.Remove(this);
            _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        public static void ClearAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Recycle();
        }
    }
}
