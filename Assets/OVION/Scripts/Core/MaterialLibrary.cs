using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ovion
{
    /// <summary>
    /// Creates and caches every runtime material. All toon materials share one shader so the
    /// SRP Batcher can batch them. Falls back to built-in/URP Lit shaders if the custom shaders
    /// are unavailable (e.g. no URP asset assigned yet).
    /// </summary>
    public static class MaterialLibrary
    {
        private static readonly Dictionary<int, Material> ToonCache = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> ParticleCache = new Dictionary<int, Material>();
        private static Shader _toon, _toonOutline, _water, _particle, _ghost, _sky;
        private static Material _terrain, _propsWind, _propsStatic, _water0, _sky0, _ghostValid, _ghostInvalid, _crystal, _toonVertexOutline;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int UseVertexColorId = Shader.PropertyToID("_UseVertexColor");
        private static readonly int WindId = Shader.PropertyToID("_Wind");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int TintId = Shader.PropertyToID("_TintColor");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        public static bool UsingCustomShaders => GraphicsSettings.currentRenderPipeline != null && LoadShader(ref _toon, "Ovion/Toon") != null;

        private static Shader LoadShader(ref Shader cache, string name)
        {
            if (cache != null) return cache;
            cache = Shader.Find(name);
            if (cache != null && !cache.isSupported) cache = null;
            return cache;
        }

        private static Shader FallbackLit()
        {
            Shader s = null;
            if (GraphicsSettings.currentRenderPipeline != null) s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s == null) s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Sprites/Default");
            return s;
        }

        private static Shader FallbackTransparent()
        {
            Shader s = null;
            if (GraphicsSettings.currentRenderPipeline != null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            return s;
        }

        private static int ColorKey(Color c, int extra)
        {
            unchecked
            {
                int r = Mathf.RoundToInt(c.r * 255f), g = Mathf.RoundToInt(c.g * 255f), b = Mathf.RoundToInt(c.b * 255f), a = Mathf.RoundToInt(c.a * 255f);
                return (((r * 397) ^ g) * 397 ^ b) * 397 ^ a ^ (extra * 7919);
            }
        }

        private static void SetColor(Material m, Color c)
        {
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
        }

        /// <summary>Cel-shaded opaque material with a flat colour.</summary>
        public static Material Toon(Color color, bool outline = false, Color emission = default)
        {
            int key = ColorKey(color, outline ? 1 : 0) ^ ColorKey(emission, 3);
            if (ToonCache.TryGetValue(key, out var cached) && cached != null) return cached;
            Shader shader = outline ? LoadShader(ref _toonOutline, "Ovion/ToonOutline") : LoadShader(ref _toon, "Ovion/Toon");
            bool custom = shader != null && GraphicsSettings.currentRenderPipeline != null;
            var m = new Material(custom ? shader : FallbackLit()) { name = "Toon_" + ColorUtility.ToHtmlStringRGB(color), enableInstancing = true };
            SetColor(m, color);
            if (emission.maxColorComponent > 0f && m.HasProperty(EmissionId))
            {
                m.SetColor(EmissionId, emission);
                m.EnableKeyword("_EMISSION");
            }
            if (outline && m.HasProperty(OutlineWidthId)) m.SetFloat(OutlineWidthId, 0.025f);
            ToonCache[key] = m;
            return m;
        }

        /// <summary>Vertex-coloured terrain material.</summary>
        public static Material Terrain
        {
            get
            {
                if (_terrain != null) return _terrain;
                _terrain = CreateVertexColor("Terrain", 0f);
                if (_terrain.HasProperty(DetailId)) _terrain.SetFloat(DetailId, 1f);
                // Ground is seen at grazing angles everywhere; a rim light there would wash the whole view out.
                SetRim(_terrain, 0f);
                return _terrain;
            }
        }

        /// <summary>Vertex-coloured material with wind sway (trees, bushes, plants).</summary>
        public static Material PropsWind => _propsWind != null ? _propsWind : (_propsWind = WithDetail(CreateVertexColor("PropsWind", 1f), 0.35f));

        /// <summary>Vertex-coloured material without wind (rocks, ore, ruins).</summary>
        public static Material PropsStatic => _propsStatic != null ? _propsStatic : (_propsStatic = WithDetail(CreateVertexColor("PropsStatic", 0f), 0.45f));

        private static readonly int DetailId = Shader.PropertyToID("_Detail");
        private static readonly int GlossId = Shader.PropertyToID("_Gloss");

        private static readonly int RimId = Shader.PropertyToID("_RimColor");

        private static Material WithDetail(Material m, float detail)
        {
            if (m.HasProperty(DetailId)) m.SetFloat(DetailId, detail);
            SetRim(m, 0.12f); // subtle edge light on props; characters keep the strong anime rim
            return m;
        }

        private static void SetRim(Material m, float strength)
        {
            if (!m.HasProperty(RimId)) return;
            Color c = m.GetColor(RimId);
            c.a = strength;
            m.SetColor(RimId, c);
        }

        /// <summary>Vertex-coloured cel material with ink outlines (characters and creatures).</summary>
        public static Material ToonVertexOutline
        {
            get
            {
                if (_toonVertexOutline != null) return _toonVertexOutline;
                Shader shader = LoadShader(ref _toonOutline, "Ovion/ToonOutline");
                bool custom = shader != null && GraphicsSettings.currentRenderPipeline != null;
                _toonVertexOutline = new Material(custom ? shader : FallbackLit()) { name = "ToonVertexOutline", enableInstancing = true };
                SetColor(_toonVertexOutline, Color.white);
                if (_toonVertexOutline.HasProperty(UseVertexColorId)) _toonVertexOutline.SetFloat(UseVertexColorId, 1f);
                if (_toonVertexOutline.HasProperty(OutlineWidthId)) _toonVertexOutline.SetFloat(OutlineWidthId, 0.012f);
                return _toonVertexOutline;
            }
        }

        /// <summary>Glowing vertex-coloured material for crystals and magical objects.</summary>
        public static Material Crystal
        {
            get
            {
                if (_crystal != null) return _crystal;
                _crystal = CreateVertexColor("Crystal", 0f);
                if (_crystal.HasProperty(EmissionId)) _crystal.SetColor(EmissionId, new Color(0.18f, 0.22f, 0.35f));
                if (_crystal.HasProperty(GlossId)) _crystal.SetFloat(GlossId, 0.85f);
                return _crystal;
            }
        }

        private static Material CreateVertexColor(string name, float wind)
        {
            Shader shader = LoadShader(ref _toon, "Ovion/Toon");
            bool custom = shader != null && GraphicsSettings.currentRenderPipeline != null;
            var m = new Material(custom ? shader : FallbackLit()) { name = name, enableInstancing = true };
            SetColor(m, Color.white);
            if (m.HasProperty(UseVertexColorId)) m.SetFloat(UseVertexColorId, 1f);
            if (m.HasProperty(WindId)) m.SetFloat(WindId, wind);
            return m;
        }

        public static Material Water
        {
            get
            {
                if (_water0 != null) return _water0;
                Shader s = LoadShader(ref _water, "Ovion/Water");
                bool custom = s != null && GraphicsSettings.currentRenderPipeline != null;
                _water0 = new Material(custom ? s : FallbackTransparent()) { name = "Water" };
                if (!custom) SetColor(_water0, new Color(0.2f, 0.55f, 0.8f, 0.7f));
                return _water0;
            }
        }

        public static Material Sky
        {
            get
            {
                if (_sky0 != null) return _sky0;
                Shader s = LoadShader(ref _sky, "Ovion/Sky");
                if (s == null || GraphicsSettings.currentRenderPipeline == null) s = Shader.Find("Skybox/Procedural");
                if (s == null) return null;
                _sky0 = new Material(s) { name = "OvionSky" };
                return _sky0;
            }
        }

        /// <summary>Soft round particle material. Additive by default; alpha blended when additive is false.</summary>
        public static Material Particle(Color tint, bool additive = true)
        {
            int key = ColorKey(tint, additive ? 11 : 12);
            if (ParticleCache.TryGetValue(key, out var cached) && cached != null) return cached;
            Shader s = LoadShader(ref _particle, "Ovion/Particle");
            bool custom = s != null && GraphicsSettings.currentRenderPipeline != null;
            var m = new Material(custom ? s : FallbackTransparent()) { name = "Particle" };
            if (custom)
            {
                m.SetColor(TintId, tint);
                m.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                m.SetFloat(DstBlendId, additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            }
            else SetColor(m, tint);
            ParticleCache[key] = m;
            return m;
        }

        public static Material GhostValid => _ghostValid != null ? _ghostValid : (_ghostValid = CreateGhost(new Color(0.35f, 1f, 0.55f, 0.35f)));
        public static Material GhostInvalid => _ghostInvalid != null ? _ghostInvalid : (_ghostInvalid = CreateGhost(new Color(1f, 0.3f, 0.3f, 0.35f)));

        private static Material CreateGhost(Color c)
        {
            Shader s = LoadShader(ref _ghost, "Ovion/Ghost");
            bool custom = s != null && GraphicsSettings.currentRenderPipeline != null;
            var m = new Material(custom ? s : FallbackTransparent()) { name = "Ghost" };
            SetColor(m, c);
            return m;
        }

        /// <summary>Sets the global shader values every toon material reads.</summary>
        public static void SetGlobalAmbient(Color sky, Color ground)
        {
            Shader.SetGlobalColor("_OvionAmbientSky", sky);
            Shader.SetGlobalColor("_OvionAmbientGround", ground);
        }

        public static void SetGlobalWind(Vector2 direction, float strength)
        {
            Shader.SetGlobalVector("_OvionWind", new Vector4(direction.x, direction.y, strength, 0f));
        }
    }
}
