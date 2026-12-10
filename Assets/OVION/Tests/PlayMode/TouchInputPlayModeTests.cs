using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ovion.Tests
{
    /// <summary>On-screen touch controls feeding the device input provider.</summary>
    public class TouchInputPlayModeTests
    {
        private bool _wasEnabled;

        [SetUp]
        public void SetUp()
        {
            _wasEnabled = TouchInput.Enabled;
            TouchInput.Enabled = true;
            TouchInput.ReleaseAll();
        }

        [TearDown]
        public void TearDown()
        {
            TouchInput.ReleaseAll();
            TouchInput.SetToggled(GameAction.Crouch, false);
            TouchInput.Enabled = _wasEnabled;
        }

        [UnityTest]
        public IEnumerator TouchPressIsReportedForExactlyOneFrame()
        {
            var device = new DeviceInputProvider();
            TouchInput.Press(GameAction.Jump);
            Assert.IsFalse(device.Pressed(GameAction.Jump), "press shows up the frame after the touch");
            yield return null;
            Assert.IsTrue(device.Pressed(GameAction.Jump));
            yield return null;
            Assert.IsFalse(device.Pressed(GameAction.Jump), "press must not repeat");
        }

        [Test]
        public void JoystickAndToggleFeedMovementAndHeldActions()
        {
            var device = new DeviceInputProvider();
            TouchInput.Move = new Vector2(0f, 1f);
            TouchInput.StickSprint = true;
            TouchInput.SetToggled(GameAction.Crouch, true);
            Assert.AreEqual(1f, device.Move.y, 0.001f);
            Assert.IsTrue(device.Held(GameAction.Sprint));
            Assert.IsTrue(device.Held(GameAction.Crouch));
            TouchInput.ReleaseAll();
            Assert.AreEqual(Vector2.zero, device.Move);
            Assert.IsFalse(device.Held(GameAction.Sprint));
        }

        [UnityTest]
        public IEnumerator DragLookArrivesNextFrameScaledToScreenHeight()
        {
            var device = new DeviceInputProvider();
            TouchInput.AddLook(new Vector2(Screen.height, 0f));
            yield return null;
            Assert.AreEqual(1080f * TouchInput.LookScale, device.Look.x, 0.5f);
            yield return null;
            Assert.AreEqual(0f, device.Look.x, 0.001f);
        }
    }
}
