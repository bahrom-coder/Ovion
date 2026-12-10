using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Fixed-rate ticks for systems that do not need per-frame updates (survival, AI decisions,
    /// respawn timers). Keeps expensive logic out of hundreds of Update methods.
    /// </summary>
    public sealed class TickManager : MonoBehaviour
    {
        public const float FastInterval = 0.2f;
        public const float SlowInterval = 1f;

        /// <summary>Raised 5 times per second with the elapsed (scaled) time.</summary>
        public static event Action<float> FastTick;
        /// <summary>Raised once per second with the elapsed (scaled) time.</summary>
        public static event Action<float> SlowTick;

        private float _fastAccum;
        private float _slowAccum;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _fastAccum += dt;
            _slowAccum += dt;
            if (_fastAccum >= FastInterval)
            {
                float step = _fastAccum;
                _fastAccum = 0f;
                SafeInvoke(FastTick, step);
            }
            if (_slowAccum >= SlowInterval)
            {
                float step = _slowAccum;
                _slowAccum = 0f;
                SafeInvoke(SlowTick, step);
            }
        }

        private static void SafeInvoke(Action<float> evt, float dt)
        {
            if (evt == null) return;
            foreach (var d in evt.GetInvocationList())
            {
                try { ((Action<float>)d)(dt); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        public static void ClearAll()
        {
            FastTick = null;
            SlowTick = null;
        }
    }
}
