using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ovion
{
    /// <summary>
    /// Entry point placed in OVION_Main.unity. Creates the persistent systems (camera, light, audio,
    /// VFX, ticks, UI), loads content and settings, shows the main menu and starts/ends sessions.
    ///
    /// Command line options (useful for automated testing):
    ///   -ovion-autostart [seed]      start a new game immediately
    ///   -ovion-continue              continue the most recent save
    ///   -ovion-time HOUR             set the time of day after loading
    ///   -ovion-screenshot PATH       capture a screenshot a few seconds after loading
    ///   -ovion-quit-after SECONDS    quit automatically
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        public GameSettings Settings { get; private set; }
        public Camera MainCamera { get; private set; }
        public Light Sun { get; private set; }
        public GameState State { get; private set; } = GameState.MainMenu;
        public bool IsLoading => State == GameState.Loading;

        private Volume _volume;
        private Volume _qualityVolume;
        private VolumeProfile _builtInProfile;
        private float _menuOrbit;
        private DayNightCycle _menuSky;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Application.runInBackground = true;
            Services.Clear();

            ContentDatabase.LoadOrCreateDefault();
            DesignAssets.Preload();
            Settings = GameSettings.Load();

            gameObject.AddComponent<TickManager>();
            gameObject.AddComponent<AudioService>();
            AmbientAudio.Create(transform);
            VfxSystem.Create(transform);
            CreateCameraAndLight();
            CreatePostProcessing();

            var uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform, false);
            var ui = uiGo.AddComponent<UIManager>();
            ui.Initialize(this);
            // Designer tweaks to the code-built UI (Resources/OVION/Design/UIDesign, recorded in Play mode).
            uiGo.AddComponent<UIDesignApplier>().Initialize(DesignAssets.UI);

            GameSettings.Changed += OnSettingsChanged;
            Settings.Apply();
            SetMenuMode();
        }

        private void Start()
        {
            ProcessCommandLine();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
            if (Instance == this) Instance = null;
        }

        private void CreateCameraAndLight()
        {
            MainCamera = Camera.main;
            if (MainCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                MainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            MainCamera.transform.SetParent(transform, false);
            MainCamera.nearClipPlane = 0.15f;
            MainCamera.farClipPlane = 450f;
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            var data = MainCamera.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(transform, false);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.shadows = LightShadows.Soft;
            Sun.intensity = 1.2f;
            Sun.color = new Color(1f, 0.96f, 0.88f);
            sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.sun = Sun;
            var sky = MaterialLibrary.Sky;
            if (sky != null) RenderSettings.skybox = sky;
            // Sensible sky/haze globals for the main menu, before a session's DayNightCycle drives them.
            Shader.SetGlobalColor("_OvionFogColor", new Color(0.72f, 0.86f, 1f));
            Shader.SetGlobalColor("_OvionFogSunColor", new Color(1f, 0.93f, 0.8f));
            Shader.SetGlobalVector("_OvionFogParams", new Vector4(0.0045f, 0.012f, 0f, 0f));
            Shader.SetGlobalVector("_OvionSunDirection", -sunGo.transform.forward);
            Shader.SetGlobalFloat("_OvionDaylight", 1f);
            Shader.SetGlobalFloat("_OvionCloudCoverage", 0.18f);
        }

        /// <summary>
        /// Global post-processing: filmic ACES tonemapping with exposure and grading tuned for the anime
        /// palette (cool shadows, warm highlights), soft bloom, vignette and, on Ultra, a subtle distance
        /// blur. The look comes from the editable profiles Resources/OVION/Design/PostAnime and PostRealistic
        /// when they exist (edit them in the Inspector, also during Play); otherwise from the built-in
        /// profile below. Effects a graphics preset disables are switched off by a second, higher-priority
        /// volume, so the design profiles themselves are never modified by code.
        /// </summary>
        private void CreatePostProcessing()
        {
            var go = new GameObject("PostProcessing");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _builtInProfile = CreateBuiltInProfile();
            _volume.sharedProfile = _builtInProfile;

            var q = new GameObject("PostProcessing (quality limits)");
            q.transform.SetParent(transform, false);
            _qualityVolume = q.AddComponent<Volume>();
            _qualityVolume.isGlobal = true;
            _qualityVolume.priority = 100f;
            _qualityVolume.sharedProfile = GraphicsQuality.CreateLimitsProfile();
        }

        /// <summary>The post-processing look the game shipped with (used when no design profile exists).</summary>
        public static VolumeProfile CreateBuiltInProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Built-in post-processing";

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0f);
            color.contrast.Override(18f);
            color.saturation.Override(28f);

            var white = profile.Add<WhiteBalance>(true);
            white.temperature.Override(4f);

            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.93f, 0.97f, 1.08f, 0f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.01f, 0.95f, 0f));

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.95f, 0.9f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);

            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(180f);
            dof.gaussianEnd.Override(900f);
            dof.gaussianMaxRadius.Override(0.8f);
            dof.highQualitySampling.Override(true);
            return profile;
        }

        private void OnSettingsChanged(GameSettings s)
        {
            if (_volume != null)
            {
                _volume.enabled = true;
                var design = DesignAssets.PostProfile(ArtStyle.IsRealistic);
                if (design != null) _volume.sharedProfile = design;
                else
                {
                    _volume.sharedProfile = _builtInProfile;
                    ArtStyle.ApplyGrading(_builtInProfile);
                }
            }
            if (_qualityVolume != null) GraphicsQuality.ApplyPost(_qualityVolume.sharedProfile, s.quality);
            GraphicsQuality.ApplyCamera(MainCamera, s.quality);
        }

        public void SaveSettings()
        {
            Settings.Save();
            Settings.Apply();
        }

        // ------------------------------------------------------------------ State changes
        private void SetMenuMode()
        {
            State = GameState.MainMenu;
            Time.timeScale = 1f;
            InputReader.GameplayEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MainCamera.transform.position = new Vector3(0, 40, -60);
            MainCamera.transform.rotation = Quaternion.Euler(15f, 0, 0);
            if (Sun != null)
            {
                Sun.intensity = 1.1f;
                Sun.transform.rotation = Quaternion.Euler(25f, -35f, 0f);
            }
            // Moonlit blue-violet night sky behind the menu, as on the concept board's title screen.
            if (_menuSky == null && DayNightCycle.Instance == null)
            {
                _menuSky = DayNightCycle.Create(Sun);
                _menuSky.Paused = true;
                _menuSky.TimeOfDay = 21.3f;
                _menuSky.Apply();
            }
            RenderSettings.fog = false;
            UIManager.Instance?.ShowMainMenu();
        }

        public void StartNewGame(string seedText)
        {
            if (State == GameState.Loading) return;
            StartCoroutine(LoadRoutine(seedText, null));
        }

        public bool ContinueGame()
        {
            string slot = SaveManager.MostRecentSlot();
            return slot != null && LoadGame(slot);
        }

        public bool LoadGame(string slot)
        {
            if (State == GameState.Loading) return false;
            var data = SaveManager.Load(slot);
            if (data == null)
            {
                GameEvents.Notify("Could not load that save.", GameEvents.BadColor);
                return false;
            }
            StartCoroutine(LoadRoutine(data.seedText, data));
            return true;
        }

        private IEnumerator LoadRoutine(string seedText, SaveData save)
        {
            State = GameState.Loading;
            Time.timeScale = 1f;
            InputReader.GameplayEnabled = false;
            var ui = UIManager.Instance;
            ui?.ShowLoading(0f, "Preparing…");
            yield return null;
            if (GameSession.Instance != null) GameSession.Instance.Shutdown();
            if (_menuSky != null)
            {
                DestroyImmediate(_menuSky.gameObject);
                _menuSky = null;
            }
            GameSession session = null;
            yield return GameSession.Create(seedText, save, MainCamera, Sun,
                (p, msg) => ui?.ShowLoading(p, msg),
                s => session = s);
            if (session == null)
            {
                SetMenuMode();
                yield break;
            }
            Settings.Apply();
            ui?.ShowGameplay(session);
            State = GameState.Playing;
            SetGameplayInput(true);
            ApplyCommandLineTime();
        }

        public void ReturnToMenu(bool autosave)
        {
            if (GameSession.Instance != null)
            {
                if (autosave) GameSession.Instance.SaveTo(SaveManager.AutoSlot, true);
                GameSession.Instance.Shutdown();
            }
            SetMenuMode();
        }

        public void SetPaused(bool paused)
        {
            if (State != GameState.Playing && State != GameState.Paused) return;
            State = paused ? GameState.Paused : GameState.Playing;
            Time.timeScale = paused ? 0f : 1f;
        }

        /// <summary>Locks the cursor and enables gameplay input (false when a menu is open).</summary>
        public void SetGameplayInput(bool enabled)
        {
            InputReader.GameplayEnabled = enabled;
            Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !enabled;
        }

        public void Quit()
        {
            if (GameSession.Instance != null) GameSession.Instance.SaveTo(SaveManager.AutoSlot, true);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            if (State == GameState.MainMenu && MainCamera != null)
            {
                // Slow drifting camera behind the menu.
                _menuOrbit += Time.unscaledDeltaTime * 3f;
                MainCamera.transform.rotation = Quaternion.Euler(-14f + Mathf.Sin(_menuOrbit * 0.05f) * 4f, _menuOrbit, 0f);
            }
            if (State == GameState.Playing || State == GameState.Paused)
            {
                if (InputReader.UIPressed(GameAction.QuickSave) && State == GameState.Playing) GameSession.Instance?.SaveTo("slot1");
                if (InputReader.UIPressed(GameAction.QuickLoad) && SaveManager.Exists("slot1")) LoadGame("slot1");
            }
        }

        // ------------------------------------------------------------------ Automation
        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) return args[i + 1];
                return string.Empty;
            }
            return null;
        }

        private void ProcessCommandLine()
        {
            string quit = Arg("-ovion-quit-after");
            if (!string.IsNullOrEmpty(quit) && float.TryParse(quit, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float secs))
                StartCoroutine(QuitAfter(secs));
            // -ovion-quality 0..3 and -ovion-style 0..1 override graphics for this run (not saved).
            string q = Arg("-ovion-quality"), st = Arg("-ovion-style");
            bool changed = false;
            if (!string.IsNullOrEmpty(q) && int.TryParse(q, out int quality)) { Settings.quality = quality; changed = true; }
            if (!string.IsNullOrEmpty(st) && int.TryParse(st, out int style)) { Settings.artStyle = style; changed = true; }
            if (changed) Settings.Apply();
            string shot = Arg("-ovion-screenshot");
            if (!string.IsNullOrEmpty(shot)) StartCoroutine(ScreenshotRoutine(shot));
            if (Arg("-ovion-continue") != null && ContinueGame()) return;
            string seed = Arg("-ovion-autostart");
            if (seed != null) StartNewGame(seed);
        }

        private void ApplyCommandLineTime()
        {
            string t = Arg("-ovion-time");
            if (!string.IsNullOrEmpty(t) && float.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hour) && DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.TimeOfDay = Mathf.Repeat(hour, 24f);
                DayNightCycle.Instance.Apply();
            }
        }

        private IEnumerator QuitAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Application.Quit();
        }

        private IEnumerator ScreenshotRoutine(string path)
        {
            // Wait for the session (if any) and a few seconds of streaming/settling.
            float waited = 0f;
            while ((State == GameState.Loading || (Arg("-ovion-autostart") != null && State == GameState.MainMenu)) && waited < 60f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            // -ovion-pitch / -ovion-yaw aim the camera (e.g. a low pitch to show the horizon).
            var rig = GameSession.Instance != null ? GameSession.Instance.CameraRig : null;
            string pitch = Arg("-ovion-pitch"), yaw = Arg("-ovion-yaw"), dist = Arg("-ovion-dist");
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (rig != null && !string.IsNullOrEmpty(pitch) && float.TryParse(pitch, System.Globalization.NumberStyles.Float, inv, out float pv)) rig.Pitch = pv;
            if (rig != null && !string.IsNullOrEmpty(yaw) && float.TryParse(yaw, System.Globalization.NumberStyles.Float, inv, out float yv)) rig.Yaw = yv;
            if (rig != null && !string.IsNullOrEmpty(dist) && float.TryParse(dist, System.Globalization.NumberStyles.Float, inv, out float dv)) rig.SetDistance(dv);
            // -ovion-open inventory|crafting|spells|settings opens a window for the shot.
            string open = Arg("-ovion-open");
            if (!string.IsNullOrEmpty(open)) UIManager.Instance?.OpenByName(open);
            yield return new WaitForSecondsRealtime(4f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[OVION] Screenshot saved to " + path);
        }
    }
}
