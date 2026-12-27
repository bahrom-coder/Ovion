using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ovion.Editor
{
    /// <summary>
    /// Import rules for Blender-generated creature models (Assets/OVION/Resources/OVION/Creatures)
    /// and handheld weapons/tools (Assets/OVION/Resources/OVION/Weapons).
    /// Materials are stripped so runtime can assign cached SRP-batched MaterialLibrary shaders reading vertex colors.
    /// </summary>
    public sealed class GeneratedArtImporter : AssetPostprocessor
    {
        private const string CreaturesRoot = "Assets/OVION/Resources/OVION/Creatures/";
        private const string MountsRoot = "Assets/OVION/Resources/OVION/Mounts/";
        private const string WeaponsRoot = "Assets/OVION/Resources/OVION/Weapons/";

        private static bool IsCreature(string p) => p.Replace('\\', '/').StartsWith(CreaturesRoot, StringComparison.Ordinal);
        private static bool IsMount(string p) => p.Replace('\\', '/').StartsWith(MountsRoot, StringComparison.Ordinal);
        private static bool IsWeapon(string p) => p.Replace('\\', '/').StartsWith(WeaponsRoot, StringComparison.Ordinal);

        private void OnPreprocessModel()
        {
            bool isRigged = IsCreature(assetPath) || IsMount(assetPath);
            if (!isRigged && !IsWeapon(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.importSettingsMissing) return;

            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;

            if (isRigged)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.isReadable = true;
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsCreature(assetPath) && !IsMount(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            var defaults = mi.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return;

            string modelPrefix = Path.GetFileNameWithoutExtension(assetPath);
            var clips = new ModelImporterClipAnimation[defaults.Length];
            for (int i = 0; i < defaults.Length; i++)
            {
                var c = defaults[i];
                string n = CharacterModelImporter.CleanClipName(c.takeName, modelPrefix);
                c.name = n;
                bool loops = CharacterModelImporter.IsLoopingClip(n);
                c.loopTime = loops;
                c.loopPose = loops;
                clips[i] = c;
            }
            mi.clipAnimations = clips;
        }
    }
}
