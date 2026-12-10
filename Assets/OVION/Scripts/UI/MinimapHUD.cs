using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>HUD da pastki o'ng burchakdagi kichik minimap.</summary>
    public sealed class MinimapHUD : MonoBehaviour
    {
        public static MinimapHUD Instance { get; private set; }

        private RawImage   _mapImage;
        private RenderTexture _rt;
        private Camera     _minimapCam;
        private Transform  _playerDot;
        private Text       _coordsLabel;
        private Text       _timeLabel;

        private void Awake() => Instance = this;

        public void Build(UIManager ui)
        {
            // Container (bottom-right)
            var container = UIFactory.Panel(ui.transform, "MinimapHUD", new Color(0, 0, 0, 0.6f), false).gameObject;
            var crt = (RectTransform)container.transform;
            crt.anchorMin = new Vector2(0.78f, 0.02f);
            crt.anchorMax = new Vector2(0.98f, 0.30f);
            crt.offsetMin = crt.offsetMax = Vector2.zero;

            // RenderTexture for overhead camera
            _rt = new RenderTexture(256, 256, 16);

            // Minimap camera
            var camGo = new GameObject("MinimapCamera");
            _minimapCam = camGo.AddComponent<Camera>();
            _minimapCam.orthographic     = true;
            _minimapCam.orthographicSize = 80f;
            _minimapCam.transform.rotation = Quaternion.Euler(90, 0, 0);
            _minimapCam.targetTexture  = _rt;
            _minimapCam.cullingMask    = LayerMask.GetMask("Default", "Terrain");

            // Display
            var imgGo  = new GameObject("MinimapImage");
            imgGo.transform.SetParent(container.transform, false);
            _mapImage  = imgGo.AddComponent<RawImage>();
            _mapImage.texture = _rt;
            var irt    = (RectTransform)imgGo.transform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(5, 24); irt.offsetMax = new Vector2(-5, -5);

            // Player dot
            var dotGo = new GameObject("PlayerDot");
            dotGo.transform.SetParent(container.transform, false);
            var di    = dotGo.AddComponent<Image>();
            di.color  = Color.cyan;
            var drt   = (RectTransform)dotGo.transform;
            drt.anchorMin = new Vector2(0.5f, 0.5f); drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(10, 10);
            _playerDot = dotGo.transform;

            // Coord & time labels
            _coordsLabel = UIFactory.Label(container.transform, "Coords", "", 11, TextAnchor.LowerLeft, UIFactory.TextDim);
            _timeLabel   = UIFactory.Label(container.transform, "Time",   "", 11, TextAnchor.LowerRight, UIFactory.Gold);
            var clrt = (RectTransform)_coordsLabel.transform;
            clrt.anchorMin = Vector2.zero; clrt.anchorMax = new Vector2(0.6f, 0);
            clrt.sizeDelta = new Vector2(0, 22);
            var tlrt = (RectTransform)_timeLabel.transform;
            tlrt.anchorMin = new Vector2(0.4f, 0); tlrt.anchorMax = new Vector2(1f, 0);
            tlrt.sizeDelta = new Vector2(0, 22);
        }

        private void LateUpdate()
        {
            var player = GameSession.Instance?.Player;
            if (player == null || _minimapCam == null) return;

            var pos = player.transform.position;
            _minimapCam.transform.position = new Vector3(pos.x, pos.y + 150f, pos.z);

            if (_coordsLabel != null)
                _coordsLabel.text = $"{(int)pos.x}, {(int)pos.z}";

            if (_timeLabel != null && DayNightCycle.Instance != null)
            {
                float t = DayNightCycle.Instance.TimeOfDay;
                int h = (int)t;
                int m = (int)((t - h) * 60);
                _timeLabel.text = $"{h:00}:{m:00}";
            }
        }
    }
}
