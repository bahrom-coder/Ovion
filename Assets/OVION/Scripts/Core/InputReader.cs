using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Ovion
{
    public enum GameAction
    {
        Jump,
        Sprint,
        Crouch,
        Interact,
        UseItem,
        Attack,
        Cast,
        CycleSpell,
        Rotate,
        Drop,
        Deconstruct,
        Inventory,
        Crafting,
        Spellbook,
        Pause,
        QuickSave,
        QuickLoad,
        Hotbar1,
        Hotbar2,
        Hotbar3,
        Hotbar4,
        Hotbar5,
        Hotbar6,
        Hotbar7,
        Hotbar8,
        ToggleView,
        Dodge,
        Parry,
        Mount,
        Map,
        Journal,
        GemSocket,
        SkillTree,
        Multiplayer,
        WorldMap,
        Stats,
        Achievements,
        Bestiary,
        Enchanting,
        Sleep,
        Creative
    }

    /// <summary>
    /// Input source abstraction. The device provider reads keyboard/mouse; tests (and in the future,
    /// network-replicated players) supply their own provider.
    /// </summary>
    public interface IInputProvider
    {
        Vector2 Move { get; }
        Vector2 Look { get; }
        float Zoom { get; }
        bool Held(GameAction action);
        bool Pressed(GameAction action);
    }

    /// <summary>
    /// The real devices: keyboard + mouse, gamepad/controller, and on-screen touch controls on phones
    /// and tablets. While touch controls are active the mouse is ignored, because touchscreens also emit
    /// emulated mouse events that would otherwise double the look/attack input.
    /// </summary>
    public sealed class DeviceInputProvider : IInputProvider
    {
        private readonly KeyboardMouseInputProvider _km = new KeyboardMouseInputProvider();
        private readonly GamepadInputProvider _gp = new GamepadInputProvider();

        public Vector2 Move
        {
            get
            {
                Vector2 v = _km.Move + _gp.Move;
                if (TouchInput.Active) v += TouchInput.Move;
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        public Vector2 Look => TouchInput.Active ? TouchInput.Look : _km.Look + _gp.Look;
        public float Zoom => TouchInput.Active ? 0f : Mathf.Clamp(_km.Zoom + _gp.Zoom, -1f, 1f);

        public bool Held(GameAction action)
        {
            if (TouchInput.Active)
            {
                if (TouchInput.Held(action)) return true;
                if (action == GameAction.Attack || action == GameAction.Cast) return _gp.Held(action); // ignore emulated mouse
            }
            return _km.Held(action) || _gp.Held(action);
        }

        public bool Pressed(GameAction action)
        {
            if (TouchInput.Active)
            {
                if (TouchInput.Pressed(action)) return true;
                if (action == GameAction.Attack || action == GameAction.Cast) return _gp.Pressed(action);
            }
            return _km.Pressed(action) || _gp.Pressed(action);
        }
    }

    /// <summary>
    /// Standard gamepad / controller support using Unity Input System (left stick move, right stick look,
    /// triggers attack/cast, face buttons jump/dodge/interact/use, shoulders parry/cycle spell).
    /// </summary>
    public sealed class GamepadInputProvider : IInputProvider
    {
        private const float Deadzone = 0.18f;
        private const float TriggerThreshold = 0.5f;

#if ENABLE_INPUT_SYSTEM
        private int _triggerFrame = -1;
        private bool _rtDown, _ltDown, _rtPrev, _ltPrev;

        private void SampleTriggers(Gamepad gp)
        {
            int f = Time.frameCount;
            if (_triggerFrame == f) return;
            _triggerFrame = f;
            _rtPrev = _rtDown;
            _ltPrev = _ltDown;
            _rtDown = gp != null && gp.rightTrigger.ReadValue() > TriggerThreshold;
            _ltDown = gp != null && gp.leftTrigger.ReadValue() > TriggerThreshold;
        }

        private static Vector2 ApplyDeadzone(Vector2 v)
        {
            float m = v.magnitude;
            if (m < Deadzone) return Vector2.zero;
            float scaled = Mathf.Clamp01((m - Deadzone) / (1f - Deadzone));
            return (v / m) * scaled;
        }

        private static float FrameDt()
        {
            float dt = Time.unscaledDeltaTime;
            return dt > 0f ? Mathf.Min(dt, 0.05f) : 0.016f;
        }

        public Vector2 Move
        {
            get
            {
                var gp = Gamepad.current;
                return gp == null ? Vector2.zero : ApplyDeadzone(gp.leftStick.ReadValue());
            }
        }

        public Vector2 Look
        {
            get
            {
                var gp = Gamepad.current;
                if (gp == null) return Vector2.zero;
                return ApplyDeadzone(gp.rightStick.ReadValue()) * (FrameDt() * 950f);
            }
        }

        public float Zoom
        {
            get
            {
                var gp = Gamepad.current;
                if (gp == null) return 0f;
                float dir = (gp.dpad.up.isPressed ? 1f : 0f) - (gp.dpad.down.isPressed ? 1f : 0f);
                return dir * FrameDt() * 4f;
            }
        }

        private static UnityEngine.InputSystem.Controls.ButtonControl ButtonFor(Gamepad gp, GameAction a)
        {
            switch (a)
            {
                case GameAction.Jump: return gp.buttonSouth;
                case GameAction.Dodge: return gp.buttonEast;
                case GameAction.Interact: return gp.buttonWest;
                case GameAction.UseItem: return gp.buttonNorth;
                case GameAction.Sprint: return gp.leftStickButton;
                case GameAction.Crouch: return gp.rightStickButton;
                case GameAction.Parry: return gp.rightShoulder;
                case GameAction.CycleSpell: return gp.leftShoulder;
                case GameAction.Pause: return gp.startButton;
                case GameAction.Inventory: return gp.selectButton;
                default: return null;
            }
        }

        public bool Held(GameAction action)
        {
            var gp = Gamepad.current;
            if (gp == null) return false;
            SampleTriggers(gp);
            if (action == GameAction.Attack) return _rtDown;
            if (action == GameAction.Cast) return _ltDown;
            var btn = ButtonFor(gp, action);
            return btn != null && btn.isPressed;
        }

        public bool Pressed(GameAction action)
        {
            var gp = Gamepad.current;
            if (gp == null) return false;
            SampleTriggers(gp);
            if (action == GameAction.Attack) return _rtDown && !_rtPrev;
            if (action == GameAction.Cast) return _ltDown && !_ltPrev;
            var btn = ButtonFor(gp, action);
            return btn != null && btn.wasPressedThisFrame;
        }
#else
        public Vector2 Move => Vector2.zero;
        public Vector2 Look => Vector2.zero;
        public float Zoom => 0f;
        public bool Held(GameAction action) => false;
        public bool Pressed(GameAction action) => false;
#endif
    }

    /// <summary>
    /// Keyboard + mouse. Uses the Input System package when its backend is enabled,
    /// otherwise falls back to the legacy Input Manager so the project runs with either setting.
    /// </summary>
    public sealed class KeyboardMouseInputProvider : IInputProvider
    {
#if ENABLE_INPUT_SYSTEM
        private static Key KeyFor(GameAction a)
        {
            switch (a)
            {
                case GameAction.Jump: return Key.Space;
                case GameAction.Sprint: return Key.LeftShift;
                case GameAction.Crouch: return Key.LeftCtrl;
                case GameAction.Interact: return Key.E;
                case GameAction.UseItem: return Key.F;
                case GameAction.CycleSpell: return Key.Q;
                case GameAction.Rotate: return Key.R;
                case GameAction.Drop: return Key.G;
                case GameAction.Deconstruct: return Key.X;
                case GameAction.Inventory: return Key.Tab;
                case GameAction.Crafting: return Key.C;
                case GameAction.Spellbook: return Key.K;
                case GameAction.Pause: return Key.Escape;
                case GameAction.QuickSave: return Key.F5;
                case GameAction.QuickLoad: return Key.F9;
                case GameAction.Hotbar1: return Key.Digit1;
                case GameAction.Hotbar2: return Key.Digit2;
                case GameAction.Hotbar3: return Key.Digit3;
                case GameAction.Hotbar4: return Key.Digit4;
                case GameAction.Hotbar5: return Key.Digit5;
                case GameAction.Hotbar6: return Key.Digit6;
                case GameAction.Hotbar7: return Key.Digit7;
                case GameAction.Hotbar8: return Key.Digit8;
                case GameAction.ToggleView: return Key.V;
                case GameAction.Dodge: return Key.LeftAlt;
                case GameAction.Parry: return Key.Z;
                case GameAction.Mount: return Key.H;
                case GameAction.Map: return Key.M;
                case GameAction.Journal: return Key.J;
                case GameAction.GemSocket: return Key.T;
                case GameAction.SkillTree:    return Key.P;
                case GameAction.Multiplayer:  return Key.N;
                case GameAction.WorldMap:     return Key.F1;
                case GameAction.Stats:        return Key.O;
                case GameAction.Achievements: return Key.U;
                case GameAction.Bestiary:     return Key.B;
                case GameAction.Enchanting:   return Key.Y;
                case GameAction.Sleep:        return Key.F2;
                case GameAction.Creative:     return Key.F3;
                default: return Key.None;
            }
        }

        public Vector2 Move
        {
            get
            {
                var kb = Keyboard.current;
                if (kb == null) return Vector2.zero;
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                var v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        public Vector2 Look
        {
            get
            {
                var m = Mouse.current;
                return m == null ? Vector2.zero : m.delta.ReadValue();
            }
        }

        public float Zoom
        {
            get
            {
                var m = Mouse.current;
                return m == null ? 0f : Mathf.Clamp(m.scroll.ReadValue().y / 120f, -1f, 1f);
            }
        }

        public bool Held(GameAction action)
        {
            if (action == GameAction.Attack) return Mouse.current != null && Mouse.current.leftButton.isPressed;
            if (action == GameAction.Cast) return Mouse.current != null && Mouse.current.rightButton.isPressed;
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (action == GameAction.Inventory && kb.iKey.isPressed) return true;
            if (action == GameAction.Crouch && kb.leftCtrlKey.isPressed) return true;
            Key k = KeyFor(action);
            return k != Key.None && kb[k].isPressed;
        }

        public bool Pressed(GameAction action)
        {
            if (action == GameAction.Attack) return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (action == GameAction.Cast) return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (action == GameAction.Inventory && kb.iKey.wasPressedThisFrame) return true;
            Key k = KeyFor(action);
            return k != Key.None && kb[k].wasPressedThisFrame;
        }
#else
        private static KeyCode KeyFor(GameAction a)
        {
            switch (a)
            {
                case GameAction.Jump: return KeyCode.Space;
                case GameAction.Sprint: return KeyCode.LeftShift;
                case GameAction.Crouch: return KeyCode.LeftControl;
                case GameAction.Interact: return KeyCode.E;
                case GameAction.UseItem: return KeyCode.F;
                case GameAction.CycleSpell: return KeyCode.Q;
                case GameAction.Rotate: return KeyCode.R;
                case GameAction.Drop: return KeyCode.G;
                case GameAction.Deconstruct: return KeyCode.X;
                case GameAction.Inventory: return KeyCode.Tab;
                case GameAction.Crafting: return KeyCode.C;
                case GameAction.Spellbook: return KeyCode.K;
                case GameAction.Pause: return KeyCode.Escape;
                case GameAction.QuickSave: return KeyCode.F5;
                case GameAction.QuickLoad: return KeyCode.F9;
                case GameAction.Hotbar1: return KeyCode.Alpha1;
                case GameAction.Hotbar2: return KeyCode.Alpha2;
                case GameAction.Hotbar3: return KeyCode.Alpha3;
                case GameAction.Hotbar4: return KeyCode.Alpha4;
                case GameAction.Hotbar5: return KeyCode.Alpha5;
                case GameAction.Hotbar6: return KeyCode.Alpha6;
                case GameAction.Hotbar7: return KeyCode.Alpha7;
                case GameAction.Hotbar8: return KeyCode.Alpha8;
                case GameAction.ToggleView: return KeyCode.V;
                case GameAction.Dodge: return KeyCode.LeftAlt;
                case GameAction.Parry: return KeyCode.Z;
                case GameAction.Mount: return KeyCode.H;
                case GameAction.Map: return KeyCode.M;
                case GameAction.Journal: return KeyCode.J;
                case GameAction.GemSocket: return KeyCode.T;
                case GameAction.SkillTree:    return KeyCode.P;
                case GameAction.Multiplayer:  return KeyCode.N;
                case GameAction.WorldMap:     return KeyCode.F1;
                case GameAction.Stats:        return KeyCode.O;
                case GameAction.Achievements: return KeyCode.U;
                case GameAction.Bestiary:     return KeyCode.B;
                case GameAction.Enchanting:   return KeyCode.Y;
                case GameAction.Sleep:        return KeyCode.F2;
                case GameAction.Creative:     return KeyCode.F3;
                default: return KeyCode.None;
            }
        }

        public Vector2 Move
        {
            get
            {
                float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                var v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        // Legacy mouse axes are roughly pixel/10; scale so both backends feel identical.
        public Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        public float Zoom => Mathf.Clamp(Input.mouseScrollDelta.y, -1f, 1f);

        public bool Held(GameAction action)
        {
            if (action == GameAction.Attack) return Input.GetMouseButton(0);
            if (action == GameAction.Cast) return Input.GetMouseButton(1);
            if (action == GameAction.Inventory && Input.GetKey(KeyCode.I)) return true;
            KeyCode k = KeyFor(action);
            return k != KeyCode.None && Input.GetKey(k);
        }

        public bool Pressed(GameAction action)
        {
            if (action == GameAction.Attack) return Input.GetMouseButtonDown(0);
            if (action == GameAction.Cast) return Input.GetMouseButtonDown(1);
            if (action == GameAction.Inventory && Input.GetKeyDown(KeyCode.I)) return true;
            KeyCode k = KeyFor(action);
            return k != KeyCode.None && Input.GetKeyDown(k);
        }
#endif
    }

    /// <summary>Input provider driven by code. Used by automated tests.</summary>
    public sealed class ScriptedInputProvider : IInputProvider
    {
        private readonly System.Collections.Generic.HashSet<GameAction> _held = new System.Collections.Generic.HashSet<GameAction>();
        private readonly System.Collections.Generic.HashSet<GameAction> _pressed = new System.Collections.Generic.HashSet<GameAction>();

        public Vector2 Move { get; set; }
        public Vector2 Look { get; set; }
        public float Zoom { get; set; }

        public void SetHeld(GameAction a, bool held) { if (held) _held.Add(a); else _held.Remove(a); }
        public void Press(GameAction a) => _pressed.Add(a);
        public void ClearPresses() => _pressed.Clear();

        public bool Held(GameAction action) => _held.Contains(action);
        public bool Pressed(GameAction action) => _pressed.Contains(action);
    }

    /// <summary>
    /// Static input facade. Gameplay queries return neutral values while a menu is open,
    /// UI queries (menu toggles) always pass through.
    /// </summary>
    public static class InputReader
    {
        public static IInputProvider Provider = new DeviceInputProvider();
        public static bool GameplayEnabled = true;

        // Never pass a NaN/Infinity from any device on to gameplay: it would spread into the camera,
        // the character's velocity and position, and from there into the save file.
        public static Vector2 Move => GameplayEnabled ? Finite(Provider.Move) : Vector2.zero;
        public static Vector2 Look => GameplayEnabled ? Finite(Provider.Look) : Vector2.zero;
        public static float Zoom
        {
            get
            {
                if (!GameplayEnabled) return 0f;
                float z = Provider.Zoom;
                return float.IsNaN(z) || float.IsInfinity(z) ? 0f : z;
            }
        }

        private static Vector2 Finite(Vector2 v) => MathUtil.IsFinite(v) ? v : Vector2.zero;

        public static bool Held(GameAction a) => GameplayEnabled && Provider.Held(a);
        public static bool Pressed(GameAction a) => GameplayEnabled && Provider.Pressed(a);
        public static bool UIPressed(GameAction a) => Provider.Pressed(a);

        public static void ResetToDevice()
        {
            Provider = new DeviceInputProvider();
            GameplayEnabled = true;
        }
    }
}
