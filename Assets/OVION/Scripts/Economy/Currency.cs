using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Gold (currency) system. All economic transactions go through here.
    /// Attached to the same GameObject as the player.
    /// </summary>
    public sealed class Currency : MonoBehaviour
    {
        public static Currency Instance { get; private set; }

        public int Gold { get; private set; }

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public bool CanAfford(int price) => Gold >= price;

        public bool TrySpend(int amount)
        {
            if (amount <= 0) return true;
            if (Gold < amount)
            {
                GameEvents.Notify($"Not enough gold. Need {amount}, have {Gold}.", GameEvents.WarnColor);
                return false;
            }
            Gold -= amount;
            GameEvents.RaiseGoldChanged(Gold);
            return true;
        }

        public void Add(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            GameEvents.RaiseGoldChanged(Gold);
            GameEvents.Notify($"+{amount} gold (total: {Gold})", GameEvents.GoodColor);
        }

        public void LoadFrom(int gold) { Gold = Mathf.Max(0, gold); }
    }
}
