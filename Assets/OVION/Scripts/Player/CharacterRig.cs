using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Player visual. Uses the rigged hero model (Bahrom, see CharacterRig.Model.cs) when it is present in
    /// Resources, otherwise falls back to this procedurally built anime-style hero (big eyes, spiky hair, flowing cape) with a procedural
    /// animation layer. This is the animation integration point: if an Animator with a humanoid
    /// model is assigned later, PlayerAnimationHooks drives its parameters and the rig can be hidden.
    /// </summary>
    public sealed partial class CharacterRig : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public Transform Head { get; private set; }
        public Transform ArmL { get; private set; }
        public Transform ArmR { get; private set; }
        public Transform LegL { get; private set; }
        public Transform LegR { get; private set; }
        public Transform Cape { get; private set; }
        public Transform HandR { get; private set; }

        private Transform _heldVisual;
        private string _heldItemId;
        private float _walkPhase;
        private float _swing;      // 1 → 0 during a melee/gather swing
        private float _cast;       // 1 → 0 during a cast
        private float _roll;       // 1 → 0 during a roll
        private float _dodge;      // 1 → 0 during a quick dodge
        private float _land;       // 1 → 0 during landing squash
        private float _crouchBlend;
        private float _swimBlend;
        private float _climbBlend;

        // Palette from the concept hero: black hair with a blue sheen, dark-navy long coat with silver trim
        // and glowing blue runes, a deep-navy cloak lined in violet.
        public static readonly Color Skin = new Color(1f, 0.88f, 0.8f);
        public static readonly Color Hair = new Color(0.12f, 0.13f, 0.22f);
        public static readonly Color HairShade = new Color(0.04f, 0.045f, 0.09f);
        public static readonly Color Coat = new Color(0.09f, 0.11f, 0.22f);
        public static readonly Color CoatLight = new Color(0.16f, 0.2f, 0.38f);
        public static readonly Color Trim = new Color(0.82f, 0.86f, 0.95f);
        public static readonly Color CapeColor = new Color(0.07f, 0.08f, 0.18f);
        public static readonly Color CapeLining = new Color(0.32f, 0.22f, 0.55f);
        public static readonly Color Pants = new Color(0.1f, 0.1f, 0.15f);
        public static readonly Color Boot = new Color(0.12f, 0.09f, 0.08f);
        public static readonly Color Leather = new Color(0.32f, 0.2f, 0.13f);
        public static readonly Color RuneGlow = new Color(0.45f, 0.75f, 1f);

        private const float LegPivotY = 0.9f;

        public static CharacterRig Build(Transform parent)
        {
            var root = new GameObject("CharacterRig");
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<CharacterRig>();
            if (!rig.TryConstructModel()) rig.Construct();
            return rig;
        }

        private static Transform Part(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static void Mesh(Transform t, MeshBuilder b, string name, bool outline = true)
        {
            var mf = t.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = b.ToMesh(name);
            var mr = t.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = outline ? MaterialLibrary.ToonVertexOutline : MaterialLibrary.PropsStatic;
            b.Clear();
        }

        private static Material GlowMaterial => MaterialLibrary.Toon(RuneGlow, false, new Color(0.45f, 0.85f, 2.2f));

        /// <summary>Glowing accents (runes, emblem, cloak hem) on their own emissive mesh under a part.</summary>
        private static void GlowMesh(Transform t, MeshBuilder b, string name)
        {
            if (b.VertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(t, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GlowMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.Clear();
        }

        /// <summary>Double-sided trapezoid panel hanging down from <paramref name="top"/> (cloak, coat tails).</summary>
        private static void Panel(MeshBuilder b, Vector3 top, float topW, float bottomW, float length, float flare, Color outer, Color inner)
        {
            Vector3 tl = top + new Vector3(-topW * 0.5f, 0, 0), tr = top + new Vector3(topW * 0.5f, 0, 0);
            Vector3 bl = top + new Vector3(-bottomW * 0.5f, -length, -flare), br = top + new Vector3(bottomW * 0.5f, -length, -flare);
            b.AddQuad(tl, tr, br, bl, outer);
            b.AddQuad(tl, bl, br, tr, inner);
        }

        private void Construct()
        {
            var b = new MeshBuilder();
            var g = new MeshBuilder();

            // ---------------------------------------------------------------- Torso (pivot at the hips)
            Body = Part(transform, "Body", new Vector3(0, 0.95f, 0));
            b.AddCylinder(new Vector3(0, -0.05f, 0), 0.56f, 0.17f, 0.23f, 12, Coat);                 // chest, wider at the shoulders
            b.AddSphere(new Vector3(0, 0.48f, 0), new Vector3(0.26f, 0.1f, 0.17f), Coat, 1);          // shoulder line
            b.AddBox(new Vector3(0, 0.22f, 0.165f), new Vector3(0.05f, 0.5f, 0.03f), Trim);            // front placket
            b.AddBox(new Vector3(-0.08f, 0.32f, 0.16f), new Vector3(0.12f, 0.2f, 0.025f), CoatLight, Quaternion.Euler(0, 0, 12f)); // lapels
            b.AddBox(new Vector3(0.08f, 0.32f, 0.16f), new Vector3(0.12f, 0.2f, 0.025f), CoatLight, Quaternion.Euler(0, 0, -12f));
            b.AddCylinder(new Vector3(0, -0.06f, 0), 0.07f, 0.185f, 0.185f, 12, Leather);              // belt
            b.AddBox(new Vector3(0, -0.025f, 0.18f), new Vector3(0.08f, 0.06f, 0.02f), Trim);          // buckle
            b.AddCylinder(new Vector3(0, 0.5f, 0), 0.12f, 0.095f, 0.085f, 10, CoatLight);              // high collar
            b.AddCylinder(new Vector3(0, 0.55f, 0), 0.1f, 0.06f, 0.055f, 8, Skin);                     // neck
            // Long coat tails to the knees, split at the front.
            b.AddCylinder(new Vector3(0, -0.56f, 0), 0.52f, 0.29f, 0.19f, 12, Coat, false);
            b.AddCylinder(new Vector3(0, -0.58f, 0), 0.04f, 0.3f, 0.3f, 12, Trim, false);
            // Shoulder guards.
            for (int s = -1; s <= 1; s += 2)
            {
                b.AddSphere(new Vector3(0.25f * s, 0.46f, 0), new Vector3(0.12f, 0.07f, 0.13f), CoatLight, 1);
                b.AddSphere(new Vector3(0.27f * s, 0.43f, 0), new Vector3(0.11f, 0.03f, 0.12f), Trim, 1);
            }
            // Sword across the back: hilt over the right shoulder.
            var swordRot = Quaternion.Euler(0, 0, 32f);
            Vector3 swordBase = new Vector3(-0.28f, -0.3f, -0.2f);
            b.AddBox(swordBase + swordRot * new Vector3(0, 0.45f, 0), new Vector3(0.09f, 0.9f, 0.04f), new Color(0.12f, 0.12f, 0.2f), swordRot); // scabbard
            b.AddBox(swordBase + swordRot * new Vector3(0, 0.93f, 0), new Vector3(0.24f, 0.04f, 0.06f), Trim, swordRot);                      // guard
            b.AddCylinder(swordBase + swordRot * new Vector3(0, 0.95f, 0), 0.2f, 0.025f, 0.025f, 6, Leather, true, swordRot);                // grip
            Mesh(Body, b, "Torso");
            // Runes: emblem on the chest, lines down the coat, glowing scabbard inlay.
            g.AddCrystal(new Vector3(0, 0.27f, 0.19f), 0.1f, 0.035f, Color.white, Quaternion.Euler(90f, 0, 0));
            g.AddBox(new Vector3(0, -0.3f, 0.215f), new Vector3(0.025f, 0.45f, 0.01f), Color.white, Quaternion.Euler(-12f, 0, 0));
            for (int s = -1; s <= 1; s += 2)
                g.AddBox(new Vector3(0.13f * s, -0.36f, 0.19f), new Vector3(0.015f, 0.38f, 0.01f), Color.white, Quaternion.Euler(-14f, 0, 10f * s));
            g.AddBox(swordBase + swordRot * new Vector3(0, 0.45f, -0.022f), new Vector3(0.025f, 0.7f, 0.01f), Color.white, swordRot);
            g.AddSphere(swordBase + swordRot * new Vector3(0, 1.17f, 0), Vector3.one * 0.035f, Color.white, 1);
            GlowMesh(Body, g, "Runes");

            // ---------------------------------------------------------------- Head
            Head = Part(Body, "Head", new Vector3(0, 0.79f, 0));
            b.AddSphere(new Vector3(0, -0.01f, 0), new Vector3(0.155f, 0.18f, 0.165f), Skin, 2);
            b.AddSphere(new Vector3(0, -0.1f, 0.05f), new Vector3(0.11f, 0.09f, 0.11f), Skin, 1);   // jaw: a slimmer anime chin
            for (int s = -1; s <= 1; s += 2)
            {
                // Anime eyes: dark upper lash line, blue-violet iris, highlight.
                b.AddSphere(new Vector3(0.06f * s, -0.005f, 0.145f), new Vector3(0.035f, 0.042f, 0.02f), new Color(0.3f, 0.4f, 0.95f), 1);
                b.AddSphere(new Vector3(0.06f * s, -0.01f, 0.155f), new Vector3(0.02f, 0.026f, 0.01f), new Color(0.06f, 0.07f, 0.2f), 1);
                b.AddSphere(new Vector3(0.06f * s + 0.012f, 0.012f, 0.162f), new Vector3(0.009f, 0.011f, 0.005f), Color.white, 0);
                b.AddBox(new Vector3(0.06f * s, 0.035f, 0.148f), new Vector3(0.075f, 0.012f, 0.015f), HairShade, Quaternion.Euler(0, 0, -10f * s));
                b.AddBox(new Vector3(0.062f * s, 0.075f, 0.15f), new Vector3(0.06f, 0.01f, 0.012f), HairShade, Quaternion.Euler(0, 0, -6f * s)); // brows
            }
            b.AddSphere(new Vector3(0, -0.11f, 0.15f), new Vector3(0.018f, 0.006f, 0.008f), new Color(0.8f, 0.45f, 0.48f), 0);
            // Black, messy anime hair: cap, swept-back spikes, side locks and long bangs over the forehead.
            b.AddSphere(new Vector3(0, 0.05f, -0.015f), new Vector3(0.18f, 0.17f, 0.185f), Hair, 2, 0.05f, 7, HairShade);
            for (int i = 0; i < 13; i++)
            {
                float a = Mathf.Lerp(-150f, 150f, i / 12f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a) * 0.9f, 0.25f + 0.25f * Mathf.Cos(a * 0.5f), -Mathf.Cos(a)).normalized;
                var rot = Quaternion.FromToRotation(Vector3.up, dir);
                float len = 0.15f + 0.07f * ((i * 7) % 3) / 2f;
                b.AddCylinder(new Vector3(0, 0.07f, -0.02f) + dir * 0.11f, len, 0.06f, 0f, 5, Color.Lerp(Hair, HairShade, (i % 3) / 2.5f), true, rot);
            }
            for (int i = -3; i <= 3; i++)
            {
                var rot = Quaternion.Euler(158f + Mathf.Abs(i) * 3f, i * 6f, i * 13f);
                b.AddCylinder(new Vector3(i * 0.045f, 0.15f, 0.13f), 0.16f + (i % 2 == 0 ? 0.03f : 0f), 0.042f, 0f, 4, i % 2 == 0 ? Hair : HairShade, true, rot);
            }
            for (int s = -1; s <= 1; s += 2)
                b.AddCylinder(new Vector3(0.15f * s, 0.06f, 0.04f), 0.2f, 0.045f, 0f, 4, Hair, true, Quaternion.Euler(170f, 0, -8f * s));
            b.AddCylinder(new Vector3(0, 0.2f, 0.02f), 0.13f, 0.02f, 0f, 4, Hair, true, Quaternion.Euler(-30f, 0, 12f)); // ahoge
            Mesh(Head, b, "Head");

            // ---------------------------------------------------------------- Limbs
            ArmL = Arm(Body, "ArmL", new Vector3(-0.27f, 0.44f, 0), b, out _);
            ArmR = Arm(Body, "ArmR", new Vector3(0.27f, 0.44f, 0), b, out var handR);
            HandR = handR;
            LegL = Leg(transform, "LegL", new Vector3(-0.1f, LegPivotY, 0), b);
            LegR = Leg(transform, "LegR", new Vector3(0.1f, LegPivotY, 0), b);

            // ---------------------------------------------------------------- Cloak
            Cape = Part(Body, "Cape", new Vector3(0, 0.47f, -0.17f));
            Panel(b, new Vector3(0, 0, 0), 0.5f, 0.95f, 0.75f, 0.06f, CapeColor, CapeLining);
            Panel(b, new Vector3(0, -0.75f, -0.06f), 0.95f, 1.05f, 0.62f, 0.07f, CapeColor, CapeLining);
            // Tattered hem: three points.
            for (int i = -1; i <= 1; i++)
            {
                Vector3 c = new Vector3(i * 0.34f, -1.37f, -0.13f);
                b.AddQuad(c + new Vector3(-0.17f, 0, 0), c + new Vector3(0.17f, 0, 0), c + new Vector3(0, -0.16f, -0.02f), c + new Vector3(0, -0.16f, -0.02f), CapeColor);
                b.AddQuad(c + new Vector3(-0.17f, 0, 0), c + new Vector3(0, -0.16f, -0.02f), c + new Vector3(0, -0.16f, -0.02f), c + new Vector3(0.17f, 0, 0), CapeLining);
            }
            b.AddSphere(new Vector3(0, 0.02f, 0.03f), new Vector3(0.3f, 0.07f, 0.1f), CapeColor, 1); // fur-less mantle over the shoulders
            Mesh(Cape, b, "Cape", false);
            g.AddBox(new Vector3(0, -1.355f, -0.135f), new Vector3(1.02f, 0.025f, 0.012f), Color.white);
            for (int s = -1; s <= 1; s += 2)
                g.AddBox(new Vector3(0.49f * s, -1.0f, -0.1f), new Vector3(0.015f, 0.7f, 0.012f), Color.white, Quaternion.Euler(0, 0, -3f * s));
            g.AddCrystal(new Vector3(0, -0.5f, -0.05f), 0.16f, 0.05f, Color.white, Quaternion.Euler(-90f, 0, 0));
            GlowMesh(Cape, g, "CloakRunes");
        }

        private static Transform Arm(Transform parent, string name, Vector3 pivot, MeshBuilder b, out Transform tip)
        {
            var t = Part(parent, name, pivot);
            const float len = 0.62f;
            b.AddSphere(Vector3.zero, Vector3.one * 0.075f, Coat, 1);
            b.AddCylinder(new Vector3(0, -len * 0.5f, 0), len * 0.5f, 0.06f, 0.07f, 8, Coat);
            b.AddCylinder(new Vector3(0, -len + 0.06f, 0), len * 0.5f - 0.06f, 0.07f, 0.06f, 8, Coat);
            b.AddCylinder(new Vector3(0, -len + 0.04f, 0), 0.12f, 0.075f, 0.075f, 8, CoatLight); // cuff
            b.AddSphere(new Vector3(0, -len - 0.02f, 0.015f), new Vector3(0.055f, 0.065f, 0.06f), new Color(0.13f, 0.12f, 0.16f), 1); // glove
            Mesh(t, b, name);
            tip = Part(t, name + "_Tip", new Vector3(0, -len, 0.04f));
            return t;
        }

        private static Transform Leg(Transform parent, string name, Vector3 pivot, MeshBuilder b)
        {
            var t = Part(parent, name, pivot);
            float len = pivot.y - 0.05f;
            b.AddSphere(Vector3.zero, Vector3.one * 0.09f, Pants, 1);
            b.AddCylinder(new Vector3(0, -len * 0.55f, 0), len * 0.55f, 0.07f, 0.09f, 8, Pants);
            b.AddCylinder(new Vector3(0, -len, 0), len * 0.48f, 0.065f, 0.075f, 8, Boot);                  // tall boot
            b.AddCylinder(new Vector3(0, -len * 0.54f, 0), 0.05f, 0.08f, 0.08f, 8, Leather);                 // boot cuff
            b.AddSphere(new Vector3(0, -len - 0.01f, 0.05f), new Vector3(0.07f, 0.05f, 0.12f), Boot, 1);    // foot
            Mesh(t, b, name);
            return t;
        }

        /// <summary>Shows the held tool/weapon in the right hand.</summary>
        public void SetHeldItem(ItemDefinition def)
        {
            string id = def != null ? def.id : null;
            if (id == _heldItemId) return;
            _heldItemId = id;
            if (_heldVisual != null) Destroy(_heldVisual.gameObject);
            _heldVisual = null;
            if (_bones.TryGetValue("Bahrom_Sword", out var backSword) && backSword != null)
                backSword.gameObject.SetActive(def == null || def.toolType != ToolType.Sword);
            if (def == null || HandR == null) return;

            var modelMesh = LoadWeaponMesh(def);
            if (modelMesh != null)
            {
                var wgo = new GameObject("Held_" + def.id);
                wgo.transform.SetParent(HandR, false);
                wgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wgo.AddComponent<MeshFilter>().sharedMesh = modelMesh;
                wgo.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.PropsStatic;
                _heldVisual = wgo.transform;
                return;
            }

            var b = new MeshBuilder();
            Color handle = new Color(0.5f, 0.34f, 0.2f);
            Color head = def.iconColor;
            switch (def.toolType)
            {
                case ToolType.Axe:
                    b.AddCylinder(new Vector3(0, -0.1f, 0), 0.75f, 0.03f, 0.03f, 6, handle, true);
                    b.AddBox(new Vector3(0.1f, 0.55f, 0), new Vector3(0.22f, 0.18f, 0.04f), head);
                    break;
                case ToolType.Pickaxe:
                    b.AddCylinder(new Vector3(0, -0.1f, 0), 0.75f, 0.03f, 0.03f, 6, handle, true);
                    b.AddBox(new Vector3(0, 0.6f, 0), new Vector3(0.5f, 0.07f, 0.06f), head);
                    break;
                case ToolType.Sword:
                    b.AddCylinder(new Vector3(0, -0.1f, 0), 0.18f, 0.03f, 0.03f, 6, handle, true);
                    b.AddBox(new Vector3(0, 0.1f, 0), new Vector3(0.22f, 0.04f, 0.06f), Trim);
                    b.AddBox(new Vector3(0, 0.52f, 0), new Vector3(0.08f, 0.8f, 0.02f), head);
                    break;
                default:
                    break;
            }
            if (b.VertexCount == 0) return;
            var go = new GameObject("Held_" + def.id);
            go.transform.SetParent(HandR, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Held");
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.PropsStatic;
            _heldVisual = go.transform;
        }

        private static Mesh LoadWeaponMesh(ItemDefinition def)
        {
            string res = null;
            switch (def.toolType)
            {
                case ToolType.Axe: res = "Weapon_Axe"; break;
                case ToolType.Pickaxe: res = "Weapon_Pickaxe"; break;
                case ToolType.Bow: res = "Weapon_Bow"; break;
                case ToolType.Shield: res = "Weapon_Shield"; break;
                case ToolType.Sword:
                    bool magic = !string.IsNullOrEmpty(def.id) &&
                        (def.id.Contains("magic") || def.id.Contains("crystal") || def.id.Contains("ruby") || def.id.Contains("arcane"));
                    res = magic ? "Weapon_MagicSword" : "Weapon_Sword";
                    break;
                default:
                    if (def.category == ItemCategory.Magic) res = "Weapon_Staff";
                    break;
            }
            if (string.IsNullOrEmpty(res)) return null;
            var prefab = Resources.Load<GameObject>("OVION/Weapons/" + res);
            if (prefab == null) return null;
            var mf = prefab.GetComponentInChildren<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        public void TriggerSwing() => _swing = 1f;
        public void TriggerCast() => _cast = 1f;
        public void TriggerRoll() => _roll = 1f;
        public void TriggerDodge() => _dodge = 1f;
        public void TriggerLand() => _land = 1f;

        /// <summary>Procedural animation. speed is horizontal m/s.</summary>
        public void Animate(float speed, bool grounded, bool swimming, bool crouching, float dt)
            => Animate(speed, grounded, swimming, crouching, dt, PlayerMoveState.Idle);

        /// <summary>Procedural animation driven by the modular locomotion state.</summary>
        public void Animate(float speed, bool grounded, bool swimming, bool crouching, float dt, PlayerMoveState state)
        {
            if (_model != null) { AnimateModel(speed, grounded, swimming, crouching, dt, state); return; }
            _crouchBlend = Mathf.MoveTowards(_crouchBlend, crouching ? 1f : 0f, dt * 6f);
            _swimBlend = Mathf.MoveTowards(_swimBlend, swimming ? 1f : 0f, dt * 3f);
            _climbBlend = Mathf.MoveTowards(_climbBlend, state == PlayerMoveState.Climb ? 1f : 0f, dt * 6f);
            if (_roll > 0f) _roll = Mathf.Max(0f, _roll - dt / 0.36f);
            if (_dodge > 0f) _dodge = Mathf.Max(0f, _dodge - dt / 0.24f);
            if (_land > 0f) _land = Mathf.Max(0f, _land - dt * 5f);

            float stride = Mathf.Clamp01(speed / 7f);
            _walkPhase += dt * (4f + speed * 1.6f + _climbBlend * 3f);
            float s = Mathf.Sin(_walkPhase);
            float legSwing = grounded ? s * 40f * stride : (_climbBlend > 0.1f ? s * 35f : 15f);
            float armSwing = s * 35f * stride;

            float bob = grounded ? Mathf.Abs(Mathf.Cos(_walkPhase)) * 0.06f * stride : 0f;
            float rollTuck = _roll > 0f ? Mathf.Sin(_roll * Mathf.PI) : 0f;
            float rollPitch = _roll > 0f ? (1f - _roll) * 360f : 0f;
            float dodgeLean = _dodge > 0f ? Mathf.Sin(_dodge * Mathf.PI) * -18f : 0f;
            float landDip = _land > 0f ? Mathf.Sin(_land * Mathf.PI) * 0.12f : 0f;
            float airLift = (!grounded && !swimming && _climbBlend < 0.1f) ? 1f : 0f;

            Body.localPosition = new Vector3(0, 0.95f - _crouchBlend * 0.35f - rollTuck * 0.3f - landDip + bob, 0);
            Body.localRotation = Quaternion.Euler(_crouchBlend * 18f + stride * 6f + _swimBlend * 60f + rollPitch + dodgeLean + _climbBlend * 8f, 0, 0);
            LegL.localRotation = Quaternion.Euler(legSwing - _crouchBlend * 50f - rollTuck * 45f + _swimBlend * (s * 25f), 0, 0);
            LegR.localRotation = Quaternion.Euler(-legSwing - _crouchBlend * 50f - rollTuck * 45f - _swimBlend * (s * 25f), 0, 0);
            LegL.localPosition = new Vector3(-0.1f, LegPivotY - _crouchBlend * 0.3f - landDip * 0.5f, 0);
            LegR.localPosition = new Vector3(0.1f, LegPivotY - _crouchBlend * 0.3f - landDip * 0.5f, 0);

            float swing = _swing > 0f ? Mathf.Sin((1f - _swing) * Mathf.PI) : 0f;
            float cast = _cast > 0f ? Mathf.Sin((1f - _cast) * Mathf.PI) : 0f;
            if (_swing > 0f) _swing = Mathf.Max(0f, _swing - dt * 3.2f);
            if (_cast > 0f) _cast = Mathf.Max(0f, _cast - dt * 3f);
            float swimArm = _swimBlend * Mathf.Sin(_walkPhase * 0.8f) * 70f;
            float climbArm = _climbBlend * (-95f + s * 35f);
            ArmL.localRotation = Quaternion.Euler(-armSwing - cast * 80f + swimArm + climbArm - airLift * 35f, 0, -8f - cast * 10f - airLift * 20f);
            ArmR.localRotation = Quaternion.Euler(armSwing - swing * 140f + swing * swing * 60f - cast * 85f - swimArm + climbArm - airLift * 35f, 0, 8f + swing * 10f + airLift * 20f);
            Head.localRotation = Quaternion.Euler(-_swimBlend * 50f - _climbBlend * 15f, 0, 0);
            Cape.localRotation = Quaternion.Euler(-(10f + stride * 45f + (grounded ? 0f : 25f) + rollTuck * 30f) - Mathf.Sin(_walkPhase * 0.5f) * 4f * stride, 0, 0);
        }
    }
}
