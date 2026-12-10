using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// A gatherable object in the world. Created by TerrainChunk from deterministic placement data;
    /// depletion is recorded in WorldState so it survives chunk unloads and save/load.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResourceNode : MonoBehaviour, IHittable, IInteractable
    {
        public ResourceNodeDefinition Definition { get; private set; }
        public long Key { get; private set; }
        public float Health { get; private set; }
        public bool Depleted { get; private set; }

        private MeshRenderer _renderer;
        private Collider _collider;
        private float _shakeTime;
        private Vector3 _basePos;
        private Quaternion _baseRot;

        public void Setup(ResourceNodeDefinition def, long key, Mesh mesh, Material material, float scale, float yaw)
        {
            Definition = def;
            Key = key;
            Health = def.maxHealth;
            Depleted = false;
            gameObject.layer = Layers.Resource;
            var mf = GetComponent<MeshFilter>();
            if (mf == null) mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.enabled = true;
            _renderer.shadowCastingMode = def.solid ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            transform.localScale = Vector3.one * scale;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _basePos = transform.position;
            _baseRot = transform.rotation;

            var capsule = GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = def.colliderRadius;
            capsule.height = Mathf.Max(def.colliderHeight, def.colliderRadius * 2f);
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            // Non-solid nodes (bushes, grass) can be walked through but are still raycast targets.
            capsule.isTrigger = !def.solid;
            capsule.enabled = true;
            _collider = capsule;
            enabled = false;
        }

        public string GetHitPrompt(IInteractor interactor)
        {
            if (Depleted || Definition == null) return string.Empty;
            var held = interactor?.HeldItem;
            if (Definition.minToolTier > 0)
            {
                if (held == null || held.toolType != Definition.preferredTool || held.toolTier < Definition.minToolTier)
                    return $"{Definition.displayName}  —  needs {ToolName(Definition.preferredTool, Definition.minToolTier)}";
            }
            return $"[LMB] {Definition.actionVerb} {Definition.displayName}";
        }

        private static string ToolName(ToolType t, int tier)
        {
            string material = tier >= 2 ? "Stone" : "Wooden";
            return $"{material} {t} (tier {tier})";
        }

        // Plants/bushes can also be picked with E for convenience.
        public string GetPrompt(IInteractor interactor)
        {
            if (Depleted || Definition == null || Definition.preferredTool != ToolType.None) return string.Empty;
            return $"[E] {Definition.actionVerb} {Definition.displayName}";
        }

        public void Interact(IInteractor interactor)
        {
            if (Definition != null && Definition.preferredTool == ToolType.None) Hit(interactor, Definition.maxHealth, transform.position + Vector3.up);
        }

        /// <summary>Applies a gathering hit. Tool type/tier scale the damage; wrong tools are inefficient.</summary>
        public void Hit(IInteractor interactor, float power, Vector3 point)
        {
            if (Depleted || Definition == null) return;
            var held = interactor?.HeldItem;
            float efficiency = GatherEfficiency(Definition, held);
            if (efficiency <= 0f)
            {
                GameEvents.Notify($"You need a {ToolName(Definition.preferredTool, Definition.minToolTier)}.", GameEvents.WarnColor);
                AudioService.Play("cast_fail", point, 0.5f);
                return;
            }
            float dmg = power * efficiency;
            Health -= dmg;
            _shakeTime = 0.25f;
            enabled = true;
            AudioService.Play(Definition.hitSound, point, 0.8f);
            VfxSystem.Burst(point, Definition.visual == NodeVisual.Crystal ? new Color(0.6f, 0.85f, 1f) : (Definition.preferredTool == ToolType.Pickaxe ? new Color(0.7f, 0.7f, 0.7f) : new Color(0.55f, 0.75f, 0.35f)), 8, 3f, 0.12f);

            var inv = interactor?.Inventory;
            if (inv != null)
            {
                foreach (var drop in Definition.perHitDrops) inv.GiveLoot(drop, point);
            }

            if (Health <= 0f)
            {
                if (inv != null) foreach (var drop in Definition.drops) inv.GiveLoot(drop, point);
                Deplete(true);
            }
        }

        public static float GatherEfficiency(ResourceNodeDefinition def, ItemDefinition held)
        {
            if (def == null) return 0f;
            bool rightTool = held != null && def.preferredTool != ToolType.None && held.toolType == def.preferredTool;
            int tier = rightTool ? held.toolTier : 0;
            if (tier < def.minToolTier) return 0f;
            if (def.preferredTool == ToolType.None) return 1f;
            return rightTool ? 1f : 0.35f; // bare hands / wrong tool still work on tier-0 nodes, slowly.
        }

        public void Deplete(bool recordInWorld)
        {
            if (Depleted) return;
            Depleted = true;
            if (_renderer != null) _renderer.enabled = false;
            if (_collider != null) _collider.enabled = false;
            if (recordInWorld && Services.TryGet<WorldState>(out var ws)) ws.MarkDepleted(Key, Definition.respawnSeconds);
            VfxSystem.Burst(transform.position + Vector3.up, new Color(0.9f, 0.85f, 0.6f), 16, 4f, 0.18f);
            enabled = false;
        }

        public void Respawn()
        {
            if (!Depleted) return;
            Depleted = false;
            Health = Definition != null ? Definition.maxHealth : 1f;
            if (_renderer != null) _renderer.enabled = true;
            if (_collider != null) _collider.enabled = true;
        }

        // Update only runs for the short shake animation after a hit.
        private void Update()
        {
            _shakeTime -= Time.deltaTime;
            if (_shakeTime <= 0f)
            {
                transform.SetPositionAndRotation(_basePos, _baseRot);
                enabled = false;
                return;
            }
            float s = _shakeTime * 4f;
            transform.rotation = _baseRot * Quaternion.Euler(Mathf.Sin(Time.time * 60f) * s * 3f, 0f, Mathf.Cos(Time.time * 55f) * s * 3f);
        }
    }
}
