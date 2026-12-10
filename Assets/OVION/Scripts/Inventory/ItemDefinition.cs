using UnityEngine;

namespace Ovion
{
    public enum ItemCategory { Resource, Tool, Weapon, Armor, Consumable, Placeable, Magic }
    public enum EquipSlot { None, Head, Body, Legs, Accessory }
    public enum ToolType { None, Axe, Pickaxe, Sword, Bow, FishingRod, Shield }

    /// <summary>Data-driven item definition. Every item in the game is one of these assets.</summary>
    [CreateAssetMenu(menuName = "OVION/Item Definition", fileName = "Item_")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id = "item";
        public string displayName = "Item";
        [TextArea] public string description = "";
        public ItemCategory category = ItemCategory.Resource;
        [Tooltip("Optional authored icon. When empty a stylised icon is generated at runtime.")]
        public Sprite icon;
        public Color iconColor = Color.white;
        [Tooltip("Glyph drawn on generated icons (one or two characters).")]
        public string iconGlyph = "";

        [Header("Stacking")]
        [Min(1)] public int maxStack = 99;

        [Header("Equipment / Tools")]
        public EquipSlot equipSlot = EquipSlot.None;
        public ToolType toolType = ToolType.None;
        [Tooltip("Tool tier – resource nodes may require a minimum tier.")]
        public int toolTier;
        [Tooltip("Damage dealt to resource nodes per hit.")]
        public float toolPower = 1f;
        [Tooltip("0 means the item has no durability.")]
        public int maxDurability;
        public float weaponDamage = 5f;
        public float attackCooldown = 0.6f;
        public float armor;
        public float bonusMaxMana;

        [Header("Consumable")]
        public float restoreHealth;
        public float restoreHunger;
        public float restoreThirst;
        public float restoreStamina;
        public float restoreMana;
        public float warmth;

        [Header("Placeable")]
        [Tooltip("Building piece id placed when this item is used.")]
        public string placeablePieceId = "";

        public bool IsStackable => maxStack > 1;
        public bool HasDurability => maxDurability > 0;
        public bool IsConsumable => category == ItemCategory.Consumable;
        public bool IsPlaceable => !string.IsNullOrEmpty(placeablePieceId);
        public bool IsEquippable => equipSlot != EquipSlot.None;
    }
}
