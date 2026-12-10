using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    [Serializable]
    public struct ChestSave
    {
        public string pieceInstanceId;
        public List<ItemStack> items;
    }

    /// <summary>
    /// Storage container attached to a Chest building piece.
    /// Holds its own inventory of up to 20 slots.
    /// </summary>
    public sealed class ChestStorage : MonoBehaviour
    {
        public const int ChestSize = 20;
        public Inventory Contents { get; private set; }

        private void Awake()
        {
            Contents = new Inventory(ChestSize, id => ContentDatabase.Active?.GetItem(id));
        }

        public void Open()
        {
            AudioService.Play("build", transform.position, 0.5f, 1.4f);
            VfxSystem.Burst(transform.position + Vector3.up * 0.7f, new Color(0.9f, 0.75f, 0.4f), 4, 1.5f, 0.06f);
        }
    }
}
