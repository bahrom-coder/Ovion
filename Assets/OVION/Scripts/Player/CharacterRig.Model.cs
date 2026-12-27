using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Skinned-model mode of the player rig: instantiates the rigged hero model (Bahrom, Unity humanoid
    /// skeleton, see ArtSource/Bahrom) and drives its bones procedurally with the same walk / crouch / swim /
    /// swing / cast motion as the primitive rig, until real animation clips exist.
    ///
    /// Bone swings are composed in character space on top of the bind pose (A-pose): for each bone
    /// rotation = root * (parentDelta * localDelta) * restRotation, so children follow their parents.
    /// Character space: +Z forward, +Y up, +X is the character's right.
    /// </summary>
    public sealed partial class CharacterRig
    {
        public const string ModelResourcePath = "OVION/Characters/Bahrom/Bahrom";
        public const string ControllerResourcePath = "OVION/Characters/Bahrom/BahromController";

        /// <summary>True when the rigged model is used instead of the primitive mesh rig.</summary>
        public bool UsesModel => _model != null;
        /// <summary>True when a Unity AnimatorController is driving keyframed Blender clips.</summary>
        public bool UsesAnimatorController => _usesAnimator;

        private Transform _model;
        private bool _usesAnimator;
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private readonly Dictionary<Transform, Quaternion> _restRot = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<Transform, Quaternion> _delta = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<Transform, Quaternion> _total = new Dictionary<Transform, Quaternion>();
        private Transform[] _order;          // driven bones, parents before children
        private Vector3 _hipsRestPos;

        private static readonly string[] DrivenBones =
        {
            "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot",
            "Cloak_01", "Cloak_02", "Cloak_03",
        };

        private bool TryConstructModel()
        {
            // The designer's hero prefab (a variant of Bahrom.fbx with edited materials, scale or attachments)
            // wins over the raw model; it keeps the same bone names, so the procedural animation still works.
            var prefab = Resources.Load<GameObject>(DesignAssets.HeroPrefabPath);
            if (prefab == null) prefab = Resources.Load<GameObject>(ModelResourcePath);
            if (prefab == null) return false;
            var go = Instantiate(prefab, transform, false);
            go.name = "Bahrom";
            _model = go.transform;
            _model.localPosition = Vector3.zero;
            _model.localRotation = Quaternion.identity;

            // Use the Blender-exported AnimatorController when present; otherwise fall back to procedural bone motion.
            var animator = go.GetComponent<Animator>();
            var ctrl = Resources.Load<RuntimeAnimatorController>(ControllerResourcePath);
            if (animator != null && ctrl != null)
            {
                animator.runtimeAnimatorController = ctrl;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = true;
                animator.Update(0f);
                _usesAnimator = true;
            }
            else if (animator != null)
            {
                animator.enabled = false;
                _usesAnimator = false;
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.updateWhenOffscreen = false;

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (!_bones.ContainsKey(t.name)) _bones.Add(t.name, t);
            var order = new List<Transform>();
            Quaternion rootInv = Quaternion.Inverse(transform.rotation);
            foreach (var name in DrivenBones)
            {
                if (!_bones.TryGetValue(name, out var b)) continue;
                order.Add(b);
                _restRot[b] = rootInv * b.rotation;
                _delta[b] = Quaternion.identity;
            }
            _order = order.ToArray();
            if (_bones.TryGetValue("Hips", out var hips)) _hipsRestPos = transform.InverseTransformPoint(hips.position);

            Head = Bone("Head");
            Body = Bone("Hips");
            ArmL = Bone("LeftUpperArm");
            ArmR = Bone("RightUpperArm");
            LegL = Bone("LeftUpperLeg");
            LegR = Bone("RightUpperLeg");
            Cape = Bone("Cloak_01");

            // Held-item socket on the right hand, aligned like the primitive rig's hand tip:
            // its -Y runs down the hand so SetHeldItem's orientation works unchanged.
            var hand = Bone("RightHand");
            if (hand != null)
            {
                Vector3 handDir = Vector3.down;
                var forearm = Bone("RightLowerArm");
                if (forearm != null) handDir = (hand.position - forearm.position).normalized;
                var socket = new GameObject("RightHand_Socket").transform;
                socket.SetParent(hand, false);
                socket.position = hand.position + handDir * 0.07f;
                socket.rotation = Quaternion.FromToRotation(Vector3.down, handDir) * transform.rotation;
                HandR = socket;
            }
            return true;
        }

        private Transform Bone(string name) => _bones.TryGetValue(name, out var t) ? t : null;

        private void SetDelta(string bone, Quaternion q)
        {
            var b = Bone(bone);
            if (b != null) _delta[b] = q;
        }

        private static Quaternion Pitch(float deg) => Quaternion.AngleAxis(deg, Vector3.right);   // + leans forward / lifts hanging parts back
        private static Quaternion Roll(float deg) => Quaternion.AngleAxis(deg, Vector3.forward);
        private static Quaternion Yaw(float deg) => Quaternion.AngleAxis(deg, Vector3.up);

        private void AnimateModel(float speed, bool grounded, bool swimming, bool crouching, float dt, PlayerMoveState state)
        {
            if (_usesAnimator) return;
            _crouchBlend = Mathf.MoveTowards(_crouchBlend, crouching ? 1f : 0f, dt * 6f);
            _swimBlend = Mathf.MoveTowards(_swimBlend, swimming ? 1f : 0f, dt * 3f);
            _climbBlend = Mathf.MoveTowards(_climbBlend, state == PlayerMoveState.Climb ? 1f : 0f, dt * 6f);
            if (_roll > 0f) _roll = Mathf.Max(0f, _roll - dt / 0.36f);
            if (_dodge > 0f) _dodge = Mathf.Max(0f, _dodge - dt / 0.24f);
            if (_land > 0f) _land = Mathf.Max(0f, _land - dt * 5f);

            float stride = Mathf.Clamp01(speed / 7f);
            _walkPhase += dt * (4f + speed * 1.6f + _climbBlend * 3f);
            float s = Mathf.Sin(_walkPhase);
            float idle = Mathf.Sin(Time.time * 1.7f);

            float swing = _swing > 0f ? Mathf.Sin((1f - _swing) * Mathf.PI) : 0f;
            float cast = _cast > 0f ? Mathf.Sin((1f - _cast) * Mathf.PI) : 0f;
            if (_swing > 0f) _swing = Mathf.Max(0f, _swing - dt * 3.2f);
            if (_cast > 0f) _cast = Mathf.Max(0f, _cast - dt * 3f);

            float rollTuck = _roll > 0f ? Mathf.Sin(_roll * Mathf.PI) : 0f;
            float rollPitch = _roll > 0f ? (1f - _roll) * 360f : 0f;
            float dodgeLean = _dodge > 0f ? Mathf.Sin(_dodge * Mathf.PI) * -15f : 0f;
            float landDip = _land > 0f ? Mathf.Sin(_land * Mathf.PI) * 0.14f : 0f;
            float airLift = (!grounded && !swimming && _climbBlend < 0.1f) ? 1f : 0f;

            // Legs: forward swing is a negative pitch; the knee bends while the leg passes under the body.
            float legSwing = grounded ? s * 34f * stride : (_climbBlend > 0.1f ? s * 30f : 18f);
            float crouchHip = _crouchBlend * 55f + rollTuck * 50f, crouchKnee = _crouchBlend * 95f + rollTuck * 80f;
            float kneeL = grounded ? Mathf.Max(0f, -Mathf.Cos(_walkPhase)) * 55f * stride : (_climbBlend > 0.1f ? Mathf.Max(0f, s) * 60f : 35f);
            float kneeR = grounded ? Mathf.Max(0f, Mathf.Cos(_walkPhase)) * 55f * stride : (_climbBlend > 0.1f ? Mathf.Max(0f, -s) * 60f : 35f);
            float swimKick = _swimBlend * s * 22f;
            SetDelta("LeftUpperLeg", Pitch(-legSwing - crouchHip + swimKick));
            SetDelta("RightUpperLeg", Pitch(legSwing - crouchHip - swimKick));
            SetDelta("LeftLowerLeg", Pitch(kneeL + crouchKnee));
            SetDelta("RightLowerLeg", Pitch(kneeR + crouchKnee));
            SetDelta("LeftFoot", Pitch(-crouchKnee * 0.45f));
            SetDelta("RightFoot", Pitch(-crouchKnee * 0.45f));

            // Torso: lean into motion, crouch, roll, dodge and swim; slight counter-twist with the stride.
            SetDelta("Hips", Pitch(_swimBlend * 70f + rollPitch + dodgeLean) * Yaw(s * 6f * stride));
            SetDelta("Spine", Pitch(stride * 5f + _crouchBlend * 14f + rollTuck * 25f) * Yaw(-s * 8f * stride));
            SetDelta("Chest", Pitch(idle * 0.8f));
            SetDelta("UpperChest", Yaw(-swing * 25f));
            SetDelta("Head", Pitch(-_swimBlend * 55f - stride * 3f - _climbBlend * 18f) * Yaw(swing * 15f));

            // Arms: drop from the A-pose toward the body, swing opposite to the legs.
            float armSwing = s * 32f * stride;
            float swimArm = _swimBlend * Mathf.Sin(_walkPhase * 0.8f) * 70f;
            float climbArmL = _climbBlend * (-95f + s * 35f);
            float climbArmR = _climbBlend * (-95f - s * 35f);
            float drop = 32f - _swimBlend * 30f - _climbBlend * 22f;
            SetDelta("LeftUpperArm", Pitch(armSwing - cast * 75f - swimArm + climbArmL - airLift * 30f) * Roll(drop - cast * 20f - airLift * 18f));
            SetDelta("RightUpperArm", Pitch(-armSwing - swing * 130f + swing * swing * 55f - cast * 80f + swimArm + climbArmR - airLift * 30f) * Roll(-drop + cast * 20f + swing * 15f + airLift * 18f));
            SetDelta("LeftLowerArm", Pitch(-12f - 18f * stride - cast * 25f - _climbBlend * 35f));
            SetDelta("RightLowerArm", Pitch(-12f - 18f * stride - swing * 35f - cast * 25f - _climbBlend * 35f));

            // Cloak: trails behind with speed and in the air, with a slow sway.
            float lift = 8f + stride * 38f + (grounded ? 0f : 22f) + rollTuck * 28f + Mathf.Sin(_walkPhase * 0.5f) * 4f * stride + idle * 1.5f;
            SetDelta("Cloak_01", Pitch(lift * 0.45f + _crouchBlend * 20f));
            SetDelta("Cloak_02", Pitch(lift * 0.35f + Mathf.Sin(_walkPhase * 0.5f + 0.8f) * 5f * stride));
            SetDelta("Cloak_03", Pitch(lift * 0.25f + Mathf.Sin(_walkPhase * 0.5f + 1.6f) * 6f * stride));

            // Apply, parents first.
            Quaternion root = transform.rotation;
            foreach (var b in _order)
            {
                Quaternion parentTotal = b.parent != null && _total.TryGetValue(b.parent, out var pt) ? pt : Quaternion.identity;
                Quaternion total = parentTotal * _delta[b];
                _total[b] = total;
                b.rotation = root * total * _restRot[b];
            }

            if (Body != null)
            {
                float bob = grounded ? Mathf.Abs(Mathf.Cos(_walkPhase)) * 0.045f * stride : 0f;
                float breathe = idle * 0.004f * (1f - stride);
                Body.position = transform.TransformPoint(_hipsRestPos + Vector3.up * (bob + breathe - _crouchBlend * 0.32f - rollTuck * 0.32f - landDip));
            }
        }
    }
}
