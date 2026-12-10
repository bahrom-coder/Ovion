using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ovion
{
    /// <summary>References to renderer features that change with the quality preset (created by ProjectSetup).</summary>
    public sealed class RenderFeatureRefs : ScriptableObject
    {
        public const string ResourcePath = "OVION/RenderFeatures";
        public ScriptableRendererFeature ambientOcclusion;
        public ScriptableRendererFeature sharpen;

        private static RenderFeatureRefs _loaded;
        private static bool _tried;

        public static RenderFeatureRefs Load()
        {
            if (!_tried)
            {
                _tried = true;
                _loaded = Resources.Load<RenderFeatureRefs>(ResourcePath);
            }
            return _loaded;
        }
    }
}
