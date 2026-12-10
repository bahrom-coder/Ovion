using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    [Serializable]
    public struct SpellSave
    {
        public string id;
        public int level;
        public float xp;
    }

    public enum CastResult { Ok, UnknownSpell, NotLearned, OnCooldown, NotEnoughMana, Dead }

    /// <summary>Learned spells with level and experience. Pure C#; scales to any number of spells.</summary>
    public sealed class SpellBook
    {
        private readonly Dictionary<string, SpellSave> _spells = new Dictionary<string, SpellSave>();
        private readonly List<string> _order = new List<string>();

        public event Action<string, int> LeveledUp;
        public event Action Changed;

        public IReadOnlyList<string> LearnedIds => _order;
        public int Count => _order.Count;

        public static float XpForNextLevel(int level) => 40f * Mathf.Pow(Mathf.Max(1, level), 1.45f);

        public bool Knows(string id) => !string.IsNullOrEmpty(id) && _spells.ContainsKey(id);

        public void Learn(string id, int level = 1)
        {
            if (string.IsNullOrEmpty(id) || _spells.ContainsKey(id)) return;
            _spells[id] = new SpellSave { id = id, level = Mathf.Max(1, level), xp = 0f };
            _order.Add(id);
            Changed?.Invoke();
        }

        public int GetLevel(string id) => _spells.TryGetValue(id ?? string.Empty, out var s) ? s.level : 0;
        public float GetXp(string id) => _spells.TryGetValue(id ?? string.Empty, out var s) ? s.xp : 0f;

        /// <summary>Adds experience; returns true when the spell levelled up (possibly several times).</summary>
        public bool AddXp(string id, float xp, int maxLevel)
        {
            if (xp <= 0f || !_spells.TryGetValue(id ?? string.Empty, out var s)) return false;
            if (s.level >= maxLevel) return false;
            s.xp += xp;
            bool leveled = false;
            while (s.level < maxLevel && s.xp >= XpForNextLevel(s.level))
            {
                s.xp -= XpForNextLevel(s.level);
                s.level++;
                leveled = true;
            }
            if (s.level >= maxLevel) s.xp = 0f;
            _spells[id] = s;
            if (leveled) LeveledUp?.Invoke(id, s.level);
            Changed?.Invoke();
            return leveled;
        }

        public List<SpellSave> ToSave()
        {
            var list = new List<SpellSave>(_order.Count);
            foreach (var id in _order) list.Add(_spells[id]);
            return list;
        }

        public void LoadFrom(List<SpellSave> saves, Func<string, SpellDefinition> resolve)
        {
            _spells.Clear();
            _order.Clear();
            if (saves != null)
            {
                foreach (var s in saves)
                {
                    if (string.IsNullOrEmpty(s.id) || _spells.ContainsKey(s.id)) continue;
                    var def = resolve?.Invoke(s.id);
                    if (resolve != null && def == null) continue; // spell removed from content
                    int max = def != null ? def.maxLevel : 99;
                    _spells[s.id] = new SpellSave { id = s.id, level = Mathf.Clamp(s.level, 1, max), xp = Mathf.Max(0f, s.xp) };
                    _order.Add(s.id);
                }
            }
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Validates and pays for casts: knowledge, cooldowns (via IClock for deterministic tests) and mana.
    /// Execution of the spell's effects is done separately by SpellExecutor.
    /// </summary>
    public sealed class SpellCaster
    {
        private readonly Dictionary<string, double> _readyAt = new Dictionary<string, double>();
        private readonly IClock _clock;
        public SpellBook Book { get; }
        public Vital Mana { get; }
        public Func<bool> IsDeadCheck { get; set; }

        public SpellCaster(SpellBook book, Vital mana, IClock clock)
        {
            Book = book ?? throw new ArgumentNullException(nameof(book));
            Mana = mana ?? throw new ArgumentNullException(nameof(mana));
            _clock = clock ?? UnityClock.Instance;
        }

        public float CooldownRemaining(string id)
        {
            if (string.IsNullOrEmpty(id) || !_readyAt.TryGetValue(id, out var t)) return 0f;
            return Mathf.Max(0f, (float)(t - _clock.Now));
        }

        public float CooldownNormalized(SpellDefinition def)
        {
            if (def == null) return 0f;
            float total = def.GetCooldown(Book.GetLevel(def.id));
            return total <= 0f ? 0f : Mathf.Clamp01(CooldownRemaining(def.id) / total);
        }

        public CastResult Check(SpellDefinition def)
        {
            if (def == null) return CastResult.UnknownSpell;
            if (IsDeadCheck != null && IsDeadCheck()) return CastResult.Dead;
            if (!Book.Knows(def.id)) return CastResult.NotLearned;
            if (CooldownRemaining(def.id) > 0f) return CastResult.OnCooldown;
            if (Mana.Current + 0.0001f < def.GetManaCost(Book.GetLevel(def.id))) return CastResult.NotEnoughMana;
            return CastResult.Ok;
        }

        /// <summary>Checks, spends mana and starts the cooldown. Returns the result.</summary>
        public CastResult TryCast(SpellDefinition def)
        {
            var r = Check(def);
            if (r != CastResult.Ok) return r;
            int level = Book.GetLevel(def.id);
            Mana.TrySpend(def.GetManaCost(level));
            _readyAt[def.id] = _clock.Now + def.GetCooldown(level);
            return CastResult.Ok;
        }

        public void ResetCooldowns() => _readyAt.Clear();

        public static string Describe(CastResult r)
        {
            switch (r)
            {
                case CastResult.OnCooldown: return "Spell is recharging";
                case CastResult.NotEnoughMana: return "Not enough mana";
                case CastResult.NotLearned: return "You don't know that spell";
                case CastResult.Dead: return "";
                case CastResult.UnknownSpell: return "No spell selected";
                default: return "";
            }
        }
    }
}
