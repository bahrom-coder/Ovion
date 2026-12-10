using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Zindonlarda qayta tug'ilish nuqtalari.</summary>
    public sealed class Checkpoint : MonoBehaviour, IInteractable
    {
        public static Checkpoint LastActivated { get; private set; }

        public bool  Activated { get; private set; }
        public int   FloorIndex;

        private Renderer _r;

        private void Awake() => _r = GetComponentInChildren<Renderer>();

        public string GetPrompt(IInteractor i) =>
            Activated ? "Checkpoint (Active)" : "[E] Activate Checkpoint";

        public void Interact(IInteractor i)
        {
            if (Activated) return;
            Activated       = true;
            LastActivated   = this;
            if (_r != null) _r.material.color = new Color(0.1f, 0.9f, 0.3f);
            GameEvents.Notify("Checkpoint activated!", new Color(0.3f, 1f, 0.5f));
            AudioService.PlayUI("level_up", 0.6f);
            VfxSystem.Burst(transform.position + Vector3.up, new Color(0.2f, 1f, 0.4f), 20, 3f, 0.1f);
        }

        public static Vector3 GetRespawnPoint(Vector3 fallback)
        {
            if (LastActivated != null) return LastActivated.transform.position + Vector3.up * 1.5f;
            return fallback;
        }

        public static Checkpoint CreateAt(Vector3 pos, int floor, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"Checkpoint_F{floor}";
            go.transform.SetParent(parent);
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(1.2f, 0.15f, 1.2f);
            go.GetComponent<Renderer>().material.color = new Color(0.4f, 0.4f, 0.5f);
            var cp = go.AddComponent<Checkpoint>();
            cp.FloorIndex = floor;

            // Glow pillar
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.transform.SetParent(go.transform);
            pillar.transform.localPosition = new Vector3(0, 2f, 0);
            pillar.transform.localScale    = new Vector3(0.15f, 2f, 0.15f);
            pillar.GetComponent<Renderer>().material.color = new Color(0.4f, 0.4f, 0.6f);
            Destroy(pillar.GetComponent<Collider>());
            return cp;
        }
    }
}
