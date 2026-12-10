using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Hub component tying the player's parts together. Implements IInteractor and registers with
    /// PlayerRegistry so AI and pickups work with any number of players.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCharacter : MonoBehaviour, IInteractor
    {
        public int PlayerId { get; set; } = NetworkSession.LocalPlayerId;
        public bool IsLocal { get; set; } = true;

        public PlayerController Controller { get; private set; }
        public PlayerVitals Vitals { get; private set; }
        public PlayerInventory Inventory { get; private set; }
        public PlayerMagic Magic { get; private set; }
        public PlayerInteraction Interaction { get; private set; }
        public CharacterRig Rig { get; private set; }
        public PlayerAnimationHooks Animation { get; private set; }

        public Transform Root => transform;
        public ItemDefinition HeldItem => Inventory != null ? Inventory.SelectedItem : null;
        public int HeldSlot => Inventory != null ? Inventory.SelectedSlot : 0;

        /// <summary>Creates a fully wired player GameObject.</summary>
        public static PlayerCharacter Create(Vector3 position, ThirdPersonCamera cam, WorldGenerator world)
        {
            var go = new GameObject("Player");
            go.layer = Layers.Player;
            go.tag = "Player";
            go.transform.position = position;
            go.AddComponent<CharacterController>();
            var pc = go.AddComponent<PlayerCharacter>();
            pc.Inventory = go.AddComponent<PlayerInventory>();
            pc.Vitals = go.AddComponent<PlayerVitals>();
            pc.Controller = go.AddComponent<PlayerController>();
            pc.Controller.CameraRig = cam;
            pc.Controller.World = world;
            pc.Magic = go.AddComponent<PlayerMagic>();
            pc.Interaction = go.AddComponent<PlayerInteraction>();
            pc.Rig = CharacterRig.Build(go.transform);
            Layers.SetLayerRecursive(pc.Rig.gameObject, Layers.Player);
            pc.Animation = go.AddComponent<PlayerAnimationHooks>();
            pc.Magic.Initialize(pc, cam);
            pc.Interaction.Initialize(pc, cam);
            pc.Animation.Initialize(pc);
            PlayerRegistry.Register(pc);
            return pc;
        }

        private void Awake()
        {
            Controller = GetComponent<PlayerController>();
            Vitals = GetComponent<PlayerVitals>();
            Inventory = GetComponent<PlayerInventory>();
            Magic = GetComponent<PlayerMagic>();
            Interaction = GetComponent<PlayerInteraction>();
        }

        private void OnDestroy() => PlayerRegistry.Unregister(this);
    }
}
