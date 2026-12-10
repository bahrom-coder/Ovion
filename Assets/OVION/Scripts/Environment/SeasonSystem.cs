using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// 4-season cycle. Each season lasts seasonLengthDays in-game days.
    /// Season affects ambient temperature, fog tint and sky color.
    /// </summary>
    public sealed class SeasonSystem : MonoBehaviour
    {
        public static SeasonSystem Instance { get; private set; }

        [Tooltip("How many in-game days per season.")]
        public int seasonLengthDays = 7;

        public Season CurrentSeason { get; private set; } = Season.Spring;
        public int DayInSeason { get; private set; }

        // Temperature offsets applied to PlayerVitals cold calc
        public static float TemperatureOffset => Instance != null ? Instance.GetTempOffset() : 0f;

        private DayNightCycle _dayNight;
        private int _lastDay = -1;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Initialize(DayNightCycle dayNight)
        {
            _dayNight = dayNight;
        }

        private void Update()
        {
            if (_dayNight == null) return;
            int day = _dayNight.Day;
            if (day == _lastDay) return;
            _lastDay = day;
            Advance();
        }

        private void Advance()
        {
            DayInSeason++;
            if (DayInSeason > seasonLengthDays)
            {
                DayInSeason = 1;
                Season prev = CurrentSeason;
                CurrentSeason = (Season)(((int)CurrentSeason + 1) % 4);
                if (CurrentSeason != prev)
                {
                    ApplySeasonVisuals();
                    GameEvents.RaiseSeasonChanged(CurrentSeason);
                    GameEvents.Notify($"The season has changed: {CurrentSeason}!", GameEvents.InfoColor);
                }
            }
        }

        private void ApplySeasonVisuals()
        {
            if (_dayNight == null) return;
            switch (CurrentSeason)
            {
                case Season.Spring:
                    RenderSettings.fogColor = new Color(0.72f, 0.85f, 0.9f);
                    break;
                case Season.Summer:
                    RenderSettings.fogColor = new Color(0.78f, 0.9f, 0.95f);
                    break;
                case Season.Autumn:
                    RenderSettings.fogColor = new Color(0.75f, 0.65f, 0.5f);
                    break;
                case Season.Winter:
                    RenderSettings.fogColor = new Color(0.75f, 0.82f, 0.95f);
                    break;
            }
        }

        private float GetTempOffset()
        {
            switch (CurrentSeason)
            {
                case Season.Summer: return 5f;
                case Season.Winter: return -8f;
                case Season.Autumn: return -2f;
                default: return 0f;
            }
        }

        public void LoadFrom(Season season, int dayInSeason)
        {
            CurrentSeason = season;
            DayInSeason = Mathf.Max(1, dayInSeason);
            ApplySeasonVisuals();
        }
    }
}
