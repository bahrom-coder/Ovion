using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Interactable shrine placed in dungeon boss rooms.
    /// Player offers a gem → receives a timed buff.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class GemShrine : MonoBehaviour, IInteractable
    {
        private bool _used;

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            // Visual: glowing pillar
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.transform.SetParent(transform, false);
            body.transform.localPosition = Vector3.up * 1.1f;
            body.transform.localScale    = new Vector3(0.6f, 1.1f, 0.6f);
            Destroy(body.GetComponent<Collider>());
            var mr = body.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mr.sharedMaterial.color = new Color(0.4f, 0.2f, 0.6f);
            }
            var top = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            top.transform.SetParent(transform, false);
            top.transform.localPosition = Vector3.up * 2.4f;
            top.transform.localScale    = Vector3.one * 0.5f;
            Destroy(top.GetComponent<Collider>());
            var tmr = top.GetComponent<MeshRenderer>();
            if (tmr != null)
            {
                tmr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                tmr.sharedMaterial.color = new Color(0.8f, 0.5f, 1f);
            }
        }

        public string GetPrompt(IInteractor interactor)
        {
            if (_used) return "Shrine depleted";
            return "[E] Offer gem → receive blessing";
        }

        public void Interact(IInteractor interactor)
        {
            if (_used) { GameEvents.Notify("This shrine has already been used.", GameEvents.WarnColor); return; }
            var player = interactor.Root?.GetComponent<PlayerCharacter>();
            if (player == null) return;

            // Find first gem in inventory
            var inv = player.Inventory.Inventory;
            string foundGem  = null;
            int    foundSlot = -1;
            for (int i = 0; i < inv.Size; i++)
            {
                var stack = inv[i];
                if (!stack.IsEmpty && GemBonusTable.IsGem(stack.itemId))
                {
                    foundGem  = stack.itemId;
                    foundSlot = i;
                    break;
                }
            }

            if (foundGem == null)
            {
                GameEvents.Notify("You have no gems to offer.", GameEvents.WarnColor);
                return;
            }

            inv.RemoveAt(foundSlot, 1);
            if (GemBuff.Instance != null) GemBuff.Instance.Apply(foundGem, 600f);
            _used = true;
            AudioService.Play("build", transform.position, 0.6f, 0.7f);
            VfxSystem.Burst(transform.position + Vector3.up * 2f, new Color(0.8f, 0.5f, 1f), 30, 4f, 0.12f);
        }
    }
}
