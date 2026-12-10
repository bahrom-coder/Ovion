using UnityEngine;

namespace Ovion
{
    /// <summary>Context handed to interactables so they never need to search for the player.</summary>
    public interface IInteractor
    {
        Transform Root { get; }
        PlayerInventory Inventory { get; }
        PlayerVitals Vitals { get; }
        /// <summary>Currently held item definition (may be null for bare hands).</summary>
        ItemDefinition HeldItem { get; }
        int HeldSlot { get; }
    }

    /// <summary>Anything the player can press E on (items, doors, campfires).</summary>
    public interface IInteractable
    {
        /// <summary>Prompt text such as "Pick up Wood". Empty means not currently interactable.</summary>
        string GetPrompt(IInteractor interactor);
        void Interact(IInteractor interactor);
    }

    /// <summary>Anything that can be hit by a tool or weapon swing (resource nodes, building pieces).</summary>
    public interface IHittable
    {
        string GetHitPrompt(IInteractor interactor);
        void Hit(IInteractor interactor, float power, Vector3 point);
    }
}
