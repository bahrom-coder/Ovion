using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Shared state written by the on-screen touch controls (<see cref="TouchControls"/>) and read by
    /// <see cref="DeviceInputProvider"/>. Button presses are reported for exactly one frame, the frame
    /// after the touch arrived, so every gameplay system sees them once whatever its update order.
    /// </summary>
    public static class TouchInput
    {
        /// <summary>Look degrees scale: a full-height swipe turns about 115° at sensitivity 1.</summary>
        public const float LookScale = 0.9f;

        private static bool _init;
        private static bool _enabled;

        /// <summary>True on phones/tablets (or with the -ovion-touch command-line flag on desktop).</summary>
        public static bool Enabled
        {
            get
            {
                if (!_init)
                {
                    _init = true;
                    _enabled = Application.isMobilePlatform || HasFlag("-ovion-touch");
                }
                return _enabled;
            }
            set
            {
                _init = true;
                _enabled = value;
            }
        }

        public static bool Active => Enabled;

        private static bool HasFlag(string flag)
        {
            try
            {
                foreach (var a in Environment.GetCommandLineArgs())
                    if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        private static readonly int ActionCount = Enum.GetValues(typeof(GameAction)).Length;
        private static readonly bool[] HeldState = new bool[ActionCount];
        private static readonly bool[] ToggleState = new bool[ActionCount];
        private static readonly int[] PressFrame = NewFrames();

        private static int[] NewFrames()
        {
            var a = new int[ActionCount];
            for (int i = 0; i < a.Length; i++) a[i] = -10;
            return a;
        }

        private static Vector2 _move;

        /// <summary>Joystick direction (x = strafe, y = forward), magnitude 0..1.</summary>
        public static Vector2 Move
        {
            get => _move;
            set => _move = MathUtil.IsFinite(value) ? Vector2.ClampMagnitude(value, 1f) : Vector2.zero;
        }
        /// <summary>Joystick pushed all the way forward: sprint.</summary>
        public static bool StickSprint { get; set; }

        public static bool Held(GameAction a)
        {
            int i = (int)a;
            if (HeldState[i] || ToggleState[i]) return true;
            return a == GameAction.Sprint && StickSprint;
        }

        public static bool Pressed(GameAction a) => PressFrame[(int)a] == Time.frameCount - 1;

        public static void Press(GameAction a) => PressFrame[(int)a] = Time.frameCount;
        public static void SetHeld(GameAction a, bool held) => HeldState[(int)a] = held;
        public static bool Toggled(GameAction a) => ToggleState[(int)a];
        public static void SetToggled(GameAction a, bool on) => ToggleState[(int)a] = on;

        // ------------------------------------------------------------------ Look
        private static Vector2 _lookAcc, _lookPrev;
        private static int _lookFrame = -10;

        private static void RollLook()
        {
            int f = Time.frameCount;
            if (_lookFrame == f) return;
            _lookPrev = _lookFrame == f - 1 ? _lookAcc : Vector2.zero;
            _lookAcc = Vector2.zero;
            _lookFrame = f;
        }

        /// <summary>Adds a drag delta in screen pixels; normalised so phones of any resolution feel the same.</summary>
        public static void AddLook(Vector2 screenDelta)
        {
            // Simulated/edge-case pointer events can carry NaN deltas; one would poison the camera for good.
            if (!MathUtil.IsFinite(screenDelta)) return;
            RollLook();
            float norm = 1080f / Mathf.Max(1f, Screen.height);
            _lookAcc += screenDelta * norm * LookScale;
        }

        /// <summary>Drag accumulated during the previous frame (same one-frame latency as button presses).</summary>
        public static Vector2 Look
        {
            get
            {
                RollLook();
                return _lookPrev;
            }
        }

        /// <summary>Lets go of everything (controls hidden, menu opened, focus lost).</summary>
        public static void ReleaseAll()
        {
            Array.Clear(HeldState, 0, HeldState.Length);
            Move = Vector2.zero;
            StickSprint = false;
            _lookAcc = _lookPrev = Vector2.zero;
        }
    }
}
