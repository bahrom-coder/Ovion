using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ovion.Editor
{
    /// <summary>
    /// OVION ▸ Design: creates the editable design assets (world look, lighting, post-processing, UI overrides,
    /// hero prefab), exports the generated props as prefabs and opens the Design panel.
    /// </summary>
    public static class DesignTools
    {
        public const string ResourcesDir = "Assets/OVION/Resources/OVION/Design";
        public const string PropsDir = "Assets/OVION/Prefabs/Props";
        public const string HeroFbx = "Assets/OVION/Resources/OVION/Characters/Bahrom/Bahrom.fbx";

        public static string AssetPath(string resourcePath, string ext) =>
            "Assets/OVION/Resources/" + resourcePath + ext;

        [MenuItem("OVION/Design/Design Panel", priority = 30)]
        public static void OpenPanel() => DesignPanel.Open();

        [MenuItem("OVION/Design/Create Missing Design Assets", priority = 31)]
        public static void CreateMissing()
        {
            int made = CreateMissingAssets();
            EditorUtility.DisplayDialog("OVION Design",
                made > 0 ? $"Created {made} design asset(s) in {ResourcesDir}." : "All design assets already exist.", "OK");
        }

        /// <summary>Creates every design asset that does not exist yet. Returns how many were created.</summary>
        public static int CreateMissingAssets()
        {
            EnsureFolder(ResourcesDir);
            int made = 0;
            made += CreateIfMissing<WorldLook>(DesignAssets.WorldLookPath);
            made += CreateIfMissing<LightingLook>(DesignAssets.LightingLookPath);
            made += CreateIfMissing<UIDesign>(DesignAssets.UIDesignPath);
            if (!File.Exists(AssetPath(DesignAssets.PostAnimePath, ".asset")))
            {
                SaveProfile(BuildPostProfile(false), AssetPath(DesignAssets.PostAnimePath, ".asset"));
                made++;
            }
            if (!File.Exists(AssetPath(DesignAssets.PostRealisticPath, ".asset")))
            {
                SaveProfile(BuildPostProfile(true), AssetPath(DesignAssets.PostRealisticPath, ".asset"));
                made++;
            }
            if (!File.Exists(AssetPath(DesignAssets.HeroPrefabPath, ".prefab")) && CreateHeroPrefab()) made++;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            DesignAssets.Reload();
            return made;
        }

        private static int CreateIfMissing<T>(string resourcePath) where T : ScriptableObject
        {
            string path = AssetPath(resourcePath, ".asset");
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null) return 0;
            var a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return 1;
        }

        /// <summary>The game's built-in post profile with the grading of the given art style.</summary>
        private static VolumeProfile BuildPostProfile(bool realistic)
        {
            var profile = GameBootstrap.CreateBuiltInProfile();
            int previous = ArtStyle.Current;
            ArtStyle.Apply(realistic ? ArtStyle.Realistic : ArtStyle.Anime);
            ArtStyle.ApplyGrading(profile);
            ArtStyle.Apply(previous);
            return profile;
        }

        private static void SaveProfile(VolumeProfile profile, string path)
        {
            AssetDatabase.CreateAsset(profile, path);
            foreach (var c in profile.components)
            {
                c.name = c.GetType().Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
        }

        /// <summary>
        /// Saves a prefab variant of Bahrom.fbx as Resources/OVION/Design/Hero.prefab. Edits to it (materials,
        /// scale, extra objects) survive re-importing the FBX, and the game uses it instead of the raw model.
        /// </summary>
        public static bool CreateHeroPrefab()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbx);
            if (model == null) return false;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = "Hero";
                PrefabUtility.SaveAsPrefabAsset(instance, AssetPath(DesignAssets.HeroPrefabPath, ".prefab"));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
            return true;
        }

        [MenuItem("OVION/Design/Export Generated Props as Prefabs", priority = 32)]
        public static void ExportProps()
        {
            EnsureFolder(PropsDir);
            var mat = new Material(MaterialLibrary.PropsStatic) { name = "PropPreview" };
            string matPath = PropsDir + "/PropPreview.mat";
            AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(mat, matPath);
            PropMeshFactory.ClearCache();
            int count = 0;
            foreach (NodeVisual v in System.Enum.GetValues(typeof(NodeVisual)))
            {
                for (int i = 0; i < PropMeshFactory.VariantsPerVisual; i++)
                {
                    var mesh = Object.Instantiate(PropMeshFactory.Get(v, i));
                    mesh.name = $"{v}_{i}";
                    string meshPath = $"{PropsDir}/{v}_{i}_Mesh.asset";
                    AssetDatabase.DeleteAsset(meshPath);
                    AssetDatabase.CreateAsset(mesh, meshPath);
                    var go = new GameObject($"{v}_{i}");
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    PrefabUtility.SaveAsPrefabAsset(go, $"{PropsDir}/{v}_{i}.prefab");
                    Object.DestroyImmediate(go);
                    count++;
                }
            }
            PropMeshFactory.ClearCache();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("OVION Design",
                $"Exported {count} props to {PropsDir}.\n\nDrag them into a scene to look at them. To use your own " +
                "model for a tree or rock, put its mesh in the Resource Node's 'Custom Meshes' list " +
                "(ScriptableObjects/ResourceNodes).", "OK");
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
