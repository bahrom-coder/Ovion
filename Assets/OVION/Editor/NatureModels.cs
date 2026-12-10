using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ovion.Editor
{
    /// <summary>
    /// Blender-made nature props (Assets/OVION/Models/Nature, built by ArtSource/Nature/build_nature.py).
    ///  • import rules: metres, axis conversion baked in, vertex colours kept, no materials / rigs / animation
    ///  • OVION ▸ Art ▸ Use Blender Nature Models: puts the meshes into every resource node definition
    ///    (customMeshes; the built-in toon / crystal materials read their vertex colours)
    ///  • OVION ▸ Art ▸ Use Generated Nature Models: clears them again, back to PropMeshFactory's meshes
    /// Command line: Unity -batchmode -quit -projectPath . -executeMethod Ovion.Editor.NatureModels.UseBlender
    /// </summary>
    public sealed class NatureModels : AssetPostprocessor
    {
        private const string Root = "Assets/OVION/Models/Nature/";
        private const string NodeDir = "Assets/OVION/ScriptableObjects/ResourceNodes/";

        // node asset → FBX. Mesh order inside the FBX is variant order (Oak_3 is the cherry-blossom tree).
        private static readonly (string node, string fbx, bool tree)[] Map =
        {
            ("Node_oak_tree", "Oak", true),
            ("Node_pine_tree", "Pine", true),
            ("Node_rock", "Rock", false),
            ("Node_berry_bush", "Bush", false),
            ("Node_mystic_tree", "Mystic", true),
            ("Node_fiber_plant", "Fiber", false),
            ("Node_cactus", "Cactus", false),
            ("Node_iron_vein", "Iron", false),
            ("Node_stone_pile", "Pebbles", false),
            ("Node_crystal_cluster", "Crystal", false),
        };

        private void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Root, StringComparison.Ordinal)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.importSettingsMissing) return;   // respect later manual changes
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = true;
            mi.optimizeMeshPolygons = true;
            mi.isReadable = true;   // the distant-ring and minimap code may read meshes on the CPU
        }

        [MenuItem("OVION/Art/Use Blender Nature Models", priority = 60)]
        public static void UseBlender()
        {
            int done = 0;
            foreach (var (node, fbx, tree) in Map)
            {
                var def = AssetDatabase.LoadAssetAtPath<ResourceNodeDefinition>(NodeDir + node + ".asset");
                if (def == null) { Debug.LogWarning("[OVION] Missing " + node); continue; }
                var meshes = AssetDatabase.LoadAllAssetsAtPath(Root + fbx + ".fbx").OfType<Mesh>()
                    .OrderBy(m => m.name, StringComparer.Ordinal).ToArray();
                if (meshes.Length == 0) { Debug.LogWarning("[OVION] No meshes in " + Root + fbx + ".fbx (run ArtSource/Nature/build_nature.py)"); continue; }
                def.customMeshes = meshes;
                def.customMaterial = null;
                def.generatedFarStandIn = tree;
                EditorUtility.SetDirty(def);
                Debug.Log($"[OVION] {node}: {meshes.Length} Blender meshes ({string.Join(", ", meshes.Select(m => m.name))})");
                done++;
            }
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode && done < Map.Length) EditorApplication.Exit(1);
        }

        [MenuItem("OVION/Art/Use Generated Nature Models", priority = 61)]
        public static void UseGenerated()
        {
            foreach (var (node, _, _) in Map)
            {
                var def = AssetDatabase.LoadAssetAtPath<ResourceNodeDefinition>(NodeDir + node + ".asset");
                if (def == null) continue;
                def.customMeshes = new Mesh[0];
                def.generatedFarStandIn = false;
                EditorUtility.SetDirty(def);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
