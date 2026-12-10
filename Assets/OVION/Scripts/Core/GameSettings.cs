using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ovion
{
    /// <summary>Player-facing options persisted to PlayerPrefs as JSON.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        private const string PrefsKey = "OVION_Settings_v1";

        public float masterVolume = 0.8f;
        public float musicVolume = 0.6f;
        public float mouseSensitivity = 1f;
        public float fieldOfView = 65f;
        public int viewDistanceChunks = 3;
        public int quality = 1; // 0 low, 1 medium, 2 high, 3 ultra (see GraphicsQuality)
        public int artStyle; // 0 anime, 1 realistic (see ArtStyle)
        public bool invertY;
        public bool fullscreen = true;
        public bool showFps;
        public bool vsync = true;

        public static readonly string[] QualityNames = { "Low", "Medium", "High", "Ultra" };

        public static event Action<GameSettings> Changed;

        public static GameSettings Load()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    var s = JsonUtility.FromJson<GameSettings>(json);
                    if (s != null)
                    {
                        s.Sanitize();
                        return s;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OVION] Could not read settings, using defaults: " + e.Message);
            }
            return CreateDefaults();
        }

        /// <summary>First-launch settings: lighter graphics and a shorter view distance on phones/tablets.</summary>
        public static GameSettings CreateDefaults()
        {
            var s = new GameSettings();
            if (Application.isMobilePlatform)
            {
                s.quality = 0;
                s.viewDistanceChunks = 2;
                s.fieldOfView = 70f;
                s.mouseSensitivity = 1.2f;
            }
            return s;
        }

        public void Sanitize()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            mouseSensitivity = Mathf.Clamp(mouseSensitivity, 0.1f, 4f);
            fieldOfView = Mathf.Clamp(fieldOfView, 50f, 95f);
            viewDistanceChunks = Mathf.Clamp(viewDistanceChunks, 2, 6);
            quality = Mathf.Clamp(quality, 0, GraphicsQuality.Count - 1);
            artStyle = Mathf.Clamp(artStyle, 0, ArtStyle.Names.Length - 1);
        }

        public void Save()
        {
            Sanitize();
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        /// <summary>Applies the settings to the engine and notifies listeners (camera, world streaming).</summary>
        public void Apply()
        {
            Sanitize();
            AudioListener.volume = masterVolume;
            AmbientAudio.MusicVolume = musicVolume;
            if (Application.isMobilePlatform)
            {
                // Mobile ignores vSyncCount and defaults to 30 fps; ask for 60 and keep the screen awake.
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
            else
            {
                QualitySettings.vSyncCount = vsync ? 1 : 0;
                Application.targetFrameRate = vsync ? -1 : 120;
                if (Screen.fullScreen != fullscreen) Screen.fullScreen = fullscreen;
            }

            // Shadows, MSAA, render scale and ambient occlusion per preset (Low targets Intel Iris Xe).
            GraphicsQuality.ApplyPipeline(quality);
            ArtStyle.Apply(artStyle);
            Changed?.Invoke(this);
        }
    }
}
