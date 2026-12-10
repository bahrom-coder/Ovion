using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ovion.Editor
{
    /// <summary>
    /// Import rules for character models under Assets/OVION/Resources/OVION/Characters (e.g. Bahrom.fbx, built by
    /// ArtSource/Bahrom/build_bahrom.py):
    ///  • first import is configured as a Humanoid rig with an avatar created from the model
    ///  • materials are rebuilt as URP/Lit from the "&lt;Model&gt;_materials.json" manifest next to the FBX
    ///    (base / normal / metallic-smoothness / emission maps from the Textures folder)
    ///  • textures named *_Normal become normal maps, *_MS and *_Normal are imported as linear data
    /// </summary>
    public sealed class CharacterModelImporter : AssetPostprocessor
    {
        private const string Root = "Assets/OVION/Resources/OVION/Characters/";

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

        private static string ManifestPath(string modelPath)
        {
            string dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            return dir + "/" + Path.GetFileNameWithoutExtension(modelPath) + "_materials.json";
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (!IsCharacterAsset(assetPath)) return;
            string manifestPath = ManifestPath(assetPath);
            if (!File.Exists(manifestPath)) return;
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
            var e = Array.Find(manifest.materials, m => m.name == material.name);
            if (e == null) return;

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            material.shader = lit;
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
                material.EnableKeyword("_NORMALMAP");
            }

            material.SetFloat("_Metallic", e.metallic);
            material.SetFloat("_Smoothness", e.smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            var ms = Tex(e.metallicMap);
            if (ms != null)
            {
                material.SetTexture("_MetallicGlossMap", ms);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (e.emissionIntensity > 0f)
            {
                Color c = ToColor(e.emissionColor, Color.black) * e.emissionIntensity;
                material.SetColor("_EmissionColor", c);
                var em = Tex(e.emissionMap);
                if (em != null) material.SetTexture("_EmissionMap", em);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }

        private static Color ToColor(float[] c, Color fallback) =>
            c != null && c.Length >= 3 ? new Color(c[0], c[1], c[2], 1f) : fallback;
    }
}
