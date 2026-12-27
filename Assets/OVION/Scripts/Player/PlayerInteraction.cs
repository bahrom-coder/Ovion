using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Aiming, interaction prompts and hands-on actions: E interact, LMB gather/attack, F use item,
    /// G drop, 1–8 hotbar, drinking from water. Building placement is handled by BuildingSystem
    /// when a placeable item is selected.
    /// </summary>
    public sealed class PlayerInteraction : MonoBehaviour
    {
        public const float Reach = 3.6f;
        public string Prompt { get; private set; } = string.Empty;
        public string SecondaryPrompt { get; private set; } = string.Empty;
        public IDamageable TargetCreature { get; private set; }
        public bool IsTargetingHittable => _hittable != null;

        private PlayerCharacter _player;
        private ThirdPersonCamera _cam;
        private ComboAttack _combo;
        private IInteractable _interactable;
        private IHittable _hittable;
        private Vector3 _hitPoint;
        private bool _canDrink;
        private float _attackCooldown;
        private static readonly Collider[] MeleeBuffer = new Collider[16];
        private static readonly RaycastHit[] RayBuffer = new RaycastHit[16];

        public void Initialize(PlayerCharacter player, ThirdPersonCamera cam)
        {
            _player = player;
            _cam = cam;
        }

        private void Update()
        {
            if (_player == null) return;
            if (_attackCooldown > 0f) _attackCooldown -= Time.deltaTime;
            if (!_player.Vitals.IsAlive)
            {
                Prompt = SecondaryPrompt = string.Empty;
                return;
            }
            HandleHotbarKeys();
            UpdateTarget();

            if (!InputReader.GameplayEnabled) return;
            if (InputReader.Pressed(GameAction.Interact)) DoInteract();
            if (InputReader.Pressed(GameAction.UseItem)) UseSelected();
            if (InputReader.Pressed(GameAction.Drop)) _player.Inventory.Drop(_player.Inventory.SelectedSlot, InputReader.Held(GameAction.Sprint));

            bool building = BuildingSystem.Instance != null && BuildingSystem.Instance.IsPlacing;
            if (_combo == null) _combo = GetComponent<ComboAttack>();
            if (!building && InputReader.Held(GameAction.Attack) && _attackCooldown <= 0f)
            {
                if (_hittable != null || _combo == null) Swing();
            }
        }

        private void HandleHotbarKeys()
        {
            for (int i = 0; i < PlayerInventory.HotbarSize; i++)
                if (InputReader.Pressed(GameAction.Hotbar1 + i)) _player.Inventory.Select(i);
        }

        private void UpdateTarget()
        {
            _interactable = null;
            _hittable = null;
            TargetCreature = null;
            _canDrink = false;
            Prompt = string.Empty;
            SecondaryPrompt = string.Empty;
            if (_cam == null) return;

            Ray ray = _cam.AimRay;
            float maxDist = _cam.CurrentDistance + Reach;
            int n = Physics.RaycastNonAlloc(ray, RayBuffer, maxDist, Layers.InteractMask | Layers.TerrainMask, QueryTriggerInteraction.Collide);
            // Pick the nearest relevant hit that is within reach of the character (not just the camera).
            float best = float.MaxValue;
            Collider bestCol = null;
            for (int i = 0; i < n; i++)
            {
                var h = RayBuffer[i];
                if (h.collider.gameObject.layer == Layers.Player) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    bestCol = h.collider;
                    _hitPoint = h.point;
                }
            }
            Vector3 chest = transform.position + Vector3.up * 1.1f;
            if (bestCol != null && (Vector3.Distance(chest, _hitPoint) <= Reach + 0.8f))
            {
                _interactable = bestCol.GetComponentInParent<IInteractable>();
                _hittable = bestCol.GetComponentInParent<IHittable>();
                var dmg = DamageMath.Find(bestCol);
                if (dmg != null && dmg.Team != Team.Player && dmg.IsAlive) TargetCreature = dmg;
            }
            else if (bestCol != null)
            {
                var dmg = DamageMath.Find(bestCol);
                if (dmg != null && dmg.Team != Team.Player && dmg.IsAlive && best < 30f) TargetCreature = dmg; // show health bar further away
            }

            if (_interactable != null) Prompt = _interactable.GetPrompt(_player);
            if (_hittable != null)
            {
                string hp = _hittable.GetHitPrompt(_player);
                if (string.IsNullOrEmpty(Prompt)) Prompt = hp; else SecondaryPrompt = hp;
            }

            // Drinking: standing in water or aiming at water close by.
            var gen = _player.Controller.World;
            if (gen != null && string.IsNullOrEmpty(Prompt))
            {
                bool inWater = transform.position.y < gen.SeaLevel + 0.2f && WaterSystem.DepthAt(gen, transform.position) > 0.1f;
                bool aimWater = false;
                if (!inWater && ray.direction.y < -0.05f)
                {
                    float t = (gen.SeaLevel - ray.origin.y) / ray.direction.y;
                    if (t > 0f && t < maxDist && (bestCol == null || t < best))
                    {
                        Vector3 p = ray.origin + ray.direction * t;
                        aimWater = Vector3.Distance(p, chest) < Reach + 0.6f && WaterSystem.DepthAt(gen, p) > 0.05f;
                    }
                }
                if (inWater || aimWater)
                {
                    _canDrink = true;
                    Prompt = "[E] Drink water";
                }
            }
            if (BuildingSystem.Instance != null && BuildingSystem.Instance.IsPlacing)
            {
                SecondaryPrompt = BuildingSystem.Instance.StatusText;
            }
        }

        private void DoInteract()
        {
            if (_interactable != null)
            {
                _interactable.Interact(_player);
                if (_interactable is ResourceNode) _player.Animation.PlayGather();
                return;
            }
            if (_canDrink)
            {
                _player.Vitals.Stats.Thirst.Add(25f);
                AudioService.Play("splash", transform.position, 0.5f);
                GameEvents.Notify("You drink fresh water. (+25 thirst)", GameEvents.MagicColor);
            }
        }

        /// <summary>F: consume food/potions or equip armour from the selected hotbar slot.</summary>
        public void UseSelected()
        {
            var def = _player.Inventory.SelectedItem;
            if (def == null) return;
            if (def.IsConsumable) _player.Inventory.Consume(_player.Inventory.SelectedSlot, _player.Vitals);
            else if (def.IsEquippable) _player.Inventory.EquipFromSlot(_player.Inventory.SelectedSlot);
        }

        private void Swing()
        {
            var held = _player.Inventory.SelectedItem;
            float cooldown = held != null && (held.toolType != ToolType.None) ? held.attackCooldown : 0.55f;
            _attackCooldown = cooldown;
            if (!_player.Vitals.Stats.TrySpendStamina(4f))
            {
                GameEvents.Notify("Too tired…", GameEvents.WarnColor);
                _attackCooldown = 0.4f;
                return;
            }
            _player.Controller.FaceCamera = true;
            CancelInvoke(nameof(StopFacing));
            Invoke(nameof(StopFacing), 0.5f);
            AudioService.Play("swing", transform.position, 0.5f);

            // Gathering takes priority when aiming at a resource or building.
            if (_hittable != null)
            {
                _player.Animation.PlayGather();
                float power = held != null && held.toolType != ToolType.None ? held.toolPower : 1.2f;
                _hittable.Hit(_player, power * 4f, _hitPoint);
                if (held != null && held.HasDurability && _hittable is ResourceNode rn && ResourceNode.GatherEfficiency(rn.Definition, held) > 0f)
                    _player.Inventory.WearSelected(1);
                return;
            }

            _player.Animation.PlayAttack();
            float damage = held != null && held.toolType != ToolType.None ? held.weaponDamage : 4f;
            Vector3 center = transform.position + Vector3.up * 1f + transform.forward * 1.3f;
            if (_cam != null)
            {
                Vector3 camFwd = _cam.transform.forward;
                camFwd.y = 0f;
                if (camFwd.sqrMagnitude > 0.01f) center = transform.position + Vector3.up * 1f + camFwd.normalized * 1.3f;
            }
            int n = Physics.OverlapSphereNonAlloc(center, 1.3f, MeleeBuffer, Layers.DamageableMask, QueryTriggerInteraction.Collide);
            bool hitAny = false;
            for (int i = 0; i < n; i++)
            {
                var t = DamageMath.Find(MeleeBuffer[i]);
                if (t == null || !t.IsAlive || !DamageMath.IsHostileTo(Team.Player, t.Team)) continue;
                Vector3 dir = (t.Root.position - transform.position).normalized;
                float finalDmg = damage + (GemSocketSystem.Instance != null ? GemSocketSystem.Instance.TotalBonusDamage() : 0f)
                                        + (GemBuff.Instance != null ? GemBuff.Instance.BonusDamage : 0f);
                t.TakeDamage(new DamageInfo(finalDmg, DamageType.Physical, t.Root.position + Vector3.up, dir, Team.Player, gameObject, 4f));
                // Elemental bonus hits from socketed gems
                if (GemSocketSystem.Instance != null)
                    foreach (var el in GemSocketSystem.Instance.ElementalBonuses())
                        t.TakeDamage(new DamageInfo(el.amount, el.type, t.Root.position + Vector3.up, dir, Team.Player, gameObject, 0f));
                hitAny = true;
            }
            if (hitAny && held != null && held.HasDurability) _player.Inventory.WearSelected(1);
        }

        private void StopFacing()
        {
            if (_player != null && !_player.Magic.IsAiming) _player.Controller.FaceCamera = false;
        }
    }
}
