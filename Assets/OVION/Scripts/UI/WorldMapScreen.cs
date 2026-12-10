using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Dunyo xaritasi ekrani. [M] tugmasi.</summary>
    public sealed class WorldMapScreen : UIWindow, IBuildable
    {
        private RectTransform _mapArea;
        private Image         _playerDot;
        private Text          _coordLabel;

        private readonly List<Image> _markers = new List<Image>();
        private float _mapSize = 400f;
        private float _worldScale = 500f; // world units per half map

        public void Build(UIManager ui)
        {
            var body = WindowFrame.Create(this, "World Map", new Vector2(620, 580), ui);

            // Map background
            var mapBg = UIFactory.Image(body, "MapBg", new Color(0.08f, 0.12f, 0.08f), null, true);
            mapBg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 0), new Vector2(_mapSize, _mapSize));
            _mapArea = mapBg.rectTransform;

            // Grid lines
            for (int i = -2; i <= 2; i++)
            {
                float t = i / 2f;
                var hLine = UIFactory.Image(_mapArea, $"H{i}", new Color(0.2f, 0.3f, 0.2f, 0.4f), null, true);
                hLine.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, t * _mapSize * 0.5f), new Vector2(_mapSize, 1f));
                var vLine = UIFactory.Image(_mapArea, $"V{i}", new Color(0.2f, 0.3f, 0.2f, 0.4f), null, true);
                vLine.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(t * _mapSize * 0.5f, 0), new Vector2(1f, _mapSize));
            }

            // Player dot
            _playerDot = UIFactory.Image(_mapArea, "Player", new Color(0.3f, 0.8f, 1f), UIFactory.Soft, true);
            _playerDot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(10f, 10f));

            // Coord label
            _coordLabel = UIFactory.Label(body, "Coords", "", 18, TextAnchor.MiddleCenter, UIFactory.TextDim);
            _coordLabel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0, 24), new Vector2(400, 28));

            // Legend
            AddLegend(body);
        }

        private void AddLegend(RectTransform body)
        {
            var items = new[] {
                (new Color(0.3f, 0.8f, 1f), "You"),
                (new Color(1f, 0.4f, 0.4f), "World Boss"),
                (new Color(1f, 0.85f, 0.1f), "Dungeon"),
                (new Color(0.5f, 1f, 0.5f), "Town"),
            };
            for (int i = 0; i < items.Length; i++)
            {
                var dot = UIFactory.Image(body, $"L{i}", items[i].Item1, UIFactory.Soft, true);
                dot.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(20, 24 + i * 22f), new Vector2(10, 10));
                UIFactory.Label(body, $"Lt{i}", items[i].Item2, 16, TextAnchor.MiddleLeft, UIFactory.TextDim)
                    .rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(36, 20 + i * 22f), new Vector2(80, 18));
            }
        }

        public override void Open()
        {
            base.Open();
            Refresh();
        }

        public override void Refresh()
        {
            var player = GameSession.Instance?.Player;
            if (player == null || _playerDot == null) return;

            Vector3 pos = player.transform.position;
            float mx = Mathf.Clamp(pos.x / _worldScale, -0.5f, 0.5f) * _mapSize;
            float mz = Mathf.Clamp(pos.z / _worldScale, -0.5f, 0.5f) * _mapSize;
            _playerDot.rectTransform.anchoredPosition = new Vector2(mx, mz);

            if (_coordLabel != null)
                _coordLabel.text = $"X: {pos.x:0}  Z: {pos.z:0}";
        }

        private void Update()
        {
            if (IsOpen) Refresh();
        }
    }
}
