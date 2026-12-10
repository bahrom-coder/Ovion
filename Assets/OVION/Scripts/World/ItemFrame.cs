using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>Devorga item ilib qo'yish uchun ramka.</summary>
    public sealed class ItemFrame : MonoBehaviour, IInteractable
    {
        private string _itemId;
        private int    _count;
        private GameObject _displayObj;

        public string GetPrompt(IInteractor i)
        {
            if (string.IsNullOrEmpty(_itemId)) return "[E] Place item in frame";
            return $"[E] Take {_itemId}  |  [F] Remove frame";
        }

        public void Interact(IInteractor i)
        {
            var pc  = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            if (string.IsNullOrEmpty(_itemId))
            {
                // Place held item
                var held = pc.HeldItem;
                if (held == null)
                {
                    GameEvents.Notify("Hold an item to place in frame.", GameEvents.WarnColor);
                    return;
                }
                var inv = pc.Inventory?.Inventory;
                inv?.Remove(held.id, 1);
                SetItem(held.id, 1, held.iconColor);
                GameEvents.Notify($"Placed {held.displayName} in frame.", GameEvents.InfoColor);
            }
            else
            {
                // Take item back
                pc.Inventory?.Inventory?.Add(_itemId, _count);
                GameEvents.Notify($"Took {_itemId} from frame.", GameEvents.InfoColor);
                ClearItem();
            }
        }

        private void SetItem(string id, int count, Color col)
        {
            _itemId = id;
            _count  = count;
            if (_displayObj != null) Destroy(_displayObj);

            _displayObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _displayObj.transform.SetParent(transform);
            _displayObj.transform.localPosition = new Vector3(0, 0, 0.3f);
            _displayObj.transform.localScale    = new Vector3(0.5f, 0.5f, 0.1f);
            _displayObj.GetComponent<Renderer>().material.color = col;
            Destroy(_displayObj.GetComponent<Collider>());
        }

        private void ClearItem()
        {
            _itemId = null;
            if (_displayObj != null) Destroy(_displayObj);
        }

        public static ItemFrame CreateAt(Vector3 pos, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ItemFrame";
            go.transform.position  = pos;
            go.transform.rotation  = rot;
            go.transform.localScale = new Vector3(0.8f, 0.8f, 0.08f);
            go.GetComponent<Renderer>().material.color = new Color(0.4f, 0.28f, 0.12f);
            return go.AddComponent<ItemFrame>();
        }
    }
}
