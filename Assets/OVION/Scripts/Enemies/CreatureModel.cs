using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Builds cute stylised creature bodies from primitives and animates them procedurally.
    /// Meshes are cached per creature id so pooled creatures share geometry.
    /// </summary>
    public sealed class CreatureModel : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public Transform Head { get; private set; }
        private readonly List<Transform> _legs = new List<Transform>();
        private CreatureBody _type;
        private float _phase;
        private float _attack;
        private float _hurt;
        private float _deathT;
        private bool _dead;
        private float _scale = 1f;

        private Animator _animator;
        private bool _hasRigModel;
        private static readonly int AnimSpeedId = Animator.StringToHash("Speed");
        private static readonly int AnimDeadId = Animator.StringToHash("Dead");
        private static readonly int AnimAttackId = Animator.StringToHash("Attack");
        private static readonly int AnimHurtId = Animator.StringToHash("Hurt");

        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static CreatureModel Build(Transform parent, CreatureDefinition def)
        {
            var go = new GameObject("Model");
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<CreatureModel>();
            m._type = def.body;
            m._scale = def.scale;
            go.transform.localScale = Vector3.one * def.scale;
            if (!m.TryBuildFromFbx(def))
                m.Construct(def);
            return m;
        }

        private bool TryBuildFromFbx(CreatureDefinition def)
        {
            string modelName = def.body.ToString();
            var prefab = Resources.Load<GameObject>("OVION/Creatures/" + modelName);
            if (prefab == null) return false;

            var inst = Instantiate(prefab, transform, false);
            inst.name = modelName + "_Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            var mat = MaterialLibrary.ToonVertexOutline;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
            }

            _animator = inst.GetComponent<Animator>();
            var ctrl = Resources.Load<RuntimeAnimatorController>("OVION/Creatures/Controllers/" + modelName + "Controller");
            if (_animator != null && ctrl != null)
            {
                _animator.runtimeAnimatorController = ctrl;
                _animator.applyRootMotion = false;
                _animator.enabled = true;
            }

            Body = inst.transform;
            Head = FindChildRecursive(inst.transform, "Head") ?? Body;
            _hasRigModel = true;
            return true;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private Transform Part(string name, Transform parent, Vector3 pos, string meshKey, System.Action<MeshBuilder> build, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (!Cache.TryGetValue(meshKey, out var mesh) || mesh == null)
            {
                var b = new MeshBuilder();
                build(b);
                mesh = b.ToMesh(meshKey);
                Cache[meshKey] = mesh;
            }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static void Eyes(MeshBuilder b, Vector3 center, float spacing, float size, Color iris, bool angry)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = center + new Vector3(spacing * s, 0, 0);
                b.AddSphere(c, new Vector3(size, size * 1.25f, size * 0.5f), Color.white, 1);
                b.AddSphere(c + new Vector3(0, -size * 0.1f, size * 0.35f), new Vector3(size * 0.6f, size * 0.85f, size * 0.25f), iris, 1);
                b.AddSphere(c + new Vector3(size * 0.25f, size * 0.35f, size * 0.55f), Vector3.one * size * 0.22f, Color.white, 0);
                if (angry) b.AddBox(c + new Vector3(0, size * 1.35f, size * 0.2f), new Vector3(size * 1.6f, size * 0.25f, size * 0.2f), new Color(0.15f, 0.1f, 0.1f), Quaternion.Euler(0, 0, 18f * s));
            }
        }

        private void Construct(CreatureDefinition def)
        {
            string id = def.id;
            Color a = def.primaryColor, c = def.secondaryColor;
            var mat = MaterialLibrary.ToonVertexOutline;
            switch (def.body)
            {
                case CreatureBody.Slime:
                    Body = Part("Body", transform, Vector3.zero, id + "_body", b =>
                    {
                        b.AddSphere(new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.5f, 0.6f), a, 2, 0f, 0, Color.Lerp(a, Color.black, 0.25f));
                        b.AddSphere(new Vector3(-0.2f, 0.75f, 0.2f), new Vector3(0.12f, 0.08f, 0.1f), c, 1);
                        Eyes(b, new Vector3(0, 0.55f, 0.48f), 0.17f, 0.09f, new Color(0.1f, 0.25f, 0.2f), false);
                    }, mat);
                    Head = Body;
                    break;
                case CreatureBody.Wolf:
                case CreatureBody.Deer:
                    bool deer = def.body == CreatureBody.Deer;
                    Body = Part("Body", transform, new Vector3(0, deer ? 1.0f : 0.75f, 0), id + "_body", b =>
                    {
                        b.AddSphere(Vector3.zero, new Vector3(0.38f, 0.36f, 0.8f), a, 2, 0.03f, 3, c);
                        b.AddCylinder(new Vector3(0, 0.1f, -0.75f), deer ? 0.25f : 0.55f, 0.12f, 0.04f, 6, deer ? c : a, true, Quaternion.Euler(deer ? -60f : -120f, 0, 0));
                    }, mat);
                    Head = Part("Head", Body, new Vector3(0, 0.35f, 0.75f), id + "_head", b =>
                    {
                        b.AddSphere(Vector3.zero, new Vector3(0.3f, 0.3f, 0.32f), a, 2, 0f, 0, c);
                        b.AddSphere(new Vector3(0, -0.08f, 0.3f), new Vector3(0.15f, 0.13f, 0.22f), c, 1);
                        b.AddSphere(new Vector3(0, -0.02f, 0.5f), Vector3.one * 0.05f, new Color(0.1f, 0.08f, 0.08f), 0);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            if (deer)
                            {
                                b.AddCylinder(new Vector3(0.12f * s, 0.25f, -0.05f), 0.45f, 0.03f, 0.015f, 4, new Color(0.9f, 0.85f, 0.7f), true, Quaternion.Euler(-15f, 0, -25f * s));
                                b.AddCylinder(new Vector3(0.18f * s, 0.45f, -0.05f), 0.2f, 0.02f, 0.01f, 4, new Color(0.9f, 0.85f, 0.7f), true, Quaternion.Euler(-30f, 0, 25f * s));
                            }
                            b.AddCylinder(new Vector3(0.18f * s, 0.18f, -0.08f), deer ? 0.18f : 0.24f, 0.08f, 0.0f, 4, a, true, Quaternion.Euler(-10f, 0, -30f * s));
                        }
                        Eyes(b, new Vector3(0, 0.06f, 0.25f), 0.13f, 0.06f, deer ? new Color(0.25f, 0.15f, 0.08f) : new Color(0.9f, 0.6f, 0.1f), !deer);
                    }, mat);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -0.22f : 0.22f), z = i < 2 ? 0.45f : -0.45f;
                        float len = deer ? 0.95f : 0.7f;
                        _legs.Add(Part("Leg" + i, Body, new Vector3(x, -0.15f, z), id + "_leg", b =>
                        {
                            b.AddCylinder(new Vector3(0, -len, 0), len, 0.07f, 0.1f, 6, a);
                            b.AddSphere(new Vector3(0, -len, 0.02f), new Vector3(0.08f, 0.05f, 0.1f), deer ? new Color(0.3f, 0.22f, 0.18f) : c, 0);
                        }, mat));
                    }
                    break;
                case CreatureBody.Rabbit:
                    Body = Part("Body", transform, new Vector3(0, 0.28f, 0), id + "_body", b =>
                    {
                        b.AddSphere(Vector3.zero, new Vector3(0.24f, 0.22f, 0.3f), a, 2);
                        b.AddSphere(new Vector3(0, 0.05f, -0.3f), Vector3.one * 0.09f, Color.white, 1);
                    }, mat);
                    Head = Part("Head", Body, new Vector3(0, 0.2f, 0.25f), id + "_head", b =>
                    {
                        b.AddSphere(Vector3.zero, new Vector3(0.17f, 0.16f, 0.17f), a, 2);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            b.AddSphere(new Vector3(0.07f * s, 0.28f, -0.03f), new Vector3(0.05f, 0.18f, 0.03f), a, 1);
                            b.AddSphere(new Vector3(0.07f * s, 0.28f, -0.01f), new Vector3(0.03f, 0.13f, 0.02f), c, 1);
                        }
                        Eyes(b, new Vector3(0, 0.03f, 0.13f), 0.08f, 0.045f, new Color(0.3f, 0.1f, 0.15f), false);
                    }, mat);
                    for (int i = 0; i < 2; i++)
                        _legs.Add(Part("Leg" + i, Body, new Vector3(i == 0 ? -0.12f : 0.12f, -0.1f, -0.1f), id + "_leg", b =>
                            b.AddSphere(new Vector3(0, -0.06f, 0.05f), new Vector3(0.07f, 0.06f, 0.14f), a, 1), mat));
                    break;
                default: // humanoids: skeleton, goblin
                    bool skel = def.body == CreatureBody.Skeleton;
                    Body = Part("Body", transform, new Vector3(0, 0.85f, 0), id + "_body", b =>
                    {
                        if (skel)
                        {
                            b.AddCylinder(new Vector3(0, -0.05f, 0), 0.55f, 0.05f, 0.05f, 6, a);
                            for (int r = 0; r < 4; r++) b.AddCylinder(new Vector3(0, 0.12f + r * 0.1f, 0), 0.04f, 0.2f - r * 0.02f, 0.2f - r * 0.02f, 10, a, false);
                            b.AddBox(new Vector3(0, -0.05f, 0), new Vector3(0.36f, 0.1f, 0.16f), a);
                            b.AddBox(new Vector3(0, 0.25f, -0.18f), new Vector3(0.5f, 0.6f, 0.05f), c); // tattered cloak
                        }
                        else
                        {
                            b.AddSphere(new Vector3(0, 0.2f, 0), new Vector3(0.28f, 0.32f, 0.24f), a, 2);
                            b.AddCylinder(new Vector3(0, -0.12f, 0), 0.3f, 0.3f, 0.24f, 8, c); // tunic
                            b.AddCylinder(new Vector3(0, 0.0f, 0), 0.05f, 0.29f, 0.29f, 8, new Color(0.35f, 0.22f, 0.12f), false);
                        }
                    }, mat);
                    Head = Part("Head", Body, new Vector3(0, 0.68f, 0), id + "_head", b =>
                    {
                        if (skel)
                        {
                            b.AddSphere(Vector3.zero, new Vector3(0.22f, 0.24f, 0.22f), a, 2);
                            b.AddBox(new Vector3(0, -0.18f, 0.06f), new Vector3(0.24f, 0.1f, 0.16f), a);
                            for (int s = -1; s <= 1; s += 2)
                            {
                                b.AddSphere(new Vector3(0.08f * s, 0.02f, 0.17f), new Vector3(0.06f, 0.07f, 0.04f), new Color(0.1f, 0.05f, 0.15f), 1);
                                b.AddSphere(new Vector3(0.08f * s, 0.02f, 0.2f), Vector3.one * 0.022f, new Color(0.75f, 0.45f, 1f), 0);
                            }
                        }
                        else
                        {
                            b.AddSphere(Vector3.zero, new Vector3(0.26f, 0.24f, 0.24f), a, 2);
                            b.AddSphere(new Vector3(0, -0.05f, 0.22f), new Vector3(0.07f, 0.09f, 0.08f), Color.Lerp(a, Color.black, 0.15f), 1);
                            for (int s = -1; s <= 1; s += 2)
                                b.AddCylinder(new Vector3(0.22f * s, 0.05f, 0), 0.35f, 0.08f, 0f, 4, a, true, Quaternion.Euler(0, 0, -80f * s));
                            Eyes(b, new Vector3(0, 0.05f, 0.18f), 0.1f, 0.055f, new Color(0.85f, 0.2f, 0.1f), true);
                            b.AddBox(new Vector3(0, -0.13f, 0.2f), new Vector3(0.14f, 0.025f, 0.02f), new Color(0.2f, 0.05f, 0.05f));
                        }
                    }, mat);
                    for (int i = 0; i < 4; i++)
                    {
                        bool arm = i < 2;
                        float side = i % 2 == 0 ? -1f : 1f;
                        Transform parentT = arm ? Body : transform;
                        Vector3 pos = arm ? new Vector3(side * (skel ? 0.24f : 0.32f), 0.45f, 0) : new Vector3(side * 0.12f, 0.6f, 0);
                        float len = arm ? 0.55f : 0.58f;
                        Color limb = skel ? a : (arm ? a : new Color(0.35f, 0.25f, 0.15f));
                        var t = Part(arm ? "Arm" : "Leg", parentT, pos, id + (arm ? "_arm" : "_leg"), b =>
                        {
                            b.AddCylinder(new Vector3(0, -len, 0), len, skel ? 0.035f : 0.07f, skel ? 0.04f : 0.08f, 6, limb);
                            b.AddSphere(new Vector3(0, -len, 0.02f), Vector3.one * (skel ? 0.05f : 0.08f), limb, 0);
                        }, mat);
                        _legs.Add(t);
                    }
                    if (!skel)
                    {
                        // Goblin club in the right hand.
                        var club = Part("Club", _legs[1], new Vector3(0, -0.55f, 0.05f), id + "_club", b =>
                        {
                            b.AddCylinder(Vector3.zero, 0.6f, 0.04f, 0.09f, 6, new Color(0.45f, 0.3f, 0.18f), true);
                        }, MaterialLibrary.PropsStatic);
                        club.localRotation = Quaternion.Euler(80f, 0, 0);
                    }
                    break;
            }
        }

        public void TriggerAttack()
        {
            _attack = 1f;
            if (_hasRigModel && _animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger(AnimAttackId);
        }

        public void TriggerHurt()
        {
            _hurt = 1f;
            if (_hasRigModel && _animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger(AnimHurtId);
        }

        public void SetDead(bool dead)
        {
            _dead = dead;
            _deathT = 0f;
            if (_hasRigModel && _animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetBool(AnimDeadId, dead);
            if (!dead)
            {
                transform.localRotation = Quaternion.identity;
                transform.localPosition = Vector3.zero;
                transform.localScale = Vector3.one * _scale;
            }
        }

        /// <summary>Called by CreatureManager each frame (no per-creature Update).</summary>
        public void Animate(float speed, float dt)
        {
            if (_hasRigModel)
            {
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetFloat(AnimSpeedId, _dead ? 0f : speed);
                    _animator.SetBool(AnimDeadId, _dead);
                }
                return;
            }
            if (_dead)
            {
                _deathT += dt;
                transform.localRotation = Quaternion.Euler(0, 0, Mathf.Min(90f, _deathT * 300f));
                transform.localScale = Vector3.one * _scale * Mathf.Clamp01(1.2f - _deathT * 0.6f);
                return;
            }
            _phase += dt * (3f + speed * 2.2f);
            float s = Mathf.Sin(_phase);
            float stride = Mathf.Clamp01(speed / 4f);
            if (_attack > 0f) _attack = Mathf.Max(0f, _attack - dt * 3f);
            if (_hurt > 0f) _hurt = Mathf.Max(0f, _hurt - dt * 4f);
            float atk = Mathf.Sin(_attack * Mathf.PI);
            switch (_type)
            {
                case CreatureBody.Slime:
                    float squash = 1f + Mathf.Sin(_phase * 1.5f) * (0.08f + stride * 0.12f) + atk * 0.3f;
                    Body.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
                    Body.localPosition = new Vector3(0, Mathf.Max(0f, Mathf.Sin(_phase * 1.5f)) * 0.25f * stride, atk * 0.3f);
                    break;
                case CreatureBody.Rabbit:
                    Body.localPosition = new Vector3(0, 0.28f + Mathf.Max(0f, s) * 0.25f * stride, 0);
                    Body.localRotation = Quaternion.Euler(-s * 15f * stride, 0, 0);
                    break;
                case CreatureBody.Wolf:
                case CreatureBody.Deer:
                    for (int i = 0; i < _legs.Count; i++)
                        _legs[i].localRotation = Quaternion.Euler(((i == 0 || i == 3) ? s : -s) * 35f * stride, 0, 0);
                    if (Head != null) Head.localRotation = Quaternion.Euler(-atk * 30f + Mathf.Sin(_phase * 0.5f) * 4f, 0, 0);
                    Body.localRotation = Quaternion.Euler(atk * -12f, 0, Mathf.Sin(_phase * 0.5f) * 2f);
                    break;
                default:
                    if (_legs.Count >= 4)
                    {
                        _legs[0].localRotation = Quaternion.Euler(-s * 30f * stride - atk * 60f, 0, 0);
                        _legs[1].localRotation = Quaternion.Euler(s * 30f * stride - atk * 120f, 0, 0);
                        _legs[2].localRotation = Quaternion.Euler(s * 35f * stride, 0, 0);
                        _legs[3].localRotation = Quaternion.Euler(-s * 35f * stride, 0, 0);
                    }
                    Body.localRotation = Quaternion.Euler(atk * 15f, 0, 0);
                    break;
            }
            // Hurt flinch.
            transform.localPosition = new Vector3(0, 0, -_hurt * 0.15f);
        }
    }
}
