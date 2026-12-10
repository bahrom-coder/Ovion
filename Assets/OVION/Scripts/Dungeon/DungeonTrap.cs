using UnityEngine;

namespace Ovion
{
    public enum TrapType { SpikeTrap, ArrowTrap, PoisonGas }

    /// <summary>Dungeon floor/wall trap that damages the player on trigger.</summary>
    public sealed class DungeonTrap : MonoBehaviour
    {
        public TrapType trapType = TrapType.SpikeTrap;
        public float    damage   = 12f;
        public float    cooldown = 4f;

        private float _cooldownTimer;
        private bool  _armed = true;
        private MeshRenderer _mr;

        private static readonly Color ArmedColor    = new Color(0.6f, 0.1f, 0.1f, 0.9f);
        private static readonly Color DisabledColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);

        private void Awake()
        {
            _mr = GetComponentInChildren<MeshRenderer>();
            SetColor(ArmedColor);
        }

        private void Update()
        {
            if (_armed) return;
            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer <= 0f) { _armed = true; SetColor(ArmedColor); }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_armed) return;
            var player = other.GetComponentInParent<PlayerCharacter>();
            if (player == null) return;

            DamageType dtype = trapType == TrapType.PoisonGas ? DamageType.Dark
                             : trapType == TrapType.ArrowTrap ? DamageType.Physical
                             : DamageType.Physical;

            player.Vitals?.TakeDamage(new DamageInfo(damage, dtype,
                transform.position, Vector3.up, Team.Hostile, gameObject, trapType == TrapType.SpikeTrap ? 0f : 2f));

            AudioService.Play("hit_stone", transform.position, 0.7f, 0.8f);
            VfxSystem.Burst(transform.position + Vector3.up * 0.3f,
                trapType == TrapType.PoisonGas ? new Color(0.3f, 0.8f, 0.1f) : new Color(0.9f, 0.1f, 0.1f), 12, 2f, 0.1f);

            if (trapType == TrapType.ArrowTrap)
                ArrowProjectile.Shoot(transform.position + Vector3.up, transform.forward, damage * 0.5f, 20f);

            _armed = false;
            _cooldownTimer = cooldown;
            SetColor(DisabledColor);
        }

        private void SetColor(Color c)
        {
            if (_mr == null || _mr.material == null) return;
            _mr.material.color = c;
        }

        public static DungeonTrap Create(Vector3 pos, TrapType type, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = $"Trap_{type}";
            go.transform.SetParent(parent, false);
            go.transform.position    = pos;
            go.transform.rotation   = Quaternion.Euler(-90, 0, 0);
            go.transform.localScale = Vector3.one * 1.5f;
            Destroy(go.GetComponent<MeshCollider>());
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(1f, 0.1f, 1f);
            var trap = go.AddComponent<DungeonTrap>();
            trap.trapType = type;
            trap.damage   = type == TrapType.SpikeTrap ? 14f : type == TrapType.ArrowTrap ? 10f : 6f;
            return trap;
        }
    }
}
