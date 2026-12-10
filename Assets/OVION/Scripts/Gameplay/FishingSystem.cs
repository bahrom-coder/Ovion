using UnityEngine;

namespace Ovion
{
    /// <summary>Fishing: press [F] near water with a fishing rod equipped.</summary>
    public sealed class FishingSystem : MonoBehaviour
    {
        private static readonly string[] FishIds = { "fish_common", "fish_silver", "fish_gold" };
        private static readonly float[]  FishChance = { 0.65f, 0.28f, 0.07f };

        private PlayerCharacter _player;
        private float _castTimer;
        private bool  _isFishing;
        private float _biteTimer;
        private bool  _hasBite;
        private float _reelWindow;

        public static FishingSystem Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _player = GetComponent<PlayerCharacter>();
        }

        private void Update()
        {
            var item = _player?.Inventory?.SelectedItem;
            bool hasRod = item != null && item.toolType == ToolType.FishingRod;

            if (!_isFishing)
            {
                if (!hasRod) return;
                if (!InputReader.Pressed(GameAction.UseItem)) return;
                // Check standing in/near water
                var gen = GameSession.Instance?.World;
                if (gen == null) return;
                float water = gen.SeaLevel;
                if (_player.transform.position.y > water + 1.5f)
                {
                    GameEvents.Notify("Stand near water to fish.", GameEvents.WarnColor);
                    return;
                }
                StartFishing();
            }
            else
            {
                _castTimer -= Time.deltaTime;
                if (!_hasBite)
                {
                    if (_castTimer <= 0f) { _hasBite = true; _reelWindow = 2.5f; GameEvents.Notify("Fish biting! Press [F] to reel!", new Color(0.2f, 1f, 0.5f)); }
                }
                else
                {
                    _reelWindow -= Time.deltaTime;
                    if (InputReader.Pressed(GameAction.UseItem)) { CatchFish(); return; }
                    if (_reelWindow <= 0f) { StopFishing(false); GameEvents.Notify("The fish got away...", GameEvents.WarnColor); }
                }
                // Cancel with Escape or switch item
                if (!hasRod) StopFishing(false);
            }
        }

        private void StartFishing()
        {
            _isFishing = true;
            _hasBite   = false;
            _castTimer = Random.Range(5f, 14f);
            AudioService.Play("splash", _player.transform.position, 0.5f, 1f);
            GameEvents.Notify("Fishing... waiting for a bite.", new Color(0.6f, 0.9f, 1f));
        }

        private void CatchFish()
        {
            float r = Random.value;
            float acc = 0f;
            string fishId = FishIds[0];
            for (int i = 0; i < FishIds.Length; i++)
            {
                acc += FishChance[i];
                if (r <= acc) { fishId = FishIds[i]; break; }
            }
            _player.Inventory.Inventory.Add(fishId, 1);
            if (ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(8);
            GameEvents.Notify($"Caught: {fishId.Replace('_', ' ')}!", new Color(0.3f, 0.8f, 1f));
            AudioService.Play("splash", _player.transform.position, 0.6f, 1.3f);
            StopFishing(true);
        }

        private void StopFishing(bool success)
        {
            _isFishing = false;
            _hasBite   = false;
        }
    }
}
