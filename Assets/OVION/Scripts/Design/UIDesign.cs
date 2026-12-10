using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// Designer overrides for the code-built UI. The UI (HUD, menus, windows) is created by code each time
    /// the game starts, so it can not be edited in Edit mode. Instead: press Play, select any UI object
    /// under OVION_Bootstrap ▸ UI and move / resize / recolour / hide it in the Scene view or Inspector.
    /// The OVION.Editor recorder stores each change here (Resources/OVION/Design/UIDesign.asset) and
    /// <see cref="UIDesignApplier"/> re-applies it every time the UI is built, also in builds.
    /// </summary>
    [CreateAssetMenu(menuName = "OVION/Design/UI Design", fileName = "UIDesign")]
    public sealed class UIDesign : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Path below the UI root, e.g. HUD/Vitals/HP.")] public string path;
            public bool enabled = true;

            [Header("Rect")]
            public Vector2 anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta;
            public Vector3 scale = Vector3.one;
            public float rotation;

            [Header("Look")]
            public bool hidden;
            public bool hasColor;
            public Color color = Color.white;
            public bool hasText;
            public int fontSize;
            public FontStyle fontStyle;
            public TextAnchor alignment;
            [Tooltip("Empty = keep the text the game writes.")] public string textOverride = "";
        }

        public List<Entry> entries = new List<Entry>();

        public Entry Find(string path)
        {
            foreach (var e in entries) if (e.path == path) return e;
            return null;
        }

        /// <summary>Returns the entry for <paramref name="path"/>, creating it from the object's current rect.</summary>
        public Entry GetOrAdd(string path, RectTransform t)
        {
            var e = Find(path);
            if (e != null) return e;
            e = new Entry { path = path };
            CaptureRect(e, t);
            entries.Add(e);
            return e;
        }

        // The recorder captures only the part the designer changed, so e.g. a slot's highlight colour that
        // the game animates is not frozen just because the slot was moved.
        public static void CaptureRect(Entry e, RectTransform t)
        {
            e.anchorMin = t.anchorMin;
            e.anchorMax = t.anchorMax;
            e.pivot = t.pivot;
            e.anchoredPosition = t.anchoredPosition;
            e.sizeDelta = t.sizeDelta;
            e.scale = t.localScale;
            e.rotation = t.localEulerAngles.z;
        }

        public static void CaptureColor(Entry e, Graphic g)
        {
            if (g == null) return;
            e.hasColor = true;
            e.color = g.color;
        }

        public static void CaptureText(Entry e, Text text)
        {
            if (text == null) return;
            e.hasText = true;
            e.fontSize = text.fontSize;
            e.fontStyle = text.fontStyle;
            e.alignment = text.alignment;
        }

        public static void Apply(Entry e, RectTransform t)
        {
            if (e == null || t == null || !e.enabled) return;
            t.anchorMin = e.anchorMin;
            t.anchorMax = e.anchorMax;
            t.pivot = e.pivot;
            t.anchoredPosition = e.anchoredPosition;
            t.sizeDelta = e.sizeDelta;
            t.localScale = e.scale;
            t.localEulerAngles = new Vector3(0f, 0f, e.rotation);
            if (e.hidden) t.gameObject.SetActive(false);
            if (e.hasColor)
            {
                var g = t.GetComponent<Graphic>();
                if (g != null) g.color = e.color;
            }
            if (e.hasText)
            {
                var text = t.GetComponent<Text>();
                if (text != null)
                {
                    text.fontSize = e.fontSize;
                    text.fontStyle = e.fontStyle;
                    text.alignment = e.alignment;
                    if (!string.IsNullOrEmpty(e.textOverride)) text.text = e.textOverride;
                }
            }
        }

        /// <summary>Path of <paramref name="t"/> relative to <paramref name="root"/> ("" for the root).</summary>
        public static string PathOf(Transform t, Transform root)
        {
            if (t == null || t == root) return string.Empty;
            var parts = new List<string>();
            for (var c = t; c != null && c != root; c = c.parent) parts.Add(c.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }

    /// <summary>
    /// Sits on the UI root and applies <see cref="UIDesign"/> overrides to the code-built UI: once after the
    /// UI is built and then, a few times a second, to objects the game creates later (list rows, popups).
    /// Each object is styled once, so the game can still animate or update it afterwards.
    /// </summary>
    public sealed class UIDesignApplier : MonoBehaviour
    {
        public UIDesign Design { get; private set; }
        private readonly Dictionary<UIDesign.Entry, RectTransform> _appliedTo = new Dictionary<UIDesign.Entry, RectTransform>();
        private float _timer;

        public void Initialize(UIDesign design)
        {
            Design = design;
            ApplyAll(true);
        }

        /// <summary>Applies every entry. <paramref name="force"/> re-applies already styled objects too.</summary>
        public void ApplyAll(bool force)
        {
            if (Design == null) return;
            foreach (var e in Design.entries)
            {
                if (e == null || !e.enabled || string.IsNullOrEmpty(e.path)) continue;
                var t = transform.Find(e.path) as RectTransform;
                if (t == null) continue;
                if (!force && _appliedTo.TryGetValue(e, out var done) && ReferenceEquals(done, t))
                {
                    // Hidden stays hidden even if the game switches the object back on.
                    if (e.hidden && t.gameObject.activeSelf) t.gameObject.SetActive(false);
                    continue;
                }
                UIDesign.Apply(e, t);
                _appliedTo[e] = t;
            }
        }

        /// <summary>Marks an object as styled so it is not re-styled (the editor recorder calls this while you edit it).</summary>
        public void MarkApplied(UIDesign.Entry e, RectTransform t)
        {
            if (e != null && t != null) _appliedTo[e] = t;
        }

        private void LateUpdate()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.3f;
            ApplyAll(false);
        }
    }
}
