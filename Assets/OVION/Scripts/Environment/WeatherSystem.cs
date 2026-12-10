using System;
using UnityEngine;

namespace Ovion
{
    public enum WeatherType { Clear, Cloudy, Rain, Storm, Fog, Snow }

    [Serializable]
    public struct WeatherSave
    {
        public WeatherType type;
        public float remainingHours;
    }

    /// <summary>
    /// Weather state machine: clear, cloudy, rain, storms (lightning flashes), fog and snow
    /// (precipitation turns to snow in cold biomes). Drives wind for vegetation shaders, fog density,
    /// ambient audio and camera-following precipitation particles.
    /// </summary>
    public sealed class WeatherSystem : MonoBehaviour
    {
        private static readonly int CloudCoverageId = Shader.PropertyToID("_OvionCloudCoverage");
        private float _cloudCover = 0.18f;

        public static WeatherSystem Instance { get; private set; }

        public WeatherType Current { get; private set; } = WeatherType.Clear;
        public float Intensity { get; private set; }
        public float WindStrength { get; private set; } = 0.3f;
        public Vector2 WindDirection { get; private set; } = new Vector2(0.8f, 0.6f);
        // Rain only cools a little (it should not freeze the player on its own); snow stays cold.
        public float TemperatureOffset => Current == WeatherType.Snow ? -8f : (Current == WeatherType.Storm ? -2f : Current == WeatherType.Rain ? -1f : 0f) * Intensity;
        public bool IsPrecipitating => (Current == WeatherType.Rain || Current == WeatherType.Storm || Current == WeatherType.Snow) && Intensity > 0.2f;
        /// <summary>When true, precipitation renders as snow (set from the player's biome).</summary>
        public bool ColdBiome { get; set; }

        public Transform Follow { get; set; }

        private float _remainingHours = 6f;
        private float _lastHour = -1f;
        private ParticleSystem _rain, _snow;
        private float _lightningTimer = 5f;
        private float _flash;
        private System.Random _rng;

        public static WeatherSystem Create(int seed)
        {
            var go = new GameObject("Weather");
            var w = go.AddComponent<WeatherSystem>();
            w._rng = new System.Random(seed ^ 0x5EED);
            Instance = w;
            w.BuildParticles();
            return w;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildParticles()
        {
            _rain = VfxSystem.CreateLoop(transform, new Vector3(0, 12f, 0), new Color(0.75f, 0.85f, 1f, 0.6f), 0f, 0.06f, 0f, 1.1f, 18f, 2.8f, ParticleSystemSimulationSpace.World, false);
            var rr = _rain.GetComponent<ParticleSystemRenderer>();
            rr.renderMode = ParticleSystemRenderMode.Stretch;
            rr.velocityScale = 0.06f;
            rr.lengthScale = 1.5f;
            var rs = _rain.shape;
            rs.shapeType = ParticleSystemShapeType.Box;
            rs.scale = new Vector3(36f, 36f, 1f); // local Z points down after the 90° rotation
            var rmain = _rain.main;
            rmain.maxParticles = 1800;
            rmain.startSpeed = new ParticleSystem.MinMaxCurve(6f, 9f);
            rmain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.85f, 1f, 0.55f));
            _rain.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            _snow = VfxSystem.CreateLoop(transform, new Vector3(0, 10f, 0), new Color(1f, 1f, 1f, 0.9f), 0f, 0.12f, 0.6f, 6f, 18f, 0.08f, ParticleSystemSimulationSpace.World, false);
            var ss = _snow.shape;
            ss.shapeType = ParticleSystemShapeType.Box;
            ss.scale = new Vector3(40f, 40f, 1f);
            _snow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var smain = _snow.main;
            smain.maxParticles = 1500;
            var noise = _snow.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.4f;
        }

        public void SetWeather(WeatherType type, float hours)
        {
            Current = type;
            _remainingHours = Mathf.Max(0.5f, hours);
            if (type != WeatherType.Clear) GameEvents.Notify(Describe(type), GameEvents.InfoColor);
        }

        public static string Describe(WeatherType t)
        {
            switch (t)
            {
                case WeatherType.Cloudy: return "Clouds gather overhead.";
                case WeatherType.Rain: return "It begins to rain.";
                case WeatherType.Storm: return "A thunderstorm rolls in!";
                case WeatherType.Fog: return "A thick fog settles.";
                case WeatherType.Snow: return "Snow begins to fall.";
                default: return "The sky clears.";
            }
        }

