using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Friendly NPC. Wanders near a home point. When the player presses Interact within range,
    /// opens dialogue. Merchants open the trade window instead.
    /// </summary>
    public sealed class NPC : MonoBehaviour, IInteractable
    {
        public NPCDefinition Definition { get; private set; }

        public string GetPrompt(IInteractor interactor) =>
            Definition != null ? $"Talk to {Definition.displayName}" : "Talk";

        private Vector3 _home;
        private Vector3 _target;
        private float _moveTimer;
        private float _idleTimer;
        private bool _moving;
        private Animator _animator;

        private const float MoveSpeed = 1.8f;
        private const float InteractRadius = 3f;
        private static readonly int NpcSpeedId = Animator.StringToHash("Speed");
        private static readonly int NpcTalkId = Animator.StringToHash("Talk");

        public static NPC CreateAt(NPCDefinition def, Vector3 position, Transform parent)
        {
            var go = new GameObject("NPC_" + def.id);
            go.layer = Layers.Creature;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var npc = go.AddComponent<NPC>();
            npc.Definition = def;
            npc._home = position;
            npc._target = position;
            npc._idleTimer = Random.Range(2f, 5f);
            npc._animator = BuildVillagerVisual(go.transform, def.clothColor, def.skinColor);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.8f; col.radius = 0.4f; col.center = new Vector3(0, 0.9f, 0);
            return npc;
        }

        /// <summary>Builds a rigged animated anime Villager visual with cached toon materials.</summary>
        public static Animator BuildVillagerVisual(Transform parent, Color clothColor, Color skinColor)
        {
            var prefab = Resources.Load<GameObject>("OVION/Characters/NPC/Villager");
            if (prefab != null)
            {
                var inst = Instantiate(prefab, parent, false);
                inst.name = "VillagerModel";
                var clothMat = MaterialLibrary.Toon(clothColor, true);
                var skinMat = MaterialLibrary.Toon(skinColor, true);
                var hairMat = MaterialLibrary.Toon(new Color(0.24f, 0.16f, 0.12f), true);
                var trimMat = MaterialLibrary.Toon(new Color(0.85f, 0.78f, 0.62f), true);
                var leatherMat = MaterialLibrary.Toon(new Color(0.32f, 0.21f, 0.14f), true);
                var eyeWhiteMat = MaterialLibrary.Toon(new Color(0.98f, 0.99f, 1f), false);
                var eyeIrisMat = MaterialLibrary.Toon(new Color(0.22f, 0.46f, 0.82f), false);

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var src = r.sharedMaterials;
                    var next = new Material[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        string mname = src[i] != null ? src[i].name : "";
                        if (mname.Contains("Cloth")) next[i] = clothMat;
                        else if (mname.Contains("Skin")) next[i] = skinMat;
                        else if (mname.Contains("Hair")) next[i] = hairMat;
                        else if (mname.Contains("Trim")) next[i] = trimMat;
                        else if (mname.Contains("Leather")) next[i] = leatherMat;
                        else if (mname.Contains("EyeWhite")) next[i] = eyeWhiteMat;
                        else if (mname.Contains("EyeIris")) next[i] = eyeIrisMat;
                        else next[i] = clothMat;
                    }
                    r.sharedMaterials = next;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
                }
                Layers.SetLayerRecursive(inst, parent.gameObject.layer);

                var anim = inst.GetComponent<Animator>();
                var ctrl = Resources.Load<RuntimeAnimatorController>("OVION/Characters/NPC/VillagerController");
                if (anim != null && ctrl != null)
                {
                    anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.enabled = true;
                }
                return anim;
            }

            // Procedural fallback when Villager FBX asset is not loaded
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0, 1f, 0);
            body.transform.localScale = new Vector3(0.42f, 0.5f, 0.42f);
            Destroy(body.GetComponent<CapsuleCollider>());
            var mr = body.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = MaterialLibrary.Toon(clothColor, true);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(parent, false);
            head.transform.localPosition = new Vector3(0, 1.75f, 0);
            head.transform.localScale = new Vector3(0.38f, 0.38f, 0.38f);
            Destroy(head.GetComponent<SphereCollider>());
            var hm = head.GetComponent<MeshRenderer>();
            if (hm != null) hm.sharedMaterial = MaterialLibrary.Toon(skinColor, true);
            return null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float speed = 0f;
            if (_moving)
            {
                Vector3 to = _target - transform.position; to.y = 0f;
                if (to.sqrMagnitude < 0.25f)
                {
                    _moving = false;
                    _idleTimer = Random.Range(3f, 7f);
                }
                else
                {
                    speed = MoveSpeed;
                    transform.position += to.normalized * MoveSpeed * dt;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), 360f * dt);
                }
            }
            else
            {
                _idleTimer -= dt;
                if (_idleTimer <= 0f && Definition != null)
                {
                    Vector2 r = Random.insideUnitCircle * Definition.wanderRadius;
                    _target = _home + new Vector3(r.x, 0, r.y);
                    _moving = true;
                }
            }
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetFloat(NpcSpeedId, speed);
        }

        public void Interact(IInteractor interactor)
        {
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger(NpcTalkId);
            if (Definition == null) return;
            GameEvents.RaiseNPCInteracted(Definition.id);

            if (Definition.role == NPCRole.Merchant)
            {
                GameEvents.Notify($"{Definition.displayName}: \"Welcome! Take a look at my wares.\"", GameEvents.GoodColor);
                return;
            }

            if (!string.IsNullOrEmpty(Definition.offeredQuestId) && QuestManager.Instance != null
                && !QuestManager.Instance.IsCompleted(Definition.offeredQuestId))
            {
                QuestManager.Instance.TryStart(Definition.offeredQuestId);
                var qlines = Definition.questLines.Count > 0 ? Definition.questLines : Definition.defaultLines;
                ShowDialogue(qlines);
                return;
            }

            ShowDialogue(Definition.defaultLines);
        }

        private void ShowDialogue(System.Collections.Generic.List<DialogueLine> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                GameEvents.Notify($"{Definition.displayName}: \"Hello, traveller!\"", GameEvents.InfoColor);
                return;
            }
            int idx = Random.Range(0, lines.Count);
            GameEvents.Notify($"{Definition.displayName}: \"{lines[idx].text}\"", GameEvents.InfoColor);
        }
    }
}
