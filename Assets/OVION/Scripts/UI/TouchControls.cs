using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// On-screen controls for phones and tablets: a floating move joystick on the left, drag anywhere
    /// else to look, and action buttons on the right. It sits behind the HUD in the canvas so hotbar
    /// slots and other HUD widgets still take taps first, and it hides itself whenever a menu is open.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        private RectTransform _safe;
        private GameObject _hud;
        private GameObject _buildRow;
        private Rect _lastSafeArea;

        public static TouchControls Create(RectTransform root, GameObject hud)
        {
            var rt = UIFactory.Rect("TouchControls", root).Stretch();
            var tc = rt.gameObject.AddComponent<TouchControls>();
            tc._hud = hud;
            tc.Build();
            tc._safe.gameObject.SetActive(false);
            return tc;
        }

        private void Build()
        {
            _safe = UIFactory.Rect("SafeArea", transform).Stretch();

            // Look: everything not covered by another control.
            var look = UIFactory.Image(_safe, "LookArea", new Color(0, 0, 0, 0), null, true);
            look.rectTransform.Stretch();
            look.gameObject.AddComponent<TouchLookArea>();

            // Move: floating joystick in the lower-left part of the screen.
            var stickArea = UIFactory.Image(_safe, "StickArea", new Color(0, 0, 0, 0), null, true);
            stickArea.rectTransform.anchorMin = Vector2.zero;
            stickArea.rectTransform.anchorMax = new Vector2(0.4f, 0.62f);
            stickArea.rectTransform.offsetMin = stickArea.rectTransform.offsetMax = Vector2.zero;
            stickArea.gameObject.AddComponent<TouchJoystick>().Build();

            // Main actions (bottom-right, above the active-spell panel).
            var br = new Vector2(1f, 0f);
            Button(br, new Vector2(-140, 290), 190, "HIT", GameAction.Attack, 30);
            Button(br, new Vector2(-350, 225), 130, "JUMP", GameAction.Jump);
            Button(br, new Vector2(-120, 490), 130, "CAST", GameAction.Cast);
            Button(br, new Vector2(-320, 420), 116, "GRAB", GameAction.Interact);
            Button(br, new Vector2(-500, 330), 100, "USE", GameAction.UseItem, 20);
            Button(br, new Vector2(-530, 190), 100, "CROUCH", GameAction.Crouch, 17, toggle: true);

            // Building placement extras, shown only while a piece is selected.
            _buildRow = UIFactory.Rect("BuildButtons", _safe).Stretch().gameObject;
            Button(br, new Vector2(-480, 500), 96, "ROTATE", GameAction.Rotate, 17, _buildRow.transform);
            Button(br, new Vector2(-620, 420), 96, "REMOVE", GameAction.Deconstruct, 17, _buildRow.transform);

            // Menus and camera (top-centre row).
            var row = new (string, GameAction)[]
            {
                ("MENU", GameAction.Pause), ("BAG", GameAction.Inventory), ("CRAFT", GameAction.Crafting),
                ("SPELLS", GameAction.Spellbook), ("NEXT", GameAction.CycleSpell), ("VIEW", GameAction.ToggleView)
            };
            const float w = 104f, gap = 12f;
            float x0 = -(row.Length - 1) * (w + gap) * 0.5f;
            for (int i = 0; i < row.Length; i++)
                Pill(new Vector2(x0 + i * (w + gap), -118), new Vector2(w, 58), row[i].Item1, row[i].Item2);
        }

        private TouchButton Button(Vector2 anchor, Vector2 pos, float size, string label, GameAction action, int font = 22, Transform parent = null, bool toggle = false)
        {
            var img = UIFactory.Image(parent ?? _safe, label, new Color(0.05f, 0.1f, 0.24f, 0.55f), UIFactory.Circle, true);
            img.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            UIFactory.AddGlowFrame(img, 0.5f);
            var t = UIFactory.Label(img.transform, "Text", label, font, TextAnchor.MiddleCenter, UIFactory.TextColor);
            t.rectTransform.Stretch();
            t.fontStyle = FontStyle.Bold;
            var b = img.gameObject.AddComponent<TouchButton>();
            b.Init(action, toggle, img);
            return b;
        }

        private void Pill(Vector2 pos, Vector2 size, string label, GameAction action)
        {
            var img = UIFactory.Image(_safe, label, new Color(0.04f, 0.08f, 0.2f, 0.6f), UIFactory.Rounded, true);
            img.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), pos, size);
            UIFactory.AddGlowFrame(img, 0.45f);
            var t = UIFactory.Label(img.transform, "Text", label, 18, TextAnchor.MiddleCenter, UIFactory.TextColor);
            t.rectTransform.Stretch();
            t.fontStyle = FontStyle.Bold;
            img.gameObject.AddComponent<TouchButton>().Init(action, false, img);
        }

        private void Update()
        {
            bool show = TouchInput.Enabled && _hud != null && _hud.activeInHierarchy && InputReader.GameplayEnabled;
            if (_safe.gameObject.activeSelf != show)
            {
                _safe.gameObject.SetActive(show);
                if (!show) TouchInput.ReleaseAll();
            }
            if (!show) return;

            var build = BuildingSystem.Instance;
            bool placing = build != null && build.IsPlacing;
            if (_buildRow.activeSelf != placing) _buildRow.SetActive(placing);

            ApplySafeArea();
        }

        /// <summary>Keeps the controls clear of notches and rounded corners.</summary>
        private void ApplySafeArea()
        {
            Rect sa = Screen.safeArea;
            if (sa == _lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            _lastSafeArea = sa;
            _safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            _safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) TouchInput.ReleaseAll();
        }
    }

    /// <summary>Drag to turn the camera. Follows one finger at a time.</summary>
    public sealed class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const int None = int.MinValue;
        private int _pointer = None;

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer == None) _pointer = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == _pointer) TouchInput.AddLook(e.delta);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == _pointer) _pointer = None;
        }

        private void OnDisable() => _pointer = None;
    }

    /// <summary>Floating joystick: the base appears where the thumb lands. Full forward push sprints.</summary>
    public sealed class TouchJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const int None = int.MinValue;
        private const float Radius = 130f;
        private const float DeadZone = 0.12f;

        private RectTransform _area, _base, _knob;
        private Image _knobImage;
        private Vector2 _restPos;
        private int _pointer = None;

        public void Build()
        {
            _area = (RectTransform)transform;
            _restPos = new Vector2(250f, 230f);
            var b = UIFactory.Image(_area, "Base", new Color(0.05f, 0.1f, 0.24f, 0.45f), UIFactory.Circle);
            _base = b.rectTransform;
            _base.Place(Vector2.zero, new Vector2(0.5f, 0.5f), _restPos, new Vector2(Radius * 2f, Radius * 2f));
            UIFactory.AddGlowFrame(b, 0.45f);
            _knobImage = UIFactory.Image(_base, "Knob", new Color(0.55f, 0.78f, 1f, 0.75f), UIFactory.Circle);
            _knob = _knobImage.rectTransform;
            _knob.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));
        }

        private bool Local(PointerEventData e, out Vector2 p)
        {
            // Positions relative to the area's bottom-left corner, matching the base's anchor.
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, e.position, e.pressEventCamera, out p);
            p -= _area.rect.min;
            return ok;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer != None) return;
            _pointer = e.pointerId;
            if (Local(e, out var p)) _base.anchoredPosition = p;
            UpdateStick(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == _pointer) UpdateStick(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            Release();
        }

        private void UpdateStick(PointerEventData e)
        {
            if (!Local(e, out var p)) return;
            Vector2 offset = Vector2.ClampMagnitude(p - _base.anchoredPosition, Radius);
            _knob.anchoredPosition = offset;
            Vector2 v = offset / Radius;
            float m = v.magnitude;
            v = m < DeadZone ? Vector2.zero : v.normalized * Mathf.InverseLerp(DeadZone, 1f, m);
            TouchInput.Move = v;
            TouchInput.StickSprint = m > 0.97f && v.y > 0.75f;
            _knobImage.color = TouchInput.StickSprint ? new Color(1f, 0.84f, 0.45f, 0.9f) : new Color(0.55f, 0.78f, 1f, 0.75f);
        }

        private void Release()
        {
            _pointer = None;
            TouchInput.Move = Vector2.zero;
            TouchInput.StickSprint = false;
            if (_base != null) _base.anchoredPosition = _restPos;
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            if (_knobImage != null) _knobImage.color = new Color(0.55f, 0.78f, 1f, 0.75f);
        }

        private void OnDisable() => Release();
    }

    /// <summary>A touch button mapped to a <see cref="GameAction"/>: press + hold, or an on/off toggle.</summary>
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private GameAction _action;
        private bool _toggle;
        private Image _image;
        private Color _idle;
        private int _downs;

        public void Init(GameAction action, bool toggle, Image image)
        {
            _action = action;
            _toggle = toggle;
            _image = image;
            _idle = image.color;
        }

        public void OnPointerDown(PointerEventData e)
        {
            _downs++;
            if (_toggle) TouchInput.SetToggled(_action, !TouchInput.Toggled(_action));
            else
            {
                TouchInput.Press(_action);
                TouchInput.SetHeld(_action, true);
            }
            if (_action == GameAction.Pause || _action == GameAction.Inventory || _action == GameAction.Crafting || _action == GameAction.Spellbook)
                AudioService.PlayUI("ui_click", 0.4f);
        }

        public void OnPointerUp(PointerEventData e)
        {
            _downs = Mathf.Max(0, _downs - 1);
            if (!_toggle && _downs == 0) TouchInput.SetHeld(_action, false);
        }

        private void OnDisable()
        {
            _downs = 0;
            if (!_toggle) TouchInput.SetHeld(_action, false);
        }

        private void Update()
        {
            bool lit = _toggle ? TouchInput.Toggled(_action) : _downs > 0;
            _image.color = lit ? new Color(0.25f, 0.5f, 1f, 0.85f) : _idle;
        }
    }
}
