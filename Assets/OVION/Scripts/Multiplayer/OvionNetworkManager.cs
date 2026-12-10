using Mirror;
using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>
    /// Central Mirror NetworkManager for OVION.
    /// Handles host/join, player spawning and world sync.
    /// </summary>
    public sealed class OvionNetworkManager : NetworkManager
    {
        public static OvionNetworkManager Net => singleton as OvionNetworkManager;

        [Header("OVION")]
        public GameObject networkPlayerPrefab;

        // Track all connected players
        private readonly Dictionary<NetworkConnectionToClient, NetworkPlayer> _players
            = new Dictionary<NetworkConnectionToClient, NetworkPlayer>();

        public IReadOnlyCollection<NetworkPlayer> ConnectedPlayers => _players.Values;

        // ------------------------------------------------------------------ Server callbacks

        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("[OVION] Server started");
            GameEvents.Notify("Server started. Waiting for players...", new Color(0.3f, 1f, 0.5f));
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
            // Spawn position: near world origin, spread out a bit
            Vector3 spawnPos = GetSpawnPosition();
            var go  = Instantiate(networkPlayerPrefab, spawnPos, Quaternion.identity);
            NetworkServer.AddPlayerForConnection(conn, go);

            var np = go.GetComponent<NetworkPlayer>();
            if (np != null) _players[conn] = np;

            Debug.Log($"[OVION] Player connected: {conn.connectionId}  total={numPlayers}");
            int total = numPlayers;
            // Notify via NetworkSync if available
            if (NetworkSync.Instance != null)
                NetworkSync.Instance.CmdAnnounce($"A player joined! Online: {total}");
            else
                GameEvents.Notify($"A player joined! Online: {total}", new Color(0.6f, 1f, 0.6f));
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            _players.Remove(conn);
            base.OnServerDisconnect(conn);
            Debug.Log($"[OVION] Player disconnected: {conn.connectionId}");
        }

        public override void OnClientConnect()
        {
            base.OnClientConnect();
            GameEvents.Notify("Connected to server!", new Color(0.3f, 1f, 0.5f));
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            GameEvents.Notify("Disconnected from server.", GameEvents.WarnColor);
        }

        private Vector3 GetSpawnPosition()
        {
            // Spread spawns in a circle
            float angle = numPlayers * 60f * Mathf.Deg2Rad;
            float r = 5f + numPlayers * 2f;
            var gen = GameSession.Instance?.World;
            float x = Mathf.Sin(angle) * r;
            float z = Mathf.Cos(angle) * r;
            float y = gen != null ? gen.GetHeight(x, z) + 1.5f : 2f;
            return new Vector3(x, y, z);
        }
    }
}
