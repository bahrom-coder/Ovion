using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Ochiq dunyoda bandit lagerilari.</summary>
    public sealed class BanditCamp : MonoBehaviour
    {
        public static readonly List<BanditCamp> All = new List<BanditCamp>();

        public bool Cleared => _alive == 0;
        private int _alive;

        private void Awake() { All.Add(this); }
        private void OnDestroy() { All.Remove(this); }

        public static BanditCamp CreateAt(Vector3 center)
        {
            var root = new GameObject("BanditCamp");
            root.transform.position = center;
            var camp = root.AddComponent<BanditCamp>();

            // Campfire
            var fire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fire.name = "Campfire";
            fire.transform.SetParent(root.transform);
            fire.transform.localPosition = Vector3.zero;
            fire.transform.localScale    = new Vector3(0.5f, 0.3f, 0.5f);
            fire.GetComponent<Renderer>().material.color = new Color(1f, 0.4f, 0.1f);

            // Tents
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 120f * Mathf.Deg2Rad;
                var tpos  = center + new Vector3(Mathf.Cos(ang) * 6f, 0, Mathf.Sin(ang) * 6f);
                var tent  = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tent.transform.position   = tpos;
                tent.transform.localScale = new Vector3(2f, 1.5f, 2f);
                tent.GetComponent<Renderer>().material.color = new Color(0.4f, 0.3f, 0.2f);
                tent.transform.SetParent(root.transform);
            }

            // Bandits (using WorldBoss as stand-in hostile)
            camp._alive = 4;
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                var bpos  = center + new Vector3(Mathf.Cos(ang) * 10f, 0, Mathf.Sin(ang) * 10f);
                var boss  = WorldBoss.CreateAt(bpos, "Bandit");
                // Track kill
                camp.TrackBandit(boss);
            }

            // Loot chest
            TreasureChest.CreateAt(center + Vector3.right * 3f);

            return camp;
        }

        private void TrackBandit(WorldBoss b)
        {
            // Poll each second for death (WorldBoss.Health == 0)
            StartCoroutine(WatchBandit(b));
        }

        private System.Collections.IEnumerator WatchBandit(WorldBoss b)
        {
            while (b != null && b.Health > 0) yield return new WaitForSeconds(1f);
            _alive--;
            BountyBoard.OnKill("bandit");
            Bestiary.OnKill("bandit");
            if (Cleared)
            {
                GameEvents.Notify("Bandit camp cleared! +100 XP", GameEvents.GoodColor);
                for (int k = 0; k < 4; k++) PlayerStats.Instance?.OnKill();
            }
        }
    }
}
