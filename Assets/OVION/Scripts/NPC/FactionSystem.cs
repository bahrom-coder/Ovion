using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Faction reputation system. Each faction has a reputation value from -100 (hostile) to 100 (honored).
    /// Default reputation is 0 (neutral). Defeating enemies of a faction, completing quests and trading
    /// raises reputation. Attacking NPCs lowers it.
    /// </summary>
    public sealed class FactionSystem : MonoBehaviour
    {
        public static FactionSystem Instance { get; private set; }

        private readonly Dictionary<string, float> _rep = new Dictionary<string, float>();

        public static readonly string Villagers = "villagers";
        public static readonly string Merchants = "merchants";
        public static readonly string Bandits = "bandits";
        public static readonly string MysticOrder = "mystic_order";

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public float GetRep(string factionId)
        {
            _rep.TryGetValue(factionId, out float v);
            return v;
        }

        public string GetRank(string factionId)
        {
            float r = GetRep(factionId);
            if (r >= 75f) return "Honored";
            if (r >= 40f) return "Friendly";
            if (r >= 10f) return "Neutral";
            if (r >= -20f) return "Unfriendly";
            if (r >= -60f) return "Hostile";
            return "Hated";
        }

        public void ChangeRep(string factionId, float delta)
        {
            _rep.TryGetValue(factionId, out float cur);
            float newVal = Mathf.Clamp(cur + delta, -100f, 100f);
            _rep[factionId] = newVal;
            GameEvents.RaiseFactionChanged(factionId, newVal);
            if (delta > 0)
                GameEvents.Notify($"{factionId}: reputation +{delta:0} ({GetRank(factionId)})", GameEvents.GoodColor);
            else if (delta < 0)
                GameEvents.Notify($"{factionId}: reputation {delta:0} ({GetRank(factionId)})", GameEvents.BadColor);
        }

        public List<FactionSave> ToSave()
        {
            var list = new List<FactionSave>();
            foreach (var kv in _rep) list.Add(new FactionSave { id = kv.Key, reputation = kv.Value });
            return list;
        }

        public void LoadFrom(List<FactionSave> saves)
        {
            if (saves == null) return;
            foreach (var s in saves) _rep[s.id] = s.reputation;
        }
    }
}
