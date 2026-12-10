using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Aktiv status effektlar (zahar, yong'in, muzlash) HUD da ko'rsatish.</summary>
    public sealed class StatusEffectsHUD : MonoBehaviour
    {
        public static StatusEffectsHUD Instance { get; private set; }

        private Transform _container;
        private readonly List<(string name, Image icon, Text label)> _slots =
            new List<(string, Image, Text)>();

        private void Awake() => Instance = this;

        public void Build(UIManager ui)
        {
            var go = new GameObject("StatusEffectsHUD");
            go.transform.SetParent(ui.transform, false);
            _container = go.transform;
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.01f, 0.12f);
            rt.anchorMax = new Vector2(0.12f, 0.45f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var vl = go.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 4;
            vl.childAlignment = TextAnchor.UpperLeft;
            vl.childControlWidth  = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
        }

        private void Update()
        {
            if (_container == null) return;
            foreach (Transform child in _container) Destroy(child.gameObject);
            _slots.Clear();

            var player = GameSession.Instance?.Player;
            if (player == null) return;

            ShowIfPresent<BurnEffect>(player,  "🔥 Burning",  new Color(1f, 0.4f, 0.1f));
            ShowIfPresent<SlowEffect>(player,  "❄ Slowed",    new Color(0.4f, 0.8f, 1f));
            ShowIfPresent<PoisonEffect>(player,"☠ Poisoned",  new Color(0.4f, 1f, 0.3f));
        }

        private void ShowIfPresent<T>(PlayerCharacter player, string label, Color color) where T : MonoBehaviour
        {
            if (player.GetComponent<T>() == null) return;

            var row = new GameObject(label);
            row.transform.SetParent(_container, false);
            var rowRt = row.AddComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0, 28);

            // Color bar
            var img = UIFactory.Image(_container, $"{label}_bg", new Color(color.r, color.g, color.b, 0.4f));

            // Label
            var txt = UIFactory.Label(row.transform, "Lbl", label, 13, TextAnchor.MiddleLeft, color);
            var trt = (RectTransform)txt.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(6, 0); trt.offsetMax = Vector2.zero;
        }
    }
}
