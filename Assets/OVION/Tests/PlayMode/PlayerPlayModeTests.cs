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
        private GameObject _wall;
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
            if (_wall != null) Object.Destroy(_wall);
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

        [UnityTest]
        public IEnumerator StateMachine_TransitionsThroughIdleWalkRunSprint()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(PlayerMoveState.Idle, pc.CurrentState);

            _input.Move = new Vector2(0f, 0.35f);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(PlayerMoveState.Walk, pc.CurrentState);

            _input.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(PlayerMoveState.Run, pc.CurrentState);

            _input.SetHeld(GameAction.Sprint, true);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(PlayerMoveState.Sprint, pc.CurrentState);

            _input.SetHeld(GameAction.Sprint, false);
            _input.Move = Vector2.zero;
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(PlayerMoveState.Idle, pc.CurrentState);
        }

        [UnityTest]
        public IEnumerator StateMachine_TransitionsThroughJumpFallLand()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            bool sawJump = false, sawFall = false, sawLand = false;
            pc.StateChanged += (_, next) =>
            {
                if (next == PlayerMoveState.Jump) sawJump = true;
                if (next == PlayerMoveState.Fall) sawFall = true;
                if (next == PlayerMoveState.Land) sawLand = true;
            };

            yield return new WaitForSeconds(0.3f);
            _input.Press(GameAction.Jump);
            yield return null;
            _input.ClearPresses();

            float end = Time.time + 1.5f;
            while (Time.time < end && !(sawJump && sawFall && sawLand))
                yield return null;

            Assert.IsTrue(sawJump, "entered Jump state");
            Assert.IsTrue(sawFall, "entered Fall state");
            Assert.IsTrue(sawLand, "entered Land state");
        }

        [UnityTest]
        public IEnumerator Crouch_LowersColliderAndSyncsStealth()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            var stealth = _player.AddComponent<StealthSystem>();
            var cc = _player.GetComponent<CharacterController>();
            yield return new WaitForSeconds(0.3f);

            _input.SetHeld(GameAction.Crouch, true);
            yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(pc.IsCrouching);
            Assert.AreEqual(PlayerMoveState.Crouch, pc.CurrentState);
            Assert.AreEqual(pc.crouchHeight, cc.height, 0.01f);
            Assert.IsTrue(stealth.IsSneaking);

            _input.SetHeld(GameAction.Crouch, false);
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(pc.IsCrouching);
            Assert.AreEqual(pc.standingHeight, cc.height, 0.01f);
            Assert.IsFalse(stealth.IsSneaking);
        }

        [UnityTest]
        public IEnumerator DodgeAndRoll_SpendStaminaAndMove()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            var vitals = _player.GetComponent<PlayerVitals>();
            yield return new WaitForSeconds(0.3f);

            // Neutral dodge (no Move input)
            float startStamina = vitals.Stats.Stamina.Current;
            _input.Press(GameAction.Dodge);
            yield return null;
            _input.ClearPresses();
            Assert.AreEqual(PlayerMoveState.Dodge, pc.CurrentState);
            Assert.IsTrue(pc.IsDodging);
            Assert.IsTrue(vitals.Status.IsInvincible);
            Assert.Less(vitals.Stats.Stamina.Current, startStamina);

            yield return new WaitForSeconds(1.1f); // wait for dodge + cooldown

            // Directional roll (with Move input)
            Vector3 beforeRoll = pc.transform.position;
            _input.Move = new Vector2(0f, 1f);
            _input.Press(GameAction.Dodge);
            yield return null;
            _input.ClearPresses();
            Assert.AreEqual(PlayerMoveState.Roll, pc.CurrentState);
            Assert.IsTrue(pc.IsRolling);

            yield return new WaitForSeconds(0.45f);
            _input.Move = Vector2.zero;
            Assert.Greater(pc.transform.position.z - beforeRoll.z, 1.5f, "roll covered ground");
        }

        [UnityTest]
        public IEnumerator Climb_ClimbsVerticalWall_AndWallJumpsOff()
        {
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.transform.position = new Vector3(0f, 3f, 0.85f);
            _wall.transform.localScale = new Vector3(4f, 6f, 0.5f);

            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            var climb = _player.AddComponent<ClimbingSystem>();
            yield return new WaitForSeconds(0.3f);

            _input.Press(GameAction.Jump);
            yield return null;
            _input.ClearPresses();

            Assert.AreEqual(PlayerMoveState.Climb, pc.CurrentState);
            Assert.IsTrue(pc.IsClimbing);
            Assert.IsTrue(climb.IsClimbing);

            float startY = pc.transform.position.y;
            _input.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.4f);
            _input.Move = Vector2.zero;
            Assert.Greater(pc.transform.position.y, startY + 0.5f, "climbed upward");

            _input.Press(GameAction.Dodge);
            yield return null;
            _input.ClearPresses();
            Assert.IsFalse(pc.IsClimbing, "wall jump exited climb");
            Assert.IsFalse(climb.IsClimbing);
        }

        [UnityTest]
        public IEnumerator CombatMove_ActivatesWhenFacingCameraDuringMovement()
        {
            var pc = CreatePlayer(new Vector3(0f, 0.1f, 0f));
            yield return new WaitForSeconds(0.3f);

            pc.FaceCamera = true;
            _input.Move = new Vector2(1f, 0f);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(PlayerMoveState.CombatMove, pc.CurrentState);
            Assert.IsTrue(pc.IsInCombatMove);

            pc.FaceCamera = false;
            _input.Move = Vector2.zero;
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(PlayerMoveState.Idle, pc.CurrentState);
        }

        [UnityTest]
        public IEnumerator CharacterRig_Creatures_Boss_NPC_LoadBlenderModelsAndControllers()
        {
            var hero = PlayerCharacter.Create(new Vector3(0f, 0.2f, 0f), null, null);
            var sword = ContentDatabase.Active.GetItem("iron_sword");
            hero.Rig.SetHeldItem(sword);
            yield return null;

            Assert.IsTrue(hero.Rig.UsesModel, "Hero uses Bahrom.fbx model");
            Assert.IsTrue(hero.Rig.UsesAnimatorController, "Hero uses BahromController Animator");
            Assert.IsNotNull(hero.Animation.Animator);
            Assert.IsNotNull(hero.Animation.Animator.runtimeAnimatorController);
            Assert.IsNotNull(hero.Rig.HandR.Find("Held_iron_sword"), "Held sword visual attached");
            Transform backSword = null;
            foreach (var t in hero.GetComponentsInChildren<Transform>(true))
                if (t.name == "Bahrom_Sword") { backSword = t; break; }
            Assert.IsNotNull(backSword, "Bahrom_Sword child exists on hero rig");
            Assert.IsFalse(backSword.gameObject.activeSelf, "Back sword hides while wielding melee sword");
            hero.Rig.SetHeldItem(null);
            Assert.IsTrue(backSword.gameObject.activeSelf, "Back sword reappears when unequipped");

            yield return new WaitForSeconds(0.1f);
            Transform chestBone = null, leftHandBone = null;
            foreach (var t in hero.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Chest") chestBone = t;
                else if (t.name == "LeftHand") leftHandBone = t;
            }
            Assert.IsNotNull(chestBone);
            Assert.IsNotNull(leftHandBone);
            Assert.Less(Mathf.Abs(leftHandBone.position.x - chestBone.position.x), 0.38f,
                "Idle animation must lower arms from bind A-pose to sides");

            var wolfDef = ContentDatabase.Active.GetEnemy("forest_wolf");
            var wolf = Creature.CreateNew(wolfDef, null);
            var boss = WorldBoss.CreateAt(new Vector3(12f, 0f, 0f));
            var npcDef = ContentDatabase.Active.npcs[0];
            var npc = NPC.CreateAt(npcDef, new Vector3(4f, 0f, 0f), null);
            var horsePrefab = Resources.Load<GameObject>("OVION/Mounts/Mount_Horse");
            var horseInst = Object.Instantiate(horsePrefab);
            var horseAnim = horseInst.GetComponent<Animator>();
            horseAnim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("OVION/Mounts/Controllers/Mount_HorseController");
            yield return null;

            Assert.IsNotNull(wolf.GetComponentInChildren<Animator>()?.runtimeAnimatorController, "Wolf uses AnimatorController");
            Assert.IsNotNull(boss.GetComponentInChildren<Animator>()?.runtimeAnimatorController, "AncientDragon uses AnimatorController");
            Assert.IsNotNull(npc.GetComponentInChildren<Animator>()?.runtimeAnimatorController, "NPC uses VillagerController");
            Assert.IsNotNull(horseAnim.runtimeAnimatorController, "Mount_Horse uses Mount_HorseController");

            Object.Destroy(hero.gameObject);
            Object.Destroy(wolf.gameObject);
            Object.Destroy(boss.gameObject);
            Object.Destroy(npc.gameObject);
            Object.Destroy(horseInst);
        }

        [UnityTest]
        public IEnumerator HUD_And_MiniMap_BuildModernizedLayout()
        {
            var canvasGo = new GameObject("TestCanvas", typeof(Canvas));
            var root = canvasGo.GetComponent<RectTransform>();
            var hud = HUD.Create(root);
            var feed = NotificationFeed.Create(root);
            yield return null;

            Assert.IsNotNull(hud.transform.Find("HeroLevel"), "Hero level badge missing");
            Assert.IsNotNull(hud.transform.Find("HintPill"), "Hint pill backdrop missing");
            Assert.IsNotNull(hud.transform.Find("FPSPill"), "FPS pill missing");
            var mm = hud.GetComponentInChildren<MiniMap>();
            Assert.IsNotNull(mm, "MiniMap missing from HUD");
            Assert.IsNotNull(mm.transform.Find("Bezel"), "MiniMap outer compass bezel missing");
            var compassN = mm.transform.Find("Compass_N") as RectTransform;
            Assert.IsNotNull(compassN, "Compass_N medallion missing");
            Assert.Greater(compassN.anchoredPosition.y, 90f, "Compass_N should sit outside the inner map circle");

            GameEvents.Notify("UI upgrade smoke note", GameEvents.GoodColor);
            yield return null;
            Assert.GreaterOrEqual(feed.transform.childCount, 1, "Notification toast pill should be created");

            Object.Destroy(canvasGo);
        }
    }
}
