using UnityEngine;

namespace Ovion
{
    /// <summary>Mineable ore node. Hit with pickaxe to yield ore.</summary>
    public sealed class OreNode : MonoBehaviour, IInteractable
    {
        public string oreItemId = "iron_ore";
        public int    minYield  = 2;
        public int    maxYield  = 4;
        public float  respawnTime = 120f;

        private int   _hits;
        private int   _hitsRequired = 3;
        private bool  _depleted;
        private float _respawnTimer;
        private MeshRenderer _mr;

        private void Awake()
        {
            _mr = GetComponentInChildren<MeshRenderer>();
            _hitsRequired = oreItemId == "gold_ore" ? 5 : oreItemId == "gem_ore" ? 6 : 3;
        }

        private void Update()
        {
            if (!_depleted) return;
            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer <= 0f) Respawn();
        }

        public string GetPrompt(IInteractor interactor)
        {
            if (_depleted) return "Depleted";
            var item = (interactor.Root?.GetComponent<PlayerCharacter>())?.Inventory?.SelectedItem;
            bool hasPick = item != null && item.toolType == ToolType.Pickaxe;
            return hasPick ? $"[LMB] Mine {oreItemId.Replace('_', ' ')}" : "Need a pickaxe";
        }

        public void Interact(IInteractor interactor)
        {
            if (_depleted) return;
            var player = interactor.Root?.GetComponent<PlayerCharacter>();
            var item   = player?.Inventory?.SelectedItem;
            if (item == null || item.toolType != ToolType.Pickaxe)
            {
                GameEvents.Notify("Equip a pickaxe to mine.", GameEvents.WarnColor);
                return;
            }
            _hits++;
            AudioService.Play("hit_stone", transform.position, 0.5f, Random.Range(0.9f, 1.1f));
            VfxSystem.Burst(transform.position + Vector3.up, new Color(0.6f, 0.6f, 0.6f), 8, 2f, 0.1f);
            if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(3);
            if (_hits >= _hitsRequired) Deplete(player);
        }

        private void Deplete(PlayerCharacter player)
        {
            int count = Random.Range(minYield, maxYield + 1);
            WorldItem.Spawn(new ItemStack(oreItemId, count), transform.position + Vector3.up)?.Throw(Vector3.up * 3f);
            _depleted = true;
            _respawnTimer = respawnTime;
            if (_mr != null) _mr.enabled = false;
            AudioService.Play("build", transform.position, 0.4f, 0.5f);
        }

        private void Respawn()
        {
            _depleted = false;
            _hits = 0;
            if (_mr != null) _mr.enabled = true;
        }

        public static OreNode CreateAt(Vector3 pos, string oreId)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = $"OreNode_{oreId}";
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1.2f, 0.9f, 1.2f);
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.5f;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mr.sharedMaterial.color = oreId == "gold_ore" ? new Color(1f, 0.8f, 0.1f)
                                        : oreId == "gem_ore"  ? new Color(0.4f, 0.1f, 0.8f)
                                        : new Color(0.4f, 0.4f, 0.45f);
            }
            var node = go.AddComponent<OreNode>();
            node.oreItemId = oreId;
            return node;
        }
    }
}
