using System.Threading.Tasks;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Living soundscape and background music.
    ///  * Ambience: birdsong by day, crickets at night (both scaled by biome and silenced by rain), sea waves
    ///    near the coast and a river rush near rivers (found by sampling the terrain around the listener).
    ///  * Music: a bright day piece and a calm night piece (<see cref="ProceduralMusic"/>), crossfaded with
    ///    the daylight. Rendered on a worker thread at startup, so loading does not stall.
    /// Volumes follow the master volume (AudioListener) and the separate music volume setting.
    /// </summary>
    public sealed class AmbientAudio : MonoBehaviour
    {
        public static AmbientAudio Instance { get; private set; }

        /// <summary>Music volume 0..1 (GameSettings.musicVolume).</summary>
        public static float MusicVolume { get; set; } = 0.6f;

        private AudioSource _birds, _crickets, _waves, _river, _musicDay, _musicNight;
        private Task<float[]> _dayJob, _nightJob;
        private float _sampleTimer;
        private float _ocean, _riverNear;   // 0..1 water around the listener
        private float _birdBiome = 0.7f, _insectBiome = 0.8f;

        public static AmbientAudio Create(Transform parent)
        {
            var go = new GameObject("AmbientAudio");
            go.transform.SetParent(parent, false);
            return go.AddComponent<AmbientAudio>();
        }

        private void Awake()
        {
            Instance = this;
            var audio = AudioService.Instance;
            _birds = Loop(audio != null ? audio.GetClip("birds_loop") : null);
            _crickets = Loop(audio != null ? audio.GetClip("crickets_loop") : null);
            _waves = Loop(audio != null ? audio.GetClip("waves_loop") : null);
            _river = Loop(audio != null ? audio.GetClip("river_loop") : null);
            _musicDay = Loop(null);
            _musicNight = Loop(null);
            _dayJob = Task.Run(() => ProceduralMusic.Render(ProceduralMusic.Track.Day));
            _nightJob = Task.Run(() => ProceduralMusic.Render(ProceduralMusic.Track.Night));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource Loop(AudioClip clip)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.clip = clip;
            if (clip != null) src.Play();
            return src;
        }

        private void StartMusic(AudioSource src, ref Task<float[]> job, string name)
        {
            if (job == null || !job.IsCompleted) return;
            if (job.IsFaulted) { Debug.LogException(job.Exception); job = null; return; }
            var data = job.Result;
            job = null;
            var clip = AudioClip.Create(name, data.Length, 1, ProceduralMusic.SampleRate, false);
            clip.SetData(data, 0);
            src.clip = clip;
            src.Play();
        }

        private void Update()
        {
            StartMusic(_musicDay, ref _dayJob, "music_day");
            StartMusic(_musicNight, ref _nightJob, "music_night");

            var dn = DayNightCycle.Instance;
            float daylight = dn != null ? dn.Daylight : 1f;
            float rain = Mathf.Clamp01(AudioService.RainLevel);
            var session = GameSession.Instance;
            bool inWorld = session != null && session.World != null && session.Player != null;

            _sampleTimer -= Time.unscaledDeltaTime;
            if (inWorld && _sampleTimer <= 0f)
            {
                _sampleTimer = 0.5f;
                SampleSurroundings(session.World, session.Player.transform.position);
            }
            if (!inWorld) { _ocean = 0f; _riverNear = 0f; }

            // Dawn chorus and dusk insects overlap a little around sunrise and sunset.
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.6f, daylight));
            float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.05f, daylight));
            float world = inWorld ? 1f : 0f;
            float dt = Time.unscaledDeltaTime;
            Fade(_birds, world * day * _birdBiome * (1f - rain * 0.9f) * 0.32f, dt);
            Fade(_crickets, world * night * _insectBiome * (1f - rain * 0.8f) * 0.16f, dt);
            Fade(_waves, _ocean * 0.5f, dt);
            Fade(_river, _riverNear * 0.4f, dt);

            // Music: day piece by day, night piece by night; quieter in heavy rain so the storm is heard.
            float music = MusicVolume * 0.55f * (1f - rain * 0.35f);
            float nightMix = inWorld ? night : 0.35f; // menu: mostly the day theme
            Fade(_musicDay, music * (1f - nightMix), dt * 0.5f);
            Fade(_musicNight, music * nightMix, dt * 0.5f);
        }

        private static void Fade(AudioSource src, float target, float dt)
        {
            if (src == null || src.clip == null) return;
            src.volume = Mathf.MoveTowards(src.volume, target, dt * 0.35f);
        }

        /// <summary>Biome under the listener and how much sea or river is within ~40 m.</summary>
        private void SampleSurroundings(WorldGenerator gen, Vector3 p)
        {
            float h = gen.GetHeight(p.x, p.z);
            Biome here = gen.GetBiome(p.x, p.z, h);
            switch (here)
            {
                case Biome.Forest: _birdBiome = 1f; _insectBiome = 1f; break;
                case Biome.MagicGrove: _birdBiome = 0.85f; _insectBiome = 0.9f; break;
                case Biome.Grassland: _birdBiome = 0.75f; _insectBiome = 1f; break;
                case Biome.Swamp: _birdBiome = 0.5f; _insectBiome = 1f; break;
                case Biome.Beach: case Biome.River: _birdBiome = 0.45f; _insectBiome = 0.5f; break;
                case Biome.Desert: _birdBiome = 0.15f; _insectBiome = 0.45f; break;
                case Biome.Mountain: _birdBiome = 0.3f; _insectBiome = 0.2f; break;
                case Biome.Snow: _birdBiome = 0.15f; _insectBiome = 0f; break;
                default: _birdBiome = 0.1f; _insectBiome = 0f; break; // ocean, volcanic
            }
            float sea = gen.SeaLevel;
            int ocean = 0, river = 0, total = 0;
            for (int ring = 0; ring < 2; ring++)
            {
                float radius = ring == 0 ? 14f : 38f;
                for (int k = 0; k < 10; k++)
                {
                    float a = k / 10f * Mathf.PI * 2f + ring * 0.3f;
                    float x = p.x + Mathf.Cos(a) * radius, z = p.z + Mathf.Sin(a) * radius;
                    float wh = gen.GetHeight(x, z);
                    total++;
                    if (wh >= sea) continue;
                    // Near ring counts double: close water is louder.
                    int w = ring == 0 ? 2 : 1;
                    if (gen.GetBiome(x, z, wh) == Biome.River) river += w; else ocean += w;
                }
            }
            float norm = 1f / (total * 1.5f / 2f);
            _ocean = Mathf.Clamp01(ocean * norm * 1.6f);
            _riverNear = Mathf.Clamp01(river * norm * 2.2f);
            // Standing in the water: full sound.
            if (h < sea) { if (here == Biome.River) _riverNear = 1f; else _ocean = 1f; }
        }
    }
}
