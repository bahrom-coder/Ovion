using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Pooled, code-configured particle effects. Every burst reuses one of a fixed set of
    /// ParticleSystems, so spells and gathering never instantiate at runtime.
    /// </summary>
    public sealed class VfxSystem : MonoBehaviour
    {
        private static VfxSystem _instance;
        private readonly List<ParticleSystem> _bursts = new List<ParticleSystem>();
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private readonly List<float> _lineLife = new List<float>();
        private int _nextBurst, _nextLine;
        private const int BurstPool = 24;
        private const int LinePool = 6;
        private static Mesh _quad;

        public static void Create(Transform parent)
        {
            if (_instance != null) return;
            var go = new GameObject("VFX");
            go.transform.SetParent(parent, false);
            _instance = go.AddComponent<VfxSystem>();
            _instance.Build();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Build()
        {
            for (int i = 0; i < BurstPool; i++) _bursts.Add(CreateBurstSystem(transform));
            for (int i = 0; i < LinePool; i++)
            {
                var go = new GameObject("Bolt_" + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 12;
                lr.widthMultiplier = 0.25f;
                lr.numCapVertices = 2;
                lr.sharedMaterial = MaterialLibrary.Particle(Color.white);
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.enabled = false;
                _lines.Add(lr);
                _lineLife.Add(0f);
            }
        }

        private static ParticleSystem CreateBurstSystem(Transform parent)
        {
            var go = new GameObject("Burst");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.4f;
            main.maxParticles = 80;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MaterialLibrary.Particle(Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>Spherical burst of glowing particles.</summary>
        public static void Burst(Vector3 position, Color color, int count, float speed, float size, float gravity = 0.4f)
        {
            if (_instance == null) return;
            var ps = _instance._bursts[_instance._nextBurst];
            _instance._nextBurst = (_instance._nextBurst + 1) % _instance._bursts.Count;
            ps.transform.position = position;
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
            main.gravityModifier = gravity;
            ps.Emit(Mathf.Clamp(count, 1, 80));
        }

        /// <summary>Ring/area effect (explosions, spikes, healing).</summary>
        public static void Area(Vector3 position, float radius, Color color, int count = 40)
        {
            if (_instance == null) return;
            var ps = _instance._bursts[_instance._nextBurst];
            _instance._nextBurst = (_instance._nextBurst + 1) % _instance._bursts.Count;
            ps.transform.position = position;
            var shape = ps.shape;
            float old = shape.radius;
            shape.radius = Mathf.Max(0.2f, radius);
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.gravityModifier = -0.2f;
            ps.Emit(Mathf.Clamp(count, 1, 80));
            shape.radius = old;
        }

        /// <summary>Jagged lightning line between two points.</summary>
        public static void Bolt(Vector3 from, Vector3 to, Color color, float duration = 0.18f)
        {
            if (_instance == null) return;
            int i = _instance._nextLine;
            _instance._nextLine = (i + 1) % _instance._lines.Count;
            var lr = _instance._lines[i];
            lr.enabled = true;
            lr.startColor = color;
            lr.endColor = Color.white;
            int n = lr.positionCount;
            Vector3 dir = to - from;
            Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)(n - 1);
                Vector3 p = from + dir * t;
                if (k > 0 && k < n - 1)
                    p += side * Random.Range(-0.6f, 0.6f) + Vector3.up * Random.Range(-0.4f, 0.4f);
                lr.SetPosition(k, p);
            }
            _instance._lineLife[i] = duration;
            _instance.enabled = true;
        }

        private void Update()
        {
            bool any = false;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lineLife[i] <= 0f) continue;
                _lineLife[i] -= Time.deltaTime;
                if (_lineLife[i] <= 0f) _lines[i].enabled = false;
                else
                {
                    any = true;
                    _lines[i].widthMultiplier = 0.25f * Mathf.Clamp01(_lineLife[i] * 8f);
                }
            }
            if (!any) enabled = false;
        }

        /// <summary>Looping particle system (fire, magic auras, ambient motes). Caller owns the result.</summary>
        public static ParticleSystem CreateLoop(Transform parent, Vector3 localPos, Color color, float rate, float size, float speed, float lifetime,
            float radius, float gravity, ParticleSystemSimulationSpace space = ParticleSystemSimulationSpace.World, bool additive = true)
        {
            var go = new GameObject("Particles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.4f));
            main.simulationSpace = space;
            main.gravityModifier = gravity;
            main.maxParticles = Mathf.CeilToInt(rate * lifetime * 1.5f) + 4;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MaterialLibrary.Particle(Color.white, additive);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public static ParticleSystem CreateAmbientMotes(Transform parent, float radius, Color color)
        {
            return CreateLoop(parent, Vector3.up * 2f, color, Mathf.Clamp(radius * 0.8f, 3f, 14f), 0.18f, 0.25f, 4f, radius, -0.02f);
        }

        /// <summary>Simple shared quad mesh for billboards.</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                var b = new MeshBuilder();
                b.AddQuad(new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0), Color.white);
                _quad = b.ToMesh("Quad");
                return _quad;
            }
        }
    }
}
