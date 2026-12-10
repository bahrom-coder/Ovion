using UnityEngine;
using System.Collections;

namespace Ovion
{
    /// <summary>Hopper — har 2 sekundda ustdagi sandiqdan pastdagi sandiqga item o'tkazadi.</summary>
    public sealed class Hopper : MonoBehaviour, IInteractable
    {
        private Inventory _internal;
        private Hopper    _outputHopper;
        private float     _transferTimer;
        private const float TransferInterval = 2f;

        private void Awake()
        {
            _internal = new Inventory(9, id => ContentDatabase.Active?.GetItem(id));
        }

        private void Start()
        {
            // Find hopper or chest directly below
            if (Physics.Raycast(transform.position, Vector3.down, out var hit, 1.2f))
                _outputHopper = hit.collider.GetComponentInParent<Hopper>();
        }

        private void Update()
        {
            _transferTimer += Time.deltaTime;
            if (_transferTimer < TransferInterval) return;
            _transferTimer = 0;

            // Pull from above (find inventory or chest above)
            PullFromAbove();
            // Push down
            PushDown();
        }

        private void PullFromAbove()
        {
            var above = Physics.OverlapBox(transform.position + Vector3.up * 0.6f, Vector3.one * 0.4f);
            foreach (var c in above)
            {
                var chest = c.GetComponentInParent<StorageChestObject>();
                if (chest == null) continue;
                for (int i = 0; i < chest.Inventory.Size; i++)
                {
                    var stack = chest.Inventory[i];
                    if (stack.IsEmpty) continue;
                    if (_internal.Add(stack.itemId, 1) == 1)
                    {
                        chest.Inventory.RemoveAt(i, 1);
                        break;
                    }
                }
                break;
            }
        }

        private void PushDown()
        {
            if (_outputHopper != null)
            {
                for (int i = 0; i < _internal.Size; i++)
                {
                    var stack = _internal[i];
                    if (stack.IsEmpty) continue;
                    if (_outputHopper._internal.Add(stack.itemId, 1) == 1)
                    {
                        _internal.RemoveAt(i, 1);
                        break;
                    }
                }
                return;
            }

            // Push to chest below
            var below = Physics.OverlapBox(transform.position + Vector3.down * 0.6f, Vector3.one * 0.4f);
            foreach (var c in below)
            {
                var chest = c.GetComponentInParent<StorageChestObject>();
                if (chest == null) continue;
                for (int i = 0; i < _internal.Size; i++)
                {
                    var stack = _internal[i];
                    if (stack.IsEmpty) continue;
                    if (chest.Inventory.Add(stack.itemId, 1) == 1)
                    {
                        _internal.RemoveAt(i, 1);
                        break;
                    }
                }
                break;
            }
        }

        public string GetPrompt(IInteractor i) => "[E] Hopper (auto-transfer items)";
        public void Interact(IInteractor i)
        {
            int total = 0;
            for (int s = 0; s < _internal.Size; s++) if (!_internal[s].IsEmpty) total++;
            GameEvents.Notify($"Hopper: {total}/9 slots used", GameEvents.InfoColor);
        }

        public static Hopper CreateAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Hopper";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(0.8f, 0.6f, 0.8f);
            go.GetComponent<Renderer>().material.color = new Color(0.3f, 0.3f, 0.35f);
            return go.AddComponent<Hopper>();
        }
    }

    /// <summary>Sandiq ob'ekti — Hopper ulanishi uchun.</summary>
    public sealed class StorageChestObject : MonoBehaviour, IInteractable
    {
        public Inventory Inventory { get; private set; }
        private const int Slots = 27;

        private void Awake() => Inventory = new Inventory(Slots, id => ContentDatabase.Active?.GetItem(id));

        public string GetPrompt(IInteractor i) => "[E] Open Chest";

        public void Interact(IInteractor i)
        {
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;
            // Show first few items
            for (int s = 0; s < Inventory.Size; s++)
            {
                var stack = Inventory[s];
                if (!stack.IsEmpty)
                    GameEvents.Notify($"  [{s}] {stack.itemId} x{stack.count}", GameEvents.InfoColor);
            }
        }

        public static StorageChestObject CreateAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "StorageChest";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(0.9f, 0.7f, 0.6f);
            go.GetComponent<Renderer>().material.color = new Color(0.5f, 0.35f, 0.1f);
            return go.AddComponent<StorageChestObject>();
        }
    }
}
