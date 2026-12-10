using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ovion
{
    /// <summary>One graphics preset. Low targets integrated GPUs such as Intel Iris Xe.</summary>
    public readonly struct GraphicsPreset
    {
        public readonly string name;
        public readonly float shadowDistance;
        public readonly int shadowCascades;
        public readonly int shadowResolution;
        public readonly int msaa;
        public readonly float renderScale;
        public readonly bool depthTexture;      // water depth colour + shoreline foam
        public readonly bool ambientOcclusion;  // screen-space AO
        public readonly bool bloom;
        public readonly bool depthOfField;      // subtle distance blur
        public readonly float farTerrain;       // distant LOD ring radius (m)
        public readonly float grassDensity;

        public GraphicsPreset(string name, float shadowDistance, int shadowCascades, int shadowResolution, int msaa, float renderScale,
            bool depthTexture, bool ambientOcclusion, bool bloom, bool depthOfField, float farTerrain, float grassDensity)
        {
            this.name = name;
            this.shadowDistance = shadowDistance;
            this.shadowCascades = shadowCascades;
            this.shadowResolution = shadowResolution;
            this.msaa = msaa;
            this.renderScale = renderScale;
            this.depthTexture = depthTexture;
            this.ambientOcclusion = ambientOcclusion;
            this.bloom = bloom;
            this.depthOfField = depthOfField;
            this.farTerrain = farTerrain;
            this.grassDensity = grassDensity;
        }
    }

    /// <summary>
    /// Low / Medium / High / Ultra presets and how they are applied to URP, the camera and post-processing.
    /// </summary>
    public static class GraphicsQuality
    {
        public static readonly GraphicsPreset[] Presets =
        {
            //                    name     shadowDist casc  res   msaa scale  depth  ssao   bloom  dof    far    grass
            new GraphicsPreset("Low",     45f,  1, 1024, 1, 0.8f,  false, false, false, false, 1024f, 0f),
            new GraphicsPreset("Medium",  80f,  2, 2048, 1, 1f,    true,  false, true,  false, 1536f, 0.7f),
            new GraphicsPreset("High",    130f, 4, 2048, 2, 1f,    true,  true,  true,  false, 2048f, 1f),
            new GraphicsPreset("Ultra",   200f, 4, 4096, 4, 1f,    true,  true,  true,  false, 3072f, 1f),
        };

        public static int Count => Presets.Length;

        public static GraphicsPreset Get(int quality) => Presets[Mathf.Clamp(quality, 0, Presets.Length - 1)];

        /// <summary>
        /// How far low-poly tree stand-ins are drawn in the distant ring (0 = none). Beyond the near chunks the
        /// hills would otherwise be bare. Off on Low (integrated GPUs).
        /// </summary>
        public static float FarTreeDistance(int quality)
        {
            switch (Mathf.Clamp(quality, 0, Presets.Length - 1))
            {
                case 0: return 0f;
                case 1: return 700f;
                case 2: return 1100f;
                default: return 1600f;
            }
        }

        /// <summary>How much drifting cloud shadows darken sunlit ground (0 = off; off on Low).</summary>
        public static float CloudShadowStrength(int quality) => quality <= 0 ? 0f : (quality == 1 ? 0.38f : 0.45f);

        /// <summary>Light shaft (god ray) strength (0 = off). Needs the depth texture, so off on Low.</summary>
        public static float LightShaftStrength(int quality)
        {
            if (!Get(quality).depthTexture) return 0f;
            return quality == 1 ? 0.6f : (quality == 2 ? 0.8f : 1f);
        }

        /// <summary>Pipeline-wide settings (shadows, MSAA, render scale, ambient occlusion).</summary>
        public static void ApplyPipeline(int quality)
        {
            var p = Get(quality);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = p.shadowDistance;
                urp.shadowCascadeCount = p.shadowCascades;
                urp.mainLightShadowmapResolution = p.shadowResolution;
                urp.msaaSampleCount = p.msaa;
                urp.renderScale = p.renderScale;
                if (p.shadowCascades == 4) urp.cascade4Split = new Vector3(0.06f, 0.18f, 0.45f);
                else if (p.shadowCascades == 2) urp.cascade2Split = 0.25f;
            }
            else
            {
                QualitySettings.shadowDistance = p.shadowDistance;
            }
            var refs = RenderFeatureRefs.Load();
            if (refs != null && refs.ambientOcclusion != null) refs.ambientOcclusion.SetActive(p.ambientOcclusion);
            // Sharpening: strongest on Low, where the 0.8 render scale softens the image.
            Shader.SetGlobalFloat("_OvionSharpness", quality == 0 ? 0.9f : 0.6f);
            // Drifting cloud shadows on the land and screen-space light shafts (shafts need the depth texture).
            Shader.SetGlobalFloat("_OvionCloudShadows", CloudShadowStrength(quality));
            Shader.SetGlobalFloat("_OvionShafts", LightShaftStrength(quality));
            if (refs != null && refs.sharpen != null)
            {
                refs.sharpen.SetActive(true);
                // The render graph only hands the depth texture to passes that ask for it. Ask only when light
                // shafts are on, so Low (no depth texture) does not pay for one.
                if (refs.sharpen is FullScreenPassRendererFeature fs)
                    fs.requirements = LightShaftStrength(quality) > 0f ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None;
            }
            // Crisper textures at grazing angles (UI icons, generated sprites).
            QualitySettings.anisotropicFiltering = quality >= 2 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
        }

        /// <summary>Per-camera settings: depth texture for water, post-processing on.</summary>
        public static void ApplyCamera(Camera camera, int quality)
        {
            var p = Get(quality);
            Shader.SetGlobalFloat("_OvionDepthAvailable", p.depthTexture ? 1f : 0f);
            if (camera == null) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null) return;
            data.renderPostProcessing = true; // tonemapping and grading are part of the look on every preset
            data.requiresDepthOption = p.depthTexture ? CameraOverrideOption.On : CameraOverrideOption.Off;
            data.antialiasing = p.msaa > 1 ? AntialiasingMode.None : (quality >= 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None);
        }

        /// <summary>
        /// Profile for the high-priority "quality limits" volume: it switches off effects the preset does not
        /// allow (bloom, depth of field) without touching the look profile underneath.
        /// </summary>
        public static VolumeProfile CreateLimitsProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Quality limits";
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0f);
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Off);
            return profile;
        }

        /// <summary>Turns the limits on for the effects the preset disables (see <see cref="CreateLimitsProfile"/>).</summary>
        public static void ApplyPost(VolumeProfile limits, int quality)
        {
            if (limits == null) return;
            var p = Get(quality);
            if (limits.TryGet<Bloom>(out var bloom)) bloom.active = !p.bloom;
            if (limits.TryGet<DepthOfField>(out var dof)) dof.active = !p.depthOfField;
        }
    }

    /// <summary>
    /// Art style: the anime cel-shaded look of the concept art, or a realistic, physically based look.
    /// Switches the global shader keyword _OVION_REALISTIC, so it changes instantly in game.
    /// </summary>
    public static class ArtStyle
    {
        public const int Anime = 0;
        public const int Realistic = 1;
        public static readonly string[] Names = { "Anime", "Realistic" };
        public const string Keyword = "_OVION_REALISTIC";

        public static int Current { get; private set; }
        public static bool IsRealistic => Current == Realistic;

        public static void Apply(int style)
        {
            Current = Mathf.Clamp(style, 0, Names.Length - 1);
            if (IsRealistic) Shader.EnableKeyword(Keyword);
            else Shader.DisableKeyword(Keyword);
        }

        /// <summary>Colour grading for the style: vivid anime palette, or natural filmic colour.</summary>
        public static void ApplyGrading(VolumeProfile profile)
        {
            if (profile == null) return;
            bool real = IsRealistic;
            if (profile.TryGet<ColorAdjustments>(out var c))
            {
                c.postExposure.Override(real ? 0.25f : 0f);
                c.contrast.Override(real ? 10f : 18f);
                c.saturation.Override(real ? 2f : 28f);
            }
            if (profile.TryGet<WhiteBalance>(out var wb)) wb.temperature.Override(real ? 2f : 4f);
            if (profile.TryGet<ShadowsMidtonesHighlights>(out var smh))
            {
                smh.shadows.Override(real ? new Vector4(0.98f, 0.99f, 1.03f, 0f) : new Vector4(0.93f, 0.97f, 1.08f, 0f));
                smh.highlights.Override(real ? new Vector4(1.02f, 1.0f, 0.97f, 0f) : new Vector4(1.05f, 1.01f, 0.95f, 0f));
            }
            if (profile.TryGet<Bloom>(out var bloom)) bloom.intensity.Override(real ? 0.35f : 0.7f);
            if (profile.TryGet<Vignette>(out var v)) v.intensity.Override(real ? 0.18f : 0.24f);
        }
    }
}
