using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>PvP zona — ichida o'yinchilar bir-birini zararlay oladi.</summary>
    public sealed class PvPZone : MonoBehaviour
    {
        public static bool InPvP { get; private set; }

        public float Radius = 40f;

        private static readonly List<PvPZone> _zones = new List<PvPZone>();

        private void OnEnable()  => _zones.Add(this);
        private void OnDisable() => _zones.Remove(this);

        private void Update()
        {
            var player = GameSession.Instance?.Player;
            if (player == null) return;

            bool wasIn = InPvP;
            InPvP = false;
            foreach (var z in _zones)
            {
                if (z == null) continue;
                if (Vector3.Distance(player.transform.position, z.transform.position) < z.Radius)
                {
                    InPvP = true;
                    break;
                }
            }

            if (InPvP != wasIn)
                GameEvents.Notify(InPvP ? "⚔ Entered PvP Zone!" : "✅ Left PvP Zone.",
                    InPvP ? new Color(1f, 0.3f, 0.3f) : GameEvents.GoodColor);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.3f);
            Gizmos.DrawSphere(transform.position, Radius);
        }

        public static PvPZone CreateAt(Vector3 center, float radius = 40f)
        {
            var go = new GameObject("PvPZone");
            go.transform.position = center;
            var zone = go.AddComponent<PvPZone>();
            zone.Radius = radius;

            // Visual ring
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(go.transform);
            ring.transform.localPosition = Vector3.zero;
            ring.transform.localScale    = new Vector3(radius * 2f, 0.05f, radius * 2f);
            ring.GetComponent<Renderer>().material.color = new Color(1f, 0.1f, 0.1f, 0.3f);
            Destroy(ring.GetComponent<Collider>());
            return zone;
        }
    }
}
