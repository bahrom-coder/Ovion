using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Ovion.Editor
{
    /// <summary>
    /// Generates Unity RuntimeAnimatorControllers in Resources from the Blender-exported FBX animation clips:
    ///   - Resources/OVION/Characters/Bahrom/BahromController.controller
    ///   - Resources/OVION/Characters/NPC/VillagerController.controller
    ///   - Resources/OVION/Creatures/Controllers/&lt;Name&gt;Controller.controller
    /// </summary>
    public static class AnimationControllerBuilder
    {
        private const string HeroAnimsFbx = "Assets/OVION/Resources/OVION/Characters/Bahrom/Animations/Bahrom_Anims.fbx";
        private const string HeroControllerPath = "Assets/OVION/Resources/OVION/Characters/Bahrom/BahromController.controller";

        private const string NpcFbx = "Assets/OVION/Resources/OVION/Characters/NPC/Villager.fbx";
        private const string NpcControllerPath = "Assets/OVION/Resources/OVION/Characters/NPC/VillagerController.controller";

        private const string CreaturesDir = "Assets/OVION/Resources/OVION/Creatures";
        private const string CreatureCtrlDir = CreaturesDir + "/Controllers";
        private const string MountsDir = "Assets/OVION/Resources/OVION/Mounts";
        private const string MountCtrlDir = MountsDir + "/Controllers";

        private static readonly string[] CreatureNames =
            { "Slime", "Wolf", "Deer", "Goblin", "Skeleton", "Rabbit", "AncientDragon" };

        [MenuItem("OVION/Art/Build Animation Controllers", priority = 62)]
        public static void BuildAll()
        {
            BuildHeroController();
            BuildVillagerController();
            BuildCreatureControllers();
            BuildMountControllers();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[OVION] Built all AnimatorControllers from Blender FBX clips.");
        }

        public static void RunBatch()
        {
            BuildAll();
            EditorApplication.Exit(0);
        }

        private static Dictionary<string, AnimationClip> LoadClips(string fbxPath)
        {
            var dict = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    dict[clip.name] = clip;
            }
            return dict;
        }

        public static void BuildHeroController()
        {
            var clips = LoadClips(HeroAnimsFbx);
            if (clips.Count == 0)
            {
                Debug.LogWarning("[OVION] No animation clips found in " + HeroAnimsFbx);
                return;
            }

            if (File.Exists(HeroControllerPath)) AssetDatabase.DeleteAsset(HeroControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(HeroControllerPath);

            // Exact parameters read/written by PlayerAnimationHooks.cs
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("State", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Swimming", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Crouching", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Falling", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Climbing", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dodging", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Combat", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Blocking", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("AttackStep", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Gather", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Land", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState State(string name, string clipName = null)
            {
                var st = sm.AddState(name);
                if (clips.TryGetValue(clipName ?? name, out var clip)) st.motion = clip;
                else if (clips.TryGetValue("Idle", out var fallback)) st.motion = fallback;
                return st;
            }

            var idle = State("Idle");
            var walk = State("Walk");
            var run = State("Run");
            var sprint = State("Sprint");
            var crouchIdle = State("Crouch_Idle");
            var crouchWalk = State("Crouch_Walk");
            var jump = State("Jump");
            var fall = State("Fall");
            var land = State("Land");
            var swim = State("Swim");
            var climb = State("Climb");
            var dodge = State("Dodge");
            var roll = State("Roll");
            var atk1 = State("Attack1");
            var atk2 = State("Attack2");
            var atk3 = State("Attack3");
            var cast = State("Cast");
            var gather = State("Gather");
            var block = State("Block");
            var combatMove = State("Combat_Move");
            var die = State("Die");

            sm.defaultState = idle;

            // Base locomotion state-machine transitions using exact PlayerMoveState int values
            void ConnectByState(AnimatorState target, int stateEnumValue, float dur = 0.1f)
            {
                var t = sm.AddAnyStateTransition(target);
                t.canTransitionToSelf = false;
                t.duration = dur;
                t.hasExitTime = false;
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Blocking");
                t.AddCondition(AnimatorConditionMode.Equals, stateEnumValue, "State");
            }

            ConnectByState(idle, (int)PlayerMoveState.Idle, 0.12f);
            ConnectByState(walk, (int)PlayerMoveState.Walk, 0.10f);
            ConnectByState(run, (int)PlayerMoveState.Run, 0.10f);
            ConnectByState(sprint, (int)PlayerMoveState.Sprint, 0.10f);
            ConnectByState(combatMove, (int)PlayerMoveState.CombatMove, 0.10f);
            ConnectByState(jump, (int)PlayerMoveState.Jump, 0.06f);
            ConnectByState(fall, (int)PlayerMoveState.Fall, 0.10f);
            ConnectByState(land, (int)PlayerMoveState.Land, 0.06f);
            ConnectByState(dodge, (int)PlayerMoveState.Dodge, 0.05f);
            ConnectByState(roll, (int)PlayerMoveState.Roll, 0.05f);
            ConnectByState(swim, (int)PlayerMoveState.Swim, 0.12f);
            ConnectByState(climb, (int)PlayerMoveState.Climb, 0.10f);

            var cIdle = sm.AddAnyStateTransition(crouchIdle);
            cIdle.canTransitionToSelf = false; cIdle.duration = 0.1f; cIdle.hasExitTime = false;
            cIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            cIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Blocking");
            cIdle.AddCondition(AnimatorConditionMode.Equals, (int)PlayerMoveState.Crouch, "State");
            cIdle.AddCondition(AnimatorConditionMode.Less, 0.35f, "Speed");

            var cWalk = sm.AddAnyStateTransition(crouchWalk);
            cWalk.canTransitionToSelf = false; cWalk.duration = 0.1f; cWalk.hasExitTime = false;
            cWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            cWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Blocking");
            cWalk.AddCondition(AnimatorConditionMode.Equals, (int)PlayerMoveState.Crouch, "State");
            cWalk.AddCondition(AnimatorConditionMode.Greater, 0.35f, "Speed");

            var toBlock = sm.AddAnyStateTransition(block);
            toBlock.canTransitionToSelf = false; toBlock.duration = 0.08f; toBlock.hasExitTime = false;
            toBlock.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            toBlock.AddCondition(AnimatorConditionMode.If, 0, "Blocking");

            var blockOut = block.AddTransition(idle);
            blockOut.hasExitTime = false; blockOut.duration = 0.10f;
            blockOut.AddCondition(AnimatorConditionMode.IfNot, 0, "Blocking");

            // Action overlays via triggers -> automatically return to Idle on completion
            void AddActionTrigger(AnimatorState st, string triggerParam, int? atkStep = null)
            {
                var tr = sm.AddAnyStateTransition(st);
                tr.canTransitionToSelf = false;
                tr.duration = 0.05f;
                tr.hasExitTime = false;
                tr.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                tr.AddCondition(AnimatorConditionMode.If, 0, triggerParam);
                if (atkStep.HasValue)
                    tr.AddCondition(AnimatorConditionMode.Equals, atkStep.Value, "AttackStep");

                var ret = st.AddTransition(idle);
                ret.hasExitTime = true;
                ret.exitTime = 0.9f;
                ret.duration = 0.1f;
            }

            AddActionTrigger(atk1, "Attack", 1);
            AddActionTrigger(atk2, "Attack", 2);
            AddActionTrigger(atk3, "Attack", 3);
            AddActionTrigger(gather, "Gather");
            AddActionTrigger(cast, "Cast");

            var toDie = sm.AddAnyStateTransition(die);
            toDie.canTransitionToSelf = false; toDie.duration = 0.08f; toDie.hasExitTime = false;
            toDie.AddCondition(AnimatorConditionMode.If, 0, "Dead");

            var revive = die.AddTransition(idle);
            revive.hasExitTime = false; revive.duration = 0.1f;
            revive.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

            EditorUtility.SetDirty(ctrl);
        }

        public static void BuildVillagerController()
        {
            var clips = LoadClips(NpcFbx);
            if (clips.Count == 0)
            {
                Debug.LogWarning("[OVION] No animation clips found in " + NpcFbx);
                return;
            }
            if (File.Exists(NpcControllerPath)) AssetDatabase.DeleteAsset(NpcControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(NpcControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Talk", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var idle = sm.AddState("Idle");
            var walk = sm.AddState("Walk");
            var talk = sm.AddState("Talk");
            if (clips.TryGetValue("Idle", out var cIdle)) idle.motion = cIdle;
            if (clips.TryGetValue("Walk", out var cWalk)) walk.motion = cWalk;
            if (clips.TryGetValue("Talk", out var cTalk)) talk.motion = cTalk;
            sm.defaultState = idle;

            var toWalk = idle.AddTransition(walk);
            toWalk.hasExitTime = false; toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.2f, "Speed");

            var toIdle = walk.AddTransition(idle);
            toIdle.hasExitTime = false; toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");

            var toTalk = sm.AddAnyStateTransition(talk);
            toTalk.canTransitionToSelf = false; toTalk.hasExitTime = false; toTalk.duration = 0.1f;
            toTalk.AddCondition(AnimatorConditionMode.If, 0, "Talk");

            var talkBack = talk.AddTransition(idle);
            talkBack.hasExitTime = true; talkBack.exitTime = 0.92f; talkBack.duration = 0.15f;

            EditorUtility.SetDirty(ctrl);
        }

        public static void BuildCreatureControllers()
        {
            DesignTools.EnsureFolder(CreatureCtrlDir);
            foreach (var cname in CreatureNames)
            {
                string fbx = $"{CreaturesDir}/{cname}.fbx";
                var clips = LoadClips(fbx);
                if (clips.Count == 0)
                {
                    Debug.LogWarning("[OVION] No clips in " + fbx);
                    continue;
                }

                string ctrlPath = $"{CreatureCtrlDir}/{cname}Controller.controller";
                if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
                ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
                ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);

                var sm = ctrl.layers[0].stateMachine;
                AnimatorState Make(string name)
                {
                    var st = sm.AddState(name);
                    if (clips.TryGetValue(name, out var cl)) st.motion = cl;
                    else if (clips.TryGetValue("Idle", out var fb)) st.motion = fb;
                    return st;
                }

                var idle = Make("Idle");
                var walk = Make("Walk");
                var run = Make("Run");
                var atk = Make("Attack");
                var hurt = Make("Hurt");
                var die = Make("Die");
                sm.defaultState = idle;

                var iw = idle.AddTransition(walk); iw.hasExitTime = false; iw.duration = 0.12f;
                iw.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
                iw.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

                var wi = walk.AddTransition(idle); wi.hasExitTime = false; wi.duration = 0.12f;
                wi.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");

                var wr = walk.AddTransition(run); wr.hasExitTime = false; wr.duration = 0.12f;
                wr.AddCondition(AnimatorConditionMode.Greater, 3.6f, "Speed");

                var rw = run.AddTransition(walk); rw.hasExitTime = false; rw.duration = 0.12f;
                rw.AddCondition(AnimatorConditionMode.Less, 3.6f, "Speed");

                var anyAtk = sm.AddAnyStateTransition(atk);
                anyAtk.canTransitionToSelf = false; anyAtk.hasExitTime = false; anyAtk.duration = 0.06f;
                anyAtk.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                anyAtk.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var atkOut = atk.AddTransition(idle); atkOut.hasExitTime = true; atkOut.exitTime = 0.9f; atkOut.duration = 0.1f;

                var anyHurt = sm.AddAnyStateTransition(hurt);
                anyHurt.canTransitionToSelf = false; anyHurt.hasExitTime = false; anyHurt.duration = 0.05f;
                anyHurt.AddCondition(AnimatorConditionMode.If, 0, "Hurt");
                anyHurt.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var hurtOut = hurt.AddTransition(idle); hurtOut.hasExitTime = true; hurtOut.exitTime = 0.85f; hurtOut.duration = 0.1f;

                var anyDie = sm.AddAnyStateTransition(die);
                anyDie.canTransitionToSelf = false; anyDie.hasExitTime = false; anyDie.duration = 0.08f;
                anyDie.AddCondition(AnimatorConditionMode.If, 0, "Dead");

                var revive = die.AddTransition(idle);
                revive.hasExitTime = false; revive.duration = 0.05f;
                revive.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

                EditorUtility.SetDirty(ctrl);
            }
        }

        public static void BuildMountControllers()
        {
            string horseFbx = MountsDir + "/Mount_Horse.fbx";
            var clips = LoadClips(horseFbx);
            if (clips.Count == 0)
            {
                Debug.LogWarning("[OVION] No clips in " + horseFbx);
                return;
            }

            DesignTools.EnsureFolder(MountCtrlDir);
            string ctrlPath = MountCtrlDir + "/Mount_HorseController.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState Make(string name)
            {
                var st = sm.AddState(name);
                if (clips.TryGetValue(name, out var cl)) st.motion = cl;
                else if (clips.TryGetValue("Idle", out var fb)) st.motion = fb;
                return st;
            }

            var idle = Make("Idle");
            var walk = Make("Walk");
            var run = Make("Run");
            var jump = Make("Jump");
            sm.defaultState = idle;

            var iw = idle.AddTransition(walk); iw.hasExitTime = false; iw.duration = 0.12f;
            iw.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");

            var wi = walk.AddTransition(idle); wi.hasExitTime = false; wi.duration = 0.12f;
            wi.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");

            var wr = walk.AddTransition(run); wr.hasExitTime = false; wr.duration = 0.12f;
            wr.AddCondition(AnimatorConditionMode.Greater, 8.5f, "Speed");

            var rw = run.AddTransition(walk); rw.hasExitTime = false; rw.duration = 0.12f;
            rw.AddCondition(AnimatorConditionMode.Less, 8.5f, "Speed");

            var anyJump = sm.AddAnyStateTransition(jump);
            anyJump.canTransitionToSelf = false; anyJump.hasExitTime = false; anyJump.duration = 0.06f;
            anyJump.AddCondition(AnimatorConditionMode.If, 0, "Jump");

            var jumpOut = jump.AddTransition(idle); jumpOut.hasExitTime = true; jumpOut.exitTime = 0.9f; jumpOut.duration = 0.12f;

            EditorUtility.SetDirty(ctrl);
        }
    }
}
