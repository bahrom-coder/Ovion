using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    // =========================================================================
    // Gem stat bonuses per gem type
    // =========================================================================
    public static class GemBonusTable
    {
        public struct GemBonus
        {
            public float bonusHp;        // flat max-HP increase
            public float bonusMana;      // flat max-mana increase
            public float bonusArmor;     // flat armor
            public float bonusDamage;    // flat melee damage bonus
            public DamageType elementType;  // elemental damage added to melee
            public float elementDamage;  // how much elemental damage per hit
        }

        private static readonly Dictionary<string, GemBonus> _table = new Dictionary<string, GemBonus>
        {
            { "ruby",       new GemBonus { bonusDamage=4f,  elementType=DamageType.Fire,      elementDamage=6f  } },
            { "sapphire",   new GemBonus { bonusMana=30f,   elementType=DamageType.Ice,       elementDamage=4f  } },
            { "emerald",    new GemBonus { bonusHp=25f,     elementType=DamageType.Earth,     elementDamage=3f  } },
            { "topaz",      new GemBonus { bonusArmor=5f,   elementType=DamageType.Lightning, elementDamage=5f  } },
            { "amethyst",   new GemBonus { bonusMana=50f,   bonusDamage=2f                                     } },
            { "black_opal", new GemBonus { bonusHp=40f,     bonusArmor=8f,  bonusDamage=3f                     } },
            { "soul_gem",   new GemBonus { bonusHp=60f,     bonusMana=60f,  bonusDamage=5f,
                                           elementType=DamageType.Dark, elementDamage=8f                        } },
            { "void_shard", new GemBonus { bonusHp=80f,     bonusMana=80f,  bonusArmor=12f, bonusDamage=10f,
                                           elementType=DamageType.Arcane, elementDamage=12f                     } },
            { "crystal",    new GemBonus { bonusMana=15f                                                        } },
            { "mana_shard", new GemBonus { bonusMana=25f                                                        } },
        };

        public static GemBonus Get(string gemId)
        {
            _table.TryGetValue(gemId, out var b);
            return b;
        }

        public static bool IsGem(string itemId)
        {
            return _table.ContainsKey(itemId);
        }
    }

    // =========================================================================
    // Socket system — tracks which gems are socketed in which equipment slots
    // =========================================================================
    [Serializable]
    public struct GemSocketSave
    {
        public string slotName;   // EquipSlot.ToString()
        public string gemId;
    }

    public sealed class GemSocketSystem : MonoBehaviour
    {
        public static GemSocketSystem Instance { get; private set; }

        // One gem per equipment slot (weapons: use "Weapon" key)
        private readonly Dictionary<string, string> _sockets = new Dictionary<string, string>();

        private PlayerCharacter _player;

        public event Action Changed;

        private void Awake() { Instance = this; }

        public void Initialize(PlayerCharacter player) { _player = player; }

        // ---- Socket API -------------------------------------------------------
        public bool HasSocket(string slotKey) => _sockets.ContainsKey(slotKey);

        public string GetGem(string slotKey)
        {
            _sockets.TryGetValue(slotKey, out var g);
            return g;
        }

        /// <summary>Socket gemId into slotKey. Returns the previously socketed gem (or null).</summary>
        public string Socket(string slotKey, string gemId)
        {
            _sockets.TryGetValue(slotKey, out var prev);
            if (string.IsNullOrEmpty(gemId))
                _sockets.Remove(slotKey);
            else
                _sockets[slotKey] = gemId;
            Changed?.Invoke();
            GameEvents.Notify($"Socketed {ContentDatabase.Active?.ItemName(gemId)} into {slotKey}", GameEvents.GoodColor);
            return prev;
        }

        /// <summary>Remove gem from slot and return it to player inventory.</summary>
        public void Unsocket(string slotKey)
        {
            if (!_sockets.TryGetValue(slotKey, out var gem)) return;
            _sockets.Remove(slotKey);
            _player?.Inventory.Inventory.Add(gem, 1);
            Changed?.Invoke();
            GameEvents.Notify($"Removed {ContentDatabase.Active?.ItemName(gem)}", GameEvents.InfoColor);
        }

        // ---- Stat aggregation -------------------------------------------------
        public float TotalBonusHp()     => Sum(b => b.bonusHp);
        public float TotalBonusMana()   => Sum(b => b.bonusMana);
        public float TotalBonusArmor()  => Sum(b => b.bonusArmor);
        public float TotalBonusDamage() => Sum(b => b.bonusDamage);

        /// <summary>All elemental hit bonuses from socketed gems.</summary>
        public List<(DamageType type, float amount)> ElementalBonuses()
        {
            var result = new List<(DamageType, float)>();
            foreach (var kv in _sockets)
            {
                var b = GemBonusTable.Get(kv.Value);
                if (b.elementDamage > 0f)
                    result.Add((b.elementType, b.elementDamage));
            }
            return result;
        }

        private float Sum(Func<GemBonusTable.GemBonus, float> selector)
        {
            float t = 0f;
            foreach (var kv in _sockets) t += selector(GemBonusTable.Get(kv.Value));
            return t;
        }

        // ---- Save/Load --------------------------------------------------------
        public List<GemSocketSave> ToSave()
        {
            var list = new List<GemSocketSave>();
            foreach (var kv in _sockets)
                list.Add(new GemSocketSave { slotName = kv.Key, gemId = kv.Value });
            return list;
        }

        public void LoadFrom(List<GemSocketSave> entries)
        {
            _sockets.Clear();
            if (entries == null) return;
            foreach (var e in entries)
                if (!string.IsNullOrEmpty(e.slotName) && !string.IsNullOrEmpty(e.gemId))
                    _sockets[e.slotName] = e.gemId;
            Changed?.Invoke();
        }
    }

    // =========================================================================
    // Gem Buff — timed stat boost from shrines
    // =========================================================================
    public sealed class GemBuff : MonoBehaviour
    {
        public static GemBuff Instance { get; private set; }

        private float _hpBonus, _manaBonus, _armorBonus, _damageBonus;
        private float _timer;
        private string _activeName;

        public bool IsActive => _timer > 0f;
        public float Remaining => _timer;
        public float BonusHp     => IsActive ? _hpBonus    : 0f;
        public float BonusMana   => IsActive ? _manaBonus  : 0f;
        public float BonusArmor  => IsActive ? _armorBonus : 0f;
        public float BonusDamage => IsActive ? _damageBonus: 0f;

        private void Awake() { Instance = this; }

        private void Update()
        {
            if (_timer > 0f)
            {
                _timer -= Time.deltaTime;
                if (_timer <= 0f)
                {
                    _timer = 0f;
                    GameEvents.Notify($"{_activeName} buff expired.", GameEvents.WarnColor);
                }
            }
        }

        public void Apply(string gemId, float duration = 600f)
        {
            var b = GemBonusTable.Get(gemId);
            // Shrines give 2.5× the socket bonus, for duration seconds
            _hpBonus     = b.bonusHp     * 2.5f;
            _manaBonus   = b.bonusMana   * 2.5f;
            _armorBonus  = b.bonusArmor  * 2.5f;
            _damageBonus = b.bonusDamage * 2.5f + b.elementDamage * 1.5f;
            _timer       = duration;
            _activeName  = ContentDatabase.Active?.ItemName(gemId) ?? gemId;
            GameEvents.Notify($"<color=#ffd966>{_activeName} Blessing</color> active for {duration / 60f:0} min!", GameEvents.GoodColor);
            VfxSystem.Burst(transform.position, new Color(0.9f, 0.75f, 1f), 20, 3f, 0.1f);
        }
    }
}
