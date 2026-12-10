using Mirror;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Syncs the local player's state across the network.
    /// Attached to the networked player prefab.
    /// </summary>
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        // ---- Synced variables ------------------------------------------------
        [SyncVar] public float syncHp     = 100f;
        [SyncVar] public float syncMana   = 100f;
        [SyncVar] public float syncStamina = 100f;
        [SyncVar] public string playerName = "Player";
        [SyncVar] public int   level = 1;

        // ---- Components set up at spawn --------------------------------------
        private PlayerCharacter _player;

        // Name tag above head
        private GameObject _nameTag;

        public override void OnStartLocalPlayer()
        {
            // Link this NetworkPlayer to the local PlayerCharacter
            var session = GameSession.Instance;
            if (session != null)
            {
                _player = session.Player;
                CmdSetName($"Player {netId}");
            }
            InvokeRepeating(nameof(SyncVitals), 0.1f, 0.1f);
        }

        public override void OnStartClient()
        {
            if (!isLocalPlayer) CreateNameTag();
        }

        private void Update()
        {
            if (!isLocalPlayer) return;
            // Camera / movement handled by existing PlayerController
        }

        // ---- Vitals sync -----------------------------------------------------
        private void SyncVitals()
        {
            if (!isLocalPlayer || _player == null) return;
            var stats = _player.Vitals?.Stats;
            if (stats == null) return;
            CmdSyncVitals(
                stats.Health.Current,
                stats.Mana.Current,
                stats.Stamina.Current,
                ExperienceSystem.Instance?.Level ?? 1);
        }

        [Command]
        private void CmdSyncVitals(float hp, float mana, float stamina, int lvl)
        {
            syncHp      = hp;
            syncMana    = mana;
            syncStamina = stamina;
            level       = lvl;
        }

        [Command]
        private void CmdSetName(string name) => playerName = name;

        // ---- Server-side actions ---------------------------------------------

        /// <summary>Client requests melee hit on a creature.</summary>
        [Command]
        public void CmdMeleeHit(NetworkIdentity targetId, float damage, DamageType dtype)
        {
            if (targetId == null) return;
            var creature = targetId.GetComponent<NetworkCreature>();
            creature?.SvTakeDamage(damage, dtype, connectionToClient);
        }

        /// <summary>Client requests pickup of a world item.</summary>
        [Command]
        public void CmdPickupItem(NetworkIdentity itemId)
        {
            if (itemId == null) return;
            var wi = itemId.GetComponent<NetworkWorldItem>();
            wi?.SvPickup(this);
        }

        /// <summary>Client requests placing a building piece.</summary>
        [Command]
        public void CmdPlacePiece(string pieceId, Vector3 pos, float yaw)
        {
            var db = ContentDatabase.Active;
            var def = db?.GetBuildingPiece(pieceId);
            if (def == null) return;
            var piece = BuildingPiece.Create(def, pos, yaw);
            if (piece != null)
            {
                var ni = piece.gameObject.AddComponent<NetworkIdentity>();
                NetworkServer.Spawn(piece.gameObject);
            }
        }

        // ---- Name tag --------------------------------------------------------
        private void CreateNameTag()
        {
            // Simple world-space label handled by HUD in future; skip for now
        }

        public override void OnStopClient()
        {
            if (_nameTag != null) Destroy(_nameTag);
        }
    }
}
