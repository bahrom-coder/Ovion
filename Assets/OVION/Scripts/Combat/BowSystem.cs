using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Bow ranged attack. Requires bow in hand and arrows in inventory.
    /// Hold [RMB] to aim, release to shoot. Charge time affects damage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BowSystem : MonoBehaviour
    {
        private PlayerCharacter _player;
        private float _chargeTime;
        private bool  _isCharging;
        private const float MaxCharge = 1.5f;
        private const float BaseDamage = 18f;

        public bool IsCharging => _isCharging;
        public float ChargeRatio => Mathf.Clamp01(_chargeTime / MaxCharge);

        private void Awake() => _player = GetComponent<PlayerCharacter>();

        private void Update()
        {
            var item = _player?.Inventory?.SelectedItem;
            bool hasBow = item != null && item.toolType == ToolType.Bow;
            if (!hasBow) { _isCharging = false; _chargeTime = 0f; return; }

            bool alive = _player.Vitals != null && _player.Vitals.IsAlive;
            if (!alive) return;
            if (_player.Controller != null && _player.Controller.MovementLocked) return;

            if (InputReader.Held(GameAction.Cast))
            {
                _isCharging = true;
                _chargeTime = Mathf.Min(_chargeTime + Time.deltaTime, MaxCharge);
            }
            else if (_isCharging)
            {
                TryShoot();
                _isCharging = false;
                _chargeTime = 0f;
            }
        }

        private void TryShoot()
        {
            // Need arrows
            var inv = _player.Inventory.Inventory;
            int arrowSlot = -1;
            for (int i = 0; i < inv.Size; i++)
            {
                var s = inv[i];
                if (!s.IsEmpty && s.itemId == "arrow") { arrowSlot = i; break; }
            }
            if (arrowSlot < 0)
            {
                GameEvents.Notify("No arrows!", GameEvents.WarnColor);
                return;
            }
            inv.RemoveAt(arrowSlot, 1);

            float damage = BaseDamage * (0.5f + ChargeRatio * 0.5f);
            int   level  = ExperienceSystem.Instance != null ? ExperienceSystem.Instance.Level : 1;
            damage += (level - 1) * 1.2f;

            // Direction: camera forward or aim point
            var cam = Camera.main;
            Vector3 origin = transform.position + Vector3.up * 1.4f + transform.forward * 0.3f;
            Vector3 dir    = cam != null ? cam.transform.forward : transform.forward;
            // Slight arc adjustment for gravity
            dir = (dir + Vector3.up * 0.05f).normalized;

            ArrowProjectile.Shoot(origin, dir, damage);
            AudioService.Play("swing", transform.position, 0.5f, 1.4f);
            VfxSystem.Burst(origin, new Color(0.8f, 0.6f, 0.1f), 5, 1f, 0.06f);
        }
    }
}
