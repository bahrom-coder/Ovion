using Mirror;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Syncs day/night cycle, weather and global world events to all clients.
    /// Attach to a persistent server-side GameObject.
    /// </summary>
    public sealed class NetworkSync : NetworkBehaviour
    {
        public static NetworkSync Instance { get; private set; }

        [SyncVar(hook = nameof(OnDayChanged))]   public float syncDayTime  = 8f;
        [SyncVar(hook = nameof(OnWeatherChanged))] public int  syncWeather  = 0;
        [SyncVar] public bool syncIsNight = false;

        private float _updateTimer;

        private void Awake() => Instance = this;

        private void Update()
        {
            if (!isServer) return;
            _updateTimer -= Time.deltaTime;
            if (_updateTimer > 0f) return;
            _updateTimer = 5f;

            var day     = DayNightCycle.Instance;
            var weather = WeatherSystem.Instance;
            if (day != null)
            {
                syncDayTime  = day.TimeOfDay;
                syncIsNight  = day.IsNight;
            }
            if (weather != null) syncWeather = (int)weather.Current;
        }

        private void OnDayChanged(float old, float next)
        {
            if (isServer) return;
            var day = DayNightCycle.Instance;
            if (day != null) day.TimeOfDay = next;
        }

        private void OnWeatherChanged(int old, int next)
        {
            if (isServer) return;
            WeatherSystem.Instance?.SetWeather((WeatherType)next, 1f);
        }

        // ---- Global chat / events -------------------------------------------
        [Command(requiresAuthority = false)]
        public void CmdBroadcastChat(string message, NetworkConnectionToClient sender = null)
        {
            RpcReceiveChat(message);
        }

        [ClientRpc]
        private void RpcReceiveChat(string message)
        {
            GameEvents.Notify($"💬 {message}", new Color(0.9f, 0.9f, 0.9f));
        }

        [Command(requiresAuthority = false)]
        public void CmdAnnounce(string message)
        {
            RpcAnnounce(message);
        }

        [ClientRpc]
        private void RpcAnnounce(string message)
        {
            GameEvents.Notify(message, new Color(1f, 0.85f, 0.1f));
        }
    }
}
