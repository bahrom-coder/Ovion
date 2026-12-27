using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// Helpers that build the anime-fantasy uGUI widgets in code: procedurally generated rounded,
    /// circular and gradient sprites, panels, labels, buttons, sliders, bars and item slots.
    /// Keeping UI in code means no prefab wiring can silently break.
    /// </summary>
    public static class UIFactory
    {
        // Palette (anime obsidian glass): deep slate-navy translucent glass panels with crisp silver-ice
        // borders, vibrant blue primary CTAs, gold highlights and sakura accents.
        public static readonly Color PanelColor = new Color(0.03f, 0.048f, 0.105f, 0.88f);
        public static readonly Color PanelLight = new Color(0.075f, 0.115f, 0.225f, 0.94f);
        public static readonly Color SlotColor = new Color(0.045f, 0.072f, 0.155f, 0.92f);
        public static readonly Color SlotSelected = new Color(0.14f, 0.24f, 0.46f, 0.98f);
        public static readonly Color Primary = new Color(0.18f, 0.47f, 0.95f, 0.98f);
        public static readonly Color Glow = new Color(0.46f, 0.72f, 0.98f);
        public static readonly Color Accent = new Color(0.56f, 0.84f, 1f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.42f);
        public static readonly Color Sakura = new Color(1f, 0.6f, 0.78f);
        public static readonly Color TextColor = new Color(0.97f, 0.97f, 1f);
        public static readonly Color TextDim = new Color(0.75f, 0.78f, 0.90f);
        public static readonly Color Good = new Color(0.48f, 0.96f, 0.58f);
        public static readonly Color Bad = new Color(1f, 0.42f, 0.48f);

        private static Font _font;
        private static Sprite _rounded, _roundedSmall, _circle, _gradient, _soft, _glowFrame, _hGradient;

        /// <summary>Pixels the glow frame reaches outside the element it decorates.</summary>
        public const int GlowMargin = 10;

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Liberation Sans", "DejaVu Sans" }, 16);
                return _font;
            }
        }

        public static Sprite Rounded => _rounded != null ? _rounded : (_rounded = MakeRounded(64, 18, "Rounded"));
        public static Sprite RoundedSmall => _roundedSmall != null ? _roundedSmall : (_roundedSmall = MakeRounded(32, 8, "RoundedSmall"));
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeCircle(64));
        public static Sprite Gradient => _gradient != null ? _gradient : (_gradient = MakeGradient());
        public static Sprite Soft => _soft != null ? _soft : (_soft = MakeSoft(64));
        public static Sprite GlowFrame => _glowFrame != null ? _glowFrame : (_glowFrame = MakeGlowFrame());
        /// <summary>Horizontal fade: opaque on the left, transparent on the right.</summary>
        public static Sprite HGradient => _hGradient != null ? _hGradient : (_hGradient = MakeHGradient());

        /// <summary>
        /// Border overlay: a crisp 2 px line on the edge of a rounded rect, a soft glow outside it and a faint
        /// inner glow. The centre is transparent, so it is drawn on top of the element it decorates.
        /// </summary>
        private static Sprite MakeGlowFrame()
        {
            const int m = GlowMargin, r = 14, size = 2 * (m + r) + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "GlowFrame", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float half = size * 0.5f, inner = half - m;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Signed distance to the rounded rect inset by the glow margin (positive outside).
                float qx = Mathf.Abs(x + 0.5f - half) - (inner - r);
                float qy = Mathf.Abs(y + 0.5f - half) - (inner - r);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                float line = Mathf.Clamp01(1.35f - Mathf.Abs(d + 0.4f));
                float outer = d > 0f ? Mathf.Exp(-d / 3.2f) * 0.32f * Mathf.Clamp01((m - d) / 2.5f) : 0f;
                float innerGlow = d < 0f ? Mathf.Exp(d / 4.2f) * 0.16f : 0f;
                float a = Mathf.Max(line, Mathf.Max(outer, innerGlow));
                // Crisp light rim along the edge with subtle ambient falloff.
                float white = Mathf.Lerp(0.82f, 1f, line);
                px[y * size + x] = new Color(white, white, 1f, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = m + r + 2;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite MakeHGradient()
        {
            var tex = new Texture2D(64, 4, TextureFormat.RGBA32, false) { name = "HGradient", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[64 * 4];
            for (int x = 0; x < 64; x++)
            {
                float t = x / 63f;
                var c = new Color(1f, 1f, 1f, 1f - t * t * (3f - 2f * t));
                for (int y = 0; y < 4; y++) px[y * 64 + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 64, 4), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Adds the glowing blue border overlay to a UI element. Returns the overlay image.</summary>
        public static Image AddGlowFrame(Graphic target, float alpha = 0.8f, Color? color = null, float scale = 1f)
        {
            var c = color ?? Glow;
            c.a = alpha;
            var img = Image(target.transform, "GlowFrame", c, GlowFrame);
            img.pixelsPerUnitMultiplier = 1f / scale;
            float m = GlowMargin * scale;
            img.rectTransform.Stretch(-m, -m, -m, -m);
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return img;
        }

        private static Sprite MakeRounded(int size, int radius, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d + 0.5f);
                // Subtle top highlight gives panels a glassy anime feel.
                float shade = Mathf.Lerp(0.88f, 1f, y / (float)size);
                px[y * size + x] = new Color(shade, shade, shade, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = radius + 1;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Circle", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeSoft(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Soft", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                float a = Mathf.Clamp01(1f - d);
                px[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeGradient()
        {
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false) { name = "Gradient", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[4 * 64];
            for (int y = 0; y < 64; y++)
            {
                float t = y / 63f;
                var c = new Color(Mathf.Lerp(0.8f, 1f, t), Mathf.Lerp(0.8f, 1f, t), Mathf.Lerp(0.8f, 1f, t), 1f);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 4, 64), new Vector2(0.5f, 0.5f));
        }

        // ------------------------------------------------------------------ Layout helpers
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Anchors a rect: anchor = normalised point of the parent, pos = offset from it in pixels.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static Image Panel(Transform parent, string name, Color? color = null, bool border = true)
        {
            var img = Image(parent, name, color ?? PanelColor, Rounded, true);
            if (border) AddGlowFrame(img, 0.52f);
            return img;
        }

        /// <summary>Compact dark pill backdrop for hints, badges, prompts and toast notifications.</summary>
        public static Image Pill(Transform parent, string name, Color? color = null, bool border = true)
        {
            var img = Image(parent, name, color ?? new Color(0.025f, 0.04f, 0.095f, 0.78f), RoundedSmall, false);
            if (border) AddGlowFrame(img, 0.30f, null, 0.6f);
            return img;
        }

        /// <summary>Subtle rim highlight colour derived from an item's category and tier.</summary>
        public static Color TierColor(ItemDefinition def)
        {
            if (def == null) return new Color(Glow.r, Glow.g, Glow.b, 0.22f);
            if (def.category == ItemCategory.Magic || def.toolTier >= 3 || def.bonusMaxMana > 0f)
                return new Color(0.78f, 0.56f, 1f, 0.78f);
            if (def.toolTier == 2 || def.armor >= 10f)
                return new Color(0.40f, 0.78f, 1f, 0.68f);
            if (def.category == ItemCategory.Consumable)
                return new Color(0.42f, 0.90f, 0.58f, 0.55f);
            if (def.IsPlaceable)
                return new Color(0.95f, 0.72f, 0.40f, 0.52f);
            return new Color(Glow.r, Glow.g, Glow.b, 0.34f);
        }

        public static Text Label(Transform parent, string name, string text, int size, TextAnchor anchor = TextAnchor.MiddleLeft, Color? color = null, bool shadow = true)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color ?? TextColor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0.05f, 0.75f);
                s.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
        }

        /// <summary>Bright-blue call-to-action button (Continue, Craft, Begin Adventure).</summary>
        public static Button PrimaryButton(Transform parent, string name, string text, UnityAction onClick, int fontSize = 24)
        {
            var b = Button(parent, name, text, onClick, fontSize, Primary);
            var f = b.transform.Find("GlowFrame");
            if (f != null) f.GetComponent<Image>().color = new Color(0.6f, 0.85f, 1f, 1f);
            var t = ButtonText(b);
            t.fontStyle = FontStyle.Bold;
            return b;
        }

        public static Button Button(Transform parent, string name, string text, UnityAction onClick, int fontSize = 22, Color? color = null)
        {
            var img = Image(parent, name, color ?? PanelLight, Rounded, true);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.4f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.9f, 1f);
            colors.selectedColor = new Color(1.1f, 1.1f, 1.2f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.55f, 0.6f);
            colors.colorMultiplier = 1.4f;
            btn.colors = colors;
            AddGlowFrame(img, 0.55f);
            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
                btn.onClick.AddListener(() => AudioService.PlayUI("ui_click", 0.5f));
            }
            var label = Label(img.transform, "Text", text, fontSize, TextAnchor.MiddleCenter);
            label.rectTransform.Stretch(6, 6, 2, 2);
            return btn;
        }

        public static Text ButtonText(Button b) => b != null ? b.GetComponentInChildren<Text>() : null;

        /// <summary>Horizontal bar with a gradient fill and centred label. Returns the fill image.</summary>
        public static Image Bar(Transform parent, string name, Color fillColor, out Text label, float height = 18f)
        {
            var bg = Image(parent, name, new Color(0.02f, 0.03f, 0.085f, 0.90f), RoundedSmall);
            AddGlowFrame(bg, 0.24f, null, 0.5f);
            var fill = Image(bg.transform, "Fill", fillColor, RoundedSmall);
            fill.rectTransform.Stretch(2, 2, 2, 2);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.sprite = Gradient;
            label = Label(bg.transform, "Label", "", Mathf.RoundToInt(height * 0.72f), TextAnchor.MiddleCenter);
            label.rectTransform.Stretch(4, 4, 0, 0);
            label.fontStyle = FontStyle.Bold;
            return fill;
        }

        public static Slider Slider(Transform parent, string name, float min, float max, float value, bool whole, UnityAction<float> onChange)
        {
            var root = Rect(name, parent);
            var slider = root.gameObject.AddComponent<Slider>();
            var bg = Image(root, "Background", new Color(0.03f, 0.03f, 0.1f, 0.9f), RoundedSmall, true);
            bg.rectTransform.Stretch(0, 0, 8, 8);
            var fillArea = Rect("FillArea", root).Stretch(4, 4, 10, 10);
            var fill = Image(fillArea, "Fill", Accent, RoundedSmall);
            fill.rectTransform.Stretch();
            var handleArea = Rect("HandleArea", root).Stretch(10, 10, 0, 0);
            var handle = Image(handleArea, "Handle", Gold, Circle, true);
            handle.rectTransform.sizeDelta = new Vector2(22, 0);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            slider.value = value;
            if (onChange != null) slider.onValueChanged.AddListener(onChange);
            return slider;
        }

        public static InputField InputField(Transform parent, string name, string placeholder, string value)
        {
            var img = Image(parent, name, new Color(0.03f, 0.03f, 0.1f, 0.9f), Rounded, true);
            var field = img.gameObject.AddComponent<InputField>();
            var text = Label(img.transform, "Text", "", 22, TextAnchor.MiddleLeft, TextColor, false);
            text.rectTransform.Stretch(14, 14, 4, 4);
            text.supportRichText = false;
            var ph = Label(img.transform, "Placeholder", placeholder, 22, TextAnchor.MiddleLeft, TextDim, false);
            ph.rectTransform.Stretch(14, 14, 4, 4);
            ph.fontStyle = FontStyle.Italic;
            field.textComponent = text;
            field.placeholder = ph;
            field.text = value;
            field.characterLimit = 32;
            return field;
        }

        public static VerticalLayoutGroup VerticalLayout(GameObject go, float spacing, RectOffset padding, TextAnchor align = TextAnchor.UpperCenter)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding;
            v.childAlignment = align;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            return v;
        }

        public static LayoutElement Layout(Component c, float height = -1, float width = -1, float flexW = -1)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (height >= 0) le.preferredHeight = height;
            if (width >= 0) le.preferredWidth = width;
            if (flexW >= 0) le.flexibleWidth = flexW;
            return le;
        }

        /// <summary>Scroll view with a vertical layout content. Returns the content transform.</summary>
        public static RectTransform ScrollList(Transform parent, string name, out ScrollRect scroll)
        {
            var root = Image(parent, name, new Color(0, 0, 0, 0.18f), Rounded, true);
            scroll = root.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect("Viewport", root.transform).Stretch(4, 4, 4, 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VerticalLayout(content.gameObject, 6, new RectOffset(4, 4, 4, 4));
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false); // layout groups ignore it immediately; Destroy happens at frame end
                DestroySafe(child);
            }
        }

        /// <summary>Destroy in Play mode, DestroyImmediate in Edit mode (the editor's design preview builds the UI there).</summary>
        public static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public static string FormatTime(float seconds)
        {
            var ts = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));
            return ts.TotalHours >= 1 ? $"{(int)ts.TotalHours}h {ts.Minutes:00}m" : $"{ts.Minutes}m {ts.Seconds:00}s";
        }
    }

    /// <summary>Visual item slot: rounded frame, coloured gem icon with glyph, count and durability.</summary>
    public sealed class ItemSlotView : MonoBehaviour
    {
        public Image Frame { get; private set; }
        public Image Border { get; private set; }
        public Image Icon { get; private set; }
        public Text Glyph { get; private set; }
        public Text Count { get; private set; }
        public Text KeyHint { get; private set; }
        public Image Durability { get; private set; }
        public Button Button { get; private set; }
        public int Index { get; set; }

        private string _shownId;
        private int _shownCount = -1;
        private int _shownDurability = int.MinValue;
        private bool _highlight;
        private Color _restingBorder = new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.24f);

        public static ItemSlotView Create(Transform parent, string name, float size, Action<ItemSlotView> onClick)
        {
            var frame = UIFactory.Image(parent, name, UIFactory.SlotColor, UIFactory.Rounded, true);
            frame.rectTransform.sizeDelta = new Vector2(size, size);
            var v = frame.gameObject.AddComponent<ItemSlotView>();
            v.Frame = frame;
            v.Border = UIFactory.AddGlowFrame(frame, 0.24f, null, Mathf.Clamp(size / 80f, 0.5f, 1f));
            v.Icon = UIFactory.Image(frame.transform, "Icon", Color.white, UIFactory.Rounded);
            v.Icon.rectTransform.Stretch(size * 0.1f, size * 0.1f, size * 0.1f, size * 0.1f);
            v.Glyph = UIFactory.Label(v.Icon.transform, "Glyph", "", Mathf.RoundToInt(size * 0.3f), TextAnchor.MiddleCenter);
            v.Glyph.rectTransform.Stretch();
            v.Glyph.fontStyle = FontStyle.Bold;
            v.Count = UIFactory.Label(frame.transform, "Count", "", Mathf.RoundToInt(size * 0.25f), TextAnchor.LowerRight);
            v.Count.rectTransform.Stretch(2, 6, 2, 3);
            v.Count.fontStyle = FontStyle.Bold;
            v.KeyHint = UIFactory.Label(frame.transform, "Key", "", Mathf.RoundToInt(size * 0.2f), TextAnchor.UpperLeft, new Color(UIFactory.TextDim.r, UIFactory.TextDim.g, UIFactory.TextDim.b, 0.85f));
            v.KeyHint.rectTransform.Stretch(6, 2, 3, 2);
            var durBg = UIFactory.Image(frame.transform, "DurabilityBg", new Color(0, 0, 0, 0.6f));
            durBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 5), new Vector2(size * 0.7f, 4));
            v.Durability = UIFactory.Image(durBg.transform, "Fill", UIFactory.Good);
            v.Durability.rectTransform.Stretch();
            v.Durability.type = Image.Type.Filled;
            v.Durability.fillMethod = Image.FillMethod.Horizontal;
            v.Durability.sprite = UIFactory.Gradient;
            v.Button = frame.gameObject.AddComponent<Button>();
            v.Button.transition = Selectable.Transition.ColorTint;
            if (onClick != null) v.Button.onClick.AddListener(() => onClick(v));
            v.Set(ItemStack.Empty, null);
            return v;
        }

        public void SetHighlight(bool on, Color? color = null)
        {
            if (_highlight == on && color == null) return;
            _highlight = on;
            Frame.color = on ? (color ?? UIFactory.SlotSelected) : UIFactory.SlotColor;
            if (Border != null) Border.color = on ? new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.98f) : _restingBorder;
        }

        public void Set(ItemStack stack, ItemDefinition def)
        {
            if (stack.itemId == _shownId && stack.count == _shownCount && stack.durability == _shownDurability) return;
            _shownId = stack.itemId;
            _shownCount = stack.count;
            _shownDurability = stack.durability;
            bool empty = stack.IsEmpty || def == null;
            _restingBorder = empty ? new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.22f) : UIFactory.TierColor(def);
            if (!_highlight && Border != null) Border.color = _restingBorder;
            Icon.enabled = !empty;
            Glyph.enabled = !empty;
            Count.enabled = !empty && stack.count > 1;
            Durability.transform.parent.gameObject.SetActive(!empty && def.HasDurability);
            if (empty) return;
            var icon = def.icon != null ? def.icon : ItemIcons.Get(def);
            if (icon != null)
            {
                Icon.sprite = icon;
                Icon.type = Image.Type.Simple;
                Icon.preserveAspect = true;
                Icon.color = Color.white;
                Glyph.text = string.Empty;
            }
            else
            {
                Icon.sprite = UIFactory.Rounded;
                Icon.type = Image.Type.Sliced;
                Icon.color = def.iconColor;
                Glyph.text = def.iconGlyph;
                float lum = def.iconColor.r * 0.3f + def.iconColor.g * 0.59f + def.iconColor.b * 0.11f;
                Glyph.color = lum > 0.6f ? new Color(0.1f, 0.08f, 0.2f) : Color.white;
            }
            Count.text = stack.count.ToString();
            if (def.HasDurability)
            {
                float f = Mathf.Clamp01(stack.durability / (float)def.maxDurability);
                Durability.fillAmount = f;
                Durability.color = Color.Lerp(UIFactory.Bad, UIFactory.Good, f);
            }
        }
    }
}