        private WeatherType Roll()
        {
            double r = _rng.NextDouble();
            if (r < 0.42) return WeatherType.Clear;
            if (r < 0.62) return WeatherType.Cloudy;
            if (r < 0.80) return WeatherType.Rain;
            if (r < 0.88) return WeatherType.Storm;
            if (r < 0.95) return WeatherType.Fog;
            return WeatherType.Snow;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            // Advance weather duration in game hours.
            var dn = DayNightCycle.Instance;
            if (dn != null)
            {
                if (_lastHour >= 0f)
                {
                    float delta = dn.TimeOfDay - _lastHour;
                    if (delta < 0f) delta += 24f;
                    _remainingHours -= delta;
                }
                _lastHour = dn.TimeOfDay;
            }
            if (_remainingHours <= 0f) SetWeather(Roll(), 2f + (float)_rng.NextDouble() * 5f);

            float targetIntensity = Current == WeatherType.Clear ? 0f : 1f;
            Intensity = Mathf.MoveTowards(Intensity, targetIntensity, dt * 0.08f);

            float targetWind = Current == WeatherType.Storm ? 1.6f : (Current == WeatherType.Rain || Current == WeatherType.Snow ? 0.9f : (Current == WeatherType.Cloudy ? 0.6f : 0.3f));
            WindStrength = Mathf.MoveTowards(WindStrength, targetWind, dt * 0.2f);
            float a = Time.time * 0.03f;
            WindDirection = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            MaterialLibrary.SetGlobalWind(WindDirection, WindStrength);

            float fog = 0f;
            if (Current == WeatherType.Fog) fog = 1f;
            else if (Current == WeatherType.Rain) fog = 0.35f;
            else if (Current == WeatherType.Storm) fog = 0.55f;
            else if (Current == WeatherType.Cloudy) fog = 0.2f;
            else if (Current == WeatherType.Snow) fog = 0.45f;
            if (dn != null) dn.SetWeatherFog(fog * Intensity + _flash * -0.5f);

            // Cloud cover for the sky shader eases towards the weather's coverage.
            float cover;
            switch (Current)
            {
                case WeatherType.Storm: cover = 1f; break;
                case WeatherType.Rain: cover = 0.85f; break;
                case WeatherType.Snow: cover = 0.8f; break;
                case WeatherType.Cloudy: cover = 0.65f; break;
                case WeatherType.Fog: cover = 0.5f; break;
                default: cover = 0.18f; break;
            }
            _cloudCover = Mathf.MoveTowards(_cloudCover, Mathf.Lerp(0.18f, cover, Intensity), dt * 0.05f);
            Shader.SetGlobalFloat(CloudCoverageId, _cloudCover);

            bool wet = Current == WeatherType.Rain || Current == WeatherType.Storm || Current == WeatherType.Snow;
            bool snowing = wet && (ColdBiome || Current == WeatherType.Snow);
            SetRate(_rain, wet && !snowing ? (Current == WeatherType.Storm ? 1400f : 800f) * Intensity : 0f);
            SetRate(_snow, snowing ? 220f * Intensity : 0f);
            if (Follow != null)
            {
                Vector3 p = Follow.position;
                _rain.transform.position = p + Vector3.up * 12f + new Vector3(WindDirection.x, 0, WindDirection.y) * 3f;
                _snow.transform.position = p + Vector3.up * 10f;
            }
            AudioService.SetAmbience(wet && !snowing ? Intensity : 0f, Mathf.Clamp01(WindStrength * 0.6f));

            // Lightning flashes during storms.
            if (Current == WeatherType.Storm && Intensity > 0.6f)
            {
                _lightningTimer -= dt;
                if (_lightningTimer <= 0f)
                {
                    _lightningTimer = 6f + (float)_rng.NextDouble() * 12f;
                    _flash = 1f;
                    if (Follow != null)
                    {
                        Vector3 far = Follow.position + new Vector3((float)_rng.NextDouble() * 160f - 80f, 0, (float)_rng.NextDouble() * 160f - 80f);
                        VfxSystem.Bolt(far + Vector3.up * 70f, far, new Color(0.8f, 0.85f, 1f), 0.25f);
                        AudioService.Play("explode", Follow.position + (far - Follow.position).normalized * 20f, 0.9f, 0.5f);
                    }
                }
            }
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 4f);
                if (dn != null && dn.Sun != null) dn.Sun.intensity += _flash * 1.5f;
            }
        }

        private static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
        }

        public WeatherSave ToSave() => new WeatherSave { type = Current, remainingHours = _remainingHours };

        public void LoadFrom(WeatherSave s)
        {
            Current = s.type;
            _remainingHours = s.remainingHours <= 0f ? 3f : s.remainingHours;
            Intensity = Current == WeatherType.Clear ? 0f : 1f;
        }
    }
}
