using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Pooled one-shot audio + ambient loops. Clips come from ProceduralAudio unless an authored clip
    /// with the same name is placed in Resources/OVION/Audio.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        public static AudioService Instance { get; private set; }

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private AudioSource _rainLoop, _windLoop, _uiSource;
        private int _next;
        private const int PoolSize = 16;

        private void Awake()
        {
            Instance = this;
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("SFX_" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 2f;
                src.maxDistance = 40f;
                _sources.Add(src);
            }
            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.playOnAwake = false;
            _uiSource.spatialBlend = 0f;
            _rainLoop = CreateLoop("rain_loop");
            _windLoop = CreateLoop("wind_loop");
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateLoop(string clipId)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = GetClip(clipId);
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.playOnAwake = false;
            src.Play();
            return src;
        }

        public AudioClip GetClip(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_clips.TryGetValue(id, out var clip)) return clip;
            clip = Resources.Load<AudioClip>("OVION/Audio/" + id);
            if (clip == null) clip = ProceduralAudio.Create(id);
            _clips[id] = clip;
            return clip;
        }

        /// <summary>Plays a positional one-shot with slight pitch randomisation.</summary>
        public static void Play(string id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(id, position, volume, pitch);
        }

        public static void PlayUI(string id, float volume = 0.7f)
        {
            if (Instance == null) return;
            var clip = Instance.GetClip(id);
            if (clip != null) Instance._uiSource.PlayOneShot(clip, volume);
        }

        private void PlayInternal(string id, Vector3 position, float volume, float pitch)
        {
            var clip = GetClip(id);
            if (clip == null) return;
            var src = _sources[_next];
            _next = (_next + 1) % _sources.Count;
            src.transform.position = position;
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch * Random.Range(0.92f, 1.08f);
            src.Play();
        }

        /// <summary>Sets ambience volumes (0..1) – driven by the weather system.</summary>
        /// <summary>Latest rain and wind levels from the weather (0..1), read by AmbientAudio.</summary>
        public static float RainLevel { get; private set; }
        public static float WindLevel { get; private set; }

        public static void SetAmbience(float rain, float wind)
        {
            RainLevel = rain;
            WindLevel = wind;
            if (Instance == null) return;
            Instance._rainLoop.volume = Mathf.MoveTowards(Instance._rainLoop.volume, rain * 0.6f, Time.unscaledDeltaTime * 0.5f);
            Instance._windLoop.volume = Mathf.MoveTowards(Instance._windLoop.volume, wind * 0.4f, Time.unscaledDeltaTime * 0.5f);
        }
    }
}
