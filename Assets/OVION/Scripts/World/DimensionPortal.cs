using UnityEngine;
using System.Collections;

namespace Ovion
{
    public enum DimensionType { Overworld, Nether, End }

    /// <summary>O'lcham portali — Nether va End o'lamlarga o'tish.</summary>
    public sealed class DimensionPortal : MonoBehaviour, IInteractable
    {
        public DimensionType TargetDimension = DimensionType.Nether;
        public static DimensionType CurrentDimension { get; private set; } = DimensionType.Overworld;

        private bool _active;
        private Renderer[] _frames;
        private float _flicker;

        private void Awake()
        {
            _frames = GetComponentsInChildren<Renderer>();
        }

        private void Update()
        {
            // Flicker animation
            _flicker += Time.deltaTime * 3f;
            float glow = 0.7f + Mathf.Sin(_flicker) * 0.3f;
            Color col = PortalColor(TargetDimension);
            foreach (var r in _frames)
                r.material.color = new Color(col.r * glow, col.g * glow, col.b * glow, col.a);
        }

        public string GetPrompt(IInteractor i) =>
            $"[E] Enter portal → {TargetDimension}";

        public void Interact(IInteractor i)
        {
            if (_active) return;
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;
            StartCoroutine(Travel(pc));
        }

        private IEnumerator Travel(PlayerCharacter pc)
        {
            _active = true;
            GameEvents.Notify($"Entering {TargetDimension}...", PortalColor(TargetDimension));
            AudioService.Play("portal_enter", transform.position, 1f, 1f);

            // Fade (simple wait)
            yield return new WaitForSeconds(1.5f);

            CurrentDimension = TargetDimension;
            ApplyDimensionEffects(TargetDimension);

            // Teleport player to dimension spawn
            pc.transform.position = GetDimensionSpawn(TargetDimension);
            GameEvents.Notify($"Welcome to {TargetDimension}!", PortalColor(TargetDimension));
            VfxSystem.Burst(pc.transform.position + Vector3.up, PortalColor(TargetDimension), 30, 5f, 0.15f);

            yield return new WaitForSeconds(2f);
            _active = false;
        }

        private static void ApplyDimensionEffects(DimensionType dim)
        {
            var weather = WeatherSystem.Instance;
            switch (dim)
            {
                case DimensionType.Nether:
                    weather?.SetWeather(WeatherType.Clear, 999f);
                    if (DayNightCycle.Instance != null)
                        DayNightCycle.Instance.TimeOfDay = 12f;
                    // Spawn Nether mobs nearby
                    var player = GameSession.Instance?.Player;
                    if (player != null)
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            var pos = player.transform.position + Random.insideUnitSphere * 25f;
                            pos.y = player.transform.position.y;
                            WorldBoss.CreateAt(pos, "Nether_Demon");
                        }
                    }
                    break;
                case DimensionType.End:
                    weather?.SetWeather(WeatherType.Clear, 999f);
                    if (DayNightCycle.Instance != null)
                        DayNightCycle.Instance.TimeOfDay = 0f; // Always night
                    // Spawn End boss
                    if (GameSession.Instance?.Player != null)
                        WorldBoss.CreateAt(GameSession.Instance.Player.transform.position + Vector3.forward * 30f, "Ender_Dragon");
                    break;
                case DimensionType.Overworld:
                    weather?.SetWeather(WeatherType.Clear, 1f);
                    break;
            }
        }

        private static Vector3 GetDimensionSpawn(DimensionType dim)
        {
            var p = GameSession.Instance?.Player?.transform.position ?? Vector3.zero;
            switch (dim)
            {
                case DimensionType.Nether:  return p + new Vector3(500, 0, 500);
                case DimensionType.End:     return p + new Vector3(-500, 50, -500);
                default:                    return p;
            }
        }

        public static Color PortalColor(DimensionType dim)
        {
            switch (dim)
            {
                case DimensionType.Nether: return new Color(1f, 0.3f, 0.05f);
                case DimensionType.End:    return new Color(0.5f, 0.1f, 0.9f);
                default:                   return new Color(0.2f, 0.9f, 0.4f);
            }
        }

        public static DimensionPortal CreateAt(Vector3 pos, DimensionType target)
        {
            var root = new GameObject($"Portal_{target}");
            root.transform.position = pos;

            // Frame (obsidian-like border)
            Color frameCol = target == DimensionType.Nether
                ? new Color(0.1f, 0.07f, 0.15f)
                : new Color(0.05f, 0.05f, 0.1f);

            // Vertical pillars
            for (int side = -1; side <= 1; side += 2)
            {
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.transform.SetParent(root.transform);
                pillar.transform.localPosition = new Vector3(side * 1.5f, 2f, 0);
                pillar.transform.localScale    = new Vector3(0.5f, 5f, 0.5f);
                pillar.GetComponent<Renderer>().material.color = frameCol;
            }
            // Top/bottom bars
            for (int v = -1; v <= 1; v += 2)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.transform.SetParent(root.transform);
                bar.transform.localPosition = new Vector3(0, 2f + v * 2.25f, 0);
                bar.transform.localScale    = new Vector3(3.5f, 0.5f, 0.5f);
                bar.GetComponent<Renderer>().material.color = frameCol;
            }

            // Portal fill
            var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fill.transform.SetParent(root.transform);
            fill.transform.localPosition = new Vector3(0, 2f, 0.1f);
            fill.transform.localScale    = new Vector3(2.5f, 4f, 0.1f);
            Destroy(fill.GetComponent<Collider>());

            var portal = root.AddComponent<DimensionPortal>();
            portal.TargetDimension = target;
            portal._frames = root.GetComponentsInChildren<Renderer>();
            return portal;
        }
    }
}
