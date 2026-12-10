using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public enum EnchantType { None, Flame, Frost, Storm, Venom, Holy, Shadow }

    public sealed class EnchantData
    {
        public EnchantType Type;
        public int         Level; // 1-3
        public float       BonusDamage => Level * 8f;
        public DamageType  DamageType  => EnchantingSystem.ToDamageType(Type);
    }

    /// <summary>Qurolga sehrli kuch qo'shish stansiyasi.</summary>
    public static class EnchantingSystem
    {
        // ItemId → current enchant
        private static readonly Dictionary<string, EnchantData> _enchants =
            new Dictionary<string, EnchantData>();

        public static EnchantData GetEnchant(string itemId) =>
            _enchants.TryGetValue(itemId, out var e) ? e : null;

        public static bool Enchant(PlayerCharacter player, int weaponSlot, EnchantType type)
        {
            var inv  = player.Inventory?.Inventory;
            if (inv == null) return false;
            var stack = inv[weaponSlot];
            if (stack.IsEmpty) return false;

            // Cost: 1 soul_gem + 50 gold
            if (!inv.Has("soul_gem", 1) || !inv.Has("gold_coin", 50))
            {
                GameEvents.Notify("Need 1 soul_gem + 50 gold to enchant.", GameEvents.WarnColor);
                return false;
            }

            inv.Remove("soul_gem", 1);
            inv.Remove("gold_coin", 50);

            int curLevel = 1;
            if (_enchants.TryGetValue(stack.itemId, out var old) && old.Type == type)
                curLevel = Mathf.Min(old.Level + 1, 3);

            _enchants[stack.itemId] = new EnchantData { Type = type, Level = curLevel };
            GameEvents.Notify($"{stack.itemId} enchanted: {type} Lv{curLevel}!", new Color(0.7f, 0.4f, 1f));
            VfxSystem.Burst(player.transform.position + Vector3.up, EnchantColor(type), 20, 3f, 0.12f);
            return true;
        }

        public static DamageType ToDamageType(EnchantType t)
        {
            switch (t)
            {
                case EnchantType.Flame:  return DamageType.Fire;
                case EnchantType.Frost:  return DamageType.Ice;
                case EnchantType.Storm:  return DamageType.Lightning;
                case EnchantType.Venom:  return DamageType.Dark;
                case EnchantType.Holy:   return DamageType.Light;
                case EnchantType.Shadow: return DamageType.Dark;
                default:                 return DamageType.Physical;
            }
        }

        public static Color EnchantColor(EnchantType t)
        {
            switch (t)
            {
                case EnchantType.Flame:  return new Color(1f, 0.4f, 0.1f);
                case EnchantType.Frost:  return new Color(0.4f, 0.8f, 1f);
                case EnchantType.Storm:  return new Color(1f, 1f, 0.2f);
                case EnchantType.Venom:  return new Color(0.3f, 1f, 0.3f);
                case EnchantType.Holy:   return new Color(1f, 1f, 0.9f);
                case EnchantType.Shadow: return new Color(0.5f, 0.1f, 0.8f);
                default:                 return Color.white;
            }
        }
    }
}
