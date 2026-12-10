using UnityEngine;

namespace Ovion
{
    /// <summary>Zirh ko'rgazmasi — jihozlarni namoyish qilish.</summary>
    public sealed class ArmorStand : MonoBehaviour, IInteractable
    {
        private string _helmId, _bodyId, _legsId;
        private GameObject _helm, _body, _legs;

        public string GetPrompt(IInteractor i) => "[E] Armor Stand — equip/unequip display armor";

        public void Interact(IInteractor i)
        {
            var pc  = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            var inv = pc.Inventory?.Inventory;
            if (inv == null) return;

            // Find armor pieces in inventory and display them
            bool placed = false;
            for (int s = 0; s < inv.Size; s++)
            {
                var stack = inv[s];
                if (stack.IsEmpty) continue;
                var def = ContentDatabase.Active?.GetItem(stack.itemId);
                if (def == null) continue;

                if (def.equipSlot == EquipSlot.Head && string.IsNullOrEmpty(_helmId))
                {
                    inv.RemoveAt(s, 1);
                    SetPiece(def.equipSlot, def.id, def.iconColor);
                    placed = true;
                }
                else if (def.equipSlot == EquipSlot.Body && string.IsNullOrEmpty(_bodyId))
                {
                    inv.RemoveAt(s, 1);
                    SetPiece(def.equipSlot, def.id, def.iconColor);
                    placed = true;
                }
                else if (def.equipSlot == EquipSlot.Legs && string.IsNullOrEmpty(_legsId))
                {
                    inv.RemoveAt(s, 1);
                    SetPiece(def.equipSlot, def.id, def.iconColor);
                    placed = true;
                }
            }

            if (!placed)
            {
                // Return all displayed items
                if (!string.IsNullOrEmpty(_helmId)) { inv.Add(_helmId, 1); ClearPiece(EquipSlot.Head); }
                if (!string.IsNullOrEmpty(_bodyId)) { inv.Add(_bodyId, 1); ClearPiece(EquipSlot.Body); }
                if (!string.IsNullOrEmpty(_legsId)) { inv.Add(_legsId, 1); ClearPiece(EquipSlot.Legs); }
                GameEvents.Notify("Armor taken back from stand.", GameEvents.InfoColor);
            }
            else
            {
                GameEvents.Notify("Armor placed on stand.", GameEvents.InfoColor);
            }
        }

        private void SetPiece(EquipSlot slot, string id, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(transform);
            go.GetComponent<Renderer>().material.color = col;
            Destroy(go.GetComponent<Collider>());

            switch (slot)
            {
                case EquipSlot.Head:
                    _helmId = id;
                    go.name = "Helm";
                    go.transform.localPosition = new Vector3(0, 1.3f, 0);
                    go.transform.localScale    = new Vector3(0.5f, 0.4f, 0.5f);
                    _helm = go;
                    break;
                case EquipSlot.Body:
                    _bodyId = id;
                    go.name = "Body";
                    go.transform.localPosition = new Vector3(0, 0.6f, 0);
                    go.transform.localScale    = new Vector3(0.65f, 0.7f, 0.35f);
                    _body = go;
                    break;
                case EquipSlot.Legs:
                    _legsId = id;
                    go.name = "Legs";
                    go.transform.localPosition = new Vector3(0, -0.1f, 0);
                    go.transform.localScale    = new Vector3(0.55f, 0.6f, 0.35f);
                    _legs = go;
                    break;
            }
        }

        private void ClearPiece(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Head: _helmId = null; if (_helm) Destroy(_helm); break;
                case EquipSlot.Body: _bodyId = null; if (_body) Destroy(_body); break;
                case EquipSlot.Legs: _legsId = null; if (_legs) Destroy(_legs); break;
            }
        }

        public static ArmorStand CreateAt(Vector3 pos)
        {
            var go = new GameObject("ArmorStand");
            go.transform.position = pos;

            // Stand base
            var base1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            base1.transform.SetParent(go.transform);
            base1.transform.localPosition = new Vector3(0, -0.5f, 0);
            base1.transform.localScale    = new Vector3(0.4f, 0.1f, 0.4f);
            base1.GetComponent<Renderer>().material.color = new Color(0.3f, 0.2f, 0.1f);

            // Pole
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(go.transform);
            pole.transform.localPosition = new Vector3(0, 0.5f, 0);
            pole.transform.localScale    = new Vector3(0.08f, 1f, 0.08f);
            pole.GetComponent<Renderer>().material.color = new Color(0.3f, 0.2f, 0.1f);
            Destroy(pole.GetComponent<Collider>());

            // Shoulder bar
            var shoulders = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoulders.transform.SetParent(go.transform);
            shoulders.transform.localPosition = new Vector3(0, 1.0f, 0);
            shoulders.transform.localScale    = new Vector3(0.8f, 0.08f, 0.08f);
            shoulders.GetComponent<Renderer>().material.color = new Color(0.3f, 0.2f, 0.1f);
            Destroy(shoulders.GetComponent<Collider>());

            go.AddComponent<BoxCollider>().size = new Vector3(0.8f, 2f, 0.5f);
            return go.AddComponent<ArmorStand>();
        }
    }
}
