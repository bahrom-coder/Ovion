using UnityEngine;
using UnityEngine.Rendering;

namespace Ovion
{
    /// <summary>
    /// Loads the editable design assets from Resources/OVION/Design. Every asset is optional: when one is
    /// missing the built-in defaults (the values the game shipped with) are used, so nothing breaks.
    /// Create them all with the menu OVION ▸ Design ▸ Create design assets.
    /// </summary>
    public static class DesignAssets
    {
        public const string Folder = "OVION/Design/";
        public const string WorldLookPath = Folder + "WorldLook";
        public const string LightingLookPath = Folder + "LightingLook";
        public const string UIDesignPath = Folder + "UIDesign";
        public const string PostAnimePath = Folder + "PostAnime";
        public const string PostRealisticPath = Folder + "PostRealistic";
        /// <summary>Optional prefab of the hero (a prefab variant of Bahrom.fbx) with designer tweaks.</summary>
        public const string HeroPrefabPath = Folder + "Hero";

        private static WorldLook _world;
        private static LightingLook _lighting;
        private static UIDesign _ui;
        private static bool _uiLoaded;

        // Plain reference checks: UnityEngine.Object's == is main-thread only and World is read by chunk workers.
        public static WorldLook World => (object)_world != null ? _world : (_world = LoadOrDefault<WorldLook>(WorldLookPath));
        public static LightingLook Lighting => (object)_lighting != null ? _lighting : (_lighting = LoadOrDefault<LightingLook>(LightingLookPath));

        /// <summary>UI overrides, or null when there are none.</summary>
        public static UIDesign UI
        {
            get
            {
                if (!_uiLoaded || _ui == null)
                {
                    _ui = Resources.Load<UIDesign>(UIDesignPath);
                    _uiLoaded = true;
                }
                return _ui;
            }
        }

        /// <summary>Post-processing profile for the art style, or null to use the built-in one.</summary>
        public static VolumeProfile PostProfile(bool realistic) =>
            Resources.Load<VolumeProfile>(realistic ? PostRealisticPath : PostAnimePath);

        /// <summary>
        /// Loads the assets on the main thread. Call before any worker thread reads <see cref="World"/>
        /// (Resources.Load is main-thread only).
        /// </summary>
        public static void Preload()
        {
            _ = World;
            _ = Lighting;
            _ = UI;
        }

        /// <summary>Drops cached references (the editor calls this after creating or replacing assets).</summary>
        public static void Reload()
        {
            _world = null;
            _lighting = null;
            _ui = null;
            _uiLoaded = false;
            Preload();
        }

        private static T LoadOrDefault<T>(string path) where T : ScriptableObject
        {
            var a = Resources.Load<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            a.name = typeof(T).Name + " (defaults)";
            a.hideFlags = HideFlags.DontSave;
            return a;
        }
    }
}
