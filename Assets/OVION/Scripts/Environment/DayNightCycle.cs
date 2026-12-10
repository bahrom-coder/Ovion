using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Real-time day/night cycle: rotates the sun (and moon), colours the sky, fog and ambient light,
    /// fades stars in, and tracks the day count. One directional light alternates between sun and
    /// moon so only one shadow-casting light is ever active (cheap on integrated GPUs).
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        [Tooltip("Real minutes per full in-game day. Negative = use LightingLook.dayLengthMinutes.")]
        public float dayLengthMinutes = -1f;

        /// <summary>Day length in use: the component's own value when set, otherwise the design asset's.</summary>
        public float DayLengthMinutes => dayLengthMinutes >= 0f ? dayLengthMinutes : DesignAssets.Lighting.dayLengthMinutes;
        /// <summary>0..24 hours.</summary>
        public float TimeOfDay { get; set; } = 8f;
        public int Day { get; set; } = 1;
        public bool Paused { get; set; }
        public Light Sun { get; private set; }

        public bool IsNight => TimeOfDay < 5.5f || TimeOfDay > 19.5f;
        /// <summary>0 at night, 1 at noon.</summary>
        public float Daylight { get; private set; } = 1f;
        /// <summary>Temperature modifier: colder at night.</summary>
        // Nights are cooler, but a temperate beach should not freeze at midnight.
        public float TemperatureOffset => Mathf.Lerp(-4f, 3f, Daylight);

        private Material _sky;
        private float _fogBoost;
        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDirection");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDirection");
        private static readonly int StarsId = Shader.PropertyToID("_StarIntensity");

        // Key colours through the day (night, dawn, day, dusk) and every other value: LightingLook asset.

        public static DayNightCycle Create(Light sun)
        {
            var go = new GameObject("DayNightCycle");
            var d = go.AddComponent<DayNightCycle>();
            d.Sun = sun;
            Instance = d;
            d._sky = MaterialLibrary.Sky;
            if (d._sky != null) RenderSettings.skybox = d._sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            d.Apply();
            return d;
        }

        private void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        private void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private Vector3 _sunDir = Vector3.up;
        private float _shaftVisibility;
        private static readonly int SunScreenId = Shader.PropertyToID("_OvionSunScreen");
        private static readonly int ShaftColorId = Shader.PropertyToID("_OvionShaftColor");

        /// <summary>Sun position on screen for the light shaft pass, computed for each camera just before it renders.</summary>
        private void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || cam.cameraType != CameraType.Game) return;
            Transform t = cam.transform;
            float facing = Vector3.Dot(t.forward, _sunDir);
            Vector3 vp = cam.WorldToViewportPoint(t.position + _sunDir * (cam.farClipPlane * 0.5f));
            // Fade out as the sun leaves the screen (beams still reach in from just off-screen) or goes behind.
            float edge = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) * 2f + 0.6f);
            float vis = vp.z > 0f ? _shaftVisibility * Mathf.Clamp01(facing * 2f) * edge : 0f;
            Shader.SetGlobalVector(SunScreenId, new Vector4(vp.x, vp.y, vis, 0f));
        }

        /// <summary>
        /// Clear-weather fog density. Set from the terrain view distance so the horizon fades out where the
        /// terrain ends (exponential-squared fog: about 4% visibility at 1.8 / density metres).
        /// </summary>
        public float BaseFogDensity { get; set; } = 0.0045f;

        /// <summary>Distance at which terrain is fully hazed (the end of the view distance); 0 = no fade.</summary>
        public float FogFadeDistance { get; set; }

        private static readonly int FogColorId = Shader.PropertyToID("_OvionFogColor");
        private static readonly int FogSunColorId = Shader.PropertyToID("_OvionFogSunColor");
        private static readonly int FogParamsId = Shader.PropertyToID("_OvionFogParams");
        private static readonly int SunDirectionId = Shader.PropertyToID("_OvionSunDirection");
        private static readonly int DaylightId = Shader.PropertyToID("_OvionDaylight");

        /// <summary>Fog density that fades terrain out at <paramref name="visibleDistance"/> metres.</summary>
        public static float FogDensityFor(float visibleDistance) => 1.8f / Mathf.Max(100f, visibleDistance);

        /// <summary>Height at which the haze is densest (sea level).</summary>
        public float SeaLevelForFog { get; set; }

        /// <summary>Extra fog from weather (0..1).</summary>
        public void SetWeatherFog(float amount) => _fogBoost = Mathf.Clamp01(amount);

        private void Update()
        {
            float dayLength = DayLengthMinutes;
            if (!Paused && dayLength > 0f)
            {
                TimeOfDay += Time.deltaTime * 24f / (dayLength * 60f);
                if (TimeOfDay >= 24f)
                {
                    TimeOfDay -= 24f;
                    Day++;
                    GameEvents.Notify($"Day {Day} begins", GameEvents.InfoColor);
                }
            }
            Apply();
        }

        private static Color Blend4(float t, Color night, Color dawn, Color day, Color dusk)
        {
            // t = hours. Smooth piecewise blend between key colours.
            if (t < 4.5f || t >= 21f) return night;
            if (t < 6.5f) return Color.Lerp(night, dawn, Mathf.SmoothStep(0, 1, (t - 4.5f) / 2f));
            if (t < 9f) return Color.Lerp(dawn, day, Mathf.SmoothStep(0, 1, (t - 6.5f) / 2.5f));
            if (t < 17f) return day;
            if (t < 19f) return Color.Lerp(day, dusk, Mathf.SmoothStep(0, 1, (t - 17f) / 2f));
            return Color.Lerp(dusk, night, Mathf.SmoothStep(0, 1, (t - 19f) / 2f));
        }

        /// <summary>Applies lighting for the current time (also used after loading a save).</summary>
        public void Apply()
        {
            var L = DesignAssets.Lighting;
            float t = TimeOfDay;
            // Sun angle: rises at 6, peaks at 12, sets at 18.
            float sunAngle = (t - 6f) / 12f * 180f;
            Quaternion sunRot = Quaternion.Euler(sunAngle, L.sunHeading, 0f);
            Vector3 sunDir = sunRot * Vector3.back; // direction *towards* the sun
            Vector3 moonDir = -sunDir;
            float sunHeight = sunDir.y;
            Daylight = Mathf.Clamp01(sunHeight * 2.2f + 0.15f);

            Color zenith = Blend4(t, L.nightZenith, L.dawnZenith, L.dayZenith, L.duskZenith);
            Color horizon = Blend4(t, L.nightHorizon, L.dawnHorizon, L.dayHorizon, L.duskHorizon);
            Color overcast = L.overcast * Mathf.Lerp(0.25f, 1f, Daylight);
            zenith = Color.Lerp(zenith, overcast, _fogBoost * 0.7f);
            horizon = Color.Lerp(horizon, overcast, _fogBoost * 0.7f);

            if (Sun != null)
            {
                bool moonUp = sunHeight < -0.02f;
                Vector3 lightDir = moonUp ? moonDir : sunDir;
                Sun.transform.rotation = Quaternion.LookRotation(-lightDir);
                Color sunColor = Color.Lerp(L.sunLow, L.sunNoon, Mathf.Clamp01(sunHeight * 3f));
                Sun.color = moonUp ? L.moon : sunColor;
                float dayIntensity = Mathf.Clamp01(sunHeight * 4f) * L.sunIntensity;
                float moonIntensity = Mathf.Clamp01(moonDir.y * 4f) * L.moonIntensity;
                Sun.intensity = (moonUp ? moonIntensity : dayIntensity) * (1f - _fogBoost * 0.45f);
                Sun.shadowStrength = moonUp ? L.shadowStrengthMoon : (ArtStyle.IsRealistic ? L.shadowStrengthRealistic : L.shadowStrengthAnime);
            }

            Color ambientSky = Color.Lerp(L.ambientNightSky, Color.Lerp(horizon, zenith, 0.5f) * L.ambientDaySky, Daylight);
            Color ambientGround = Color.Lerp(L.ambientNightGround, L.ambientDayGround, Daylight);
            // Twilight: just after sunset (and before sunrise) the sky is still bright pink and violet, so the land
            // takes that glow instead of dropping straight to night ambient.
            float twilight = Mathf.Clamp01(1f - Mathf.Abs(sunHeight + 0.03f) / 0.24f) * (1f - _fogBoost * 0.5f);
            ambientSky = Color.Lerp(ambientSky, Color.Lerp(horizon, zenith, 0.4f) * 1.15f, twilight * 0.85f);
            ambientGround = Color.Lerp(ambientGround, horizon * 0.5f, twilight * 0.6f);
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientSky, horizon, 0.5f) * 0.8f;
            RenderSettings.ambientGroundColor = ambientGround;
            MaterialLibrary.SetGlobalAmbient(ambientSky, ambientGround);

            Color fogColor = Color.Lerp(horizon, zenith, L.fogZenithBlend); // bluish aerial perspective on distant ranges
            float fogDensity = Mathf.Lerp(BaseFogDensity * L.fogAmount, 0.022f, _fogBoost) * (IsNight ? 1.2f : 1f);
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            // Atmospheric haze for the OVION shaders: thins with altitude (thicker in bad weather), turns
            // the sun's colour when looking into it, and fully hides terrain at the end of the view distance.
            Color sunHaze = Color.Lerp(fogColor, Color.Lerp(L.hazeSunLow, L.hazeSunHigh, Mathf.Clamp01(sunHeight * 3f)), 0.55f * Daylight);
            Shader.SetGlobalColor(FogColorId, fogColor);
            Shader.SetGlobalColor(FogSunColorId, sunHaze);
            float heightFalloff = Mathf.Lerp(0.012f, 0.002f, _fogBoost);
            Shader.SetGlobalVector(FogParamsId, new Vector4(fogDensity, heightFalloff, SeaLevelForFog, FogFadeDistance));
            Shader.SetGlobalVector(SunDirectionId, sunHeight >= -0.02f ? sunDir : moonDir);
            Shader.SetGlobalFloat(DaylightId, Daylight);

            // Light shafts: warm and strong with a low sun, gone at night and in thick weather.
            _sunDir = sunDir;
            _shaftVisibility = Mathf.Clamp01(sunHeight * 6f + 0.15f) * (1f - _fogBoost * 0.85f);
            Color shaft = Color.Lerp(L.sunLow, L.sunNoon, Mathf.Clamp01(sunHeight * 2.5f));
            Shader.SetGlobalColor(ShaftColorId, shaft * Mathf.Lerp(0.75f, 0.45f, Mathf.Clamp01(sunHeight * 2f)));

            if (_sky != null)
            {
                _sky.SetColor(ZenithId, zenith);
                _sky.SetColor(HorizonId, horizon);
                _sky.SetColor(GroundId, Color.Lerp(horizon, ambientGround, 0.6f));
                _sky.SetColor(SunColorId, Color.Lerp(L.sunLow, L.sunNoon, Mathf.Clamp01(sunHeight * 3f)));
                _sky.SetVector(SunDirId, sunDir);
                _sky.SetVector(MoonDirId, moonDir);
                _sky.SetFloat(StarsId, Mathf.Clamp01(1f - Daylight * 2.5f) * (1f - _fogBoost) * L.starBrightness);
            }
        }

        public string ClockText
        {
            get
            {
                int h = Mathf.FloorToInt(TimeOfDay);
                int m = Mathf.FloorToInt((TimeOfDay - h) * 60f);
                return $"Day {Day}  {h:00}:{m:00}";
            }
        }
    }
}
