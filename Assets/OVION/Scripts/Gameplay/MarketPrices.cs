using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Bozor narxlari — talab/taklif asosida o'zgaradi.</summary>
    public static class MarketPrices
    {
        private static readonly Dictionary<string, float> _base = new Dictionary<string, float>
        {
            { "iron_ore",    5  }, { "iron_ingot",  15 }, { "iron_sword",  80 },
            { "gold_ore",    20 }, { "gold_ingot",  60 }, { "gold_coin",   1  },
            { "wood",        3  }, { "coal",        4  }, { "wool",        6  },
            { "raw_meat",    8  }, { "fish_common", 5  }, { "fish_silver", 15 },
            { "fish_gold",   40 }, { "herb",        12 }, { "soul_gem",    200},
            { "legendary_gem",500}, { "wolf_pelt",  25 }, { "bone",        3  },
        };

        // Current multiplier (0.5 – 2.0), changes over real time
        private static readonly Dictionary<string, float> _mult = new Dictionary<string, float>();
        private static float _lastUpdate;

        public static int GetBuyPrice(string itemId)
        {
            MaybeRefresh();
            float b = _base.TryGetValue(itemId, out float bv) ? bv : 10f;
            float m = _mult.TryGetValue(itemId, out float mv) ? mv : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(b * m * 1.2f)); // NPC sells 20% higher
        }

        public static int GetSellPrice(string itemId)
        {
            MaybeRefresh();
            float b = _base.TryGetValue(itemId, out float bv) ? bv : 10f;
            float m = _mult.TryGetValue(itemId, out float mv) ? mv : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(b * m * 0.6f)); // Player sells 40% lower
        }

        private static void MaybeRefresh()
        {
            if (Time.time - _lastUpdate < 300f) return; // every 5 real minutes
            _lastUpdate = Time.time;
            foreach (var key in _base.Keys)
            {
                // Fluctuate ±40%
                _mult[key] = Random.Range(0.6f, 1.4f);
            }
        }

        public static void OnPlayerSell(string itemId, int count)
        {
            // Supply increases → price drops slightly
            if (_mult.ContainsKey(itemId))
                _mult[itemId] = Mathf.Max(0.5f, _mult[itemId] - 0.03f * count);
        }

        public static void OnPlayerBuy(string itemId, int count)
        {
            // Demand increases → price rises slightly
            if (_mult.ContainsKey(itemId))
                _mult[itemId] = Mathf.Min(2f, _mult[itemId] + 0.04f * count);
        }
    }
}
