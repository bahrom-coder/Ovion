using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ovion.Editor
{
    /// <summary>
    /// Shows the game in Edit mode: the world around your latest save (or a default seed), the sky and
    /// lighting, the hero and the HUD, under "◆ Design Preview" in the Hierarchy. Nothing of it is saved
    /// into the scene, and it is removed before Play so the game builds its own world as usual.
    ///
    /// It follows the design assets: lighting and post-processing change live, the world rebuilds shortly
    /// after a WorldLook edit, and UI objects you move / recolour in the preview are recorded into
    /// UIDesign exactly like in Play mode. The hero is a prefab instance of Design/Hero: change it and
    /// use Overrides ▸ Apply All to keep the change.
    /// </summary>
    [InitializeOnLoad]
    public static class DesignPreview
    {
        public const string RootName = "◆ Design Preview (not saved)";
        private const string DefaultSeed = "OVION";

        public static bool Enabled
        {
            get => EditorPrefs.GetBool("Ovion.DesignPreview", true);
            set
            {
                if (Enabled == value) return;
                EditorPrefs.SetBool("Ovion.DesignPreview", value);
                if (value) Rebuild(); else Remove();
            }
        }

        public static bool ShowUI
        {
            get => EditorPrefs.GetBool("Ovion.DesignPreview.UI", true);
            set
            {
                EditorPrefs.SetBool("Ovion.DesignPreview.UI", value);
                if (_ui != null) _ui.SetActive(value);
            }
        }

        public static float TimeOfDay
        {
            get => EditorPrefs.GetFloat("Ovion.DesignPreview.Time", 10f);
            set
            {
                EditorPrefs.SetFloat("Ovion.DesignPreview.Time", Mathf.Repeat(value, 24f));
                ApplyLighting();
            }
        }

        public static bool IsBuilt => _root != null;
        /// <summary>True while the preview is being built (the UI recorder ignores changes then).</summary>
        public static bool Building { get; private set; }
        public static string Description { get; private set; } = "";

        private static GameObject _root, _ui;
        private static WorldStreamer _streamer;
        private static DayNightCycle _dayNight;
        private static Volume _volume;
        private static Vector3 _focus;
        private static double _rebuildWorldAt = -1;
        private static bool _framed;

        static DesignPreview()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.sceneSaving += (scene, path) => Remove();
            EditorSceneManager.sceneSaved += scene => EditorApplication.delayCall += AutoBuild;
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += AutoBuild;
            EditorApplication.update += Tick;
            // After a script reload the old preview objects survive but our references do not: rebuild.
            EditorApplication.delayCall += AutoBuild;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Remove();
            else if (change == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += AutoBuild;
        }

        private static void AutoBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            RemoveStray();
            if (Enabled && UnityEngine.Object.FindAnyObjectByType<GameBootstrap>() != null)
            {
                Rebuild();
                // Open the Design panel once so the new tools are easy to find.
                if (IsBuilt && !EditorPrefs.GetBool("Ovion.DesignPanelShown", false))
                {
                    EditorPrefs.SetBool("Ovion.DesignPanelShown", true);
                    DesignPanel.Open();
                }
            }
        }

        private static void Tick()
        {
            if (_rebuildWorldAt > 0 && EditorApplication.timeSinceStartup >= _rebuildWorldAt)
            {
                _rebuildWorldAt = -1;
                RebuildWorld();
            }
        }

        /// <summary>Rebuilds the terrain and props a moment after the last WorldLook edit.</summary>
        public static void ScheduleWorldRebuild()
        {
            if (_root != null) _rebuildWorldAt = EditorApplication.timeSinceStartup + 0.6;
        }

        public static void RebuildWorld()
        {
            if (_streamer == null) return;
            try { _streamer.RebuildAll(); }
            catch (Exception e) { Debug.LogException(e); }
            SceneView.RepaintAll();
        }

        /// <summary>Re-applies the LightingLook and post-processing (cheap, called on every edit).</summary>
        public static void ApplyLighting()
        {
            if (_dayNight != null)
            {
                _dayNight.TimeOfDay = TimeOfDay;
                _dayNight.Apply();
            }
            if (_volume != null)
            {
                var design = DesignAssets.PostProfile(ArtStyle.IsRealistic);
                if (design != null) _volume.sharedProfile = design;
            }
            SceneView.RepaintAll();
        }

        public static void Remove()
        {
            _rebuildWorldAt = -1;
            if (EditingUI && SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.in2DMode = false;
            EditingUI = false;
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            RemoveStray();
            _root = _ui = null;
            _streamer = null;
            _dayNight = null;
            _volume = null;
            Services.Clear();
        }

        private static void RemoveStray()
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.transform.parent == null && go.name == RootName && !EditorUtility.IsPersistent(go))
                    UnityEngine.Object.DestroyImmediate(go);
        }

        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Remove();
            try
            {
                Building = true;
                EditorUtility.DisplayProgressBar("OVION Design Preview", "Generating the world…", 0.2f);
                Build();
            }
            catch (Exception e)
            {
                Debug.LogError("[OVION] Design preview failed: " + e);
                Remove();
            }
            finally
            {
                Building = false;
                EditorUtility.ClearProgressBar();
            }
        }

        private static void Build()
        {
            DesignAssets.Reload();
            var db = ContentDatabase.LoadOrCreateDefault();

            // The world of the most recent save, around where the player stands; a default seed otherwise.
            int seed = HashUtil.SeedFromText(DefaultSeed);
            int version = WorldGenVersions.Current;
            Vector3? playerPos = null;
            string from = $"seed \"{DefaultSeed}\"";
            try
            {
                string slot = SaveManager.MostRecentSlot();
                var save = slot != null ? SaveManager.Load(slot) : null;
                if (save != null && WorldGenVersions.IsSupported(save.worldGenVersion))
                {
                    seed = save.worldSeed;
                    version = save.worldGenVersion;
                    if (save.player != null && save.player.position != Vector3.zero) playerPos = save.player.position;
                    from = $"save \"{slot}\"";
                }
            }
            catch (Exception e) { Debug.LogWarning("[OVION] Design preview could not read the save: " + e.Message); }

            _root = new GameObject(RootName);
            var gen = new WorldGenerator(seed, version);
            Services.Clear();
            Services.Register(gen);
            Services.Register(new WorldState());

            var worldGo = new GameObject("World");
            worldGo.transform.SetParent(_root.transform, false);
            _streamer = worldGo.AddComponent<WorldStreamer>();
            _streamer.Initialize(gen, db != null ? db.resourceNodes : null);
            _streamer.ApplySettings(new GameSettings());
            Services.Register(_streamer);
            _focus = playerPos ?? gen.FindSpawnPoint();
            var focusGo = new GameObject("Focus");
            focusGo.transform.SetParent(_root.transform, false);
            focusGo.transform.position = _focus;
            _streamer.Focus = focusGo.transform;
            EditorUtility.DisplayProgressBar("OVION Design Preview", "Growing forests…", 0.45f);
            _streamer.LoadImmediate(_focus, 2);
            EditorUtility.DisplayProgressBar("OVION Design Preview", "Painting distant horizons…", 0.65f);
            _streamer.LoadFarImmediate(_focus);

            var water = WaterSystem.Create(gen.SeaLevel);
            water.transform.SetParent(_root.transform, true);
            water.transform.position = new Vector3(_focus.x, water.transform.position.y, _focus.z);
            water.SetFarExtent(_streamer.FarEnabled ? _streamer.VisibleDistance + 300f : 0f);
            TryAdd(() => FloatingIslands.Create(gen, db).transform);
            TryAdd(() => SkyLandmarks.Create(gen).transform);

            // Sky, sun, fog and post-processing, driven by LightingLook and the PostAnime/PostRealistic profiles.
            EditorUtility.DisplayProgressBar("OVION Design Preview", "Lighting…", 0.8f);
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(_root.transform, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            _dayNight = DayNightCycle.Create(sun);
            _dayNight.transform.SetParent(_root.transform, true);
            _dayNight.Paused = true;
            _dayNight.BaseFogDensity = _streamer.FarEnabled ? DayNightCycle.FogDensityFor(_streamer.VisibleDistance) : 0.0045f;
            _dayNight.FogFadeDistance = _streamer.FarEnabled ? _streamer.VisibleDistance : 0f;
            _dayNight.SeaLevelForFog = gen.SeaLevel;
            var volGo = new GameObject("PostProcessing");
            volGo.transform.SetParent(_root.transform, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.sharedProfile = DesignAssets.PostProfile(ArtStyle.IsRealistic) ?? GameBootstrap.CreateBuiltInProfile();
            ApplyLighting();

            // The hero, as an editable instance of Design/Hero.prefab.
            var heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DesignTools.AssetPath(DesignAssets.HeroPrefabPath, ".prefab"));
            if (heroPrefab != null)
            {
                var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, _root.transform);
                float ground = Mathf.Max(gen.GetHeight(_focus.x, _focus.z), gen.SeaLevel);
                if (Physics.Raycast(new Vector3(_focus.x, 600f, _focus.z), Vector3.down, out var hit, 1200f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                    ground = hit.point.y;
                hero.transform.position = new Vector3(_focus.x, ground, _focus.z);
                _focus = hero.transform.position;
            }

            // A camera behind the hero, like the game's, so the Game view shows the game with its HUD.
            var camGo = new GameObject("Preview Camera");
            camGo.transform.SetParent(_root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = Mathf.Max(450f, _streamer.VisibleDistance + 250f);
            cam.clearFlags = CameraClearFlags.Skybox;
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            Quaternion camRot = Quaternion.Euler(14f, 30f, 0f);
            camGo.transform.SetPositionAndRotation(_focus + Vector3.up * 1.6f - camRot * Vector3.forward * 7f, camRot);

            // The HUD, built by the game's own UI code, with the recorded UIDesign applied.
            EditorUtility.DisplayProgressBar("OVION Design Preview", "Building the HUD…", 0.9f);
            try
            {
                _ui = new GameObject("UI");
                _ui.transform.SetParent(_root.transform, false);
                var ui = _ui.AddComponent<UIManager>();
                ui.Initialize(null);
                var hud = _ui.transform.Find("HUD");
                if (hud != null) hud.gameObject.SetActive(true);
                _ui.AddComponent<UIDesignApplier>().Initialize(DesignAssets.UI);
                _ui.SetActive(ShowUI);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OVION] Design preview: the HUD could not be built in Edit mode: " + e.Message);
                if (_ui != null) UnityEngine.Object.DestroyImmediate(_ui);
                _ui = null;
            }

            foreach (var t in _root.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags |= HideFlags.DontSave;
            // A screen-space canvas covers the 3D Scene view as a huge plane: show it in the Game view only.
            if (_ui != null) SceneVisibilityManager.instance.Hide(_ui, true);
            Description = $"World from {from} at ({_focus.x:0}, {_focus.y:0}, {_focus.z:0}), {_streamer.LoadedChunkCount} chunks.";

            if (!_framed && SceneView.lastActiveSceneView != null)
            {
                _framed = true;
                FrameHero();
            }
            SceneView.RepaintAll();
        }

        private static void TryAdd(Func<Transform> create)
        {
            try { create().SetParent(_root.transform, true); }
            catch (Exception e) { Debug.LogWarning("[OVION] Design preview: " + e.Message); }
        }

        /// <summary>Points the Scene view at the hero, looking over the landscape.</summary>
        public static void FrameHero()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null || _root == null) return;
            sv.LookAt(_focus + Vector3.up * 1.6f, Quaternion.Euler(12f, 30f, 0f), 9f);
            sv.Repaint();
        }

        public static bool EditingUI { get; private set; }

        /// <summary>
        /// Switches the Scene view to 2D on the HUD so its elements can be dragged and resized with the
        /// Rect tool; every change is recorded into UIDesign. Call again to return to the 3D world.
        /// </summary>
        public static void ToggleEditUI()
        {
            var sv = SceneView.lastActiveSceneView;
            if (_ui == null || sv == null) return;
            EditingUI = !EditingUI;
            if (EditingUI)
            {
                ShowUI = true;
                SceneVisibilityManager.instance.Show(_ui, true);
                sv.in2DMode = true;
                var hud = _ui.transform.Find("HUD");
                Selection.activeGameObject = hud != null ? hud.gameObject : _ui;
                sv.FrameSelected();
                Tools.current = Tool.Rect;
            }
            else
            {
                SceneVisibilityManager.instance.Hide(_ui, true);
                sv.in2DMode = false;
                Selection.activeGameObject = null;
                FrameHero();
            }
            sv.Repaint();
        }
    }
}
