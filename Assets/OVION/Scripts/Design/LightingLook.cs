using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Editable lighting: sky colours through the day, sun / moon colour and strength, ambient light, fog
    /// and day length. Lives at Resources/OVION/Design/LightingLook.asset. DayNightCycle reads it every
    /// frame, so edits made in Play mode show immediately and stay after stopping.
    /// Post-processing (bloom, grading, vignette) is in the PostAnime / PostRealistic volume profiles.
    /// </summary>
    [CreateAssetMenu(menuName = "OVION/Design/Lighting Look", fileName = "LightingLook")]
    public sealed class LightingLook : ScriptableObject
    {
        [Header("Time")]
        [Tooltip("Real minutes per full in-game day.")] public float dayLengthMinutes = 24f;

        [Header("Sky: top (zenith) and horizon")]
        public Color nightZenith = new Color(0.03f, 0.05f, 0.16f);
        public Color nightHorizon = new Color(0.12f, 0.14f, 0.32f);
        public Color dawnZenith = new Color(0.32f, 0.42f, 0.78f);
        public Color dawnHorizon = new Color(1f, 0.62f, 0.5f);
        public Color dayZenith = new Color(0.25f, 0.52f, 0.98f);
        public Color dayHorizon = new Color(0.72f, 0.88f, 1f);
        public Color duskZenith = new Color(0.3f, 0.28f, 0.65f);
        public Color duskHorizon = new Color(1f, 0.5f, 0.42f);
        [Tooltip("Sky colour in rain / fog.")] public Color overcast = new Color(0.55f, 0.58f, 0.64f);
        [Range(0f, 2f)] public float starBrightness = 1f;

        [Header("Sun and moon")]
        [Tooltip("Compass direction the sun travels along (degrees).")] public float sunHeading = -35f;
        public Color sunNoon = new Color(1f, 0.96f, 0.88f);
        public Color sunLow = new Color(1f, 0.55f, 0.35f);
        [Range(0f, 4f)] public float sunIntensity = 1.25f;
        public Color moon = new Color(0.55f, 0.65f, 1f);
        [Range(0f, 2f)] public float moonIntensity = 0.32f;
        [Range(0f, 1f)] public float shadowStrengthAnime = 0.85f;
        [Range(0f, 1f)] public float shadowStrengthRealistic = 1f;
        [Range(0f, 1f)] public float shadowStrengthMoon = 0.5f;

        [Header("Ambient light")]
        public Color ambientNightSky = new Color(0.14f, 0.17f, 0.32f);
        public Color ambientNightGround = new Color(0.06f, 0.06f, 0.12f);
        public Color ambientDayGround = new Color(0.38f, 0.34f, 0.3f);
        [Range(0f, 2f), Tooltip("Daytime sky ambient = average sky colour × this.")] public float ambientDaySky = 0.9f;

        [Header("Fog / haze")]
        [Range(0f, 3f), Tooltip("Multiplies the fog density (1 = fades at the end of the view distance).")] public float fogAmount = 1f;
        [Range(0f, 1f), Tooltip("How much of the zenith colour tints the fog (rest is horizon).")] public float fogZenithBlend = 0.32f;
        public Color hazeSunLow = new Color(1f, 0.62f, 0.4f);
        public Color hazeSunHigh = new Color(1f, 0.93f, 0.8f);
    }
}
