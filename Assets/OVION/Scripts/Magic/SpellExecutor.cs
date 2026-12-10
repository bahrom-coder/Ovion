using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>Who cast a spell – used for team filtering, lifesteal and XP.</summary>
    public struct SpellContext
    {
        public SpellDefinition spell;
        public int level;
        public Team team;
        public IDamageable caster;
        public GameObject casterObject;
        /// <summary>Called with damage dealt so the player can gain spell XP.</summary>
        public System.Action<SpellDefinition, float> onDamageDealt;
    }

    /// <summary>
    /// Generic spell runtime. A spell is data (delivery + effect list); this class turns that data into
    /// projectiles, hitscan bolts, area bursts, self buffs or teleports. Adding a new spell never
    /// requires new code unless it introduces a new delivery or effect type.
    /// </summary>
    public static class SpellExecutor
    {
        private static readonly Collider[] OverlapBuffer = new Collider[32];
        private static readonly HashSet<IDamageable> HitSet = new HashSet<IDamageable>();

        /// <summary>Executes a validated cast from origin toward aimPoint.</summary>
        public static void Execute(in SpellContext ctx, Vector3 origin, Vector3 aimPoint)
        {
            var s = ctx.spell;
            if (s == null) return;
            AudioService.Play(s.castSound, origin, 0.7f);
            Vector3 dir = aimPoint - origin;
            if (dir.sqrMagnitude < 0.0001f) dir = ctx.casterObject != null ? ctx.casterObject.transform.forward : Vector3.forward;
            dir.Normalize();
            switch (s.delivery)
            {
                case SpellDelivery.Projectile:
                    SpellProjectile.Launch(ctx, origin, dir);
                    break;
                case SpellDelivery.Instant:
                    ExecuteInstant(ctx, origin, dir);
                    break;
                case SpellDelivery.Self:
                    if (ctx.caster != null) ApplyEffects(ctx, ctx.caster, ctx.caster.Root.position + Vector3.up, Vector3.up, 1f);
                    VfxSystem.Area(ctx.casterObject != null ? ctx.casterObject.transform.position + Vector3.up : origin, 1.2f, s.primaryColor, 50);
                    AudioService.Play(s.impactSound, origin, 0.7f);
                    break;
                case SpellDelivery.TargetArea:
                    ExecuteArea(ctx, origin, aimPoint);
                    break;
                case SpellDelivery.Teleport:
                    ExecuteTeleport(ctx, origin, aimPoint);
                    break;
            }
        }

        private static void ExecuteInstant(in SpellContext ctx, Vector3 origin, Vector3 dir)
        {
            var s = ctx.spell;
            Vector3 end = origin + dir * s.range;
            if (Physics.SphereCast(origin, 0.3f, dir, out var hit, s.range, Layers.HitMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var target = DamageMath.Find(hit.collider);
                if (target != null && target.IsAlive && DamageMath.IsHostileTo(ctx.team, target.Team))
                    ApplyEffects(ctx, target, hit.point, dir, 1f);
            }
            // Sky-to-target bolt plus the caster's arc.
            VfxSystem.Bolt(origin, end, s.primaryColor);
            VfxSystem.Bolt(end + Vector3.up * 14f + Random.insideUnitSphere * 2f, end, s.secondaryColor, 0.25f);
            VfxSystem.Burst(end, s.secondaryColor, 30, 6f, 0.2f, 0f);
            if (s.areaRadius > 0f) Explode(ctx, end, s.areaRadius, null);
            AudioService.Play(s.impactSound, end, 0.9f);
            if (CameraShake != null) CameraShake(0.4f);
        }

        private static void ExecuteArea(in SpellContext ctx, Vector3 origin, Vector3 aimPoint)
        {
            var s = ctx.spell;
            Vector3 offset = aimPoint - origin;
            float offsetMag = offset.magnitude;
            if (offsetMag > s.range) aimPoint = origin + (offset / offsetMag) * s.range;
            // Snap to the ground beneath the aim point.
            if (Physics.Raycast(aimPoint + Vector3.up * 6f, Vector3.down, out var g, 20f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) aimPoint = g.point;
            EarthSpikeVisual.Spawn(aimPoint, s.areaRadius, s.primaryColor, s.secondaryColor);
            Explode(ctx, aimPoint, s.areaRadius, null);
            AudioService.Play(s.impactSound, aimPoint, 1f);
            if (CameraShake != null) CameraShake(0.5f);
        }

        private static void ExecuteTeleport(in SpellContext ctx, Vector3 origin, Vector3 aimPoint)
        {
            var s = ctx.spell;
            if (ctx.casterObject == null) return;
            Vector3 start = ctx.casterObject.transform.position;
            Vector3 dir = aimPoint - start;
            float dist = Mathf.Min(dir.magnitude, s.range);
            dir = dir.sqrMagnitude > 0.001f ? dir.normalized : ctx.casterObject.transform.forward;
            Vector3 target = start + dir * dist;
            // Stop short of walls; then find the floor at the destination.
            if (Physics.SphereCast(start + Vector3.up, 0.4f, dir, out var wall, dist, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                target = start + dir * Mathf.Max(0f, wall.distance - 0.5f);
            if (Physics.Raycast(target + Vector3.up * 3f, Vector3.down, out var floor, 30f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                target = floor.point + Vector3.up * 0.05f;
            else target.y = Mathf.Max(target.y, start.y);
            VfxSystem.Area(start + Vector3.up, 0.8f, s.primaryColor, 40);
            var pc = ctx.casterObject.GetComponent<PlayerController>();
            if (pc != null) pc.Teleport(target, false);
            else ctx.casterObject.transform.position = target;
            VfxSystem.Area(target + Vector3.up, 0.8f, s.secondaryColor, 40);
            AudioService.Play(s.impactSound, target, 0.8f);
        }

        /// <summary>Damages every hostile target within radius (each target once).</summary>
        public static void Explode(in SpellContext ctx, Vector3 center, float radius, IDamageable alreadyHit)
        {
            HitSet.Clear();
            if (alreadyHit != null) HitSet.Add(alreadyHit);
            int n = Physics.OverlapSphereNonAlloc(center, radius, OverlapBuffer, Layers.DamageableMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var t = DamageMath.Find(OverlapBuffer[i]);
                if (t == null || !t.IsAlive || HitSet.Contains(t) || !DamageMath.IsHostileTo(ctx.team, t.Team)) continue;
                HitSet.Add(t);
                Vector3 dir = t.Root.position - center;
                dir.y = Mathf.Max(0.3f, dir.y);
                float falloff = 1f - 0.5f * Mathf.Clamp01(Vector3.Distance(t.Root.position, center) / Mathf.Max(0.1f, radius));
                ApplyEffects(ctx, t, t.Root.position + Vector3.up, dir.normalized, falloff);
            }
            VfxSystem.Area(center, radius * 0.6f, ctx.spell.primaryColor, 50);
            VfxSystem.Burst(center, ctx.spell.secondaryColor, 30, radius * 3f, 0.3f, 0.2f);
        }

        /// <summary>Applies all effects of the spell to one target. scale multiplies damage (area falloff).</summary>
        public static void ApplyEffects(in SpellContext ctx, IDamageable target, Vector3 point, Vector3 direction, float scale)
        {
            var s = ctx.spell;
            if (s == null || target == null) return;
            float effectScale = s.GetEffectScale(ctx.level);
            float baseDamage = s.GetDamage(ctx.level) * scale;
            float dealtTotal = 0f;
            float knockback = 0f;
            foreach (var e in s.effects)
            {
                if (e.type == SpellEffectType.Knockback) knockback += e.magnitude * effectScale;
            }
            foreach (var e in s.effects)
            {
                switch (e.type)
                {
                    case SpellEffectType.Damage:
                        if (!DamageMath.IsHostileTo(ctx.team, target.Team)) break;
                        var info = new DamageInfo(baseDamage * Mathf.Max(0.01f, e.magnitude), s.damageType, point, direction, ctx.team, ctx.casterObject, knockback);
                        dealtTotal += target.TakeDamage(info);
                        break;
                    case SpellEffectType.Heal:
                        target.Heal(e.magnitude * effectScale);
                        break;
                    case SpellEffectType.Shield:
                        target.Status?.Apply(StatusType.Shield, e.magnitude * effectScale, Mathf.Max(1f, e.duration), ctx.team);
                        break;
                    case SpellEffectType.Burn:
                        if (DamageMath.IsHostileTo(ctx.team, target.Team)) target.Status?.Apply(StatusType.Burn, e.magnitude * effectScale, e.duration, ctx.team);
                        break;
                    case SpellEffectType.Slow:
                        if (DamageMath.IsHostileTo(ctx.team, target.Team)) target.Status?.Apply(StatusType.Slow, e.magnitude, e.duration, ctx.team);
                        break;
                    case SpellEffectType.Cleanse:
                        target.Status?.Cleanse();
                        break;
                    case SpellEffectType.Knockback:
                    case SpellEffectType.Lifesteal:
                        break; // handled with damage / after damage
                }
            }
            if (dealtTotal > 0f)
            {
                foreach (var e in s.effects)
                    if (e.type == SpellEffectType.Lifesteal && ctx.caster != null && ctx.caster.IsAlive)
                        ctx.caster.Heal(dealtTotal * e.magnitude);
                ctx.onDamageDealt?.Invoke(s, dealtTotal);
            }
        }

        /// <summary>Hook for camera shake (set by the session to avoid a hard camera dependency).</summary>
        public static System.Action<float> CameraShake;
    }

    /// <summary>Short-lived rising stone spikes for Earth Spike (pooled).</summary>
    public sealed class EarthSpikeVisual : MonoBehaviour
    {
        private static readonly Stack<EarthSpikeVisual> Pool = new Stack<EarthSpikeVisual>();
        private static Mesh _mesh;
        private float _t;
        private Vector3 _base;

        public static void Spawn(Vector3 position, float radius, Color a, Color b)
        {
            EarthSpikeVisual v = Pool.Count > 0 ? Pool.Pop() : null;
            if (v == null)
            {
                var go = new GameObject("EarthSpikes");
                go.AddComponent<MeshFilter>().sharedMesh = GetMesh();
                go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.PropsStatic;
                v = go.AddComponent<EarthSpikeVisual>();
            }
            v.gameObject.SetActive(true);
            v._base = position;
            v._t = 0f;
            v.transform.localScale = new Vector3(radius / 2.6f, 1f, radius / 2.6f);
            v.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            v.transform.position = position + Vector3.down * 2f;
            VfxSystem.Burst(position, a, 40, 7f, 0.3f, 1f);
        }

        private static Mesh GetMesh()
        {
            if (_mesh != null) return _mesh;
            var b = new MeshBuilder();
            Color c = new Color(0.62f, 0.5f, 0.36f), tip = new Color(0.8f, 0.72f, 0.55f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                float r = i == 0 ? 0f : 1.3f + (i % 3) * 0.4f;
                var rot = Quaternion.Euler(Mathf.Sin(a) * 15f, 0, -Mathf.Cos(a) * 15f);
                b.AddCylinder(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), i == 0 ? 2.6f : 1.6f + (i % 2) * 0.5f, 0.45f, 0f, 5, Color.Lerp(c, tip, (i % 3) / 3f), true, rot);
            }
            _mesh = b.ToMesh("EarthSpikes");
            return _mesh;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            // Rise fast, hold, then sink.
            float y = _t < 0.15f ? Mathf.Lerp(-2f, 0f, _t / 0.15f) : (_t < 1.2f ? 0f : Mathf.Lerp(0f, -2.5f, (_t - 1.2f) / 0.6f));
            transform.position = _base + Vector3.up * y;
            if (_t > 1.8f)
            {
                gameObject.SetActive(false);
                Pool.Push(this);
            }
        }
    }
}
