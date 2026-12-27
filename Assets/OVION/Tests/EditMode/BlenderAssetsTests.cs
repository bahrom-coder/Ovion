using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Ovion.Tests
{
    /// <summary>Verifies all Blender-exported FBX models, split animation clips, and built AnimatorControllers.</summary>
    public class BlenderAssetsTests
    {
        [Test]
        public void HeroAnimations_Fbx_ImportsHumanoidClips()
        {
            const string path = "Assets/OVION/Resources/OVION/Characters/Bahrom/Animations/Bahrom_Anims.fbx";
            var clips = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .Select(c => c.name)
                .ToHashSet();

            string[] required =
            {
                "Idle", "Walk", "Run", "Sprint", "Jump", "Fall", "Land",
                "Crouch_Idle", "Crouch_Walk", "Dodge", "Roll", "Swim", "Climb",
                "Attack1", "Attack2", "Attack3", "Cast", "Gather", "Block", "Combat_Move", "Die"
            };
            foreach (var r in required)
                Assert.IsTrue(clips.Contains(r), $"Missing Bahrom animation clip '{r}' in {path}");

            var ctrl = Resources.Load<RuntimeAnimatorController>(CharacterRig.ControllerResourcePath);
            Assert.IsNotNull(ctrl, "BahromController missing in Resources");

            var idleClip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == "Idle");
            Assert.IsNotNull(idleClip);
            Assert.Greater(AnimationUtility.GetCurveBindings(idleClip).Length, 20, "Idle clip should contain bone/muscle curves");
        }

        [Test]
        public void CreatureModels_And_Controllers_ExistForAllBodiesAndBoss()
        {
            string[] names = { "Slime", "Wolf", "Deer", "Goblin", "Skeleton", "Rabbit", "AncientDragon" };
            foreach (var n in names)
            {
                var prefab = Resources.Load<GameObject>("OVION/Creatures/" + n);
                Assert.IsNotNull(prefab, $"Missing creature FBX: OVION/Creatures/{n}");
                Assert.IsNotNull(prefab.GetComponentInChildren<SkinnedMeshRenderer>(), $"Creature '{n}' has no SkinnedMeshRenderer");

                var clips = AssetDatabase.LoadAllAssetsAtPath($"Assets/OVION/Resources/OVION/Creatures/{n}.fbx")
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                    .Select(c => c.name)
                    .ToHashSet();
                foreach (var cName in new[] { "Idle", "Walk", "Run", "Attack", "Hurt", "Die" })
                    Assert.IsTrue(clips.Contains(cName), $"Creature '{n}' missing clip '{cName}'");

                var ctrl = Resources.Load<RuntimeAnimatorController>($"OVION/Creatures/Controllers/{n}Controller");
                Assert.IsNotNull(ctrl, $"Missing controller for creature '{n}'");
            }
        }

        [Test]
        public void VillagerAndWeaponModels_ExistWithExpectedData()
        {
            var villager = Resources.Load<GameObject>("OVION/Characters/NPC/Villager");
            Assert.IsNotNull(villager, "Villager.fbx missing in Resources");
            Assert.IsNotNull(Resources.Load<RuntimeAnimatorController>("OVION/Characters/NPC/VillagerController"), "VillagerController missing");

            string[] weapons = { "Weapon_Sword", "Weapon_MagicSword", "Weapon_Axe", "Weapon_Pickaxe", "Weapon_Bow", "Weapon_Shield", "Weapon_Staff", "Weapon_Arrow" };
            foreach (var w in weapons)
            {
                var wp = Resources.Load<GameObject>("OVION/Weapons/" + w);
                Assert.IsNotNull(wp, $"Weapon FBX missing: OVION/Weapons/{w}");
                var mf = wp.GetComponentInChildren<MeshFilter>();
                Assert.IsNotNull(mf != null ? mf.sharedMesh : null, $"Weapon '{w}' has no mesh");
            }

            var horse = Resources.Load<GameObject>("OVION/Mounts/Mount_Horse");
            Assert.IsNotNull(horse, "Mount_Horse.fbx missing in Resources");
            Assert.IsNotNull(horse.GetComponentInChildren<SkinnedMeshRenderer>(), "Mount_Horse has no SkinnedMeshRenderer");
            var horseClips = AssetDatabase.LoadAllAssetsAtPath("Assets/OVION/Resources/OVION/Mounts/Mount_Horse.fbx")
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .Select(c => c.name)
                .ToHashSet();
            foreach (var cName in new[] { "Idle", "Walk", "Run", "Jump" })
                Assert.IsTrue(horseClips.Contains(cName), $"Mount_Horse missing clip '{cName}'");
            Assert.IsNotNull(Resources.Load<RuntimeAnimatorController>("OVION/Mounts/Controllers/Mount_HorseController"), "Mount_HorseController missing");
        }

        [Test]
        public void HeroModel_UsesCelOutlineShader()
        {
            var shader = Shader.Find("Ovion/HeroToonOutline");
            Assert.IsNotNull(shader, "Ovion/HeroToonOutline shader missing");
            var mats = AssetDatabase.LoadAllAssetsAtPath("Assets/OVION/Resources/OVION/Characters/Bahrom/Bahrom.fbx")
                .OfType<Material>()
                .ToList();
            Assert.GreaterOrEqual(mats.Count, 10, "Bahrom.fbx should export embedded materials");
            Assert.IsTrue(mats.Any(m => m.name == "M_Gold"), "Bahrom.fbx should include M_Gold trim material");
            Assert.IsTrue(mats.Any(m => m.name == "M_Scarf"), "Bahrom.fbx should include M_Scarf material");
            foreach (var m in mats)
            {
                Assert.AreEqual("Ovion/HeroToonOutline", m.shader.name, $"Material {m.name} should use Ovion/HeroToonOutline");
                if (m.name == "M_Eye" || m.name == "M_FaceLine" || m.name == "M_Lips")
                    Assert.LessOrEqual(m.GetFloat("_OutlineWidth"), 0.0001f, $"{m.name} should keep zero outline");
                else if (m.name == "M_JacketNavy")
                    Assert.Greater(m.GetFloat("_OutlineWidth"), 0.002f, "Jacket should carry ink outline");
                else if (m.name == "M_Skin")
                    Assert.Less(m.GetFloat("_ShadowReceive"), 0.5f, "Skin should soften harsh cast shadow wrap");
                else if (m.name == "M_Hair")
                    Assert.Greater(m.GetFloat("_HairSpec"), 0.5f, "Hair should enable anime specular halo");
            }
        }

        [Test]
        public void PropAndBuildingMeshes_BuildWithPolishedDetail()
        {
            foreach (var v in new[] { NodeVisual.OakTree, NodeVisual.PineTree, NodeVisual.MagicTree, NodeVisual.Bush, NodeVisual.Crystal, NodeVisual.Rock })
            {
                var m = PropMeshFactory.Get(v, 0);
                Assert.IsNotNull(m, $"Missing prop mesh for {v}");
                Assert.Greater(m.vertexCount, 40, $"Prop mesh {v} looks degenerate");
            }
            var ruins = PropMeshFactory.Ruins(0);
            Assert.IsNotNull(ruins);
            Assert.Greater(ruins.vertexCount, 100);
        }
    }
}
