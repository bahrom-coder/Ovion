using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ovion.Tests
{
    /// <summary>Runtime tests: real CharacterController physics, scripted input, item pickup.</summary>
    public class PlayerPlayModeTests
    {
        private GameObject _ground;
        private GameObject _player;
        private ScriptedInputProvider _input;

        [SetUp]
        public void SetUp()
        {
            ContentDatabase.SetActive(DefaultContent.Build());
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _input = new ScriptedInputProvider();
            InputReader.Provider = _input;
            InputReader.GameplayEnabled = true;
        }

        [TearDown]
        public void TearDown()
        {
            if (_player != null) Object.Destroy(_player);
            if (_ground != null) Object.Destroy(_ground);
            InputReader.ResetToDevice();
        }

        private PlayerController CreatePlayer(Vector3 position)
        {
            _player = new GameObject("TestPlayer");
            _player.transform.position = position;
            _player.AddComponent<CharacterController>();
            _player.AddComponent<PlayerInventory>();
            _player.AddComponent<PlayerVitals>();
            return _player.AddComponent<PlayerController>();
        }

        [UnityTest]
        public IEnumerator Player_FallsToGround_AndBecomesGrounded()
        {
            var pc = CreatePlayer(new Vector3(0f, 2f, 0f));
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(pc.IsGrounded);
            Assert.AreEqual(0f, pc.transform.position.y, 0.15f);
        }

        [UnityTest]
        public IEnumerator Player_MovesForward_WithInput()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            yield return new WaitForSeconds(0.3f);
            float startZ = pc.transform.position.z;
            _input.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1f);
            _input.Move = Vector2.zero;
            float moved = pc.transform.position.z - startZ;
            Assert.Greater(moved, 2.5f, "walked forward");
            Assert.Less(moved, pc.walkSpeed * 1.2f, "no faster than walk speed");
        }

        [UnityTest]
        public IEnumerator Sprinting_IsFaster_AndDrainsStamina()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            var vitals = pc.GetComponent<PlayerVitals>();
            yield return new WaitForSeconds(0.3f);
            float start = pc.transform.position.z;
            _input.Move = new Vector2(0f, 1f);
            _input.SetHeld(GameAction.Sprint, true);
            yield return new WaitForSeconds(1f);
            _input.SetHeld(GameAction.Sprint, false);
            _input.Move = Vector2.zero;
            Assert.Greater(pc.transform.position.z - start, pc.walkSpeed * 1.1f, "sprint is faster than walking");
            Assert.Less(vitals.Stats.Stamina.Current, vitals.Stats.Stamina.Max);
        }

        [UnityTest]
        public IEnumerator Jump_LeavesTheGround()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            yield return new WaitForSeconds(0.4f);
            _input.Press(GameAction.Jump);
            yield return null;
            _input.ClearPresses();
            // Sample by time, not frame count: in batchmode frames can be a millisecond long.
            float maxY = 0f, end = Time.time + 0.6f;
            while (Time.time < end)
            {
                yield return null;
                maxY = Mathf.Max(maxY, pc.transform.position.y);
            }
            Assert.Greater(maxY, 0.5f);
        }

        [UnityTest]
        public IEnumerator FallDamage_AppliedFromHeight()
        {
            var pc = CreatePlayer(new Vector3(0f, 15f, 0f));
            var vitals = pc.GetComponent<PlayerVitals>();
            yield return new WaitForSeconds(2.5f);
            Assert.IsTrue(pc.IsGrounded);
            Assert.Less(vitals.Stats.Health.Current, vitals.Stats.Health.Max, "took fall damage");
        }

        [UnityTest]
        public IEnumerator Damage_ReducesPlayerHealth_ThroughIDamageable()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            yield return null;
            IDamageable target = pc.GetComponent<PlayerVitals>();
            float dealt = target.TakeDamage(new DamageInfo(25f, DamageType.Physical, Vector3.zero, Vector3.forward, Team.Hostile));
            Assert.AreEqual(25f, dealt, 0.01f);
            Assert.IsTrue(target.IsAlive);
            target.TakeDamage(new DamageInfo(500f, DamageType.Physical, Vector3.zero, Vector3.forward, Team.Hostile));
            Assert.IsFalse(target.IsAlive);
        }

        [UnityTest]
        public IEnumerator ItemPickup_AddsToInventory_AndDespawns()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            var inv = pc.GetComponent<PlayerInventory>();
            yield return null;
            var item = WorldItem.Spawn(new ItemStack("wood", 12), new Vector3(3f, 1f, 0f));
            Assert.IsNotNull(item);
            Assert.IsTrue(item.TryPickup(inv));
            Assert.AreEqual(12, inv.Inventory.CountOf("wood"));
            Assert.IsFalse(item.gameObject.activeSelf, "picked-up item returned to pool");
        }

        [UnityTest]
        public IEnumerator ItemPickup_PartialWhenInventoryFull()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            var inv = pc.GetComponent<PlayerInventory>();
            yield return null;
            for (int i = 0; i < PlayerInventory.InventorySize - 1; i++) inv.Inventory.Set(i, new ItemStack("stone", 99));
            inv.Inventory.Set(PlayerInventory.InventorySize - 1, new ItemStack("wood", 95));
            var item = WorldItem.Spawn(new ItemStack("wood", 10), new Vector3(3f, 1f, 0f));
            Assert.IsFalse(item.TryPickup(inv));
            Assert.AreEqual(99, inv.Inventory.CountOf("wood"));
            Assert.AreEqual(6, item.Stack.count, "remainder stays in the world");
            item.Despawn();
        }
    }
}
