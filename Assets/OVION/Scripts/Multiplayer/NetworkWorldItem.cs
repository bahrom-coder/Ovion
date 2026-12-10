using Mirror;
using UnityEngine;

namespace Ovion
{
    /// <summary>Synced dropped item in the world. Server controls pickup.</summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public sealed class NetworkWorldItem : NetworkBehaviour
    {
        [SyncVar] public string itemId;
        [SyncVar] public int    count;

        private WorldItem _wi;

        private void Awake() => _wi = GetComponent<WorldItem>();

        [Server]
        public void SvPickup(NetworkPlayer picker)
        {
            if (!isServer) return;
            // Give item to that player's local character via TargetRpc
            TargetReceiveItem(picker.connectionToClient, itemId, count);
            NetworkServer.Destroy(gameObject);
        }

        [TargetRpc]
        private void TargetReceiveItem(NetworkConnectionToClient conn, string id, int amount)
        {
            var player = GameSession.Instance?.Player;
            player?.Inventory?.Inventory?.Add(id, amount);
            GameEvents.Notify($"+{amount} {id.Replace('_', ' ')}", new Color(0.9f, 0.9f, 0.4f));
        }
    }
}
