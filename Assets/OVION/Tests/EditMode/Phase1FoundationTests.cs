using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Ovion.Tests
{
    /// <summary>Phase 1 foundation checks: content uniqueness, input providers, camera defaults, state machine.</summary>
    public class Phase1FoundationTests
    {
        [Test]
        public void DefaultContent_HasUniqueIds_AcrossAllCollections()
        {
            var db = DefaultContent.Build();
            try
            {
                db.Initialize();
                AssertUnique(db.items, d => d.id, "items");
                AssertUnique(db.recipes, d => d.id, "recipes");
                AssertUnique(db.spells, d => d.id, "spells");
                AssertUnique(db.enemies, d => d.id, "enemies");
                AssertUnique(db.animals, d => d.id, "animals");
                AssertUnique(db.buildingPieces, d => d.id, "buildingPieces");
                AssertUnique(db.resourceNodes, d => d.id, "resourceNodes");
                AssertUnique(db.npcs, d => d.id, "npcs");
                AssertUnique(db.quests, d => d.id, "quests");
                AssertUnique(db.mounts, d => d.id, "mounts");

                Assert.IsNotNull(db.GetRecipe("health_potion"));
                Assert.IsNotNull(db.GetRecipe("health_potion_emerald"));
                Assert.IsNotNull(db.GetRecipe("magic_sword"));
                Assert.IsNotNull(db.GetRecipe("magic_sword_ruby"));
                Assert.IsNotNull(db.GetRecipe("greater_mana_potion"));
                Assert.IsNotNull(db.GetRecipe("greater_mana_potion_sapphire"));
                Assert.IsNotNull(db.GetRecipe("crystal_amulet"));
                Assert.IsNotNull(db.GetRecipe("crystal_amulet_amethyst"));
            }
            finally
            {
                Object.DestroyImmediate(db);
            }
        }

        private static void AssertUnique<T>(List<T> list, System.Func<T, string> getId, string label) where T : Object
        {
            var seen = new HashSet<string>();
            foreach (var item in list)
            {
                Assert.IsNotNull(item, label);
                string id = getId(item);
                Assert.IsFalse(string.IsNullOrEmpty(id), $"{label} empty id");
                Assert.IsTrue(seen.Add(id), $"Duplicate id '{id}' in {label}");
            }
        }

        [Test]
        public void GamepadProvider_IsSafeWhenNoControllerConnected()
        {
            var gp = new GamepadInputProvider();
            Assert.IsTrue(MathUtil.IsFinite(gp.Move));
            Assert.IsTrue(MathUtil.IsFinite(gp.Look));
            Assert.IsFalse(float.IsNaN(gp.Zoom));
            // Without throwing when no gamepad is attached in CI/headless mode:
            gp.Held(GameAction.Attack);
            gp.Pressed(GameAction.Jump);
        }

        [Test]
        public void InputReader_SanitizesNonFiniteInput_AndGatesGameplayQueries()
        {
            var scripted = new ScriptedInputProvider();
            InputReader.Provider = scripted;
            try
            {
                scripted.Move = new Vector2(float.NaN, 1f);
                scripted.Look = new Vector2(float.PositiveInfinity, 0f);
                scripted.Zoom = float.NaN;
                Assert.AreEqual(Vector2.zero, InputReader.Move);
                Assert.AreEqual(Vector2.zero, InputReader.Look);
                Assert.AreEqual(0f, InputReader.Zoom);

                scripted.Move = new Vector2(0.5f, 0.5f);
                scripted.Press(GameAction.Inventory);
                InputReader.GameplayEnabled = false;
                Assert.AreEqual(Vector2.zero, InputReader.Move);
                Assert.IsFalse(InputReader.Pressed(GameAction.Inventory));
                Assert.IsTrue(InputReader.UIPressed(GameAction.Inventory));
            }
            finally
            {
                InputReader.ResetToDevice();
            }
        }

        [Test]
        public void ThirdPersonCamera_DefaultsToThirdPerson_AndToggles()
        {
            var go = new GameObject("TestCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                var rig = ThirdPersonCamera.Create(cam);
                Assert.IsFalse(rig.FirstPerson, "OVION starts in third-person view");
                rig.ToggleView();
                Assert.IsTrue(rig.FirstPerson);
                rig.ToggleView();
                Assert.IsFalse(rig.FirstPerson);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private sealed class StubMoveState : IPlayerMoveState
        {
            public PlayerMoveState Id { get; }
            public int EnterCount { get; private set; }
            public int ExitCount { get; private set; }
            public StubMoveState(PlayerMoveState id) => Id = id;
            public void Enter(PlayerController ctx) => EnterCount++;
            public void Exit(PlayerController ctx) => ExitCount++;
            public PlayerMoveState? Tick(PlayerController ctx, float dt) => null;
        }

        [Test]
        public void PlayerStateMachine_TransitionsAndTracksHistory()
        {
            var sm = new PlayerStateMachine();
            var idle = new StubMoveState(PlayerMoveState.Idle);
            var walk = new StubMoveState(PlayerMoveState.Walk);
            sm.Register(idle);
            sm.Register(walk);
            sm.Initialize(null, PlayerMoveState.Idle);
            Assert.AreEqual(PlayerMoveState.Idle, sm.CurrentState);
            Assert.AreEqual(1, idle.EnterCount);

            int transitions = 0;
            PlayerMoveState lastPrev = PlayerMoveState.Idle;
            PlayerMoveState lastNext = PlayerMoveState.Idle;
            sm.StateChanged += (p, n) => { transitions++; lastPrev = p; lastNext = n; };

            sm.TransitionTo(null, PlayerMoveState.Walk);
            Assert.AreEqual(1, transitions);
            Assert.AreEqual(PlayerMoveState.Idle, lastPrev);
            Assert.AreEqual(PlayerMoveState.Walk, lastNext);
            Assert.AreEqual(PlayerMoveState.Walk, sm.CurrentState);
            Assert.AreEqual(PlayerMoveState.Idle, sm.PreviousState);
            Assert.AreEqual(1, idle.ExitCount);
            Assert.AreEqual(1, walk.EnterCount);

            sm.TransitionTo(null, PlayerMoveState.Walk);
            Assert.AreEqual(1, transitions, "transitioning to same state is a no-op");
        }
    }
}
