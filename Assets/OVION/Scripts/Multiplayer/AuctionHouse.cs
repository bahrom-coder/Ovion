using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class AuctionListing
    {
        public string SellerName;
        public string ItemId;
        public int    Count;
        public int    BuyoutPrice;
        public float  ExpiresAt; // Time.time + duration
    }

    public static class AuctionHouse
    {
        private static readonly List<AuctionListing> _listings = new List<AuctionListing>();

        public static IReadOnlyList<AuctionListing> Listings => _listings;

        public static bool List(PlayerCharacter seller, string itemId, int count, int price, float hours = 24f)
        {
            var inv = seller.Inventory?.Inventory;
            int slot = -1;
            for (int i = 0; i < inv?.Size; i++)
            {
                var s = inv[i];
                if (s.itemId == itemId && s.count >= count) { slot = i; break; }
            }
            if (slot < 0)
            {
                GameEvents.Notify($"Don't have {count}x {itemId}.", GameEvents.WarnColor);
                return false;
            }
            inv.RemoveAt(slot, count);
            _listings.Add(new AuctionListing
            {
                SellerName  = "You",
                ItemId      = itemId,
                Count       = count,
                BuyoutPrice = price,
                ExpiresAt   = Time.time + hours * 3600f
            });
            GameEvents.Notify($"Listed {count}x {itemId} for {price}g.", GameEvents.GoodColor);
            return true;
        }

        public static bool Buy(PlayerCharacter buyer, AuctionListing listing)
        {
            if (listing == null || !_listings.Contains(listing)) return false;
            if (Time.time > listing.ExpiresAt)
            {
                _listings.Remove(listing);
                GameEvents.Notify("Listing expired.", GameEvents.WarnColor);
                return false;
            }

            var inv = buyer.Inventory?.Inventory;
            int goldSlot = -1, goldCount = 0;
            for (int i = 0; i < inv?.Size; i++)
            {
                var s = inv[i];
                if (s.itemId == "gold_coin") { goldCount = s.count; goldSlot = i; break; }
            }

            if (goldCount < listing.BuyoutPrice)
            {
                GameEvents.Notify($"Need {listing.BuyoutPrice} gold.", GameEvents.WarnColor);
                return false;
            }

            inv.RemoveAt(goldSlot, listing.BuyoutPrice);
            inv.Add(listing.ItemId, listing.Count);
            _listings.Remove(listing);

            GameEvents.Notify($"Bought {listing.Count}x {listing.ItemId}!", GameEvents.GoodColor);
            return true;
        }

        public static void Tick()
        {
            _listings.RemoveAll(l => Time.time > l.ExpiresAt);
        }
    }
}
