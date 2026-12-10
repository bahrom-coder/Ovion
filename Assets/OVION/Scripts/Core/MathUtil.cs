namespace Ovion
{
    /// <summary>Thread-safe math helpers (UnityEngine.Mathf is fine too, these avoid engine calls in workers).</summary>
    public static class MathUtil
    {
        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public static bool IsFinite(UnityEngine.Vector2 v) => IsFinite(v.x) && IsFinite(v.y);
        public static bool IsFinite(UnityEngine.Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));

        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = InverseLerp(edge0, edge1, x);
            return t * t * (3f - 2f * t);
        }
    }
}
