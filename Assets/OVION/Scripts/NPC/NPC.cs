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

        private const float MoveSpeed = 1.8f;
        private const float InteractRadius = 3f;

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
            BuildVisual(go.transform, def);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.8f; col.radius = 0.4f; col.center = new Vector3(0, 0.9f, 0);
            return npc;
        }

        private static void BuildVisual(Transform parent, NPCDefinition def)
        {
            // Simple procedural capsule body — same as creature model approach
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0, 1f, 0);
            body.transform.localScale = new Vector3(0.42f, 0.5f, 0.42f);
            Destroy(body.GetComponent<CapsuleCollider>());
            var mr = body.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mr.sharedMaterial.color = def.clothColor;
            }
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(parent, false);
            head.transform.localPosition = new Vector3(0, 1.75f, 0);
            head.transform.localScale = new Vector3(0.38f, 0.38f, 0.38f);
            Destroy(head.GetComponent<SphereCollider>());
            var hm = head.GetComponent<MeshRenderer>();
            if (hm != null)
            {
                hm.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                hm.sharedMaterial.color = def.skinColor;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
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
        }

        public void Interact(IInteractor interactor)
        {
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
