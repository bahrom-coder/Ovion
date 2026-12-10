using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public enum FactionId { Villagers, Merchants, Warriors, Mages, Outlaws }

    public static class FactionReputation
    {
        private static readonly Dictionary<FactionId, int> _rep = new Dictionary<FactionId, int>();

        public static int GetRep(FactionId f) => _rep.TryGetValue(f, out int v) ? v : 0;

        public static void AddRep(FactionId f, int amount)
        {
            if (!_rep.ContainsKey(f)) _rep[f] = 0;
            _rep[f] = Mathf.Clamp(_rep[f] + amount, -1000, 1000);
            GameEvents.Notify($"{f}: {GetRank(f)} ({_rep[f]})", RankColor(GetRank(f)));
        }

        public static string GetRank(FactionId f)
        {
            int r = GetRep(f);
            if (r >=  600) return "Champion";
            if (r >=  300) return "Honored";
            if (r >=  100) return "Friendly";
            if (r >=    0) return "Neutral";
            if (r >= -200) return "Unfriendly";
            if (r >= -500) return "Hostile";
            return "Hated";
        }

        public static bool CanTrade(FactionId f) => GetRep(f) >= 0;
        public static bool HasDiscount(FactionId f) => GetRep(f) >= 300;
        public static float GetPriceMultiplier(FactionId f)
        {
            int r = GetRep(f);
            if (r >= 600) return 0.7f;
            if (r >= 300) return 0.85f;
            if (r >= 0)   return 1.0f;
            return 1.3f;
        }

        private static Color RankColor(string rank)
        {
            switch (rank)
            {
                case "Champion": return new Color(1f, 0.85f, 0.1f);
                case "Honored":  return new Color(0.3f, 1f, 0.5f);
                case "Friendly": return new Color(0.5f, 0.8f, 1f);
                case "Hostile":  return new Color(1f, 0.3f, 0.3f);
                case "Hated":    return new Color(0.8f, 0.1f, 0.1f);
                default:         return GameEvents.InfoColor;
            }
        }
    }
}
