using UnityEngine;

namespace Ovion
{
    public enum HazardType { Lava, Acid, Thorns, DeepWater, PoisonGas }

    /// <summary>Muhit xatarlari — lava, kislota, tikan maydon.</summary>
    public sealed class EnvironmentHazard : MonoBehaviour
    {
        public HazardType Type = HazardType.Lava;
        public float DamagePerSecond = 20f;

        private void OnTriggerStay(Collider other)
        {
            var dmg = other.GetComponentInParent<IDamageable>();
            if (dmg == null || !dmg.IsAlive) return;

            var info = new DamageInfo
            {
                amount     = DamagePerSecond * Time.fixedDeltaTime,
                type       = ToDamageType(),
                point      = other.transform.position,
                direction  = Vector3.up,
                sourceTeam = Team.Neutral
            };
            dmg.TakeDamage(in info);

            if (Type == HazardType.PoisonGas)
            {
                var sc = other.GetComponentInParent<MonoBehaviour>();
                if (sc != null && sc.GetComponent<PoisonEffect>() == null)
                    sc.gameObject.AddComponent<PoisonEffect>();
            }
        }

        private DamageType ToDamageType()
        {
            switch (Type)
            {
                case HazardType.Lava:      return DamageType.Fire;
                case HazardType.Acid:      return DamageType.Dark;
                case HazardType.PoisonGas: return DamageType.Dark;
                case HazardType.DeepWater: return DamageType.Cold;
                default:                   return DamageType.Physical;
            }
        }

        public static EnvironmentHazard CreateAt(Vector3 pos, HazardType type, float radius = 3f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"Hazard_{type}";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(radius * 2f, 0.1f, radius * 2f);

            var col = go.GetComponent<Collider>();
            col.isTrigger = true;

            var rend = go.GetComponent<Renderer>();
            switch (type)
            {
                case HazardType.Lava:      rend.material.color = new Color(1f, 0.3f, 0.05f); break;
                case HazardType.Acid:      rend.material.color = new Color(0.3f, 1f, 0.2f);  break;
                case HazardType.Thorns:    rend.material.color = new Color(0.2f, 0.5f, 0.1f); break;
                case HazardType.PoisonGas: rend.material.color = new Color(0.5f, 0.8f, 0.3f); break;
                default:                   rend.material.color = new Color(0.3f, 0.5f, 0.8f); break;
            }

            var h = go.AddComponent<EnvironmentHazard>();
            h.Type = type;
            h.DamagePerSecond = type == HazardType.Lava ? 30f : type == HazardType.DeepWater ? 5f : 15f;
            return h;
        }
    }
}
