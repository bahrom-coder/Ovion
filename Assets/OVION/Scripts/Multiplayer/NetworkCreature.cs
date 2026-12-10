using Mirror;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Server-authoritative creature. Only server runs AI; clients receive position + health.
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public sealed class NetworkCreature : NetworkBehaviour
    {
        [SyncVar(hook = nameof(OnHpChanged))]
        public float syncHp = 100f;

        [SyncVar] public float syncMaxHp = 100f;
        [SyncVar] public bool  syncDead  = false;

        private Creature _creature;

        private void Awake() => _creature = GetComponent<Creature>();

        public override void OnStartServer()
        {
            if (_creature != null) syncMaxHp = _creature.Health;
        }

        private void Update()
        {
            if (!isServer || _creature == null) return;
            syncHp   = _creature.Health;
            syncDead = !_creature.IsAlive;
        }

        // Called by server when a player hits this creature
        [Server]
        public void SvTakeDamage(float amount, DamageType dtype, NetworkConnectionToClient attacker)
        {
            if (!isServer || _creature == null || !_creature.IsAlive) return;
            var info = new DamageInfo(amount, dtype,
                transform.position, Vector3.up, Team.Player, gameObject, 2f);
            _creature.TakeDamage(info);
            RpcShowHitEffect(transform.position);
        }

        [ClientRpc]
        private void RpcShowHitEffect(Vector3 pos)
        {
            VfxSystem.Burst(pos + Vector3.up, new Color(1f, 0.3f, 0.1f), 8, 2f, 0.1f);
            AudioService.Play("hit_stone", pos, 0.4f, 1f);
        }

        private void OnHpChanged(float oldHp, float newHp)
        {
            // Could drive health bar on client here
        }
    }
}
