using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// A dropped item lying in the world. Pooled; bobs and spins, can be picked up with E or by
    /// walking close (auto-pickup), and despawns after a while.
    /// </summary>
    public sealed class WorldItem : MonoBehaviour, IInteractable
    {
        public ItemStack Stack { get; private set; }
        public const float AutoPickupRadius = 1.3f;
        public const float Lifetime = 600f;

        private static readonly Stack<WorldItem> Pool = new Stack<WorldItem>();
        private static readonly List<WorldItem> Active = new List<WorldItem>();
        private static Transform _root;

        private MeshRenderer _renderer;
        private Vector3 _velocity;
        private bool _resting;
        private float _age;
        private float _pickupDelay;

        public static IReadOnlyList<WorldItem> ActiveItems => Active;

        public static WorldItem Spawn(ItemStack stack, Vector3 position)
        {
            if (stack.IsEmpty) return null;
            WorldItem item;
            if (Pool.Count > 0)
            {
                item = Pool.Pop();
                if (item == null) return Spawn(stack, position);
                item.gameObject.SetActive(true);
            }
            else item = Create();
            item.transform.position = position;
            item.Stack = stack;
            item._velocity = Vector3.zero;
            item._resting = false;
            item._age = 0f;
            item._pickupDelay = 0.6f;
            var def = ContentDatabase.Active != null ? ContentDatabase.Active.GetItem(stack.itemId) : null;
            Color c = def != null ? def.iconColor : Color.white;
            item._renderer.sharedMaterial = MaterialLibrary.Toon(c, false, c * 0.25f);
            Active.Add(item);
            return item;
        }

        private static WorldItem Create()
        {
            if (_root == null) _root = new GameObject("WorldItems").transform;
            var go = new GameObject("WorldItem");
            go.layer = Layers.Item;
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = SharedMesh(new MeshBuilder());
            var item = go.AddComponent<WorldItem>();
            item._renderer = go.AddComponent<MeshRenderer>();
            item._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.45f;
            col.isTrigger = true;
            return item;
        }

        private static Mesh _mesh;
        private static Mesh SharedMesh(MeshBuilder b)
        {
            if (_mesh == null)
            {
                b.Clear();
                b.AddSphere(Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), Color.white, 1);
                _mesh = b.ToMesh("WorldItem");
            }
            return _mesh;
        }

        public void Throw(Vector3 velocity)
        {
            _velocity = velocity;
            _resting = false;
        }

        public string GetPrompt(IInteractor interactor)
        {
            if (Stack.IsEmpty || ContentDatabase.Active == null) return string.Empty;
            return $"[E] Pick up {ContentDatabase.Active.ItemName(Stack.itemId)} x{Stack.count}";
        }

        public void Interact(IInteractor interactor) => TryPickup(interactor?.Inventory);

        /// <summary>Moves as much as fits into the inventory. Returns true when the item was fully collected.</summary>
        public bool TryPickup(PlayerInventory inventory)
        {
            if (inventory == null || Stack.IsEmpty) return false;
            inventory.EnsureInitialized();
            int leftover = inventory.Inventory.Add(Stack.itemId, Stack.count, Stack.durability);
            int added = Stack.count - leftover;
            if (added > 0)
            {
                GameEvents.RaiseItemCollected(Stack.itemId, added);
                if (ContentDatabase.Active != null) GameEvents.Notify($"+{added} {ContentDatabase.Active.ItemName(Stack.itemId)}", GameEvents.GoodColor);
                AudioService.Play("pickup", transform.position, 0.5f);
            }
            if (leftover <= 0)
            {
                Despawn();
                return true;
            }
            Stack = Stack.WithCount(leftover);
            return false;
        }

        public void Despawn()
        {
            Active.Remove(this);
            Stack = ItemStack.Empty;
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        /// <summary>Destroys all dropped items (session end).</summary>
        public static void ClearAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
                if (Active[i] != null) Active[i].Despawn();
            Active.Clear();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_pickupDelay > 0f) _pickupDelay -= dt;
            if (_age > Lifetime)
            {
                Despawn();
                return;
            }
            if (!_resting)
            {
                _velocity.y -= 18f * dt;
                Vector3 next = transform.position + _velocity * dt;
                float ground = GroundHeight(next);
                if (next.y <= ground + 0.35f)
                {
                    next.y = ground + 0.35f;
                    _velocity = Vector3.zero;
                    _resting = true;
                }
                transform.position = next;
            }
            else
            {
                // Bob and spin purely visually (no physics cost).
                transform.Rotate(0f, 90f * dt, 0f, Space.World);
            }

            // Auto pickup when the player walks over it.
            if (_pickupDelay <= 0f && PlayerRegistry.LocalPlayer != null)
            {
                var p = PlayerRegistry.LocalPlayer;
                if ((p.transform.position + Vector3.up * 0.5f - transform.position).sqrMagnitude < AutoPickupRadius * AutoPickupRadius && p.Vitals.IsAlive)
                    TryPickup(p.Inventory);
            }
        }

        private static float GroundHeight(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            if (Services.TryGet<WorldGenerator>(out var gen))
                return Mathf.Max(gen.GetHeight(p.x, p.z), gen.SeaLevel);
            return p.y - 0.35f;
        }
    }
}
