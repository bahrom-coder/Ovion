using UnityEngine;

namespace Ovion
{
    public enum FarmState { Empty, Planted, Growing, Ready }

    /// <summary>Farmable soil tile. Place seeds, water, harvest.</summary>
    public sealed class FarmPlot : MonoBehaviour, IInteractable
    {
        private FarmState _state = FarmState.Empty;
        private string    _seedId;
        private string    _cropId;
        private float     _growTime;
        private float     _growTimer;
        private MeshRenderer _mr;

        private static readonly Color ColorEmpty   = new Color(0.35f, 0.22f, 0.08f);
        private static readonly Color ColorPlanted = new Color(0.28f, 0.18f, 0.06f);
        private static readonly Color ColorGrowing = new Color(0.2f,  0.5f,  0.1f);
        private static readonly Color ColorReady   = new Color(0.1f,  0.75f, 0.05f);

        private void Awake()
        {
            _mr = GetComponentInChildren<MeshRenderer>();
            SetColor(ColorEmpty);
        }

        private void Update()
        {
            if (_state != FarmState.Growing) return;
            _growTimer -= Time.deltaTime;
            if (_growTimer <= 0f) { _state = FarmState.Ready; SetColor(ColorReady); GameEvents.Notify($"{_cropId.Replace('_',' ')} is ready to harvest!"); }
        }

        public void FastGrow()
        {
            if (_state != FarmState.Growing && _state != FarmState.Planted) return;
            _growTimer = Mathf.Max(0f, _growTimer - 60f);
            if (_growTimer <= 0f) { _state = FarmState.Ready; SetColor(ColorReady); }
            GameEvents.Notify("Crop grew faster!", new Color(0.5f, 1f, 0.3f));
        }

        public void TickGrowth()
        {
            if (_state == FarmState.Growing || _state == FarmState.Planted)
                _growTimer = Mathf.Max(0f, _growTimer - 20f);
        }

        public string GetPrompt(IInteractor interactor)
        {
            var player = interactor.Root?.GetComponent<PlayerCharacter>();
            switch (_state)
            {
                case FarmState.Empty:
                    var item = player?.Inventory?.SelectedItem;
                    return item != null && item.id.EndsWith("_seed") ? $"[E] Plant {item.id.Replace('_',' ')}" : "[E] Plant (hold seed)";
                case FarmState.Planted: return "Planted — needs time";
                case FarmState.Growing: return $"Growing... {_growTimer:0}s left";
                case FarmState.Ready:   return "[E] Harvest";
                default: return "";
            }
        }

        public void Interact(IInteractor interactor)
        {
            var player = interactor.Root?.GetComponent<PlayerCharacter>();
            if (player == null) return;
            switch (_state)
            {
                case FarmState.Empty:
                    var inv  = player.Inventory.Inventory;
                    int slot = -1;
                    for (int i = 0; i < inv.Size; i++)
                    {
                        var s = inv[i];
                        if (!s.IsEmpty && s.itemId.EndsWith("_seed")) { slot = i; break; }
                    }
                    if (slot < 0) { GameEvents.Notify("No seeds in inventory.", GameEvents.WarnColor); return; }
                    _seedId = inv[slot].itemId;
                    _cropId = _seedId.Replace("_seed", "_crop");
                    _growTime = _seedId.Contains("rare") ? 180f : 60f;
                    _growTimer = _growTime;
                    inv.RemoveAt(slot, 1);
                    _state = FarmState.Planted;
                    SetColor(ColorPlanted);
                    AudioService.Play("build", transform.position, 0.3f, 1.1f);
                    // Start growing after a moment
                    Invoke(nameof(StartGrowing), 2f);
                    break;
                case FarmState.Ready:
                    int yield = Random.Range(2, 5);
                    player.Inventory.Inventory.Add(_cropId, yield);
                    if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(10);
                    GameEvents.Notify($"Harvested {yield}x {_cropId.Replace('_',' ')}!");
                    _state  = FarmState.Empty;
                    _seedId = null;
                    SetColor(ColorEmpty);
                    break;
            }
        }

        private void StartGrowing() { if (_state == FarmState.Planted) { _state = FarmState.Growing; SetColor(ColorGrowing); } }

        private void SetColor(Color c)
        {
            if (_mr == null) return;
            if (_mr.sharedMaterial == null || _mr.sharedMaterial.name == "Default-Material")
                _mr.material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            _mr.material.color = c;
        }

        public static FarmPlot CreateAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "FarmPlot";
            go.transform.position = pos;
            go.transform.localScale = new Vector3(2f, 0.15f, 2f);
            Destroy(go.GetComponent<BoxCollider>());
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1f, 4f, 1f);
            return go.AddComponent<FarmPlot>();
        }
    }
}
