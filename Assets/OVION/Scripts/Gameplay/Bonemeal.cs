using UnityEngine;

namespace Ovion
{
    /// <summary>Suyak uni — ekinlarni va daraxtlarni tez o'stirtirish.</summary>
    public static class BoneMealSystem
    {
        public static bool TryApply(PlayerCharacter player, Vector3 targetPos)
        {
            var inv = player.Inventory?.Inventory;
            if (inv == null || !inv.Has("bone_meal", 1)) return false;

            // Check for farm plot or tree sapling in radius
            var cols = Physics.OverlapSphere(targetPos, 1.5f);
            bool applied = false;

            foreach (var c in cols)
            {
                // Farm crop
                var plot = c.GetComponentInParent<FarmPlot>();
                if (plot != null)
                {
                    plot.FastGrow();
                    applied = true;
                    break;
                }

                // Tree sapling (tagged)
                if (c.CompareTag("Sapling"))
                {
                    GrowTree(c.transform.position);
                    Object.Destroy(c.gameObject);
                    applied = true;
                    break;
                }

                // Grass — spawn flowers/mushrooms
                if (c.CompareTag("Terrain") || c.CompareTag("Ground"))
                {
                    SpawnVegetation(targetPos);
                    applied = true;
                    break;
                }
            }

            if (!applied)
            {
                // Apply to nearest ore node — reveal it faster
                SpawnVegetation(targetPos);
                applied = true;
            }

            if (applied)
            {
                inv.Remove("bone_meal", 1);
                VfxSystem.Burst(targetPos + Vector3.up * 0.3f, new Color(0.9f, 1f, 0.7f), 15, 1.5f, 0.08f);
                AudioService.Play("pickup_gold", targetPos, 0.5f, 1.3f);
            }
            return applied;
        }

        private static void GrowTree(Vector3 pos)
        {
            var tree = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tree.name = "Tree";
            tree.transform.position   = pos;
            tree.transform.localScale = new Vector3(0.4f, 3f, 0.4f);
            tree.GetComponent<Renderer>().material.color = new Color(0.3f, 0.2f, 0.1f);

            var leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            leaves.transform.position   = pos + Vector3.up * 4f;
            leaves.transform.localScale = new Vector3(3f, 2.5f, 3f);
            leaves.GetComponent<Renderer>().material.color = new Color(0.2f, 0.6f, 0.15f);
            Object.Destroy(leaves.GetComponent<Collider>());

            GameEvents.Notify("Tree grew instantly!", new Color(0.4f, 0.9f, 0.3f));
        }

        private static void SpawnVegetation(Vector3 pos)
        {
            int count = Random.Range(4, 8);
            for (int i = 0; i < count; i++)
            {
                var offset = Random.insideUnitSphere * 2f;
                offset.y = 0;
                var veg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                veg.name = "Flower";
                veg.transform.position   = pos + offset + Vector3.up * 0.2f;
                veg.transform.localScale = new Vector3(0.2f, 0.3f, 0.2f);
                float h = Random.Range(0f, 1f);
                veg.GetComponent<Renderer>().material.color = Color.HSVToRGB(h, 0.8f, 0.9f);
                Object.Destroy(veg.GetComponent<Collider>());
            }
        }
    }

}
