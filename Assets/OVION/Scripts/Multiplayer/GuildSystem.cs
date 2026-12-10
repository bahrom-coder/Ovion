using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class GuildMember
    {
        public string Name;
        public int    Rank; // 0=Member, 1=Officer, 2=Leader
    }

    public sealed class Guild
    {
        public string               Name;
        public string               Tag;
        public List<GuildMember>    Members = new List<GuildMember>();
        public int                  Bank;
        public string               Description;
    }

    /// <summary>Guild (klan) tizimi. Multiplayer uchun.</summary>
    public static class GuildSystem
    {
        public static Guild  PlayerGuild { get; private set; }

        public static bool CreateGuild(string name, string tag, PlayerCharacter leader)
        {
            if (PlayerGuild != null)
            {
                GameEvents.Notify("Already in a guild!", GameEvents.WarnColor);
                return false;
            }
            var inv = leader.Inventory?.Inventory;
            // Cost: 500 gold
            int goldCount = 0;
            int goldSlot  = -1;
            for (int i = 0; i < inv?.Size; i++)
            {
                var s = inv[i];
                if (s.itemId == "gold_coin") { goldCount = s.count; goldSlot = i; break; }
            }
            if (goldCount < 500)
            {
                GameEvents.Notify("Need 500 gold coins to create a guild.", GameEvents.WarnColor);
                return false;
            }
            inv.RemoveAt(goldSlot, 500);

            PlayerGuild = new Guild { Name = name, Tag = tag };
            PlayerGuild.Members.Add(new GuildMember { Name = "You", Rank = 2 });
            GameEvents.Notify($"Guild [{tag}] {name} created!", new Color(1f, 0.85f, 0.1f));
            return true;
        }

        public static void Invite(string playerName)
        {
            if (PlayerGuild == null) { GameEvents.Notify("Not in a guild.", GameEvents.WarnColor); return; }
            PlayerGuild.Members.Add(new GuildMember { Name = playerName, Rank = 0 });
            GameEvents.Notify($"{playerName} joined [{PlayerGuild.Tag}]!", new Color(0.5f, 1f, 0.5f));
        }

        public static void Deposit(int amount, PlayerCharacter player)
        {
            if (PlayerGuild == null) return;
            var inv = player.Inventory?.Inventory;
            for (int i = 0; i < inv?.Size; i++)
            {
                var s = inv[i];
                if (s.itemId == "gold_coin" && s.count >= amount)
                {
                    inv.RemoveAt(i, amount);
                    PlayerGuild.Bank += amount;
                    GameEvents.Notify($"Deposited {amount} gold to guild bank.", GameEvents.GoodColor);
                    return;
                }
            }
            GameEvents.Notify("Not enough gold.", GameEvents.WarnColor);
        }

        public static string GetInfo()
        {
            if (PlayerGuild == null) return "Not in a guild.";
            return $"[{PlayerGuild.Tag}] {PlayerGuild.Name} — {PlayerGuild.Members.Count} members | Bank: {PlayerGuild.Bank}g";
        }
    }
}
