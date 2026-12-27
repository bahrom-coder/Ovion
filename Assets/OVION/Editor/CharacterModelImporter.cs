using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ovion.Editor
{
    /// <summary>
    /// Import rules for character models under Assets/OVION/Resources/OVION/Characters (e.g. Bahrom.fbx,
    /// Bahrom_Anims.fbx, Villager.fbx):
    ///  • Bahrom.fbx imports as a Humanoid rig with an avatar created from the model (no baked clips)
    ///  • Bahrom_Anims.fbx under .../Animations/ copies Bahrom.fbx's Humanoid avatar and imports split clips
    ///  • NPC Villager.fbx imports as Generic rig with Idle / Walk / Talk clips and ToonOutline materials
    ///  • &lt;Model&gt;_materials.json rebuilds URP/Lit materials where present
    /// </summary>
    public sealed class CharacterModelImporter : AssetPostprocessor
    {
        private const string Root = "Assets/OVION/Resources/OVION/Characters/";
        private const string HeroFbxPath = "Assets/OVION/Resources/OVION/Characters/Bahrom/Bahrom.fbx";

        [Serializable]
        private sealed class MaterialEntry
        {
            public string name, baseMap, normalMap, metallicMap, emissionMap;
            public float[] baseColor, emissionColor;
            public float metallic, smoothness, normalScale = 1f, emissionIntensity;
        }

        [Serializable]
        private sealed class Manifest { public MaterialEntry[] materials; }

        private static bool IsCharacterAsset(string path) => path.Replace('\\', '/').StartsWith(Root, StringComparison.Ordinal);
        private static bool IsAnimBank(string path) => path.Replace('\\', '/').Contains("/Animations/");
        private static bool IsNpcAsset(string path) => path.Replace('\\', '/').StartsWith(Root + "NPC/", StringComparison.Ordinal);

        private void OnPreprocessTexture()
        {
            if (!IsCharacterAsset(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            if (!ti.importSettingsMissing) return;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            if (n.EndsWith("_Normal", StringComparison.Ordinal)) ti.textureType = TextureImporterType.NormalMap;
            else if (n.EndsWith("_MS", StringComparison.Ordinal)) ti.sRGBTexture = false;
            ti.maxTextureSize = 2048;
        }

        private void OnPreprocessModel()
        {
            if (!IsCharacterAsset(assetPath)) return;
            var mi = (ModelImporter)assetImporter;

            if (IsAnimBank(assetPath))
            {
                if (!mi.importSettingsMissing) return;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.bakeAxisConversion = true;
                mi.importAnimation = true;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                return;
            }

            if (IsNpcAsset(assetPath))
            {
                if (!mi.importSettingsMissing) return;
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.bakeAxisConversion = true;
                mi.importAnimation = true;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                return;
            }

            // The textures must be imported before materials are built from the manifest.
            string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string texDir = dir + "/Textures";
            if (Directory.Exists(texDir))
                foreach (var tex in Directory.GetFiles(texDir, "*.png"))
                    context.DependsOnArtifact(tex.Replace('\\', '/'));
            string manifest = ManifestPath(assetPath);
            if (File.Exists(manifest)) context.DependsOnSourceAsset(manifest);

            if (!mi.importSettingsMissing) return;   // respect later manual changes
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.bakeAxisConversion = true;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsCharacterAsset(assetPath)) return;
            if (!IsAnimBank(assetPath) && !IsNpcAsset(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            var defaults = mi.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return;

            var clips = new ModelImporterClipAnimation[defaults.Length];
            for (int i = 0; i < defaults.Length; i++)
            {
                var c = defaults[i];
                string n = CleanClipName(c.takeName, IsNpcAsset(assetPath) ? "Villager" : null);
                c.name = n;
                bool loops = IsLoopingClip(n);
                c.loopTime = loops;
                c.loopPose = loops;
                if (IsAnimBank(assetPath))
                {
                    c.lockRootRotation = true;
                    c.lockRootHeightY = n != "Jump" && n != "Fall" && n != "Die";
                    c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionXZ = true;
                    c.keepOriginalPositionY = true;
                }
                clips[i] = c;
            }
            mi.clipAnimations = clips;
        }

        internal static string CleanClipName(string raw, string objectPrefix)
        {
            if (string.IsNullOrEmpty(raw)) return "Clip";
            int bar = raw.LastIndexOf('|');
            string n = bar >= 0 ? raw.Substring(bar + 1) : raw;
            if (!string.IsNullOrEmpty(objectPrefix) && n.StartsWith(objectPrefix + "_", StringComparison.Ordinal))
                n = n.Substring(objectPrefix.Length + 1);
            return n;
        }

        internal static bool IsLoopingClip(string name)
        {
            switch (name)
            {
                case "Idle":
                case "Walk":
                case "Run":
                case "Sprint":
                case "Fall":
                case "Crouch_Idle":
                case "Crouch_Walk":
                case "Swim":
                case "Climb":
                case "Talk":
                case "Combat_Move":
                case "Block":
                    return true;
                default:
                    return false;
            }
        }

        private static string ManifestPath(string modelPath)
        {
            string dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            return dir + "/" + Path.GetFileNameWithoutExtension(modelPath) + "_materials.json";
        }

        public static void ReimportHeroBatch()
        {
            AssetDatabase.ImportAsset(HeroFbxPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            Debug.Log("[OVION] Reimported Bahrom.fbx with Ovion/HeroToonOutline.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (!IsCharacterAsset(assetPath)) return;
            if (IsNpcAsset(assetPath))
            {
                var toon = Shader.Find("Ovion/ToonOutline") ?? Shader.Find("Ovion/Toon");
                if (toon != null)
                {
                    Color c = Color.white;
                    if (material.HasProperty("_BaseColor")) c = material.GetColor("_BaseColor");
                    else if (material.HasProperty("_Color")) c = material.GetColor("_Color");
                    material.shader = toon;
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
                    if (material.HasProperty("_OutlineWidth")) material.SetFloat("_OutlineWidth", 0.015f);
                }
                return;
            }

            string manifestPath = ManifestPath(assetPath);
            if (!File.Exists(manifestPath)) return;
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
            var e = Array.Find(manifest.materials, m => m.name == material.name);
            if (e == null) return;

            var heroToon = Shader.Find("Ovion/HeroToonOutline");
            var lit = heroToon == null ? Shader.Find("Universal Render Pipeline/Lit") : null;
            if (heroToon == null && lit == null) return;
            material.shader = heroToon != null ? heroToon : lit;

            string texDir = Path.GetDirectoryName(assetPath).Replace('\\', '/') + "/Textures/";
            Texture2D Tex(string n) => string.IsNullOrEmpty(n) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + n + ".png");

            material.SetColor("_BaseColor", ToColor(e.baseColor, Color.white));
            var baseMap = Tex(e.baseMap);
            if (baseMap != null) material.SetTexture("_BaseMap", baseMap);

            var normal = Tex(e.normalMap);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", e.normalScale);
                if (heroToon == null) material.EnableKeyword("_NORMALMAP");
            }

            material.SetFloat("_Metallic", e.metallic);
            if (e.emissionIntensity > 0f)
            {
                material.SetColor("_EmissionColor", ToColor(e.emissionColor, Color.black) * e.emissionIntensity);
                var em = Tex(e.emissionMap);
                if (em != null) material.SetTexture("_EmissionMap", em);
                if (heroToon == null) material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (heroToon != null)
            {
                material.SetColor("_EmissionColor", Color.black);
            }

            if (heroToon != null)
            {
                material.SetFloat("_Gloss", e.smoothness);
                bool isSkin = e.name == "M_Skin" || e.name == "M_Lips";
                bool isFaceDetail = e.name == "M_Eye" || e.name == "M_FaceLine" || e.name == "M_Lips" || e.name == "M_Glow" || e.name == "M_Crystal";
                bool isHair = e.name == "M_Hair" || e.name == "M_HairHighlight";
                material.SetColor("_ShadeColor", isSkin ? new Color(0.91f, 0.78f, 0.76f, 1f) : new Color(0.70f, 0.72f, 0.80f, 1f));
                material.SetColor("_RimColor", isFaceDetail ? new Color(0.90f, 0.95f, 1f, 0.10f) : new Color(0.92f, 0.96f, 1f, 0.34f));
                material.SetColor("_OutlineColor", isSkin ? new Color(0.30f, 0.18f, 0.17f, 1f) : new Color(0.10f, 0.09f, 0.14f, 1f));
                float ow = isFaceDetail ? 0f : (e.name == "M_Skin" ? 0.0016f : (isHair ? 0.0024f : 0.0034f));
                material.SetFloat("_OutlineWidth", ow);
                material.SetFloat("_ShadowReceive", (isSkin || isFaceDetail) ? 0.24f : (isHair ? 0.52f : 1.0f));
                material.SetFloat("_HairSpec", e.name == "M_HairHighlight" ? 0.72f : (isHair ? 0.58f : 0f));
                return;
            }

            material.SetFloat("_Smoothness", e.smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            var ms = Tex(e.metallicMap);
            if (ms != null)
            {
                material.SetTexture("_MetallicGlossMap", ms);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
        }

        private static Color ToColor(float[] c, Color fallback) =>
            c != null && c.Length >= 3 ? new Color(c[0], c[1], c[2], 1f) : fallback;
    }
}
