using UnityEngine;

namespace Ovion
{
    /// <summary>O'yinchilar o'rtasida savdo tizimi.</summary>
    public sealed class TradeSession
    {
        public PlayerCharacter Initiator;
        public PlayerCharacter Receiver;
        public string OfferedItemId;
        public int    OfferedCount;
        public int    RequestedGold;
        public bool   InitiatorReady;
        public bool   ReceiverReady;
    }

    public static class TradeSystem
    {
        public static TradeSession ActiveTrade { get; private set; }

        public static void Propose(PlayerCharacter from, PlayerCharacter to,
                                   string itemId, int count, int goldWanted)
        {
            if (Vector3.Distance(from.transform.position, to.transform.position) > 5f)
            {
                GameEvents.Notify("Too far to trade.", GameEvents.WarnColor);
                return;
            }
            ActiveTrade = new TradeSession
            {
                Initiator       = from,
                Receiver        = to,
                OfferedItemId   = itemId,
                OfferedCount    = count,
                RequestedGold   = goldWanted
            };
            GameEvents.Notify($"Trade proposed: {count}x {itemId} for {goldWanted} gold.", GameEvents.InfoColor);
        }

        public static bool AcceptTrade(PlayerCharacter accepter)
        {
            if (ActiveTrade == null) return false;

            if (accepter == ActiveTrade.Initiator) ActiveTrade.InitiatorReady = true;
            if (accepter == ActiveTrade.Receiver)  ActiveTrade.ReceiverReady  = true;

            if (!ActiveTrade.InitiatorReady || !ActiveTrade.ReceiverReady) return false;

            // Execute trade
            var fromInv = ActiveTrade.Initiator.Inventory?.Inventory;
            var toInv   = ActiveTrade.Receiver.Inventory?.Inventory;

            // Check both sides have items
            bool hasItem = false;
            int  hasGold = 0;
            int  itemSlot = -1, goldSlot = -1;

            for (int i = 0; i < fromInv?.Size; i++)
            {
                var s = fromInv[i];
                if (s.itemId == ActiveTrade.OfferedItemId && s.count >= ActiveTrade.OfferedCount)
                { hasItem = true; itemSlot = i; }
            }
            for (int i = 0; i < toInv?.Size; i++)
            {
                var s = toInv[i];
                if (s.itemId == "gold_coin") { hasGold = s.count; goldSlot = i; }
            }

            if (!hasItem || hasGold < ActiveTrade.RequestedGold)
            {
                GameEvents.Notify("Trade failed: insufficient items.", GameEvents.WarnColor);
                ActiveTrade = null;
                return false;
            }

            fromInv.RemoveAt(itemSlot, ActiveTrade.OfferedCount);
            toInv.RemoveAt(goldSlot, ActiveTrade.RequestedGold);
            fromInv.Add("gold_coin", ActiveTrade.RequestedGold);
            toInv.Add(ActiveTrade.OfferedItemId, ActiveTrade.OfferedCount);

            GameEvents.Notify("Trade complete!", GameEvents.GoodColor);
            ActiveTrade = null;
            return true;
        }

        public static void CancelTrade()
        {
            ActiveTrade = null;
            GameEvents.Notify("Trade cancelled.", GameEvents.WarnColor);
        }
    }
}
