using UnityEngine;
using System;

namespace Ovion
{
    /// <summary>
    /// Real vaqt tizimi.
    /// - Kun/tun: real soat bilan mos (08:00 real = 08:00 o'yinda).
    /// - Fasllar: real oy bilan mos (3-5=Bahor, 6-8=Yoz, 9-11=Kuz, 12-2=Qish).
    /// - 1 real minut = 1 o'yin soati (1 real soat = 1 o'yin kuni).
    /// </summary>
    public sealed class RealTimeClock : MonoBehaviour
    {
        public static RealTimeClock Instance { get; private set; }

        [Header("Mode")]
        [Tooltip("true=real soat, false=tezlashtirilgan")]
        public bool UseRealClock = true;

        [Tooltip("UseRealClock=false bo'lsa, 1 real sekund = bu miqdor o'yin daqiqasi")]
        public float GameMinutesPerRealSecond = 1f;

        private void Awake()
        {
            Instance = this;
            if (UseRealClock) SyncToRealTime();
        }

        private void Update()
        {
            if (UseRealClock)
            {
                // Har 10 sekundda sinxronlash
                if (Time.frameCount % 600 == 0) SyncToRealTime();
            }
            else
            {
                var day = DayNightCycle.Instance;
                if (day != null)
                    day.TimeOfDay = Mathf.Repeat(
                        day.TimeOfDay + GameMinutesPerRealSecond / 60f * Time.deltaTime, 24f);
            }

            SyncSeason();
        }

        private void SyncToRealTime()
        {
            var now = DateTime.Now;
            float realHour = now.Hour + now.Minute / 60f + now.Second / 3600f;
            var day = DayNightCycle.Instance;
            if (day != null) day.TimeOfDay = realHour;
        }

        private void SyncSeason()
        {
            var season = SeasonSystem.Instance;
            if (season == null) return;

            int month = DateTime.Now.Month;
            Season target;
            if (month >= 3 && month <= 5)       target = Season.Spring;
            else if (month >= 6 && month <= 8)  target = Season.Summer;
            else if (month >= 9 && month <= 11) target = Season.Autumn;
            else                                target = Season.Winter;

            if (season.CurrentSeason != target)
                season.LoadFrom(target, 0);
        }

        public static string RealTimeString()
        {
            var now = DateTime.Now;
            return $"{now:HH:mm}  {now:dd/MM/yyyy}";
        }
    }
}
