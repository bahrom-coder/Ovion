using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ovion.Editor
{
    /// <summary>
    /// One-click project configuration (menu OVION ▸ Setup Project, or -executeMethod
    /// Ovion.Editor.ProjectSetup.RunBatch). Idempotent: safe to run repeatedly.
    ///  • Creates and assigns an integrated-GPU friendly URP asset to Graphics and every Quality level
    ///  • Switches the active input handler to the Input System package
    ///  • Adds the OVION shaders to "Always Included Shaders"
    ///  • Serialises DefaultContent into editable ScriptableObject assets + the ContentDatabase
    ///  • Sets player settings (product name, resolution, linear colour space)
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        private const string SettingsDir = "Assets/OVION/Settings";
        private const string UrpPath = SettingsDir + "/OVION_URP.asset";
        private const string RendererPath = SettingsDir + "/OVION_URP_Renderer.asset";
        private const string ContentDir = "Assets/OVION/ScriptableObjects";
        private const string DatabasePath = "Assets/OVION/Resources/OVION/ContentDatabase.asset";

        static ProjectSetup()
        {
            // First open of the project: configure automatically so Play works immediately.
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (GraphicsSettings.defaultRenderPipeline == null)
                {
                    Debug.Log("[OVION] No render pipeline assigned – running OVION project setup.");
                    Setup();
                }
            };
        }

        [MenuItem("OVION/Setup Project", priority = 0)]
        public static void Setup()
        {
            EnsureFolder(SettingsDir);
            var urp = CreateOrLoadUrp();
            EnsureRenderFeatures();
            AssignPipeline(urp);
            ConfigureInput();
            ConfigurePlayer();
            AddAlwaysIncludedShaders();
            GenerateContentAssets(false);
            SyncMissingContent();
            SyncContentBiomes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[OVION] Project setup complete.");
        }

        /// <summary>Batch-mode entry point.</summary>
        public static void RunBatch()
        {
            Setup();
            EditorApplication.Exit(0);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static UniversalRenderPipelineAsset CreateOrLoadUrp()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            if (urp == null)
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, UrpPath);
            }
            // Integrated-GPU friendly defaults (Intel Iris Xe class hardware).
            urp.shadowDistance = 80f;
            urp.shadowCascadeCount = 2;
            urp.supportsHDR = true;
            urp.msaaSampleCount = 1;
            urp.renderScale = 1f;
            urp.maxAdditionalLightsCount = 4;
            var so = new SerializedObject(urp);
            SetInt(so, "m_MainLightShadowmapResolution", 2048);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetInt(so, "m_AdditionalLightsRenderingMode", 1); // per pixel
            SetBool(so, "m_AdditionalLightShadowsSupported", false);
            SetBool(so, "m_RequireDepthTexture", false);
            SetBool(so, "m_RequireOpaqueTexture", false);
            SetBool(so, "m_SupportsTerrainHoles", false);
            SetInt(so, "m_ColorGradingMode", 1); // HDR grading: grade before tonemapping, no clipped highlights
            SetInt(so, "m_ColorGradingLutSize", 32);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            return urp;
        }

        private const string FeatureRefsPath = "Assets/OVION/Resources/OVION/RenderFeatures.asset";

        /// <summary>
        /// Adds screen-space ambient occlusion to the OVION renderer (once) and records it in a Resources
        /// asset so the runtime quality presets can switch it on (High/Ultra) or off (Low/Medium).
        /// </summary>
        public static void EnsureRenderFeatures()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null) return;
            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (var f in renderer.rendererFeatures)
                if (f is ScreenSpaceAmbientOcclusion found) ssao = found;
            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "OVION SSAO";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                var rso = new SerializedObject(renderer);
                var list = rso.FindProperty("m_RendererFeatures");
                var map = rso.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ssao;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                rso.ApplyModifiedPropertiesWithoutUndo();
            }
            // Soft, wide contact shadows that suit the cel-shaded look; half resolution for speed.
            var sso = new SerializedObject(ssao);
            SetEnum(sso, "m_Settings.Source", 1);          // DepthNormals (needs the toon DepthNormals pass)
            SetEnum(sso, "m_Settings.NormalSamples", 1);   // Medium
            SetFloat(sso, "m_Settings.Intensity", 1.4f);
            SetFloat(sso, "m_Settings.DirectLightingStrength", 0.2f);
            SetFloat(sso, "m_Settings.Radius", 0.45f);
            SetFloat(sso, "m_Settings.Falloff", 120f);
            SetBool(sso, "m_Settings.Downsample", true);
            SetBool(sso, "m_Settings.AfterOpaque", false);
            sso.ApplyModifiedPropertiesWithoutUndo();
            ssao.SetActive(true);
            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(renderer);

            EnsureFolder("Assets/OVION/Resources/OVION");
            var refs = AssetDatabase.LoadAssetAtPath<RenderFeatureRefs>(FeatureRefsPath);
            if (refs == null)
            {
                refs = ScriptableObject.CreateInstance<RenderFeatureRefs>();
                AssetDatabase.CreateAsset(refs, FeatureRefsPath);
            }
            refs.ambientOcclusion = ssao;
            refs.sharpen = EnsureSharpen(renderer);
            EditorUtility.SetDirty(refs);
            AssetDatabase.SaveAssets();
        }

        private const string SharpenMaterialPath = "Assets/OVION/Resources/OVION/Materials/OvionSharpen.mat";

        /// <summary>
        /// Full-screen contrast-adaptive sharpen after post-processing (Ovion/Sharpen). Its strength is the
        /// global _OvionSharpness, set by each graphics preset.
        /// </summary>
        private static ScriptableRendererFeature EnsureSharpen(UniversalRendererData renderer)
        {
            var shader = Shader.Find("Ovion/Sharpen");
            if (shader == null) { Debug.LogWarning("[OVION] Ovion/Sharpen shader not found"); return null; }
            EnsureFolder("Assets/OVION/Resources/OVION/Materials");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SharpenMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "OvionSharpen" };
                AssetDatabase.CreateAsset(mat, SharpenMaterialPath);
            }
            FullScreenPassRendererFeature feature = null;
            foreach (var f in renderer.rendererFeatures)
                if (f is FullScreenPassRendererFeature fs && fs.name == "OVION Sharpen") feature = fs;
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "OVION Sharpen";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                var rso = new SerializedObject(renderer);
                var list = rso.FindProperty("m_RendererFeatures");
                var map = rso.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                rso.ApplyModifiedPropertiesWithoutUndo();
            }
            feature.passMaterial = mat;
            feature.passIndex = 0;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.None;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(renderer);
            return feature;
        }

        private static void SetFloat(SerializedObject so, string name, float v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = v;
            else Debug.LogWarning($"[OVION] Setting '{name}' not found on {so.targetObject.GetType().Name}");
        }

        private static void SetEnum(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.enumValueIndex = v;
            else Debug.LogWarning($"[OVION] Setting '{name}' not found on {so.targetObject.GetType().Name}");
        }

        private static void SetInt(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = v;
        }

        private static void SetBool(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = v;
        }

        private static void AssignPipeline(RenderPipelineAsset urp)
        {
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        private static void ConfigureInput()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var p = so.FindProperty("activeInputHandler");
            if (p != null && p.intValue != 1)
            {
                p.intValue = 1; // Input System package (new). OVION's InputReader also supports the legacy manager.
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[OVION] Active input handling set to the Input System package (takes effect after an editor restart).");
            }
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "OVION Team";
            PlayerSettings.productName = "OVION";
            PlayerSettings.bundleVersion = OvionVersion.Game;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
        }

        private static void AddAlwaysIncludedShaders()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs == null || gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;
            string[] names = { "Ovion/Toon", "Ovion/ToonOutline", "Ovion/HeroToonOutline", "Ovion/Water", "Ovion/Particle", "Ovion/Ghost", "Ovion/Sky" };
            foreach (var n in names)
            {
                var shader = Shader.Find(n);
                if (shader == null) continue;
                bool present = false;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader) present = true;
                if (present) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("OVION/Content/Regenerate Content Assets (overwrite)", priority = 20)]
        public static void RegenerateContent() => GenerateContentAssets(true);

        /// <summary>Writes the default content as individual ScriptableObject assets plus a database referencing them.</summary>
        public static void GenerateContentAssets(bool overwrite)
        {
            var existing = AssetDatabase.LoadAssetAtPath<ContentDatabase>(DatabasePath);
            if (existing != null && existing.items.Count > 0 && !overwrite) return;
            EnsureFolder(ContentDir);
            EnsureFolder("Assets/OVION/Resources/OVION");
            var src = DefaultContent.Build();
            var db = ScriptableObject.CreateInstance<ContentDatabase>();
            Save(src.items, "Items", db.items);
            Save(src.recipes, "Recipes", db.recipes);
            Save(src.spells, "Spells", db.spells);
            Save(src.enemies, "Enemies", db.enemies);
            Save(src.animals, "Animals", db.animals);
            Save(src.buildingPieces, "BuildingPieces", db.buildingPieces);
            Save(src.resourceNodes, "ResourceNodes", db.resourceNodes);
            Save(src.npcs, "NPCs", db.npcs);
            Save(src.quests, "Quests", db.quests);
            Save(src.mounts, "Mounts", db.mounts);
            if (existing != null) AssetDatabase.DeleteAsset(DatabasePath);
            AssetDatabase.CreateAsset(db, DatabasePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[OVION] Content assets generated: {db.items.Count} items, {db.recipes.Count} recipes, {db.spells.Count} spells.");
        }

        /// <summary>
        /// Adds any items, recipes, spells, creatures, pieces, nodes, NPCs, quests or mounts present in
        /// DefaultContent that are missing from ContentDatabase.asset without overwriting edited assets.
        /// </summary>
        [MenuItem("OVION/Content/Sync Missing Content Assets", priority = 21)]
        public static int SyncMissingContent()
        {
            var db = AssetDatabase.LoadAssetAtPath<ContentDatabase>(DatabasePath);
            if (db == null) return 0;
            var src = DefaultContent.Build();
            int added = 0;
            try
            {
                added += MergeMissing(db.items, src.items, "Items", d => d.id);
                added += MergeMissing(db.recipes, src.recipes, "Recipes", d => d.id);
                added += MergeMissing(db.spells, src.spells, "Spells", d => d.id);
                added += MergeMissing(db.enemies, src.enemies, "Enemies", d => d.id);
                added += MergeMissing(db.animals, src.animals, "Animals", d => d.id);
                added += MergeMissing(db.buildingPieces, src.buildingPieces, "BuildingPieces", d => d.id);
                added += MergeMissing(db.resourceNodes, src.resourceNodes, "ResourceNodes", d => d.id);
                added += MergeMissing(db.npcs, src.npcs, "NPCs", d => d.id);
                added += MergeMissing(db.quests, src.quests, "Quests", d => d.id);
                added += MergeMissing(db.mounts, src.mounts, "Mounts", d => d.id);
            }
            finally
            {
                Object.DestroyImmediate(src);
            }
            if (added > 0)
            {
                EditorUtility.SetDirty(db);
                AssetDatabase.SaveAssets();
                Debug.Log($"[OVION] Added {added} missing content assets to ContentDatabase.");
            }
            return added;
        }

        private static int MergeMissing<T>(System.Collections.Generic.List<T> target, System.Collections.Generic.List<T> source,
            string folder, System.Func<T, string> getId) where T : ScriptableObject
        {
            var known = new System.Collections.Generic.HashSet<string>();
            foreach (var t in target)
            {
                if (t == null) continue;
                string id = getId(t);
                if (!string.IsNullOrEmpty(id)) known.Add(id);
            }
            string dir = ContentDir + "/" + folder;
            int added = 0;
            foreach (var s in source)
            {
                if (s == null) continue;
                string id = getId(s);
                if (string.IsNullOrEmpty(id) || known.Contains(id))
                {
                    Object.DestroyImmediate(s);
                    continue;
                }
                EnsureFolder(dir);
                string path = $"{dir}/{s.name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<T>(path);
                if (existing != null)
                {
                    Object.DestroyImmediate(s);
                    target.Add(existing);
                }
                else
                {
                    AssetDatabase.CreateAsset(s, path);
                    target.Add(s);
                }
                known.Add(id);
                added++;
            }
            return added;
        }

        /// <summary>
        /// Adds biomes that DefaultContent assigns but existing content assets lack (for example the
        /// biomes added in V2), so saved/edited assets pick them up. Never removes anything.
        /// Returns the number of assets changed.
        /// </summary>
        public static int SyncContentBiomes()
        {
            var db = AssetDatabase.LoadAssetAtPath<ContentDatabase>(DatabasePath);
            if (db == null) return 0;
            var src = DefaultContent.Build();
            int changed = 0;
            try
            {
                changed += MergeBiomes(db.resourceNodes, src.resourceNodes, d => d.id, d => d.biomes);
                changed += MergeBiomes(db.enemies, src.enemies, d => d.id, d => d.biomes);
                changed += MergeBiomes(db.animals, src.animals, d => d.id, d => d.biomes);
            }
            finally
            {
                // DefaultContent.Build creates throwaway instances; do not leak them into the editor.
                foreach (var o in src.resourceNodes) Object.DestroyImmediate(o);
                foreach (var o in src.enemies) Object.DestroyImmediate(o);
                foreach (var o in src.animals) Object.DestroyImmediate(o);
                foreach (var o in src.items) Object.DestroyImmediate(o);
                foreach (var o in src.recipes) Object.DestroyImmediate(o);
                foreach (var o in src.spells) Object.DestroyImmediate(o);
                foreach (var o in src.buildingPieces) Object.DestroyImmediate(o);
                foreach (var o in src.npcs) Object.DestroyImmediate(o);
                foreach (var o in src.quests) Object.DestroyImmediate(o);
                foreach (var o in src.mounts) Object.DestroyImmediate(o);
                Object.DestroyImmediate(src);
            }
            if (changed > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[OVION] Added new biomes to {changed} content assets.");
            }
            return changed;
        }

        private static int MergeBiomes<T>(System.Collections.Generic.List<T> target, System.Collections.Generic.List<T> source,
            System.Func<T, string> id, System.Func<T, System.Collections.Generic.List<Biome>> biomes) where T : ScriptableObject
        {
            int changed = 0;
            foreach (var t in target)
            {
                if (t == null) continue;
                var s = source.Find(x => id(x) == id(t));
                if (s == null) continue;
                var have = biomes(t);
                bool dirty = false;
                foreach (var b in biomes(s))
                {
                    if (have.Contains(b)) continue;
                    have.Add(b);
                    dirty = true;
                }
                if (!dirty) continue;
                EditorUtility.SetDirty(t);
                changed++;
            }
            return changed;
        }

        private static void Save<T>(System.Collections.Generic.List<T> source, string folder, System.Collections.Generic.List<T> target) where T : ScriptableObject
        {
            string dir = ContentDir + "/" + folder;
            EnsureFolder(dir);
            foreach (var asset in source)
            {
                string path = $"{dir}/{asset.name}.asset";
                var old = AssetDatabase.LoadAssetAtPath<T>(path);
                if (old != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(asset, path);
                target.Add(asset);
            }
        }
    }
}
