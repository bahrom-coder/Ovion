using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ovion.Editor
{
    /// <summary>One place to find and edit every part of OVION's look (menu OVION ▸ Design ▸ Design Panel).</summary>
    public sealed class DesignPanel : EditorWindow
    {
        private Vector2 _scroll;

        public static void Open()
        {
            var w = GetWindow<DesignPanel>("OVION Design");
            w.minSize = new Vector2(320, 420);
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox(
                "The world, UI and hero are created by code. The Design Preview shows them in Edit mode " +
                "(Hierarchy ▸ ◆ Design Preview, not saved into the scene). Their look lives in the assets below: " +
                "edit them any time, also during Play — changes are kept.", MessageType.Info);

            EditorGUILayout.LabelField("Design Preview (Edit mode)", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                DesignPreview.Enabled = EditorGUILayout.ToggleLeft("Show the game in the Scene view", DesignPreview.Enabled);
                using (new EditorGUI.DisabledScope(!DesignPreview.IsBuilt))
                {
                    DesignPreview.ShowUI = EditorGUILayout.ToggleLeft("Show HUD in the Game view", DesignPreview.ShowUI);
                    float t = EditorGUILayout.Slider("Time of day", DesignPreview.TimeOfDay, 0f, 24f);
                    if (!Mathf.Approximately(t, DesignPreview.TimeOfDay)) DesignPreview.TimeOfDay = t;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Look at hero")) DesignPreview.FrameHero();
                        if (GUILayout.Button(DesignPreview.EditingUI ? "Done editing HUD" : "Edit HUD in Scene view")) DesignPreview.ToggleEditUI();
                    }
                }
                if (GUILayout.Button(DesignPreview.IsBuilt ? "Rebuild preview" : "Build preview")) DesignPreview.Rebuild();
                if (DesignPreview.IsBuilt) EditorGUILayout.LabelField(DesignPreview.Description, EditorStyles.wordWrappedMiniLabel);
            }

            if (GUILayout.Button("Create missing design assets", GUILayout.Height(26)))
                DesignTools.CreateMissing();

            Section("World look", "Biome ground, grass, flowers, tree and rock colours.");
            Row<WorldLook>(DesignAssets.WorldLookPath, ".asset");

            Section("Lighting", "Sky colours through the day, sun, moon, ambient light, fog, day length. Live in Play mode.");
            Row<LightingLook>(DesignAssets.LightingLookPath, ".asset");

            Section("Post-processing", "Bloom, colour grading, vignette — one profile per art style (Settings ▸ Art Style). Live in Play mode.");
            Row<VolumeProfile>(DesignAssets.PostAnimePath, ".asset", "Anime");
            Row<VolumeProfile>(DesignAssets.PostRealisticPath, ".asset", "Realistic");

            Section("UI / HUD", "Select objects under ◆ Design Preview ▸ UI (or OVION_Bootstrap ▸ UI in Play) and move, resize, " +
                                "recolour or switch them off. Each change is recorded here and applied on every start.");
            UIDesignRecorder.Enabled = EditorGUILayout.ToggleLeft("Record UI changes", UIDesignRecorder.Enabled);
            Row<UIDesign>(DesignAssets.UIDesignPath, ".asset");
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button("Select the game's UI (Play mode)"))
                {
                    var ui = Object.FindAnyObjectByType<UIDesignApplier>();
                    if (ui != null)
                    {
                        Selection.activeGameObject = ui.gameObject;
                        EditorGUIUtility.PingObject(ui.gameObject);
                    }
                }

            Section("Hero", "Prefab variant of Bahrom.fbx: change materials, scale or add objects (keep bone names). " +
                            "In the preview, edit the hero and use Overrides ▸ Apply All to keep it.");
            Row<GameObject>(DesignAssets.HeroPrefabPath, ".prefab");

            Section("Trees, rocks, plants", "Each Resource Node has 'Custom Meshes' / 'Custom Material' for your own models. " +
                                            "Export the generated ones to see them in the editor.");
            if (GUILayout.Button("Open Resource Nodes folder"))
                PingFolder("Assets/OVION/ScriptableObjects/ResourceNodes");
            if (GUILayout.Button("Export generated props as prefabs")) DesignTools.ExportProps();

            Section("Items, enemies, buildings, spells", "Already editable: assets in ScriptableObjects.");
            if (GUILayout.Button("Open ScriptableObjects folder")) PingFolder("Assets/OVION/ScriptableObjects");
            EditorGUILayout.EndScrollView();
        }

        private static void Section(string title, string help)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(help, EditorStyles.wordWrappedMiniLabel);
        }

        private static void Row<T>(string resourcePath, string ext, string label = null) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(DesignTools.AssetPath(resourcePath, ext));
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField(label ?? typeof(T).Name, asset, typeof(T), false);
                using (new EditorGUI.DisabledScope(asset == null))
                    if (GUILayout.Button("Edit", GUILayout.Width(50)))
                    {
                        if (asset is GameObject) AssetDatabase.OpenAsset(asset);
                        else Selection.activeObject = asset;
                    }
            }
            if (asset == null) EditorGUILayout.LabelField("   missing — press \"Create missing design assets\"", EditorStyles.miniLabel);
        }

        private static void PingFolder(string path)
        {
            var folder = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (folder == null) return;
            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }

        private void OnInspectorUpdate() => Repaint();
    }

    [CustomEditor(typeof(WorldLook))]
    public sealed class WorldLookEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("The Design Preview rebuilds a moment after each change. In Play mode press the button.", MessageType.None);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button("Rebuild world now (Play mode)", GUILayout.Height(24))) RebuildWorld();
            EditorGUILayout.Space(4);
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck() && !EditorApplication.isPlaying) DesignPreview.ScheduleWorldRebuild();
        }

        public static void RebuildWorld()
        {
            var streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null)
            {
                Debug.LogWarning("[OVION] No world is loaded — start or continue a game first.");
                return;
            }
            streamer.RebuildAll();
        }
    }

    [CustomEditor(typeof(LightingLook))]
    public sealed class LightingLookEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Live in Play mode and in the Design Preview (set its time of day in OVION ▸ Design ▸ Design Panel).", MessageType.None);
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck()) DesignPreview.ApplyLighting();
        }
    }

    [CustomEditor(typeof(UIDesign))]
    public sealed class UIDesignEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Recorded automatically when you change UI objects in Play mode. Untick 'Enabled' " +
                                    "on an entry to try the game's original layout, or delete the entry to undo it.", MessageType.None);
            var design = (UIDesign)target;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Re-apply now"))
                        foreach (var a in Object.FindObjectsByType<UIDesignApplier>()) a.ApplyAll(true);
                if (GUILayout.Button("Remove all") &&
                    EditorUtility.DisplayDialog("OVION Design", "Remove all recorded UI changes?", "Remove", "Cancel"))
                {
                    Undo.RecordObject(design, "Remove UI design entries");
                    design.entries.Clear();
                    EditorUtility.SetDirty(design);
                }
            }
            EditorGUILayout.Space(4);
            DrawDefaultInspector();
        }
    }
}
