using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// Circular north-up minimap with compass letters, a player arrow and an Ancient Tower marker.
    /// The terrain image is sampled from the world generator (biome colour + hill shading + water depth),
    /// a few rows per frame so it never causes a hitch, and re-centred when the player has moved far enough.
    /// </summary>
    public sealed class MiniMap : MonoBehaviour
    {
        private const int Res = 128;
        private const float MetresPerPixel = 3f;
        private const float Span = Res * MetresPerPixel;     // metres covered by the texture
        private const float Visible = 0.72f;                  // fraction of the texture shown in the circle
        private const int RowsPerFrame = 6;

        private RawImage _map;
        private RectTransform _arrow, _tower, _mapRect;
        private Texture2D _tex;
        private Color32[] _px;
        private Vector2 _centre, _pendingCentre;
        private int _row = -1;
        private bool _hasImage;
        private float _radius;

        public static MiniMap Create(Transform parent, float size)
        {
            var root = UIFactory.Rect("MiniMap", parent);
            var mm = root.gameObject.AddComponent<MiniMap>();
            mm.Build(size);
            return mm;
        }

        private void Build(float size)
        {
            _radius = size * 0.5f;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(size, size);
            var back = UIFactory.Image(transform, "Back", new Color(0.03f, 0.06f, 0.14f, 0.9f), UIFactory.Circle);
            back.rectTransform.Stretch();
            var mask = UIFactory.Image(transform, "Mask", Color.white, UIFactory.Circle);
            mask.rectTransform.Stretch(4, 4, 4, 4);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _tex = new Texture2D(Res, Res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "MiniMap" };
            _px = new Color32[Res * Res];
            var mapGo = UIFactory.Rect("Map", mask.transform).Stretch();
            _map = mapGo.gameObject.AddComponent<RawImage>();
            _map.texture = _tex;
            _map.raycastTarget = false;
            _map.color = new Color(1, 1, 1, 0f);
            _mapRect = mapGo;

            // Outer compass bezel & cardinal medallions (seated outside the terrain disk so N/E/S/W never overlap map pixels).
            var bezel = UIFactory.Image(transform, "Bezel", new Color(0.03f, 0.048f, 0.105f, 0.92f), UIFactory.Circle);
            bezel.rectTransform.Stretch(-12, -12, -12, -12);
            bezel.transform.SetAsFirstSibling();
            var ring = UIFactory.AddGlowFrame(bezel, 0.48f);
            ring.sprite = UIFactory.Circle;
            ring.type = Image.Type.Simple;
            ring.rectTransform.Stretch(-2, -2, -2, -2);
            ring.color = new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.45f);
            ring.transform.SetAsFirstSibling();
            string[] letters = { "N", "E", "S", "W" };
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                Vector2 pipPos = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (_radius + 5f);
                var pip = UIFactory.Image(transform, "Compass_" + letters[i], new Color(0.03f, 0.05f, 0.11f, 0.96f), UIFactory.Circle);
                pip.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pipPos, new Vector2(22, 22));
                var l = UIFactory.Label(pip.transform, letters[i], letters[i], 14, TextAnchor.MiddleCenter, i == 0 ? UIFactory.Gold : UIFactory.TextColor);
                l.fontStyle = FontStyle.Bold;
                l.rectTransform.Stretch();
            }

            var tower = UIFactory.Label(transform, "Tower", "◆", 20, TextAnchor.MiddleCenter, new Color(0.55f, 0.9f, 1f));
            _tower = tower.rectTransform;
            _tower.sizeDelta = new Vector2(24, 24);
            var arrow = UIFactory.Label(transform, "Player", "▲", 20, TextAnchor.MiddleCenter, UIFactory.Gold);
            _arrow = arrow.rectTransform;
            _arrow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
        }

        private void Update()
        {
            var session = GameSession.Instance;
            var player = session != null ? session.Player : null;
            if (player == null || session.World == null) return;
            var gen = session.World;
            Vector3 pos = player.transform.position;
            var p2 = new Vector2(pos.x, pos.z);

            // Start a new image when the player nears the edge of the current one.
            if (_row < 0 && (!_hasImage || (p2 - _centre).magnitude > Span * (1f - Visible) * 0.4f))
            {
                _pendingCentre = new Vector2(Mathf.Round(p2.x / MetresPerPixel), Mathf.Round(p2.y / MetresPerPixel)) * MetresPerPixel;
                _row = 0;
            }
            if (_row >= 0)
            {
                for (int n = 0; n < RowsPerFrame && _row < Res; n++, _row++) SampleRow(gen, _row);
                if (_row >= Res)
                {
                    _tex.SetPixels32(_px);
                    _tex.Apply(false);
                    _centre = _pendingCentre;
                    _hasImage = true;
                    _map.color = Color.white;
                    _row = -1;
                }
            }

            if (_hasImage)
            {
                Vector2 off = (p2 - _centre) / Span;
                _map.uvRect = new Rect(0.5f - Visible * 0.5f + off.x, 0.5f - Visible * 0.5f + off.y, Visible, Visible);
            }
            float yaw = player.transform.eulerAngles.y;
            _arrow.localRotation = Quaternion.Euler(0, 0, -yaw);

            // Tower marker: on the map when in range, pinned to the rim otherwise.
            var top = SkyLandmarks.TowerTop;
            _tower.gameObject.SetActive(top.HasValue);
            if (top.HasValue)
            {
                Vector2 d = new Vector2(top.Value.x, top.Value.z) - p2;
                float pxPerMetre = (_radius - 4f) / (Span * Visible * 0.5f);
                Vector2 ui = d * pxPerMetre;
                float max = _radius - 16f;
                if (ui.magnitude > max) ui = ui.normalized * max;
                _tower.anchoredPosition = ui;
                _tower.anchorMin = _tower.anchorMax = new Vector2(0.5f, 0.5f);
            }
        }

        private void SampleRow(WorldGenerator gen, int y)
        {
            float sea = gen.SeaLevel;
            float z = _pendingCentre.y + (y - Res * 0.5f) * MetresPerPixel;
            float prevH = gen.GetHeight(_pendingCentre.x - Res * 0.5f * MetresPerPixel - MetresPerPixel, z);
            for (int x = 0; x < Res; x++)
            {
                float wx = _pendingCentre.x + (x - Res * 0.5f) * MetresPerPixel;
                float h = gen.GetHeight(wx, z);
                Color c;
                if (h < sea)
                {
                    float depth = Mathf.Clamp01((sea - h) / 12f);
                    c = Color.Lerp(new Color(0.35f, 0.78f, 0.92f), new Color(0.08f, 0.22f, 0.5f), depth);
                }
                else
                {
                    c = WorldGenerator.BiomeGroundColor(gen.GetBiome(wx, z, h));
                    // Hill shading from the west-east slope, plus a little altitude brightening.
                    float shade = Mathf.Clamp((h - prevH) * 0.25f, -0.35f, 0.35f);
                    c = c * (1f + shade) + Color.white * Mathf.Clamp01((h - sea) / 400f) * 0.25f;
                    if (h < sea + 1.2f) c = Color.Lerp(c, new Color(0.92f, 0.86f, 0.62f), 0.6f);
                }
                prevH = h;
                c.a = 1f;
                _px[y * Res + x] = c;
            }
        }

        private void OnDestroy()
        {
            if (_tex != null) UIFactory.DestroySafe(_tex);
        }
    }

    /// <summary>Main quest tracker: guides the player to the Ancient Tower with a live distance.</summary>
    public sealed class QuestTracker : MonoBehaviour
    {
        private Text _objective, _distance;
        private float _timer;

        public static QuestTracker Create(Transform parent)
        {
            var panel = UIFactory.Panel(parent, "Quest", new Color(0.03f, 0.048f, 0.105f, 0.84f));
            var q = panel.gameObject.AddComponent<QuestTracker>();
            var head = UIFactory.Label(panel.transform, "Head", "◆  Main Quest", 19, TextAnchor.UpperLeft, UIFactory.Gold);
            head.rectTransform.Stretch(14, 10, 8, 0);
            head.fontStyle = FontStyle.Bold;
            q._objective = UIFactory.Label(panel.transform, "Objective", "", 18, TextAnchor.UpperLeft, UIFactory.TextColor);
            q._objective.rectTransform.Stretch(16, 10, 34, 0);
            q._distance = UIFactory.Label(panel.transform, "Distance", "", 20, TextAnchor.LowerRight, UIFactory.Gold);
            q._distance.rectTransform.Stretch(10, 14, 0, 8);
            q._distance.fontStyle = FontStyle.Bold;
            return q;
        }

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.25f;
            var player = GameSession.Instance != null ? GameSession.Instance.Player : null;
            var top = SkyLandmarks.TowerTop;
            if (player == null || !top.HasValue)
            {
                _objective.text = "";
                _distance.text = "";
                return;
            }
            Vector3 p = player.transform.position;
            float d = new Vector2(top.Value.x - p.x, top.Value.z - p.z).magnitude;
            if (d < 120f)
            {
                _objective.text = "The Ancient Tower floats above you.\n<color=#c8cce8>Find a way up…</color>";
                _distance.text = "";
            }
            else
            {
                _objective.text = "Find the Ancient Tower\n<color=#c8cce8>• Follow the ◆ on the minimap</color>";
                _distance.text = d >= 1000f ? $"{d / 1000f:0.0} km" : $"{d:0} m";
            }
        }
    }
}
