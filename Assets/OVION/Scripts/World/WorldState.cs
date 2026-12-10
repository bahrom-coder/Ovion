using System;
using System.Collections.Generic;

namespace Ovion
{
    [Serializable]
    public struct DepletedNodeSave
    {
        public long key;
        public double respawnAt;
    }

    /// <summary>
    /// Persistent, mutable world data layered on top of the deterministic generator: which resource
    /// nodes are depleted (and when they come back) and the total world time. Pure C# for tests and
    /// future server authority.
    /// </summary>
    public sealed class WorldState
    {
        private readonly Dictionary<long, double> _depleted = new Dictionary<long, double>();
        private readonly List<long> _expired = new List<long>();

        /// <summary>Seconds of world time elapsed since the world was created (saved).</summary>
        public double WorldTime { get; private set; }

        public event Action<long> NodeRespawned;

        public int DepletedCount => _depleted.Count;

        public void Advance(double seconds)
        {
            if (seconds <= 0) return;
            WorldTime += seconds;
        }

        public void SetWorldTime(double t) => WorldTime = Math.Max(0, t);

        public void MarkDepleted(long key, float respawnSeconds)
        {
            _depleted[key] = WorldTime + Math.Max(1f, respawnSeconds);
        }

        public bool IsDepleted(long key) => _depleted.TryGetValue(key, out var t) && t > WorldTime;

        /// <summary>Removes expired depletion entries and raises NodeRespawned for each.</summary>
        public void ProcessRespawns()
        {
            _expired.Clear();
            foreach (var kv in _depleted)
                if (kv.Value <= WorldTime) _expired.Add(kv.Key);
            for (int i = 0; i < _expired.Count; i++)
            {
                _depleted.Remove(_expired[i]);
                NodeRespawned?.Invoke(_expired[i]);
            }
        }

        public List<DepletedNodeSave> ToSave()
        {
            var list = new List<DepletedNodeSave>(_depleted.Count);
            foreach (var kv in _depleted) list.Add(new DepletedNodeSave { key = kv.Key, respawnAt = kv.Value });
            return list;
        }

        public void LoadFrom(List<DepletedNodeSave> list, double worldTime)
        {
            _depleted.Clear();
            WorldTime = Math.Max(0, worldTime);
            if (list == null) return;
            foreach (var e in list) _depleted[e.key] = e.respawnAt;
        }
    }
}
