using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Registry of every player character in the session. In V1 there is exactly one (local) player,
    /// but AI targeting, item pickup and spawning already query this list, so 2–4 player co-op only
    /// needs remote PlayerCharacters to register here.
    /// </summary>
    public static class PlayerRegistry
    {
        private static readonly List<PlayerCharacter> Players = new List<PlayerCharacter>(4);

        public static IReadOnlyList<PlayerCharacter> All => Players;
        public static PlayerCharacter LocalPlayer { get; private set; }

        public static void Register(PlayerCharacter p)
        {
            if (p == null || Players.Contains(p)) return;
            Players.Add(p);
            if (p.IsLocal) LocalPlayer = p;
        }

        public static void Unregister(PlayerCharacter p)
        {
            Players.Remove(p);
            if (LocalPlayer == p) LocalPlayer = null;
        }

        public static void Clear()
        {
            Players.Clear();
            LocalPlayer = null;
        }

        /// <summary>Closest living player within maxDistance (null if none).</summary>
        public static PlayerCharacter GetNearestAlive(Vector3 position, float maxDistance)
        {
            PlayerCharacter best = null;
            float bestSq = maxDistance * maxDistance;
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                if (p == null || p.Vitals == null || !p.Vitals.IsAlive) continue;
                float d = (p.transform.position - position).sqrMagnitude;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = p;
                }
            }
            return best;
        }
    }
}
